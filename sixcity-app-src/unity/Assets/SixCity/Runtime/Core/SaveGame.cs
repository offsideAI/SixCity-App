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
            // These flags are Toronto's. Every later city has its own in visits. Stamps need no split: place ids are unique in the world.
            public bool rented, towerSeen, flownOnce;
            public string rentedOn = "";
            public List<long> stamps = new();
            public bool reduceMotion, seatView, invertDrive;
            public float volume = 1;
            public bool cameraPad = true, drivePad = true; // on-screen D-pads
            public bool flyButton = true;                  // the Fly / Land button in the corner
            public bool nightSeen;                         // the night arrival has played once
            public List<Visit> visits = new();
            public bool controller;                        // play with a paired controller; hides both D-pads
        }

        [Serializable] public sealed class Visit { public string city, rentedOn = ""; public bool rented, finaleSeen, nightSeen; }

        Visit Here
        {
            get
            {
                var id = Game.City.Id();
                foreach (var v in data.visits) if (v.city == id) return v;
                var n = new Visit { city = id }; data.visits.Add(n); return n;
            }
        }
        static bool First => Game.City == City.Toronto;
        // What has happened in the city the player is in.
        public bool Rented { get => First ? data.rented : Here.rented; set { if (First) data.rented = value; else Here.rented = value; } }
        public string RentedOn { get => First ? data.rentedOn : Here.rentedOn; set { if (First) data.rentedOn = value; else Here.rentedOn = value; } }
        public bool FinaleSeen { get => First ? data.towerSeen : Here.finaleSeen; set { if (First) data.towerSeen = value; else Here.finaleSeen = value; } }
        public bool NightSeen { get => First ? data.nightSeen : Here.nightSeen; set { if (First) data.nightSeen = value; else Here.nightSeen = value; } }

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
            foreach (var v in o.visits)
            {
                var mine = data.visits.Find(m => m.city == v.city);
                if (mine == null) { data.visits.Add(v); continue; }
                mine.rented |= v.rented; mine.finaleSeen |= v.finaleSeen; mine.nightSeen |= v.nightSeen;
                if (mine.rentedOn == "") mine.rentedOn = v.rentedOn;
            }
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
