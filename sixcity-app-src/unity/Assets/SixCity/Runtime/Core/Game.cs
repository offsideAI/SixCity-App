using System;
using UnityEngine;

namespace SixCity.Core
{
    public enum Phase { Arrival, Rental, FirstDrive, Free, TowerFlight }
    public enum Adventure { Day, Night }
    public enum Panel { None, Map, Passport, Photo, Settings, Credits }

    /// <summary>Shared state and events. Systems talk through this and never to each other's internals.</summary>
    public static class Game
    {
        public static Phase Phase { get; private set; }
        public static Panel Panel { get; private set; }
        /// <summary>Which SixCity the player picked on the landing screen.</summary>
        public static Adventure Adventure { get; private set; }
        public static City City { get; private set; }
        public static bool Night => Adventure == Adventure.Night;
        public static event Action<Adventure> Picked;
        public static event Action<Phase> PhaseChanged;
        public static event Action<Panel> PanelChanged;
        public static event Action<CityMap.Place, bool> Stopped;     // place, newly stamped
        public static event Action LeftPlace;
        public static event Action<int> PageFilled;
        public static event Action<string> Hint;
        public static event Action<string> Sound;

        public static bool CanDrive => (Phase is Phase.FirstDrive or Phase.Free) && Panel == Panel.None;

        /// <summary>A free camera would make people unwell on a headset, so its tier has no photo mode.</summary>
        public static bool CanPhoto => !QualityTier.Active || QualityTier.Active.cinematicCamera;

        public static void Pick(Adventure a, City c = City.Toronto) { Adventure = a; City = c; Picked?.Invoke(a); }
        /// <summary>A city's own scene says where we are, also when it was opened without the landing screen.</summary>
        public static void Enter(City c) => City = c;
        /// <summary>Back to the landing screen. The passport is already saved, so nothing is lost.</summary>
        public static void Home() { SaveGame.Current.Write(); UnityEngine.SceneManagement.SceneManager.LoadScene("Boot"); }
        /// <summary>A clean start for the next adventure, once the last one is gone.</summary>
        public static void Restart() { Phase = Phase.Arrival; Panel = Panel.None; City = City.Toronto; Controls.Now = default; }
        public static void Go(Phase p) { Phase = p; PhaseChanged?.Invoke(p); }
        public static void Show(Panel s) { if (Panel == s) return; Panel = s; PanelChanged?.Invoke(s); Play(s == Panel.None ? "ui_close" : "ui_open"); }
        public static void StopAt(CityMap.Place p, bool isNew) { Stopped?.Invoke(p, isNew); if (isNew) Play("stamp"); }
        public static void Leave() => LeftPlace?.Invoke();
        public static void FillPage(int hood) => PageFilled?.Invoke(hood);
        public static void Say(string key) => Hint?.Invoke(key);
        public static void Play(string sound) => Sound?.Invoke(sound);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Clear()
        {
            Phase = Phase.Arrival; Panel = Panel.None; Adventure = Adventure.Day; City = City.Toronto; Picked = null;
            PhaseChanged = null; PanelChanged = null; Stopped = null; LeftPlace = null; PageFilled = null; Hint = null; Sound = null;
        }
    }
}
