using System.Collections;
using SixCity.Core;
using SixCity.Places;
using SixCity.Vehicle;
using SixCity.World;
using UnityEngine;

namespace SixCity.Story
{
    /// <summary>Runs the storyboard: arrival, rental, first drive, free roam, and the flight that rewards the first full page.</summary>
    public sealed class Director : MonoBehaviour
    {
        public City city;
        public TextAsset map;
        public Transform kiosk;
        public Vector3 tower = new(-518.6f, 4.5f, -309.7f);
        public Vector3 bridge; public float bridgeYaw; // San Francisco: the foot of the south tower, and which way the bridge runs
        static readonly int Guide = Shader.PropertyToID("_SixGuide");

        public static Director Current { get; private set; }
        /// <summary>0..1 while the title is on screen.</summary>
        public float Title { get; private set; }
        public float Fade { get; private set; } = 1;
        public bool Skippable { get; private set; }
        Vector3 start; float startYaw;
        bool rent;

        void Awake()
        {
            Current = this;
            Game.Enter(city);
            CityMap.Load(map.bytes); // always this city's: another may have been open before
        }

        void OnDestroy() { Game.PageFilled -= OnPage; if (Current == this) Current = null; Shader.SetGlobalFloat(Guide, 0); }

        IEnumerator Start()
        {
            Game.PageFilled += OnPage;
            var g = CityMap.Current.guide;
            var dir = (g[1] - g[0]).normalized;
            startYaw = Quaternion.LookRotation(new Vector3(dir.x, 0, dir.z)).eulerAngles.y;
            var right = Vector3.Cross(Vector3.up, dir);
            start = g[0] + right * 1.7f;
            var cart = Cart.Current;
            cart.Hold(true);
            cart.Place(start + Vector3.up * .4f, startYaw);
            Shader.SetGlobalFloat(Guide, 0);
            DynamicGI.UpdateEnvironment();

            yield return new WaitUntil(() => Streamer.Current.ReadyAt(start) && Streamer.Current.Loaded > 3);
            yield return new WaitForFixedUpdate();
            start = Cart.Ground(start);
            cart.Place(start + Vector3.up * .45f, startYaw);
            var spot = Cart.Ground(g[0] + right * 9.5f - dir * 1.5f);
            kiosk.SetPositionAndRotation(spot, Quaternion.LookRotation(-right));
            kiosk.gameObject.SetActive(true);

            // The first night is worth arriving for, even with a cart already rented.
            var d = SaveGame.Current; var fresh = Game.Night && !d.NightSeen && !Controls.Scripted;
            if (Game.Night) d.NightSeen = true;
            if (d.Rented && !fresh) yield return Resume(); else yield return Arrival(right, dir);
        }

        IEnumerator Resume()
        {
            Cart.Current.Hold(false);
            CameraRig.Current.Release(true);
            Game.Go(Phase.Free);
            for (var t = 0f; t < 4; t += Time.deltaTime) { Fade = 1 - t * 1.5f; Title = Envelope(t, 4); yield return null; }
            Title = Fade = 0;
        }

        static float Envelope(float t, float length) => Mathf.Clamp01(Mathf.Min(t / .8f, (length - t) / .8f));

        IEnumerator Arrival(Vector3 right, Vector3 dir)
        {
            Game.Go(Phase.Arrival);
            Skippable = true;
            var calm = SaveGame.Current.data.reduceMotion;
            var union = start + Vector3.up * 3;
            var rented = SaveGame.Current.Rented;
            Vector3[] path = { default, default, default, default, start - dir * 70 + Vector3.up * 95, start - dir * 26 + Vector3.up * 17, start - dir * 7.5f + right * -3.4f + Vector3.up * 2.7f };
            Vector3[] aim = { default, default, default, default, union + dir * 40, union, start + dir * 2 + Vector3.up * 1.1f };
            // Toronto: rise from the water, cross Harbourfront west of the towers, and come down to Front Street.
            // San Francisco: come in from the bay out of the fog, with the towers behind the hill, and drop to the piers.
            var (far, to) = city == City.Toronto
                ? (new Vector3[] { new(-330, 5, -1750), new(-300, 26, -1250), new(-245, 120, -760), new(-150, 190, -330) }, new Vector3[] { new(-420, 60, -300), new(-450, 120, -300), new(-420, 170, -250), new(-200, 120, 60) })
                : (new Vector3[] { new(150, 6, 2100), new(330, 30, 1500), new(420, 105, 850), new(260, 120, 330) }, new Vector3[] { new(900, 90, -900), new(1000, 110, -1100), new(900, 80, -900), new(200, 20, -300) });
            far.CopyTo(path, 0); to.CopyTo(aim, 0);
            var length = calm ? 5f : 17f;
            for (var t = 0f; t < length; t += Time.deltaTime)
            {
                Fade = 1 - t / 1.4f;
                Title = Envelope(t - length * .3f, length * .5f);
                if (t > .6f && Controls.AnyPressed) break;
                var u = calm ? 1 : Mathf.SmoothStep(0, 1, t / length);
                CameraRig.Current.Shot(Spline(path, u), Spline(aim, u), 52);
                yield return null;
            }
            Title = Fade = 0; Skippable = false;
            CameraRig.Current.Shot(path[^1], aim[^1], 52);
            if (rented) { SaveGame.Current.Write(); Cart.Current.Hold(false); CameraRig.Current.Release(); Game.Go(Phase.Free); yield break; }
            Game.Go(Phase.Rental);
            rent = false;
            yield return null; // the press that skipped the arrival must not also rent the cart
            while (!rent) { if (Controls.Now.confirm) rent = true; yield return null; }
            var save = SaveGame.Current;
            save.Rented = true;
            save.RentedOn = System.DateTime.Now.ToString("yyyy-MM-dd");
            save.Write();
            Game.Play("rent");
            Cart.Current.Hold(false);
            CameraRig.Current.Release();
            Game.Go(Phase.FirstDrive);
            StartCoroutine(FirstDrive());
        }

