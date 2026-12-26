namespace SixCity.Platform
{
    /// <summary>The few switches that only exist for the Siri Remote. Nothing happens on other devices.</summary>
    public static class AppleTv
    {
        /// <summary>Swipes must not pose as touches on a screen.</summary>
        public static void Setup()
        {
#if UNITY_TVOS && !UNITY_EDITOR
            UnityEngine.tvOS.Remote.touchesEnabled = false;
#endif
        }

        /// <summary>On the landing screen Back leaves the app; in the city it opens the menu. The remote always tells where the thumb is, not how far it slid.</summary>
        public static void Mode(bool backLeaves)
        {
#if UNITY_TVOS && !UNITY_EDITOR
            UnityEngine.tvOS.Remote.allowExitToHome = backLeaves;
            UnityEngine.tvOS.Remote.reportAbsoluteDpadValues = true;
#endif
        }
    }
}
