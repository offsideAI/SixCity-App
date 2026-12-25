using System.Collections;
using SixCity.Core;
using SixCity.Places;
using SixCity.Vehicle;
using SixCity.World;
using UnityEngine;

namespace SixCity.Story
{
    /// <summary>Runs the storyboard: arrival, rental, first drive, free roam, and the CN Tower flight.</summary>
    public sealed class Director : MonoBehaviour
    {
        public TextAsset map;
        public Transform kiosk;
        public Vector3 tower = new(-518.6f, 4.5f, -309.7f);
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
            if (CityMap.Current == null) CityMap.Load(map.bytes);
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
            var d = SaveGame.Current.data; var fresh = Game.Night && !d.nightSeen && !Controls.Scripted;
            if (Game.Night) d.nightSeen = true;
            if (d.rented && !fresh) yield return Resume(); else yield return Arrival(right, dir);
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
            // Rise from the water, cross Harbourfront west of the towers, and come down to Front Street.
            var rented = SaveGame.Current.data.rented;
            Vector3[] path = { new(-330, 5, -1750), new(-300, 26, -1250), new(-245, 120, -760), new(-150, 190, -330), start - dir * 70 + Vector3.up * 95, start - dir * 26 + Vector3.up * 17, start - dir * 7.5f + right * -3.4f + Vector3.up * 2.7f };
            Vector3[] aim = { new(-420, 60, -300), new(-450, 120, -300), new(-420, 170, -250), new(-200, 120, 60), union + dir * 40, union, start + dir * 2 + Vector3.up * 1.1f };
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
            save.data.rented = true;
            save.data.rentedOn = System.DateTime.Now.ToString("yyyy-MM-dd");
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
            if (SaveGame.Current.data.towerSeen) return;
            StartCoroutine(TowerFlight());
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
            SaveGame.Current.data.towerSeen = true;
            SaveGame.Current.Write();
            Fade = 0;
            cart.Hold(false);
            cart.Place(tower + new Vector3(Mathf.Cos(5.1f) * 60, 352, Mathf.Sin(5.1f) * 60), yaw, true);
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
