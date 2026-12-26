using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace SixCity.Core
{
    /// <summary>The passport and a few flags, kept on the device. A cloud store may mirror the same text.
    /// Apple TV gives an app no folder of its own, so there the text goes into the small settings store.</summary>
    public sealed class SaveGame
    {
        [Serializable] public sealed class Data
        {
            public int version = 1;
            public bool rented, towerSeen, flownOnce;
            public string rentedOn = "";
            public List<long> stamps = new();
            public bool reduceMotion, seatView, invertDrive;
            public float volume = 1;
            public bool cameraPad = true, drivePad = true; // on-screen D-pads
            public bool flyButton = true;                  // the Fly / Land button in the corner
            public bool nightSeen;                         // the night arrival has played once
            public bool controller;                        // play with a paired controller; hides both D-pads
        }

        public static string Path = null;
        public static Action<string> Mirror;           // set by the platform layer
        static SaveGame current;
        public static SaveGame Current => current ??= Load();

        public Data data = new();
        readonly HashSet<long> stamped = new();

        public const string Key = "passport";
        static string File => Path ??= Application.persistentDataPath == "" ? "" : System.IO.Path.Combine(Application.persistentDataPath, "passport.json");
        static bool Folder => File != "";

        public static SaveGame Load()
        {
            var s = new SaveGame();
            if (!Folder)
            {
                try { s.data = JsonUtility.FromJson<Data>(PlayerPrefs.GetString(Key, "")) ?? new Data(); }
                catch (ArgumentException e) { Debug.LogWarning($"[SixCity] save unreadable, starting fresh: {e.Message}"); }
            }
            else try { if (System.IO.File.Exists(File)) s.data = JsonUtility.FromJson<Data>(System.IO.File.ReadAllText(File)) ?? new Data(); }
            catch (Exception e) { Debug.LogWarning($"[SixCity] save unreadable, starting fresh: {e.Message}"); System.IO.File.Copy(File, File + ".bad", true); }
            s.stamped.UnionWith(s.data.stamps);
            return current = s;
        }

        /// <summary>Adds what another device had. Nothing is ever removed.</summary>
        public void Merge(string json)
        {
            if (string.IsNullOrEmpty(json)) return;
            Data o;
            try { o = JsonUtility.FromJson<Data>(json); } catch (ArgumentException) { return; }
            if (o == null) return;
            foreach (var id in o.stamps) if (stamped.Add(id)) data.stamps.Add(id);
            data.rented |= o.rented; data.towerSeen |= o.towerSeen; data.flownOnce |= o.flownOnce;
            if (data.rentedOn == "") data.rentedOn = o.rentedOn;
        }

        public bool Has(long id) => stamped.Contains(id);

        public bool Stamp(long id)
        {
            if (!stamped.Add(id)) return false;
            data.stamps.Add(id);
            Write();
            return true;
        }

        public void Write()
        {
            var json = JsonUtility.ToJson(data);
            if (!Folder) { PlayerPrefs.SetString(Key, json); PlayerPrefs.Save(); Mirror?.Invoke(json); return; }
            var tmp = File + ".tmp";
            System.IO.File.WriteAllText(tmp, json);
            if (System.IO.File.Exists(File)) System.IO.File.Delete(File);
            System.IO.File.Move(tmp, File);
            Mirror?.Invoke(json);
        }

        public static void Forget() => current = null;
    }
}
