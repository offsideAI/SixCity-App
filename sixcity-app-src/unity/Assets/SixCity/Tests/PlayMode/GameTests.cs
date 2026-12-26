#if UNITY_EDITOR
using System.Collections;
using System.IO;
using NUnit.Framework;
using SixCity.Core;
using SixCity.Places;
using SixCity.Story;
using SixCity.Street;
using SixCity.Vehicle;
using SixCity.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SixCity.Tests.PlayMode
{
    /// <summary>Plays the real City scene through the normal controls.</summary>
    public class GameTests
    {
        string save;

        IEnumerator Open(bool rented, City city = City.Toronto)
        {
            save = Path.Combine(Application.temporaryCachePath, $"test-{System.Guid.NewGuid():N}.json");
            SaveGame.Path = save;
            SaveGame.Forget();
            Game.Enter(city);
            SaveGame.Current.Rented = rented;
            Controls.Scripted = true;
            Controls.Now = default;
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(city == City.Toronto ? "Assets/Generated/City.unity" : $"Assets/Generated/{city.Id()}/City.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return Until(() => Game.Phase != Phase.Arrival || Controls.Scripted && Streamer.Current.Loaded > 3, 40, "the first tiles");
        }

        static IEnumerator Until(System.Func<bool> done, float seconds, string what)
        {
            var end = Time.realtimeSinceStartup + seconds;
            while (!done())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail($"timed out waiting for {what}; phase {Game.Phase}, cart {Cart.Current.transform.position}, speed {Cart.Current.Speed:F1}, tiles {Streamer.Current.Loaded}/{Streamer.Current.Pending}");
                yield return null;
            }
        }

        static IEnumerator Tap(System.Func<DriveInput, DriveInput> with) { Controls.Now = with(default); yield return null; Controls.Now = default; yield return null; }

        // A controller connected to this Mac must not play along.
        readonly System.Collections.Generic.List<Gamepad> real = new();
        [SetUp] public void Up() { real.AddRange(Gamepad.all); foreach (var g in real) InputSystem.RemoveDevice(g); }

        [TearDown] public void Down() { foreach (var g in real) InputSystem.AddDevice(g); real.Clear(); Time.timeScale = 1; Game.Restart(); SixCity.Platform.Boot.Want = null; Controls.Television = Controls.Remote = false; Controls.Scripted = Controls.Horn = false; Controls.Now = default; SaveGame.Path = null; SaveGame.Forget(); if (File.Exists(save)) File.Delete(save); }

        [UnityTest, Timeout(170000)]
        public IEnumerator Drive_FromUnionStation_ToNathanPhillipsSquare() => FirstDrive(City.Toronto);

        [UnityTest, Timeout(170000)]
        public IEnumerator Wharf_DrivesUpHydeStreet() => FirstDrive(City.SanFrancisco);

        IEnumerator FirstDrive(City city)
        {
            yield return Open(false, city);
            yield return new WaitForSeconds(1);
            Controls.Now.confirm = true;                                   // skip the arrival
            yield return Until(() => Game.Phase == Phase.Rental, 20, "the kiosk");
            yield return null;
            Controls.Now = default; yield return null;
            Controls.Now.confirm = true;                                   // rent
            yield return Until(() => Game.Phase == Phase.FirstDrive, 5, "the rental");
            Controls.Now = default;
            var cart = Cart.Current;
            var pilot = new Autopilot(CityMap.Current.guide);
            Time.timeScale = 3;
            float top = 0, stuck = 0, maxStuck = 0, gap = 0; var where = Vector3.zero;
            var end = Time.time + 170;
            while (!pilot.Done)
            {
                pilot.Tick(cart);
                top = Mathf.Max(top, cart.Speed);
                stuck = Mathf.Abs(cart.Speed) < .3f ? stuck + Time.deltaTime : 0; if (stuck > maxStuck) { maxStuck = stuck; where = cart.transform.position; }
                if (!Streamer.Current.ReadyAt(cart.transform.position)) gap += Time.deltaTime;
                Assert.Less(Time.time, end, $"too slow: {pilot.Progress:F0} m, at {cart.transform.position}, speed {cart.Speed:F1}");
                yield return null;
            }
            Time.timeScale = 1;
            Debug.Log($"DRIVE_REPORT metres={pilot.Progress:F0} top={top * 3.6f:F1}km/h stuck={maxStuck:F1}s at {where} tram {Streetcar.Current.Front} waitedForTiles={gap:F1}s falls={cart.Falls} walkers={Object.FindAnyObjectByType<Walkers>().Active}");
            Assert.AreEqual(0, cart.Falls);
            Assert.That(top * 3.6f, Is.InRange(30f, 42f));
            Assert.Less(gap, .1f, "the cart outran the streaming");
            Assert.Less(maxStuck, 14f);
            Assert.Greater(Object.FindAnyObjectByType<Walkers>().Active, 5, "the streets are empty");
            yield return Until(() => Game.Phase == Phase.Free, 15, "the end of the first drive");
        }

        /// <summary>Beside Union Station, with one edge on the roof and nothing under the middle.</summary>
        [UnityTest, Timeout(100000)]
        public IEnumerator Flight_LandsEvenHalfOnALedge()
        {
            yield return Open(true);
            yield return Until(() => Game.Phase == Phase.Free, 20, "free roam");
            var cart = Cart.Current;
            for (var i = 0; i < 4; i++)
            {
                cart.Place(new Vector3(75.85f, 21, 34.98f), 73 + i * 90, true);
                yield return new WaitForFixedUpdate(); cart.Body.linearVelocity = Vector3.zero;
                yield return null; // the fixed step comes before Update in a frame, and the tap must be read once
                yield return Tap(c => { c.fly = true; return c; });
                Assert.IsTrue(cart.Landing);
                yield return Until(() => !cart.Flying, 25, $"the landing, turned {i * 90}");
            }
            Assert.AreEqual(0, cart.Falls);
        }

        [UnityTest, Timeout(170000)]
        public IEnumerator Game_FillsAPage_PlaysTheTower_LandsAndSaves()
        {
            yield return Open(true);
            yield return Until(() => Game.Phase == Phase.Free, 20, "free roam");
            var cart = Cart.Current;
            var map = CityMap.Current;

            // Flight works from the first minute.
            yield return new WaitForSeconds(1);
            var from = cart.transform.position.y;
            yield return Tap(c => { c.fly = true; return c; });
            Assert.IsTrue(cart.Flying);
            Controls.Now = new DriveInput { drive = 1 };
            yield return new WaitForSeconds(4);
            Assert.Greater(cart.transform.position.y, from + 20);
            Controls.Now = default;

            yield return Fill("Financial District");
            yield return Until(() => Game.Phase == Phase.TowerFlight, 10, "the CN Tower scene");
            yield return new WaitForSeconds(3);
            Assert.Greater(cart.transform.position.y, 100);
            yield return Until(() => Game.Phase == Phase.Free, 30, "control after the scene");
            Assert.IsTrue(cart.Flying);
            Assert.IsTrue(SaveGame.Current.data.towerSeen);

            // Land on a rooftop pad.
            var pad = map.pads[0];
            foreach (var q in map.pads) if (new Vector2(q.x, q.z).magnitude < new Vector2(pad.x, pad.z).magnitude) pad = q;
            cart.Place(pad + Vector3.up * 14, 0, true);
            yield return Until(() => Streamer.Current.ReadyAt(pad), 30, "the pad's tile");
            cart.Place(pad + Vector3.up * 14, 0, true); cart.Body.linearVelocity = Vector3.zero;
            yield return Tap(c => { c.fly = true; return c; });
            yield return Until(() => !cart.Flying, 15, "the landing");
            yield return new WaitForSeconds(1.5f);
            Assert.AreEqual(pad.y, cart.transform.position.y, .8f, "the cart should be standing on the roof");

            // Everything is still there after a restart.
            var total = Passport.Current.Total;
            SaveGame.Forget();
            Assert.AreEqual(total, SaveGame.Current.data.stamps.Count);
            Assert.IsTrue(SaveGame.Current.data.towerSeen);
            Debug.Log($"GAME_REPORT stamps={total} pad={pad}");
        }

        /// <summary>Fills a passport page by pulling up beside eight places on named streets.</summary>
        static IEnumerator Fill(string page)
        {
            var map = CityMap.Current; var cart = Cart.Current;
            var hood = System.Array.FindIndex(map.hoods, h => h.name == page);
            int stamped = 0, tried = 0;
            foreach (var p in map.places)
            {
                if (p.hood != hood || SaveGame.Current.Has(p.id) || stamped >= CityMap.PageSize) continue;
                if (!map.NearestRoad(p.pos, out var road, out var at, out var along, 3) || (at - p.pos).magnitude > 9) continue;
                if (++tried > 40) break;
                cart.Hold(true); cart.Place(at + Vector3.up * .8f, Quaternion.LookRotation(along).eulerAngles.y);
                yield return Until(() => Streamer.Current.ReadyAt(at), 30, "a tile");
                cart.Hold(false); cart.Place(Cart.Ground(at) + Vector3.up * .5f, cart.Yaw);
                var before = Passport.Current.Total;
                for (var t = 0f; t < 2.5f && Passport.Current.Total == before; t += Time.deltaTime) yield return null;
                if (Passport.Current.Total > before) stamped++;
            }
            Assert.AreEqual(CityMap.PageSize, Passport.Current.Count(hood), $"tried {tried}");
        }

        [UnityTest, Timeout(170000)]
        public IEnumerator Wharf_FillsAPage_AndRisesOverTheGoldenGate()
        {
            yield return Open(true, City.SanFrancisco);
            yield return Until(() => Game.Phase == Phase.Free, 20, "free roam");
            var cart = Cart.Current; var time = TimeOfDay.Current; var bridge = Director.Current.bridge;
            yield return Fill("Chinatown");
            yield return Until(() => Game.Phase == Phase.TowerFlight, 10, "the bridge scene");
            yield return new WaitForSeconds(3);
            var low = cart.transform.position; Assert.Less((low - bridge).magnitude, 700); Assert.Greater(time.FogIn(low), .5f, "it should start in the fog");
            yield return Until(() => cart.transform.position.y > 240, 30, "the climb");
            Assert.Less(time.FogIn(cart.transform.position), .1f, "it should come out above the fog");
            yield return Until(() => Game.Phase == Phase.Free, 30, "control after the scene");
            Assert.IsTrue(cart.Flying); Assert.IsTrue(SaveGame.Current.FinaleSeen); Assert.Greater(cart.transform.position.y, 200);

            // Toronto's story is its own.
            Game.Enter(City.Toronto); Assert.IsFalse(SaveGame.Current.FinaleSeen); Assert.IsFalse(SaveGame.Current.Rented); Game.Enter(City.SanFrancisco);
            SaveGame.Forget(); Assert.IsTrue(SaveGame.Current.FinaleSeen);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Wharf_CableCarClimbsTheHill_AndTheEdgeIsFog()
        {
            yield return Open(true, City.SanFrancisco);
            yield return Until(() => Game.Phase == Phase.Free, 20, "free roam");
            var tram = Streetcar.Current; var time = TimeOfDay.Current;
            Assert.AreEqual(1, tram.sections.Length);
            // Clear downtown and at the wharf, thick beyond the edge of the map, thin high above it.
            Assert.Less(time.FogIn(new Vector3(0, 5, 0)), .02f); Assert.Less(time.FogIn(new Vector3(1400, 20, -1900)), .02f);
            Assert.Greater(time.FogIn(new Vector3(-3200, 30, -3500)), .8f); Assert.Less(time.FogIn(new Vector3(-3200, 400, -3500)), .3f);
            yield return Until(() => tram.Speed > 3, 30, "the cable car to move");
            var car = tram.sections[0].transform; var from = car.position; Time.timeScale = 4; var steepest = 0f; var off = 0f;
            for (var t = Time.time; Time.time < t + 90;)
            {
                steepest = Mathf.Max(steepest, Mathf.Abs(Mathf.DeltaAngle(0, car.eulerAngles.x)));
                var p = car.position; if (Streamer.Current.ReadyAt(p)) off = Mathf.Max(off, Mathf.Abs(p.y - Cart.Ground(p + Vector3.up * .2f).y));
                yield return null;
            }
            Debug.Log($"CABLE_REPORT moved={(car.position - from).magnitude:F0} rise={car.position.y - from.y:F0} steepest={steepest:F1} off={off:F2}");
            Assert.Greater((car.position - from).magnitude, 120); Assert.Greater(steepest, 4, "it should lean with the hill");
        }

        [UnityTest, Timeout(170000)]
        public IEnumerator Landing_OpensSanFrancisco_FromItsOwnCard()
        {
            save = Path.Combine(Application.temporaryCachePath, $"test-{System.Guid.NewGuid():N}.json");
            SaveGame.Path = save; SaveGame.Forget();
            Controls.Scripted = true; Controls.Now = default;
            SceneManager.LoadScene("Boot"); yield return null; yield return null;
            Submit(Find<UnityEngine.UIElements.Button>("land.day@sanfrancisco"));
            yield return Until(() => Cart.Current && Streamer.Current && Streamer.Current.Loaded > 3, 60, "San Francisco");
            Assert.AreEqual(City.SanFrancisco, Game.City); Assert.IsTrue(System.Array.Exists(CityMap.Current.hoods, h => h.name == "Chinatown"));
            // And back to Toronto, which must find its own map again.
            Game.Show(Panel.Settings); yield return null; yield return null;
            Submit(Find<UnityEngine.UIElements.Button>("home.long")); yield return null; yield return null;
            Submit(Find<UnityEngine.UIElements.Button>("land.day"));
            yield return Until(() => Cart.Current && Streamer.Current && Streamer.Current.Loaded > 3, 60, "Toronto");
            Assert.AreEqual(City.Toronto, Game.City); Assert.IsTrue(System.Array.Exists(CityMap.Current.hoods, h => h.name == "Financial District")); Assert.IsFalse(System.Array.Exists(CityMap.Current.hoods, h => h.name == "Nob Hill"));
        }

        [UnityTest, Timeout(170000)]
        public IEnumerator Flight_FromTheLake_ToEglinton()
        {
            yield return Open(true);
            yield return Until(() => Game.Phase == Phase.Free, 20, "free roam");
            var cart = Cart.Current;
            cart.Place(new Vector3(-150, 120, -900), -13, true);
            Time.timeScale = 4;
            float top = 0; int peak = 0;
            var end = Time.time + 480;
            while (cart.transform.position.z < 6750)
            {
                var to = new Vector3(-1560, 0, 6900) - cart.transform.position;
                var angle = Mathf.DeltaAngle(cart.Yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
                Controls.Now = new DriveInput { steer = Mathf.Clamp(angle / 25, -1, 1), drive = cart.Altitude < 330 ? 1 : .15f };
                top = Mathf.Max(top, cart.Altitude); peak = Mathf.Max(peak, Streamer.Current.Loaded);
                Assert.Less(Time.time, end, $"too slow at {cart.transform.position}");
                yield return null;
            }
            Debug.Log($"FLIGHT_REPORT top={top:F0}m tilesPeak={peak} seconds={Time.time - end + 480:F0} falls={cart.Falls}");
            Assert.LessOrEqual(top, cart.ceiling + 5);
            Assert.LessOrEqual(peak, 49);
            Assert.AreEqual(0, cart.Falls);
        }

        static IEnumerator Click(Gamepad remote, GamepadButton b)
        {
            InputSystem.QueueStateEvent(remote, new GamepadState().WithButton(b)); yield return null; yield return null;
            InputSystem.QueueStateEvent(remote, new GamepadState()); yield return null; yield return null;
        }

        /// <summary>Uses only what a Siri Remote has: four directions, click, play/pause and menu.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator Remote_AlonePlaysTheGame()
        {
            InputSettings.BackgroundBehavior behaviour = InputSystem.settings.backgroundBehavior;
            var editor = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var remote = InputSystem.AddDevice<Gamepad>();
            const GamepadButton click = GamepadButton.South, play = GamepadButton.West, menu = GamepadButton.East;
            try
            {
                yield return Open(false);
                Controls.Scripted = false;
                yield return new WaitForSeconds(1);
                yield return Click(remote, click);
                yield return Until(() => Game.Phase == Phase.Rental, 20, "the kiosk");
                yield return Click(remote, click);
                yield return Until(() => Game.Phase == Phase.FirstDrive, 5, "the rental");
                var cart = Cart.Current;
                yield return new WaitForSeconds(1);

                InputSystem.QueueStateEvent(remote, new GamepadState().WithButton(click));
                yield return Until(() => cart.Speed > 3, 10, "the cart to drive off");
                var yaw = cart.Yaw;
                InputSystem.QueueStateEvent(remote, new GamepadState().WithButton(click).WithButton(GamepadButton.DpadRight));
                yield return new WaitForSeconds(1);
                Assert.Greater(Mathf.DeltaAngle(yaw, cart.Yaw), 5, "it should turn right");
                InputSystem.QueueStateEvent(remote, new GamepadState()); yield return null; yield return null;

                foreach (var b in new[] { GamepadButton.DpadUp, GamepadButton.DpadDown })
                {
                    var at = cart.transform.position;
                    yield return Click(remote, b);
                    Assert.AreEqual(Panel.None, Game.Panel, "a swipe must not open anything");
                    Assert.Less((cart.transform.position - at).magnitude, 3, "a swipe must not reset the cart");
                }

                var want = new[] { Panel.Passport, Panel.Map, Panel.Photo };
                for (var i = 0; i < want.Length; i++)
                {
                    yield return Click(remote, menu);
                    Assert.AreEqual(Panel.Settings, Game.Panel);
                    for (var k = 0; k < i; k++) yield return Click(remote, GamepadButton.DpadRight);
                    yield return Click(remote, click);
                    Assert.AreEqual(want[i], Game.Panel);
                    yield return Click(remote, menu);
                    Assert.AreEqual(Panel.None, Game.Panel);
                }

                yield return Click(remote, play);
                Assert.IsTrue(cart.Flying);
                InputSystem.QueueStateEvent(remote, new GamepadState().WithButton(click));
                yield return Until(() => cart.Altitude > 15, 15, "the climb");
                InputSystem.QueueStateEvent(remote, new GamepadState()); yield return null; yield return null;
                yield return Click(remote, play);
                yield return Until(() => !cart.Flying, 40, "the landing");
                Debug.Log("REMOTE_REPORT finished with four directions, click, play/pause and menu");
            }
            finally
            {
                InputSystem.RemoveDevice(remote);
                InputSystem.settings.backgroundBehavior = behaviour;
                InputSystem.settings.editorInputBehaviorInPlayMode = editor;
            }
        }

        /// <summary>Distance to the nearest walking path. Paths stay WalkInset inside the sidewalk, so less than that is safe.</summary>
        static float OffPath(Vector3 p)
        {
            var best = float.MaxValue;
            foreach (var s in CityMap.Current.WalksNear(p))
            {
                Vector3 a = CityMap.Current.walks[s.x][s.y], d = CityMap.Current.walks[s.x][s.y + 1] - a, q = p - a; d.y = q.y = 0;
                best = Mathf.Min(best, (q - d * Mathf.Clamp01(Vector3.Dot(q, d) / Mathf.Max(d.sqrMagnitude, 1e-6f))).magnitude);
            }
            return best;
        }

        static void Finger(Touchscreen s, int id, UnityEngine.InputSystem.TouchPhase phase, Vector2 at) =>
            InputSystem.QueueStateEvent(s, new TouchState { touchId = id, phase = phase, position = at });

        static void Submit(UnityEngine.UIElements.Button b) { using var e = UnityEngine.UIElements.NavigationSubmitEvent.GetPooled(); e.target = b; b.SendEvent(e); }

        [UnityTest, Timeout(120000)]
        public IEnumerator Touch_HornSoundsWhileHeld()
        {
            var behaviour = InputSystem.settings.backgroundBehavior; var editor = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var screen = InputSystem.AddDevice<Touchscreen>();
            const UnityEngine.InputSystem.TouchPhase down = UnityEngine.InputSystem.TouchPhase.Began, up = UnityEngine.InputSystem.TouchPhase.Ended;
            try
            {
                yield return Open(true);
                Controls.Scripted = false;
                yield return Until(() => Game.Phase == Phase.Free && Controls.DrivePad.radius > 0, 20, "the D-pads");
                yield return new WaitForSeconds(1);
                var horn = Find<UnityEngine.UIElements.Label>("horn"); var fly = Find<UnityEngine.UIElements.Button>("fly"); var pad = UnityEngine.UIElements.UQueryExtensions.Q(Ui, null, "pad-right");
                float Gap(UnityEngine.UIElements.VisualElement a, UnityEngine.UIElements.VisualElement b) => (a.worldBound.center - b.worldBound.center).magnitude - a.worldBound.width / 2 - b.worldBound.width / 2;
                Assert.Greater(Gap(horn, fly), 0, "horn and Fly overlap"); Assert.Greater(Gap(horn, pad), 0, "horn and D-pad overlap");
                var data = SaveGame.Current.data;
                data.flyButton = false; yield return null; yield return null; yield return null;
                Assert.Greater(Gap(horn, pad), 0, "horn and D-pad overlap in the corner");
                data.flyButton = true; yield return null; yield return null; yield return null;

                var at = Controls.HornPad.centre; Assert.Greater(horn.worldBound.width, 80, "big enough for a thumb");
                Finger(screen, 1, down, at); for (var i = 0; i < 4; i++) yield return null;
                Assert.IsTrue(Controls.Now.horn, "held"); Assert.AreEqual(0, Controls.Now.drive, "the D-pad must not feel it"); yield return new WaitForSeconds(.5f); Assert.IsTrue(Controls.Now.horn, "still held");
                Finger(screen, 1, up, at); for (var i = 0; i < 4; i++) yield return null;
                Assert.IsFalse(Controls.Now.horn, "let go");
                Finger(screen, 1, down, at); for (var i = 0; i < 4; i++) yield return null;
                Game.Show(Panel.Map); yield return null; yield return null; Assert.IsFalse(Controls.Now.horn, "a menu silences it");
                Finger(screen, 1, up, at); yield return null;
            }
            finally
            {
                InputSystem.RemoveDevice(screen);
                InputSystem.settings.backgroundBehavior = behaviour; InputSystem.settings.editorInputBehaviorInPlayMode = editor;
            }
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Game_OnAHeadset_HasNoLensEffectsOrPhotoMode()
        {
            SixCity.Platform.Boot.Want = "Vision";
            {
                yield return Open(true);
                yield return Until(() => Game.Phase == Phase.Free, 20, "free roam");
                Assert.AreEqual("Vision_Tier", QualityTier.Active ? QualityTier.Active.name : "none"); Assert.IsFalse(Game.CanPhoto);
                var look = TimeOfDay.Current.look; Debug.Log($"LOOK_REPORT own={look.HasInstantiatedProfile()} parts={string.Join(",", look.profile.components.ConvertAll(c => $"{c.GetType().Name}:{c.active}"))}");
                T Part<T>(UnityEngine.Rendering.VolumeProfile from) where T : UnityEngine.Rendering.VolumeComponent => from.TryGet<T>(out var c) ? c : null;
                Assert.IsFalse(Part<UnityEngine.Rendering.Universal.Bloom>(look.profile).active); Assert.IsFalse(Part<UnityEngine.Rendering.Universal.Vignette>(look.profile).active);
                Assert.IsTrue(Part<UnityEngine.Rendering.Universal.Tonemapping>(look.profile).active, "colours must not change");
                Assert.IsTrue(Part<UnityEngine.Rendering.Universal.Bloom>(look.sharedProfile).active, "the saved look must not change");
                Assert.IsNull(((UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset)QualitySettings.renderPipeline).volumeProfile, "motion blur");
                Assert.IsNull(Find<UnityEngine.UIElements.Button>("photo"));
                yield return Tap(c => { c.photo = true; return c; }); Assert.AreEqual(Panel.None, Game.Panel);
            }
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Game_ScreensCanBeReadAloud()
        {
            var support = UnityEngine.Accessibility.AssistiveSupport.screenReaderStatusOverride;
            UnityEngine.Accessibility.AssistiveSupport.screenReaderStatusOverride = UnityEngine.Accessibility.AssistiveSupport.ScreenReaderStatusOverride.ForceEnabled;
            try
            {
                yield return Open(true);
                yield return Until(() => Game.Phase == Phase.Free, 20, "free roam");
                foreach (var p in new[] { Panel.None, Panel.Settings, Panel.Credits, Panel.Passport })
                {
                    Game.Show(p); yield return new WaitForSeconds(.6f);
                    var tree = UnityEngine.Accessibility.AssistiveSupport.activeHierarchy;
                    var lines = new System.Collections.Generic.List<string>();
                    void Walk(UnityEngine.Accessibility.AccessibilityNode n) { if (n.isActive) lines.Add($"{n.role}:{n.label}={n.value}"); foreach (var k in n.children) Walk(k); }
                    if (tree != null) foreach (var n in tree.rootNodes) Walk(n);
                    Debug.Log($"ALOUD_REPORT {p} {lines.Count}: " + string.Join(" | ", lines).Replace('\n', ' '));
                    Assert.Greater(lines.Count, 3, $"{p}: VoiceOver would find nothing");
                    if (p != Panel.Settings) continue;
                    CollectionAssert.Contains(lines, "Button:Reduce motion: Off=");
                    var calm = SaveGame.Current.data.reduceMotion;
                    foreach (var n in tree.rootNodes)
                        if (n.label.StartsWith("Reduce motion:")) { Assert.Greater(n.frame.width, 10); var go = (System.Func<bool>)typeof(UnityEngine.Accessibility.AccessibilityNode).GetField("invoked", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.GetValue(n); if (go != null) { go(); Assert.AreNotEqual(calm, SaveGame.Current.data.reduceMotion, "a double tap must press it"); Debug.Log("ALOUD_REPORT pressed"); } break; }
                }
            }
            finally { UnityEngine.Accessibility.AssistiveSupport.screenReaderStatusOverride = support; }
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Touch_DPadsDriveAndLook_AndAControllerReplacesThem()
        {
            var behaviour = InputSystem.settings.backgroundBehavior; var editor = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var screen = InputSystem.AddDevice<Touchscreen>();
            Gamepad pad = null;
            const UnityEngine.InputSystem.TouchPhase down = UnityEngine.InputSystem.TouchPhase.Began, move = UnityEngine.InputSystem.TouchPhase.Moved, up = UnityEngine.InputSystem.TouchPhase.Ended;
            try
            {
                yield return Open(true);
                Controls.Scripted = false;
                yield return Until(() => Game.Phase == Phase.Free && Controls.DrivePad.radius > 0, 20, "the D-pads");
                yield return new WaitForSeconds(1);
                var cart = Cart.Current; Pad left = Controls.CameraPad, right = Controls.DrivePad;
                Assert.Less(left.centre.x, Screen.width * .4f); Assert.Greater(right.centre.x, Screen.width * .6f);

                // Right pad: up drives, up and right turns.
                Finger(screen, 1, down, right.centre + Vector2.up * right.radius * .8f); yield return null;
                yield return Until(() => cart.Speed > 3, 10, "the cart to drive off");
                Assert.AreEqual(0, Controls.Now.steer, .01f);
                var yaw = cart.Yaw;
                Finger(screen, 1, move, right.centre + Vector2.one * right.radius * .7f);
                yield return new WaitForSeconds(1);
                Assert.Greater(Mathf.DeltaAngle(yaw, cart.Yaw), 5, "it should turn right");

                // Left pad at the same time: the camera swings and the driving goes on.
                var cam = Camera.main.transform;
                Finger(screen, 2, down, left.centre + Vector2.right * left.radius * .8f);
                yield return new WaitForSeconds(1);
                Assert.Greater(Controls.Now.look.x, .9f); Assert.Greater(Controls.Now.drive, .9f);
                Assert.Greater(Mathf.DeltaAngle(cart.Yaw, cam.eulerAngles.y), 40, "the camera should look right");
                Finger(screen, 1, up, right.centre); Finger(screen, 2, up, left.centre);
                yield return null; yield return null;
                Assert.AreEqual(0, Controls.Now.drive); Assert.AreEqual(Vector2.zero, Controls.Now.look);

                // Each pad has its own switch.
                var data = SaveGame.Current.data;
                data.cameraPad = false; yield return null; yield return null;
                Assert.AreEqual(0, Controls.CameraPad.radius); Assert.Greater(Controls.DrivePad.radius, 0);
                data.cameraPad = true; data.drivePad = false; yield return null; yield return null;
                Assert.Greater(Controls.CameraPad.radius, 0); Assert.AreEqual(0, Controls.DrivePad.radius);
                Finger(screen, 3, down, right.centre + Vector2.up * right.radius * .8f); yield return null; yield return null;
                Assert.AreEqual(0, Controls.Now.drive, "a hidden pad must not drive");
                Finger(screen, 3, up, right.centre); yield return null;
                data.drivePad = true;

                // "Play with" refuses until a controller is there, then hides both pads, and they come back if it goes.
                var ui = Object.FindAnyObjectByType<UnityEngine.UIElements.UIDocument>().rootVisualElement;
                var choice = UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.Button>(ui, "set.touch");
                Game.Show(Panel.Settings); yield return null;
                Submit(choice); yield return null;
                Assert.IsFalse(data.controller, "there is no controller to use");
                pad = InputSystem.AddDevice<Gamepad>(); yield return null;
                Submit(choice); yield return null;
                Assert.IsTrue(data.controller);
                Game.Show(Panel.None); yield return null; yield return null;
                Assert.AreEqual(0, Controls.CameraPad.radius + Controls.DrivePad.radius);
                InputSystem.QueueStateEvent(pad, new GamepadState { rightTrigger = 1, rightStick = Vector2.right }); yield return null; yield return null;
                Assert.Greater(Controls.Now.drive, .9f); Assert.Greater(Controls.Now.look.x, .9f);
                InputSystem.RemoveDevice(pad); pad = null; yield return null; yield return null;
                Assert.Greater(Controls.CameraPad.radius, 0); Assert.Greater(Controls.DrivePad.radius, 0);
                Debug.Log("PAD_REPORT both D-pads, both switches and controller hand-over work");
            }
            finally
            {
                InputSystem.RemoveDevice(screen); if (pad != null) InputSystem.RemoveDevice(pad);
                InputSystem.settings.backgroundBehavior = behaviour; InputSystem.settings.editorInputBehaviorInPlayMode = editor;
            }
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator Streetcar_StopsForTheCart_AndWalkersStepAside()
        {
            yield return Open(true);
            yield return Until(() => Game.Phase == Phase.Free, 20, "free roam");
            var cart = Cart.Current; var tram = Streetcar.Current;
            yield return Until(() => tram.Speed > 4, 30, "the streetcar to move");
            var ahead = tram.sections[0].transform.position + tram.sections[0].transform.forward * 45;
            cart.Hold(true); cart.Place(ahead + Vector3.up, tram.sections[0].transform.eulerAngles.y + 90);
            yield return Until(() => Streamer.Current.ReadyAt(ahead), 30, "a tile");
            cart.Place(Cart.Ground(ahead) + Vector3.up * .4f, cart.Yaw);
            yield return Until(() => tram.Speed < .05f, 25, "the streetcar to stop");
            var gap = Vector3.Distance(tram.Front, cart.transform.position);
            Assert.Greater(gap, 4.2f, "it stopped too close");

            var people = Object.FindAnyObjectByType<Walkers>();
            cart.Hold(false);
            yield return Until(() => people.Active > 5, 20, "people");
            var nearest = float.MaxValue; var strayed = 0f; var seen = 0;
            var end = Time.time + 8;
            while (Time.time < end)
            {
                foreach (var w in people.GetComponentsInChildren<Walker>())
                {
                    var d = w.transform.position - cart.transform.position; d.y = 0;
                    nearest = Mathf.Min(nearest, d.magnitude);
                    strayed = Mathf.Max(strayed, OffPath(w.transform.position)); seen++;
                }
                Controls.Now = new DriveInput { drive = 1, steer = .15f };
                yield return null;
            }
            Debug.Log($"STREET_REPORT tramGap={gap:F1}m people={people.Active} nearestPerson={nearest:F1}m furthestFromPath={strayed:F2}m of {CityMap.WalkInset} checks={seen}");
            Assert.Less(strayed, CityMap.WalkInset, "somebody stepped off the sidewalk");
            Assert.Greater(seen, 500);
            Assert.Less(nearest, 45f, "the streets near the player are empty");
            Assert.Greater(nearest, 1f);

            // Now go straight at people: they get out of the way, and still never leave the sidewalk.
            int tried = 0; var closest = float.MaxValue; strayed = 0;
            for (var n = 0; n < 6; n++)
            {
                Walker who = null; var near = float.MaxValue;
                foreach (var w in people.GetComponentsInChildren<Walker>())
                {
                    var d = (w.transform.position - cart.transform.position).magnitude;
                    if (d < near) { near = d; who = w; }
                }
                Assert.IsNotNull(who);
                var to = who.transform.position; var facing = who.transform.forward;
                cart.Place(to + facing * 4.5f + Vector3.up * .4f, Quaternion.LookRotation(-facing).eulerAngles.y);
                for (var until = Time.time + 2; Time.time < until;)
                {
                    Controls.Now = new DriveInput { drive = 1 };
                    yield return null;
                    foreach (var w in people.GetComponentsInChildren<Walker>())
                    {
                        var d = w.transform.position - cart.transform.position; d.y = 0;
                        closest = Mathf.Min(closest, d.magnitude); strayed = Mathf.Max(strayed, OffPath(w.transform.position));
                    }
                }
                tried++;
            }
            Debug.Log($"DODGE_REPORT tried={tried} closest={closest:F2}m furthestFromPath={strayed:F2}m");
            Assert.Less(closest, 5, "the cart never got near anybody, so this proved nothing");
            Assert.Greater(closest, 1f, "somebody was hit");
            Assert.Less(strayed, CityMap.WalkInset, "somebody stepped off the sidewalk");
        }

        static UnityEngine.UIElements.VisualElement Ui => Object.FindAnyObjectByType<UnityEngine.UIElements.UIDocument>().rootVisualElement;
        static T Find<T>(string name) where T : UnityEngine.UIElements.VisualElement => UnityEngine.UIElements.UQueryExtensions.Q<T>(Ui, name);

        [UnityTest, Timeout(170000)]
        public IEnumerator Landing_PicksNight_ComesHome_ThenPicksDay()
        {
            save = Path.Combine(Application.temporaryCachePath, $"test-{System.Guid.NewGuid():N}.json");
            SaveGame.Path = save; SaveGame.Forget();
            SaveGame.Current.data.rented = SaveGame.Current.data.nightSeen = true;
            Controls.Scripted = true; Controls.Now = default;
            SceneManager.LoadScene("Boot"); yield return null; yield return null;
            Assert.IsNotNull(Find<UnityEngine.UIElements.Button>("land.day")); Assert.IsNotNull(Find<UnityEngine.UIElements.Button>("land.night"));

            Submit(Find<UnityEngine.UIElements.Button>("land.night"));
            yield return Until(() => Cart.Current && Game.Phase == Phase.Free, 60, "the city at night");
            Assert.AreEqual(1, Shader.GetGlobalFloat("_SixNight")); Assert.Greater(TimeOfDay.Current.LampCount, 13000);
            Assert.Less(TimeOfDay.Current.sun.intensity, 1); Assert.IsTrue(Cart.Current.GetComponentInChildren<CartVisual>().headlights.enabled);

            // Leave from inside Settings, in the air: nothing of it may follow the player.
            yield return Tap(c => { c.fly = true; return c; });
            Assert.IsTrue(Cart.Current.Flying);
            Game.Show(Panel.Settings); yield return null;
            Submit(Find<UnityEngine.UIElements.Button>("home.long")); yield return null; yield return null;
            Assert.AreEqual("Boot", SceneManager.GetActiveScene().name);
            Assert.IsNull(TimeOfDay.Current); Assert.AreEqual(0, Shader.GetGlobalFloat("_SixNight"));
            Assert.AreEqual(Panel.None, Game.Panel); Assert.AreEqual(Phase.Arrival, Game.Phase);

            // This time with the controls a remote has: down once, then click.
            Controls.Now = new DriveInput { pan = Vector2.down }; yield return null; Controls.Now = default; yield return null;
            Controls.Now = new DriveInput { pan = Vector2.up }; yield return null; Controls.Now = default; yield return null;
            Controls.Now = new DriveInput { confirm = true }; yield return null; Controls.Now = default;
            yield return Until(() => Cart.Current && Game.Phase == Phase.Free, 60, "the city by day");
            Assert.AreEqual(Adventure.Day, Game.Adventure); Assert.AreEqual(0, Shader.GetGlobalFloat("_SixNight"));
            Assert.Greater(TimeOfDay.Current.sun.intensity, 2); Assert.IsFalse(Cart.Current.GetComponentInChildren<CartVisual>().headlights.enabled);
            Assert.IsFalse(Cart.Current.Flying);
        }

        [UnityTest, Timeout(100000)]
        public IEnumerator Landing_FlyButton_SitsInTheCorner_AndCanBeSwitchedOff()
        {
            var screen = InputSystem.AddDevice<Touchscreen>();
            try
            {
                yield return Open(true);
                yield return Until(() => Game.Phase == Phase.Free, 20, "free roam");
                yield return new WaitForSeconds(1);
                var data = SaveGame.Current.data;
                var fly = UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.Button>(Ui, "fly", "fly"); var pad = UnityEngine.UIElements.UQueryExtensions.Q(Ui, null, "pad-right");
                Rect all = Ui.worldBound, at = fly.worldBound, there = pad.worldBound;
                Assert.Less(all.xMax - at.xMax, 60); Assert.Less(all.yMax - at.yMax, 60);
                // Both are round: the gap between the circles is what a thumb feels.
                var gap = (at.center - there.center).magnitude - at.width / 2 - there.width / 2;
                Assert.Greater(gap, 0, "the Fly button and the D-pad overlap");
                Assert.AreEqual(UnityEngine.UIElements.DisplayStyle.Flex, fly.resolvedStyle.display);

                data.flyButton = false; yield return null; yield return null; yield return null;
                Assert.AreEqual(UnityEngine.UIElements.DisplayStyle.None, fly.resolvedStyle.display);
                Assert.Greater(pad.worldBound.xMax, there.xMax + 50, "the pad should take the free corner");
                // A controller can still take off, and then there must be a way down.
                yield return Tap(c => { c.fly = true; return c; }); yield return null; yield return null;
                Assert.AreEqual(UnityEngine.UIElements.DisplayStyle.Flex, fly.resolvedStyle.display);
                Debug.Log($"FLY_REPORT gap={gap:F0} fly={at} pad={there}");
            }
            finally { InputSystem.RemoveDevice(screen); }
        }

        /// <summary>From the first screen to landing, with only what a Siri Remote can send: a thumb position, four directions, click, Play/Pause and Back.</summary>
        [UnityTest, Timeout(170000)]
        public IEnumerator Television_IsPlayedWithTheRemoteAlone()
        {
            var behaviour = InputSystem.settings.backgroundBehavior; var editor = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var screen = InputSystem.AddDevice<Touchscreen>(); // an Apple TV has one: it is the remote's touch surface
            var remote = InputSystem.AddDevice<Gamepad>();
            var idle = InputSystem.AddDevice<Gamepad>(); // a controller on the table, whose sticks tremble
            const GamepadButton click = GamepadButton.South, play = GamepadButton.West, back = GamepadButton.Select;
            void Thumb(float x, float y, params GamepadButton[] down) { var g = new GamepadState { leftStick = new Vector2(x, y) }; foreach (var b in down) g = g.WithButton(b); InputSystem.QueueStateEvent(remote, g); InputSystem.QueueStateEvent(idle, new GamepadState { leftStick = new Vector2(.01f + Random.value * .02f, Random.value * .02f) }); }
            string Says() { var words = new System.Collections.Generic.List<string>(); UnityEngine.UIElements.UQueryExtensions.Query<UnityEngine.UIElements.Label>(Ui, null, "prompt-words").ForEach(l => words.Add(l.name)); return string.Join(" ", words); }
            try
            {
                save = Path.Combine(Application.temporaryCachePath, $"test-{System.Guid.NewGuid():N}.json");
                SaveGame.Path = save; SaveGame.Forget();
                SixCity.Platform.Boot.Want = "TV"; Controls.Scripted = false;
                SceneManager.LoadScene("Boot"); yield return null; yield return null; yield return null;
                Assert.IsTrue(Controls.Television); Assert.AreEqual(30, Application.targetFrameRate);

                IEnumerator Pad(float x, float y, params GamepadButton[] noise) { Thumb(x, y, noise); yield return null; yield return null; Thumb(0, 0); yield return null; yield return null; }
                const GamepadButton low = GamepadButton.DpadDown, left = GamepadButton.DpadLeft, right = GamepadButton.DpadRight;
                yield return Pad(.8f, -.2f, right, low); Assert.AreEqual("land.night", Highlighted(), "a tap on the right");
                yield return Pad(-.7f, -.4f, left, low); Assert.AreEqual("land.day", Highlighted(), "a tap on the left and a little low");
                yield return Pad(.05f, -.05f, right, low); Assert.AreEqual("land.day", Highlighted(), "a light touch in the middle moves nothing");
                // One slide from the left edge to the right, then back in the same touch.
                Thumb(-.8f, -.3f, left, low); yield return null; yield return null; Thumb(0, -.3f, low); yield return null; yield return null; Assert.AreEqual("land.night", Highlighted(), "sliding right");
                Thumb(-.7f, -.4f, left, low); yield return null; yield return null; Assert.AreEqual("land.day", Highlighted(), "sliding back left");
                Thumb(0, 0); yield return null; yield return null; Assert.AreEqual("land.day", Highlighted(), "lifting the thumb changes nothing");
                yield return Pad(.8f, 0, right); Assert.AreEqual("land.night", Highlighted());
                yield return Click(remote, click);
                Assert.AreEqual(Adventure.Night, Game.Adventure, "a swipe right and a click pick the second card");
                yield return Until(() => SixCity.Story.Director.Current && SixCity.Story.Director.Current.Skippable && Streamer.Current.Loaded > 3, 60, "the city");
                yield return new WaitForSeconds(1);
                Assert.AreEqual("skip", Says());
                yield return Click(remote, click);
                yield return Until(() => Game.Phase == Phase.Rental, 20, "the kiosk"); yield return null; yield return null;
                Assert.AreEqual("rental.go", Says());
                yield return Click(remote, click);
                yield return Until(() => Game.Phase == Phase.FirstDrive, 5, "the rental");
                var cart = Cart.Current; var (start, ahead) = (cart.transform.position, cart.Yaw);
                yield return new WaitForSeconds(1);
                Assert.Less(cart.Speed, .5f, "the click that rents the cart must not start it");
                Assert.AreEqual("do.go fly do.menu", Says());
                Assert.AreEqual(0, Controls.DrivePad.radius + Controls.CameraPad.radius, "no D-pads on a television");
                Assert.AreEqual(UnityEngine.UIElements.DisplayStyle.None, UnityEngine.UIElements.UQueryExtensions.Q(Ui, "fly", "fly").resolvedStyle.display);

                // One click goes, the thumb steers, another click stops.
                yield return Click(remote, click);
                yield return Until(() => cart.Speed > 4, 10, "the cart to roll by itself"); Assert.AreEqual("do.stop fly do.menu", Says());
                var yaw = cart.Yaw; Thumb(.9f, .2f); yield return new WaitForSeconds(1);
                Assert.Greater(Mathf.DeltaAngle(yaw, cart.Yaw), 5, "it should turn right while rolling");
                Thumb(.1f, -.1f); yield return null; yield return null; Assert.AreEqual(0, Controls.Now.steer, "a resting thumb must not steer");
                yield return Click(remote, click);
                yield return Until(() => Mathf.Abs(cart.Speed) < .6f, 4, "the cart to stop"); yield return new WaitForSeconds(1);
                Assert.Less(Mathf.Abs(cart.Speed), .8f, "it must stay stopped");
                // A long press goes only while held, and sliding down reverses.
                Thumb(0, 0, click); yield return new WaitForSeconds(1.5f); Assert.Greater(cart.Speed, 2); Thumb(0, 0); yield return null; yield return null;
                Assert.IsFalse(Controls.Rolling);
                Thumb(0, -1, GamepadButton.DpadDown); yield return Until(() => cart.Speed < -.5f, 8, "reverse"); Thumb(0, 0); yield return null;

                // Forward goes for as long as the thumb is there, also while steering, and without any click.
                cart.Place(start + Vector3.up * .1f, ahead); yield return new WaitForSeconds(.5f); // the turns above end at the station wall
                Thumb(0, .9f, GamepadButton.DpadUp); yield return Until(() => cart.Speed > 3, 6, "sliding forward to go");
                yaw = cart.Yaw; Thumb(.7f, .7f, GamepadButton.DpadUp, GamepadButton.DpadRight); yield return new WaitForSeconds(.7f);
                Assert.Greater(Controls.Now.drive, .9f); Assert.Greater(Mathf.DeltaAngle(yaw, cart.Yaw), 3, "forward and right together");
                Thumb(0, 0); yield return null; yield return null; Assert.AreEqual(0, Controls.Now.drive, "lifting the thumb lets go"); Assert.IsFalse(Controls.Rolling);
                // The direction buttons come on at the lightest touch: that is neither going nor braking.
                Thumb(0, 0, GamepadButton.DpadUp); yield return null; yield return null; Assert.AreEqual(0, Controls.Now.drive);
                Thumb(-.05f, -.05f, low, left); yield return null; yield return null; Assert.AreEqual(0, Controls.Now.drive); Assert.AreEqual(0, Controls.Now.steer);
                Thumb(.1f, .3f, GamepadButton.DpadUp); yield return null; yield return null; Assert.AreEqual(0, Controls.Now.drive);
                // The click that stops wins over a thumb still held forward.
                Thumb(0, 0); yield return null; yield return Click(remote, click); Assert.IsTrue(Controls.Rolling);
                Thumb(0, .9f, GamepadButton.DpadUp, click); yield return null; yield return null; Thumb(0, .9f, GamepadButton.DpadUp);
                yield return Until(() => Mathf.Abs(cart.Speed) < .6f, 5, "stopping with the thumb forward"); yield return new WaitForSeconds(.7f);
                Assert.Less(Mathf.Abs(cart.Speed), .8f); Thumb(0, 0); yield return null; yield return null;

                // Back opens the one menu, and it reaches everything.
                yield return Click(remote, back); Assert.AreEqual(Panel.Settings, Game.Panel);
                yield return new WaitForSeconds(.3f);
                Assert.AreEqual("do.choose close", Says());
                yield return Pad(.1f, -.8f, low, right); Assert.AreEqual("set.on", Highlighted(), "down goes to the row of switches");
                var calm = SaveGame.Current.data.reduceMotion; yield return Click(remote, click); Assert.AreNotEqual(calm, SaveGame.Current.data.reduceMotion);
                yield return Pad(0, .8f, GamepadButton.DpadUp); yield return Click(remote, back); Assert.AreEqual(Panel.None, Game.Panel);

                // Up and down again.
                yield return Click(remote, play); Assert.IsTrue(cart.Flying); yield return null;
                Assert.AreEqual("do.climb land do.menu", Says());
                Thumb(0, .9f, GamepadButton.DpadUp); yield return Until(() => cart.Altitude > 15, 15, "the climb"); Thumb(0, 0); yield return null; yield return null;
                yield return Click(remote, play); yield return Until(() => !cart.Flying, 40, "the landing");
                Assert.Less(Mathf.Abs(Controls.Now.drive), .1f, "nothing may keep rolling after a flight");

                // A real controller changes the prompts by being used.
                InputSystem.QueueStateEvent(remote, new GamepadState { rightTrigger = 1 }); yield return null; yield return null; yield return null;
                Assert.IsFalse(Controls.Remote); Assert.AreEqual("fly map do.menu", Says()); Assert.Greater(Controls.Now.drive, .9f);
                InputSystem.QueueStateEvent(remote, new GamepadState()); yield return null;
                Debug.Log("TELEVISION_REPORT played from the first screen to landing with the remote alone");
            }
            finally
            {
                InputSystem.RemoveDevice(remote); InputSystem.RemoveDevice(idle); InputSystem.RemoveDevice(screen);
                InputSystem.settings.backgroundBehavior = behaviour; InputSystem.settings.editorInputBehaviorInPlayMode = editor;
            }
        }

        static string Highlighted() { var b = UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.Button>(Ui, null, "chosen"); return b?.name; }
    }
}
#endif
