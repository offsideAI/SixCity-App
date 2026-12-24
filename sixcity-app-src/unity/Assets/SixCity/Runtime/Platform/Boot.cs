using SixCity.Core;
using UnityEngine;

namespace SixCity.Platform
{
    /// <summary>Runs first: picks the quality tier for this device and restores the save.</summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class Boot : MonoBehaviour
    {
        public QualityTier high, standard, vision;

        void Awake()
        {
            Pick().Apply();
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            AudioListener.volume = SaveGame.Current.data.volume;
        }

        public QualityTier Pick()
        {
            if (Application.platform == RuntimePlatform.VisionOS) return vision;
            if (Application.platform == RuntimePlatform.tvOS) return standard;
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
