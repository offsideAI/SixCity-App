using SixCity.Core;
using UnityEngine;

namespace SixCity.Platform
{
    /// <summary>Runs first: picks the quality tier for this device and restores the save.</summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class Boot : MonoBehaviour
    {
        public QualityTier high, standard, vision, tv;
        /// <summary>A tier asked for by name, by a test or by -tier on the command line.</summary>
        public static string Want;

        void Awake()
        {
            Pick().Apply();
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            AppleTv.Setup();
            Photos.Setup();
#if UNITY_IOS && !UNITY_EDITOR
            CityPack.Exclude = folder => UnityEngine.iOS.Device.SetNoBackupFlag(folder); // Apple asks this of anything that can be downloaded again
#endif
            AudioListener.volume = SaveGame.Current.data.volume;
        }

        public QualityTier Pick()
        {
            var a = Launch.Options; var i = System.Array.IndexOf(a, "-tier");
            var name = Want ?? (i >= 0 && i + 1 < a.Length ? a[i + 1] : null);
            if (name != null) foreach (var t in new[] { high, standard, vision, tv }) if (t && t.name == name + "_Tier") return t;
            if (Application.platform == RuntimePlatform.VisionOS) return vision;
            if (Application.platform == RuntimePlatform.tvOS) return tv;
            if (Application.platform != RuntimePlatform.IPhonePlayer) return high;
            return ForModel(SystemInfo.deviceModel, SystemInfo.systemMemorySize) ? high : standard;
        }

        /// <summary>True for iPhone 15 Pro and later Pro-class chips, and for iPads with 8 GB or more (M-series).</summary>
        public static bool ForModel(string model, int memoryMb)
        {
            if (model.StartsWith("iPad")) return memoryMb > 7000;
            if (!model.StartsWith("iPhone")) return false;
            var comma = model.IndexOf(',');
            return comma > 6 && int.TryParse(model.Substring(6, comma - 6), out var gen) && (gen >= 17 || gen == 16);
        }
    }
}