        public void Rent() => rent = true;

        IEnumerator FirstDrive()
        {
            Shader.SetGlobalFloat(Guide, 1);
            Game.Say("hint.drive");
            var route = new Route(CityMap.Current.guide);
            var shown = 0;
            while (Game.Phase == Phase.FirstDrive)
            {
                var p = Cart.Current.transform.position;
                var s = route.Project(p);
                if (shown == 0 && s > 110) { shown = 1; Game.Say("hint.places"); }
                if (shown == 1 && s > 330) { shown = 2; if (SaveGame.Current.data.flyButton) Game.Say("hint.fly"); }
                if (shown == 2 && s > 560) { shown = 3; Game.Say("hint.map"); }
                var end = CityMap.Current.guide[^1] - p; end.y = 0;
                if (end.sqrMagnitude < 40 * 40 && !Cart.Current.Flying) { Game.Say("hint.arrived"); Game.Play("arrive"); break; }
                yield return new WaitForSeconds(.2f);
            }
            for (var t = 1f; t > 0; t -= Time.deltaTime) { Shader.SetGlobalFloat(Guide, t); yield return null; }
            Shader.SetGlobalFloat(Guide, 0);
            if (Game.Phase == Phase.FirstDrive) Game.Go(Phase.Free);
        }

        void OnPage(int hood)
        {
            if (SaveGame.Current.FinaleSeen) return;
            StartCoroutine(city == City.Toronto ? TowerFlight() : BridgeFlight());
        }

        /// <summary>The first full page: the cart climbs round the CN Tower and hands over in the air beside the pod.</summary>
        IEnumerator TowerFlight()
        {
            yield return new WaitForSeconds(2.6f);
            Game.Show(Panel.None);
            for (var t = 0f; t < 1; t += Time.deltaTime * 1.5f) { Fade = t; yield return null; }
            Fade = 1;
            Game.Go(Phase.TowerFlight);
            Shader.SetGlobalFloat(Guide, 0);
            var cart = Cart.Current;
            cart.Hold(true);
            cart.Place(tower + new Vector3(60, 120, -60), 0, true);
            yield return new WaitForSeconds(.6f);
            Game.Play("tower_theme");
            var calm = SaveGame.Current.data.reduceMotion;
            const float length = 20f;
            float yaw = 0; var p = Vector3.zero;
            for (var t = 0f; t < length; t += Time.deltaTime)
            {
                Fade = Mathf.Max(1 - t / 1.2f, 0);
                if (t > 2 && Controls.Now.confirm) break;
                var u = t / length;
                var e = Mathf.SmoothStep(0, 1, u);
                var a = Mathf.Lerp(-.6f, 5.1f, e);
                var r = Mathf.Lerp(88, 46, e);
                p = tower + new Vector3(Mathf.Cos(a) * r, Mathf.Lerp(110, 352, e), Mathf.Sin(a) * r);
                var tangent = new Vector3(-Mathf.Sin(a), .35f * (1 - e), Mathf.Cos(a));
                yaw = Quaternion.LookRotation(tangent).eulerAngles.y;
                cart.Place(p, yaw, true);
                cart.transform.rotation = Quaternion.Euler(-9 * (1 - e), yaw, 13);
                if (calm) CameraRig.Current.Shot(tower + new Vector3(170, 250, -170), Vector3.Lerp(tower + Vector3.up * 230, p, .5f), 58);
                else
                {
                    var b = a - Mathf.Lerp(.32f, .17f, e);
                    var c = tower + new Vector3(Mathf.Cos(b) * (r + 13), p.y - tower.y + Mathf.Lerp(-7, 4.5f, e), Mathf.Sin(b) * (r + 13));
                    CameraRig.Current.Shot(c, Vector3.Lerp(p, tower + Vector3.up * (p.y - tower.y + 6), .22f), 56);
                }
                Title = 0;
                yield return null;
            }
            SaveGame.Current.FinaleSeen = true;
            SaveGame.Current.Write();
            Fade = 0;
            cart.Hold(false);
            cart.Place(tower + new Vector3(Mathf.Cos(5.1f) * 60, 352, Mathf.Sin(5.1f) * 60), yaw, true);
            CameraRig.Current.Release();
            Game.Go(Phase.Free);
            Game.Say("hint.tower");
        }

