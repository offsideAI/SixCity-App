#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using NUnit.Framework;
using SixCity.Core;
using UnityEngine;
using UnityEngine.TestTools;

namespace SixCity.Tests.PlayMode
{
    /// <summary>Downloads a small made-up city from a stand-in web host that can be told to misbehave.</summary>
    public class PackTests
    {
        /// <summary>A plain file server. It answers one request at a time and notes the range that was asked for.</summary>
        sealed class Shop : IDisposable
        {
            readonly TcpListener listener = new(IPAddress.Loopback, 0);
            readonly byte[] file;
            public readonly List<long> asked = new();
            public int code = 206, breakAfter = -1, breaks, spoil = -1, pause;
            public volatile bool closed;
            public string Url => $"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}";
            public Shop(byte[] f) { file = f; listener.Start(); new Thread(Serve) { IsBackground = true }.Start(); }
            public void Dispose() { closed = true; listener.Stop(); }

            void Serve()
            {
                while (!closed)
                {
                    try
                    {
                        using var c = listener.AcceptTcpClient();
                        using var s = c.GetStream();
                        var text = new StringBuilder(); var one = new byte[1];
                        while (!text.ToString().EndsWith("\r\n\r\n") && s.Read(one, 0, 1) == 1) text.Append((char)one[0]);
                        var range = text.ToString().Split('\n').FirstOrDefault(l => l.StartsWith("Range:", StringComparison.OrdinalIgnoreCase)) ?? "Range: bytes=0-";
                        var from = long.Parse(range.Split('=')[1].Split('-')[0]); var last = range.Split('-').Last().Trim();
                        var to = last == "" ? file.Length - 1 : long.Parse(last);
                        lock (asked) asked.Add(from);
                        if (code is 404 or 503) { Head(s, $"{code} No", 9, ""); s.Write(Encoding.ASCII.GetBytes("not here!")); continue; }
                        if (code == 200) { from = 0; to = file.Length - 1; Head(s, "200 OK", file.Length, ""); }
                        else Head(s, "206 Partial Content", to - from + 1, $"Content-Range: bytes {from}-{to}/{file.Length}\r\n");
                        var data = file.Skip((int)from).Take((int)(to - from + 1)).ToArray();
                        if (spoil >= from && spoil <= to) { data[spoil - from] ^= 255; spoil = -1; } // once
                        var n = data.Length;
                        if (breaks > 0 && breakAfter < n) { n = breakAfter; breaks--; }
                        for (var i = 0; i < n; i += 4096) { s.Write(data, i, Math.Min(4096, n - i)); if (pause > 0) Thread.Sleep(pause); }
                    }
                    catch (Exception) { /* the player hung up, or the test is over */ }
                }
            }

            static void Head(Stream s, string status, long length, string more) { var b = Encoding.ASCII.GetBytes($"HTTP/1.1 {status}\r\nContent-Length: {length}\r\nConnection: close\r\n{more}\r\n"); s.Write(b, 0, b.Length); }
        }

        string root; byte[] file; CityPack.Contents list; Shop shop;

        [SetUp] public void Up()
        {
            root = Path.Combine(Application.temporaryCachePath, $"pack-{Guid.NewGuid():N}");
            int[] sizes = { 70_000, 200_000, 5, 131_072 };
            file = new byte[sizes.Sum()]; new System.Random(7).NextBytes(file);
            using var sha = SHA256.Create();
            var at = 0;
            list = new CityPack.Contents { file = "test.pack", size = file.Length, items = sizes.Select((n, i) => { var o = new CityPack.Item { name = $"{i}.bundle", offset = at, size = n, sha = BitConverter.ToString(sha.ComputeHash(file, at, n)).Replace("-", "").ToLowerInvariant() }; at += n; return o; }).ToArray() };
            shop = new Shop(file);
            CityPack.Forget(); CityPack.Root = root; CityPack.Host = shop.Url;
        }

        [TearDown] public void Down() { shop.Dispose(); CityPack.Forget(); if (Directory.Exists(root)) Directory.Delete(root, true); }

