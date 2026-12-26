using System;
using System.Collections;
using SixCity.Core;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace SixCity.Platform
{
    /// <summary>Lives in the first scene: holds the screen upright for the landing screen, then turns it and opens the city, which ships as addressable content.</summary>
    public sealed class Loader : MonoBehaviour
    {
        bool opening;
        static bool Turns => SystemInfo.deviceType == DeviceType.Handheld && !Controls.Television;

        IEnumerator Start()
        {
            Game.Restart();
            Game.Picked += Open;
            if (Turns) Screen.orientation = ScreenOrientation.Portrait;
            Resources.UnloadUnusedAssets(); // the city just left, if there was one
            var a = Launch.Options; var i = Array.IndexOf(a, "-sixcity-run");
            if (i < 0 || i + 1 >= a.Length) yield break;
            if (a[i + 1] == "landing") { yield return Landing(); yield break; }
            yield return null;
            var c = Array.IndexOf(a, "-sanfrancisco") >= 0 ? City.SanFrancisco : City.Toronto;
            if (c.Pack() is { Installed: false } pack)
            {
                yield return pack.Download();
                Debug.Log($"PACK_REPORT {c.Id()} {pack.Now} {pack.Problem} MB={pack.Size / 1e6:F0} seconds={Time.realtimeSinceStartup:F0}");
                if (!pack.Installed) yield break;
            }
            Game.Pick(Array.IndexOf(a, "-night") >= 0 ? Adventure.Night : Adventure.Day, c);
        }

        void OnDestroy() => Game.Picked -= Open;

        void Open(Adventure _) { if (!opening) StartCoroutine(Opening()); }

        IEnumerator Opening()
        {
            opening = true;
            yield return new WaitForSecondsRealtime(.45f); // the landing screen fades out
            if (Turns)
            {
                Screen.autorotateToPortrait = Screen.autorotateToPortraitUpsideDown = false;
                Screen.autorotateToLandscapeLeft = Screen.autorotateToLandscapeRight = true;
                Screen.orientation = ScreenOrientation.LandscapeLeft;
                for (var end = Time.realtimeSinceStartup + 1.5f; Screen.width < Screen.height && Time.realtimeSinceStartup < end;) yield return null;
                Screen.orientation = ScreenOrientation.AutoRotation; // either way round, but always sideways
            }
            Addressables.LoadSceneAsync(Game.City.Scene());
        }

        /// <summary>Check from the command line: picture the landing screen, visit the night, come home, visit the day, come home.</summary>
        static int visit;
        IEnumerator Landing()
        {
            yield return new WaitForSeconds(2);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(ScriptedRun.Out, $"landing-{visit}.png"));
            yield return new WaitForSeconds(1);
            Debug.Log($"LANDING_REPORT visit={visit} memoryMb={UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576}");
            if (visit == 4) { Debug.Log("LANDING_OK"); Application.Quit(); yield break; }
            Game.Pick(visit++ % 2 == 0 ? Adventure.Night : Adventure.Day);
        }
    }
}
