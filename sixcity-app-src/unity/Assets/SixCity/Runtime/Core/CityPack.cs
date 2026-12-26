using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UnityEngine;
using UnityEngine.Networking;

namespace SixCity.Core
{
    /// <summary>
    /// A city that is downloaded after the app. One plain file on a web host holds all its bundles end to end. The app carries the list of what is
    /// inside, with a checksum for each, so a wrong or damaged file is never opened, and a download that breaks off goes on where it stopped.
    /// </summary>
    public sealed class CityPack
    {
        public enum State { Missing, Loading, Ready, Failed }
        [Serializable] public sealed class Item { public string name, sha; public long offset, size; }
        [Serializable] public sealed class Contents { public string file; public long size; public Item[] items; }

        static readonly Dictionary<string, CityPack> packs = new();
        /// <summary>Where the files are served from. Kept in Resources/Packs/host.txt; the option -sixcity-host overrides it for checks.</summary>
        public static string Host;
        public static string Root;

        public readonly string id;
        public readonly Contents contents;
        public State Now { get; private set; }
        /// <summary>A text key that says what went wrong.</summary>
        public string Problem { get; private set; }
        long done; Receiver receiver; UnityWebRequest request; bool stop;

        public string Folder => Path.Combine(Root, id);
        /// <summary>False when the app was built without this city.</summary>
        public bool Offered => contents != null || Application.isEditor;
        public bool Installed => Now == State.Ready;
        public long Size => contents?.size ?? 0;
        public float Progress => Size == 0 ? 0 : Mathf.Clamp01((done + (receiver?.Part ?? 0)) / (float)Size);

        /// <summary>Addressables asks for this by name, from the load path of San Francisco's groups.</summary>
        [UnityEngine.Scripting.Preserve] public static string SanFranciscoFolder { get { Prepare(); return Path.Combine(Root, "sanfrancisco"); } }

        static void Prepare()
        {
            // Apple TV gives an app no folder of its own, only a cache that the system may empty when space runs low.
            Root ??= Path.Combine(Application.persistentDataPath == "" ? Application.temporaryCachePath : Application.persistentDataPath, "cities");
            if (Host != null) return;
            var a = Launch.Options; var i = Array.IndexOf(a, "-sixcity-host");
            var text = Resources.Load<TextAsset>("Packs/host");
            Host = i >= 0 && i + 1 < a.Length ? a[i + 1] : text ? text.text.Trim() : "";
        }

        public static CityPack Of(string id)
        {
            if (packs.TryGetValue(id, out var p)) return p;
            var text = Resources.Load<TextAsset>($"Packs/{id}");
            return packs[id] = new CityPack(id, text ? JsonUtility.FromJson<Contents>(text.text) : null);
        }

        public CityPack(string id, Contents contents) { Prepare(); this.id = id; this.contents = contents; Look(); }

        public static void Forget() { packs.Clear(); Host = Root = null; }

        bool Have(Item i) { var f = new FileInfo(Path.Combine(Folder, i.name)); return f.Exists && f.Length == i.size; }

        /// <summary>Sees what is on the device. The checksums were checked as the files came in, so sizes are enough here.</summary>
        public void Look()
        {
            if (Now == State.Loading) return;
            done = 0;
            if (contents == null) { Now = Application.isEditor ? State.Ready : State.Missing; return; } // the Editor opens the city from the project
            var all = true;
            foreach (var i in contents.items) if (Have(i)) done += i.size; else all = false;
            if (all) Now = State.Ready; else if (Now != State.Failed) Now = State.Missing;
        }

        public void Cancel() { stop = true; request?.Abort(); }

        public void Remove()
        {
            if (Now == State.Loading) return;
            if (Directory.Exists(Folder)) Directory.Delete(Folder, true);
            Now = State.Missing; done = 0; Problem = null;
        }

        sealed class Runner : MonoBehaviour { }
        static Runner runner;
        /// <summary>Starts the download on an object that outlives the scene, so that it always ends properly.</summary>
        public void Begin()
        {
            if (!runner) { runner = new GameObject("Downloads") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Runner>(); UnityEngine.Object.DontDestroyOnLoad(runner.gameObject); }
            runner.StartCoroutine(Download());
        }

