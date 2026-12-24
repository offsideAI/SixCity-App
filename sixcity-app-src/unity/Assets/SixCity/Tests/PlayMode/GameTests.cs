#if UNITY_EDITOR
using System.Collections;
using System.IO;
using NUnit.Framework;
using SixCity.Core;
using SixCity.Places;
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

        IEnumerator Open(bool rented)
        {
            save = Path.Combine(Application.temporaryCachePath, $"test-{System.Guid.NewGuid():N}.json");
            SaveGame.Path = save;
            SaveGame.Forget();
            SaveGame.Current.data.rented = rented;
            Controls.Scripted = true;
            Controls.Now = default;
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Generated/City.unity", new LoadSceneParameters(LoadSceneMode.Single));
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

        [TearDown] public void Down() { Time.timeScale = 1; Controls.Scripted = false; Controls.Now = default; SaveGame.Path = null; SaveGame.Forget(); if (File.Exists(save)) File.Delete(save); }

        [UnityTest, Timeout(170000)]
        public IEnumerator Drive_FromUnionStation_ToNathanPhillipsSquare()
        {
            yield return Open(false);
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
            yield return Until(() => Game.Phase == Phase.Free, 15, "the end of the first drive");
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

            // Fill the Financial District page by pulling up beside eight places on named streets.
            var hood = System.Array.FindIndex(map.hoods, h => h.name == "Financial District");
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
            Debug.Log($"GAME_REPORT stamps={total} tried={tried} pad={pad}");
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
            var nearest = float.MaxValue;
            var end = Time.time + 8;
            while (Time.time < end)
            {
                foreach (var w in people.GetComponentsInChildren<Walker>())
                {
                    var d = w.transform.position - cart.transform.position; d.y = 0;
                    nearest = Mathf.Min(nearest, d.magnitude);
                }
                Controls.Now = new DriveInput { drive = 1, steer = .15f };
                yield return null;
            }
            Debug.Log($"STREET_REPORT tramGap={gap:F1}m people={people.Active} nearestPerson={nearest:F1}m");
            Assert.Greater(nearest, 1f);
        }
    }
}
#endif
