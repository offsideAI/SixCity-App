using System;
using SixCity.Core;

namespace SixCity.Platform
{
    /// <summary>Connects photo mode to the Photos app on iPhone and iPad. Nothing happens on other devices.</summary>
    public static class Photos
    {
        public static void Setup()
        {
#if UNITY_IOS && !UNITY_EDITOR
            Album.Save = (png, then) => { waiting = then; SixCitySavePhoto(png, png.Length, Done); };
#endif
        }

#if UNITY_IOS && !UNITY_EDITOR
        delegate void Answer(int ok);
        static Action<bool> waiting;
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void SixCitySavePhoto(byte[] png, int length, Answer done);
        [AOT.MonoPInvokeCallback(typeof(Answer))] static void Done(int ok) { var then = waiting; waiting = null; then?.Invoke(ok != 0); }
#endif
    }
}
