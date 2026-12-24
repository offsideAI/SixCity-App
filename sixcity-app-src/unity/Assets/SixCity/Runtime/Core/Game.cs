using System;
using UnityEngine;

namespace SixCity.Core
{
    public enum Phase { Arrival, Rental, FirstDrive, Free, TowerFlight }
    public enum Panel { None, Map, Passport, Photo, Settings }

    /// <summary>Shared state and events. Systems talk through this and never to each other's internals.</summary>
    public static class Game
    {
        public static Phase Phase { get; private set; }
        public static Panel Panel { get; private set; }
        public static event Action<Phase> PhaseChanged;
        public static event Action<Panel> PanelChanged;
        public static event Action<CityMap.Place, bool> Stopped;     // place, newly stamped
        public static event Action LeftPlace;
        public static event Action<int> PageFilled;
        public static event Action<string> Hint;
        public static event Action<string> Sound;

        public static bool CanDrive => (Phase is Phase.FirstDrive or Phase.Free) && Panel == Panel.None;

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
            Phase = Phase.Arrival; Panel = Panel.None;
            PhaseChanged = null; PanelChanged = null; Stopped = null; LeftPlace = null; PageFilled = null; Hint = null; Sound = null;
        }
    }
}