        /// <summary>San Francisco's first full page: the cart climbs through the fog beside the bridge, breaks into the light above it, and hands over facing the city.</summary>
        IEnumerator BridgeFlight()
        {
            yield return new WaitForSeconds(2.6f);
            Game.Show(Panel.None);
            for (var t = 0f; t < 1; t += Time.deltaTime * 1.5f) { Fade = t; yield return null; }
            Fade = 1;
            Game.Go(Phase.TowerFlight);
            Shader.SetGlobalFloat(Guide, 0);
            var cart = Cart.Current;
            var turn = Quaternion.Euler(0, bridgeYaw, 0); // z runs along the bridge from the south tower, x is to its right: the bay
            Vector3 At(float x, float y, float z) => bridge + turn * new Vector3(x, y, z);
            Vector3[] way = { At(150, 26, 330), At(120, 48, 420), At(74, 96, 560), At(34, 175, 760), At(-30, 268, 880), At(-120, 292, 700), At(-86, 282, 380), At(40, 262, 60), At(300, 240, -260) };
            Vector3[] eye = { At(172, 24, 292), At(146, 42, 380), At(104, 84, 516), At(66, 166, 716), At(12, 276, 905), At(-96, 306, 742), At(-102, 292, 424), At(10, 272, 98), At(262, 247, -228) };
            cart.Hold(true);
            cart.Place(way[0], bridgeYaw, true);
            yield return new WaitForSeconds(.6f);
            Game.Play("tower_theme");
            var calm = SaveGame.Current.data.reduceMotion;
            const float length = 24f;
            var p = way[0]; var yaw = bridgeYaw;
            for (var t = 0f; t < length; t += Time.deltaTime)
            {
                Fade = Mathf.Max(1 - t / 1.2f, 0);
                if (t > 2 && Controls.Now.confirm) break;
                var e = Mathf.SmoothStep(0, 1, t / length);
                p = Spline(way, e);
                var ahead = Spline(way, Mathf.Min(e + .02f, 1)) - Spline(way, Mathf.Max(e - .02f, 0));
                var flat = new Vector3(ahead.x, 0, ahead.z);
                if (flat.sqrMagnitude > .01f) yaw = Quaternion.LookRotation(flat).eulerAngles.y;
                cart.Place(p, yaw, true);
                var climb = Mathf.Atan2(ahead.y, Mathf.Max(flat.magnitude, .1f)) * Mathf.Rad2Deg;
                cart.transform.rotation = Quaternion.Euler(Mathf.Clamp(-climb * .45f, -16, 8), yaw, Mathf.Lerp(0, -9, Mathf.Sin(e * Mathf.PI)));
                if (calm) CameraRig.Current.Shot(At(420, 300, -420), Vector3.Lerp(At(0, 190, 300), p, .4f), 52);
                else CameraRig.Current.Shot(Spline(eye, e), Vector3.Lerp(p, At(0, 170, e < .6f ? 640 : 0), .16f), 58);
                Title = 0;
                yield return null;
            }
            SaveGame.Current.FinaleSeen = true;
            SaveGame.Current.Write();
            Fade = 0;
            cart.Hold(false);
            cart.Place(p.y > bridge.y + 200 ? p : way[^1], bridgeYaw + 132, true);
            CameraRig.Current.Release();
            Game.Go(Phase.Free);
            Game.Say("hint.tower");
        }

        static Vector3 Spline(Vector3[] p, float u)
        {
            var x = Mathf.Clamp01(u) * (p.Length - 1);
            var i = Mathf.Min((int)x, p.Length - 2);
            var t = x - i;
            Vector3 a = p[Mathf.Max(i - 1, 0)], b = p[i], c = p[i + 1], d = p[Mathf.Min(i + 2, p.Length - 1)];
            return .5f * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * (t * t) + (3 * b - a - 3 * c + d) * (t * t * t));
        }
    }
}