        static IEnumerator Until(Func<bool> done, float seconds, string what)
        {
            var end = Time.realtimeSinceStartup + seconds;
            while (!done()) { if (Time.realtimeSinceStartup > end) Assert.Fail("timed out waiting for " + what); yield return null; }
        }

        void Whole(CityPack p)
        {
            Assert.AreEqual(CityPack.State.Ready, p.Now, p.Problem); Assert.IsNull(p.Problem); Assert.AreEqual(1, p.Progress);
            foreach (var i in list.items) CollectionAssert.AreEqual(file.Skip((int)i.offset).Take((int)i.size), File.ReadAllBytes(Path.Combine(p.Folder, i.name)));
            Assert.AreEqual(list.items.Length, Directory.GetFiles(p.Folder).Length, "nothing else is left behind");
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator Pack_ComesDownWhole_AndIsStillThereNextTime()
        {
            var p = new CityPack("test", list); Assert.AreEqual(CityPack.State.Missing, p.Now);
            p.Begin(); yield return Until(() => p.Now != CityPack.State.Loading, 20, "the download");
            Whole(p); Assert.AreEqual(1, shop.asked.Count);
            Assert.IsTrue(new CityPack("test", list).Installed);
            p.Remove(); Assert.AreEqual(CityPack.State.Missing, p.Now); Assert.IsFalse(Directory.Exists(p.Folder));
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator Pack_GoesOn_AfterTheLineBreaks()
        {
            shop.breakAfter = 150_000; shop.breaks = 2;
            var p = new CityPack("test", list); p.Begin();
            yield return Until(() => p.Now != CityPack.State.Loading, 40, "the download");
            Whole(p);
            Assert.Greater(shop.asked.Count, 1); Assert.AreEqual(70_000, shop.asked[1], "it asks only for what is missing");
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator Pack_ThrowsAwayADamagedFile_AndFetchesItAgain()
        {
            shop.spoil = 100_000;
            var p = new CityPack("test", list); p.Begin();
            yield return Until(() => p.Now != CityPack.State.Loading, 40, "the download");
            Whole(p); Assert.AreEqual(70_000, shop.asked[1]);
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator Pack_WorksWithAHostThatIgnoresRanges()
        {
            shop.code = 200; shop.breakAfter = 100_000; shop.breaks = 1;
            var p = new CityPack("test", list); p.Begin();
            yield return Until(() => p.Now != CityPack.State.Loading, 40, "the download");
            Whole(p);
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator Pack_CanBeStopped_AndTakenUpAgain()
        {
            shop.pause = 20;
            var p = new CityPack("test", list); p.Begin();
            yield return Until(() => p.Progress > .3f, 20, "a third of it");
            p.Cancel(); yield return Until(() => p.Now != CityPack.State.Loading, 10, "the stop");
            Assert.AreEqual(CityPack.State.Missing, p.Now); Assert.IsNull(p.Problem); Assert.Greater(p.Progress, .1f, "what has arrived is kept");
            shop.pause = 0; p.Begin(); yield return Until(() => p.Now != CityPack.State.Loading, 20, "the rest");
            Whole(p); Assert.AreEqual(70_000, shop.asked[1]);
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator Pack_SaysSo_WhenTheFileOrTheHostIsGone()
        {
            shop.code = 404;
            var p = new CityPack("test", list); p.Begin(); yield return Until(() => p.Now != CityPack.State.Loading, 20, "an answer");
            Assert.AreEqual(CityPack.State.Failed, p.Now); Assert.AreEqual("pack.gone", p.Problem);
            shop.Dispose(); p.Begin(); yield return Until(() => p.Now != CityPack.State.Loading, 45, "an answer");
            Assert.AreEqual(CityPack.State.Failed, p.Now); Assert.AreEqual("pack.offline", p.Problem);
            Assert.IsTrue(Words.Get(p.Problem) != p.Problem, "the player gets words, not a key");
        }
    }
}
#endif
