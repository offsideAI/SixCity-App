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
            var a = Launch.Options;
            var i = Array.IndexOf(a, "-sixcity-run");
            if (i < 0 || i + 1 >= a.Length) yield break;
            var name = a[i + 1];
            SaveGame.Current.Rented = true;
            while (Game.Phase != Phase.Free) yield return null;
            var cart = Cart.Current;
            Controls.Scripted = true;
            yield return new WaitForSeconds(5);
            if (name == "landing")
            {
                Picture(Path.Combine(Out, $"landing-{Game.City.Id()}-{Game.Adventure}.png"));
                yield return new WaitForSeconds(1);
                Controls.Scripted = false;
                Game.Home();
                yield break;
            }
            if (name == "screens")
            {
                if (!Controls.Television && UnityEngine.InputSystem.Touchscreen.current == null) UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Touchscreen>(); // so a Mac shows the D-pads
                yield return new WaitForSeconds(6); // hints fade
                foreach (Panel p in Enum.GetValues(typeof(Panel)))
                {
                    Game.Show(p);
                    yield return new WaitForSeconds(1);
                    Picture(Path.Combine(Out, $"screen-{p}.png"));
                    yield return new WaitForSeconds(1);
                    if (p == Panel.Photo && !Controls.Television) { Controls.Now.confirm = true; yield return null; Controls.Now = default; yield return new WaitForSeconds(1); }
                }
                Game.Show(Panel.None); // and once more with both D-pads held
                for (var f = 0; f < 30; f++)
                {
                    Controls.DrivePress = new Vector2(.7f, .7f); Controls.CameraPress = Vector2.left;
                    if (f == 20) Picture(Path.Combine(Out, "screen-Pressed.png"));
                    yield return null;
                }
                Debug.Log("SCREENS_OK");
                Application.Quit();
                yield break;
            }
            if (name == "glide") { yield return Glide(a, cart); yield break; }
            var times = new List<float>(20000);
            var start = Time.realtimeSinceStartup;
            var peak = 0;
            if (name == "fly") { if (Game.City == City.Toronto) cart.Place(new Vector3(0, 150, -900), -13, true); else cart.Place(new Vector3(1900, 150, -3900), -58, true); }
            var pilot = new Autopilot(CityMap.Current.guide);
            var shots = Path.Combine(Out, $"run-{name}-");
            var next = 6f; var shot = 0;
            while (Time.realtimeSinceStartup - start < 240)
            {
                if (name == "drive") { pilot.Tick(cart); if (pilot.Done) break; }
                else
                {
                    var to = (Game.City == City.Toronto ? new Vector3(-1560, 0, 6800) : new Vector3(-5300, 0, 500)) - cart.transform.position;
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
            File.WriteAllText(Path.Combine(Out, $"run-{name}.json"), JsonUtility.ToJson(r, true));
            Debug.Log("RUN_REPORT " + JsonUtility.ToJson(r));
            yield return new WaitForSeconds(1);
            Application.Quit();
        }

        /// <summary>
        /// Flicker check: the camera slides past buildings at driving speed and every frame is kept, for pipeline/flicker.py to compare.
        /// Each path is "name:x,y,z,yaw,pitch,metres-per-frame,heading". Options: -tier Standard, -glide-only name,name.
        /// </summary>
        IEnumerator Glide(string[] args, Cart cart)
        {
            string Arg(string key) { var i = Array.IndexOf(args, key); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
            foreach (var t in FindAnyObjectByType<Boot>() is var boot && boot ? new[] { boot.high, boot.standard } : Array.Empty<QualityTier>())
                if (Arg("-tier") is { } want && t.name.StartsWith(want)) t.Apply();
            var only = Arg("-glide-only")?.Split(',');
            var dir = Path.Combine(Out, "glide");
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            Directory.CreateDirectory(dir);
            Time.captureFramerate = 60;
            foreach (var d in FindObjectsByType<UnityEngine.UIElements.UIDocument>(FindObjectsSortMode.None)) d.rootVisualElement.style.display = UnityEngine.UIElements.DisplayStyle.None;
            foreach (var path in GlidePaths)
            {
                var label = path.Split(':')[0]; if (only != null && Array.IndexOf(only, label) < 0) continue;
                var v = Array.ConvertAll(path.Split(':')[1].Split(','), s => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture));
                var at = new Vector3(v[0], v[1], v[2]); var look = Quaternion.Euler(v[4], v[3], 0) * Vector3.forward; var step = Quaternion.Euler(0, v[6], 0) * Vector3.forward * v[5];
                cart.Place(at + Vector3.up * 400, 0, true); // tiles load round the cart, which stays out of the picture
                CameraRig.Current.Shot(at, at + look, 60);
                do yield return new WaitForSeconds(1); while (Streamer.Current.Pending > 0);
                for (var f = 0; f < 90; f++)
                {
                    at += step; CameraRig.Current.Shot(at, at + look, 60);
                    yield return new WaitForEndOfFrame();
                    if (f < 70) continue; // the picture is built up over several frames, so it settles first
                    var shot = ScreenCapture.CaptureScreenshotAsTexture();
                    File.WriteAllBytes(Path.Combine(dir, $"{label}-{f - 70:00}.png"), shot.EncodeToPNG());
                    Destroy(shot);
                }
            }
            Debug.Log("GLIDE_OK " + QualityTier.Active.name);
            Application.Quit();
        }

        /// <summary>Unity cannot save a picture on an Apple TV; there the simulator takes them.</summary>
        static void Picture(string file) { if (Application.persistentDataPath != "") ScreenCapture.CaptureScreenshot(file); }

        /// <summary>Where pictures and reports go. Apple TV only has a scratch folder.</summary>
        public static string Out => Application.persistentDataPath == "" ? Application.temporaryCachePath : Application.persistentDataPath;

        static readonly string[] GlidePaths =
        {
            "hotel:20,6.5,34,-55,-14,.17,-107", "station:-120,6.5,0,125,-6,.17,73", "towers:90,6.5,60,20,-30,.17,73", "west:-240,6.5,-40,-107,-10,.17,-107", "king:60,15,330,253,-8,.17,253",
            "lake:-140,9,-760,202,-4,.17,110", "skyline:-250,14,-1500,8,3,.17,90", "air:-420,260,-150,40,24,.17,40",
        };
    }
}
