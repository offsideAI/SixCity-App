using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using SixCity.Core;
using SixCity.Vehicle;
using SixCity.World;
using UnityEngine;

namespace SixCity.Platform
{
    /// <summary>Device check: started with "-sixcity-run drive|fly|screens", it plays a fixed route and writes frame times to run-{name}.json.</summary>
    public sealed class ScriptedRun : MonoBehaviour
    {
        [Serializable] class Report { public string run, device, tier, screen; public int frames, falls, tilesPeak; public float seconds, meanMs, p95Ms, p99Ms, worstMs, memoryMb; }

        IEnumerator Start()
        {
            var a = Environment.GetCommandLineArgs();
            var i = Array.IndexOf(a, "-sixcity-run");
            if (i < 0 || i + 1 >= a.Length) yield break;
            var name = a[i + 1];
            SaveGame.Current.data.rented = true;
            while (Game.Phase != Phase.Free) yield return null;
            var cart = Cart.Current;
            Controls.Scripted = true;
            yield return new WaitForSeconds(5);
            if (name == "screens")
            {
                if (UnityEngine.InputSystem.Touchscreen.current == null) UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Touchscreen>(); // so a Mac shows the D-pads
                yield return new WaitForSeconds(6); // hints fade
                foreach (Panel p in Enum.GetValues(typeof(Panel)))
                {
                    Game.Show(p);
                    yield return new WaitForSeconds(1);
                    ScreenCapture.CaptureScreenshot(Path.Combine(Application.persistentDataPath, $"screen-{p}.png"));
                    yield return new WaitForSeconds(1);
                }
                Debug.Log("SCREENS_OK");
                Application.Quit();
                yield break;
            }
            var times = new List<float>(20000);
            var start = Time.realtimeSinceStartup;
            var peak = 0;
            if (name == "fly") { cart.Place(new Vector3(0, 150, -900), -13, true); }
            var pilot = new Autopilot(CityMap.Current.guide);
            var shots = Path.Combine(Application.persistentDataPath, $"run-{name}-");
            var next = 6f; var shot = 0;
            while (Time.realtimeSinceStartup - start < 240)
            {
                if (name == "drive") { pilot.Tick(cart); if (pilot.Done) break; }
                else
                {
                    var to = new Vector3(-1560, 0, 6800) - cart.transform.position;
                    if (to.z < 60) break;
                    var angle = Mathf.DeltaAngle(cart.Yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
                    Controls.Now = new DriveInput { steer = Mathf.Clamp(angle / 25, -1, 1), drive = cart.Altitude < 260 ? .8f : .2f };
                }
                times.Add(Time.unscaledDeltaTime * 1000);
                peak = Mathf.Max(peak, Streamer.Current.Loaded);
                if (Time.realtimeSinceStartup - start > next) { next += 12; ScreenCapture.CaptureScreenshot($"{shots}{shot++}.png"); times.Add(0); times.RemoveAt(times.Count - 1); }
                yield return null;
            }
            Controls.Now = default;
            times.Sort();
            float sum = 0; foreach (var t in times) sum += t;
            var r = new Report
            {
                run = name, device = SystemInfo.deviceModel, tier = QualityTier.Active.name, screen = $"{Screen.width}x{Screen.height}", frames = times.Count, falls = cart.Falls, tilesPeak = peak,
                seconds = Time.realtimeSinceStartup - start, meanMs = sum / times.Count, p95Ms = times[(int)(times.Count * .95f)], p99Ms = times[(int)(times.Count * .99f)], worstMs = times[^1],
                memoryMb = UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong() / 1048576f
            };
            File.WriteAllText(Path.Combine(Application.persistentDataPath, $"run-{name}.json"), JsonUtility.ToJson(r, true));
            Debug.Log("RUN_REPORT " + JsonUtility.ToJson(r));
            yield return new WaitForSeconds(1);
            Application.Quit();
        }
    }
}