        /// <summary>Fetches whatever is missing. Run it as a coroutine; it ends in Ready, Missing (called off) or Failed.</summary>
        public IEnumerator Download()
        {
            if (Now is State.Loading or State.Ready || contents == null) yield break;
            Now = State.Loading; Problem = null; stop = false;
            var sleep = Screen.sleepTimeout; Screen.sleepTimeout = SleepTimeout.NeverSleep;
            var tries = 0;
            try
            {
                if (!Room()) yield break;
                while (!stop)
                {
                    var from = Array.FindIndex(contents.items, i => !Have(i));
                    if (from < 0) { Tidy(); Now = State.Ready; yield break; }
                    // Neighbours that are missing too come in one request.
                    var to = from; while (to + 1 < contents.items.Length && !Have(contents.items[to + 1])) to++;
                    done = 0; foreach (var i in contents.items) if (Have(i)) done += i.size;
                    var before = done;
                    long first = contents.items[from].offset, last = contents.items[to].offset + contents.items[to].size - 1;
                    using (request = new UnityWebRequest(Host.TrimEnd('/') + "/" + contents.file, UnityWebRequest.kHttpVerbGET))
                    using (receiver = new Receiver(this, from, to, request))
                    {
                        request.downloadHandler = receiver;
                        request.SetRequestHeader("Range", $"bytes={first}-{last}");
                        request.SetRequestHeader("Accept-Encoding", "identity");
                        yield return request.SendWebRequest();
                        receiver.Close();
                        if (stop) break;
                        if (receiver.Full) { Problem = "pack.full"; break; }
                        var code = request.responseCode;
                        if (code is 404 or 410 or 403) { Problem = "pack.gone"; break; }
                        if (receiver.Damaged) Problem = "pack.damaged"; else if (request.result != UnityWebRequest.Result.Success) Problem = "pack.offline"; else Problem = null;
                    }
                    receiver = null; request = null;
                    // As long as something new arrives it keeps going; five misses in a row and it asks the player.
                    tries = done > before ? 0 : tries + 1;
                    if (tries > 4) { Problem ??= "pack.offline"; break; }
                    if (Problem != null) yield return new WaitForSecondsRealtime(Mathf.Min(.5f * (1 << tries), 8));
                }
            }
            finally
            {
                receiver?.Close(); receiver = null; request = null; Screen.sleepTimeout = sleep;
                if (Now == State.Loading) { Now = stop ? State.Missing : State.Failed; if (stop) Problem = null; Look(); }
            }
        }

        bool Room()
        {
            try { Directory.CreateDirectory(Folder); Exclude?.Invoke(Folder); return true; }
            catch (IOException e) { Debug.LogWarning($"[SixCity] {e.Message}"); Problem = "pack.full"; return false; }
        }

        /// <summary>Set by the platform layer: keeps downloads out of the device's backup.</summary>
        public static Action<string> Exclude;

        /// <summary>Clears out what an older version of the city left behind.</summary>
        void Tidy()
        {
            var keep = new HashSet<string>(); foreach (var i in contents.items) keep.Add(i.name);
            foreach (var f in Directory.GetFiles(Folder)) if (!keep.Contains(Path.GetFileName(f))) File.Delete(f);
        }

        /// <summary>Cuts the stream into its files as it arrives. Each gets its name only once its checksum fits.</summary>
        sealed class Receiver : DownloadHandlerScript
        {
            readonly CityPack pack; readonly int last; readonly UnityWebRequest from; readonly IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            int at; long skip = -1; FileStream file;
            public long Part { get; private set; }
            public bool Damaged { get; private set; }
            public bool Full { get; private set; }

            public Receiver(CityPack p, int first, int last, UnityWebRequest r) : base(new byte[1 << 18]) { pack = p; at = first; this.last = last; from = r; }
            Item Current => pack.contents.items[at];
            string Temporary => Path.Combine(pack.Folder, Current.name + ".part");

            protected override bool ReceiveData(byte[] data, int length)
            {
                if (from.responseCode is not (200 or 206)) return true; // an error page, not the city
                if (skip < 0) skip = from.responseCode == 206 ? 0 : Current.offset; // a host that ignores ranges sends the file from its start
                var i = 0;
                if (skip > 0) { var k = (int)Math.Min(skip, length); skip -= k; i = k; }
                try
                {
                    while (i < length && at <= last)
                    {
                        file ??= new FileStream(Temporary, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16);
                        var n = (int)Math.Min(length - i, Current.size - Part);
                        file.Write(data, i, n); hash.AppendData(data, i, n);
                        i += n; Part += n;
                        if (Part < Current.size) continue;
                        file.Dispose(); file = null;
                        var sum = BitConverter.ToString(hash.GetHashAndReset()).Replace("-", "").ToLowerInvariant();
                        if (sum != Current.sha) { File.Delete(Temporary); Part = 0; Damaged = true; return false; }
                        var name = Path.Combine(pack.Folder, Current.name);
                        if (File.Exists(name)) File.Delete(name);
                        File.Move(Temporary, name);
                        pack.done += Current.size; Part = 0; at++;
                    }
                }
                catch (IOException e) { Debug.LogWarning($"[SixCity] {e.Message}"); Full = true; return false; }
                return true;
            }

            public void Close() { file?.Dispose(); file = null; Part = 0; hash.Dispose(); }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Clear() { Forget(); Exclude = null; }
    }
}
