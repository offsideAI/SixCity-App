using SixCity.Core;
using SixCity.Vehicle;
using UnityEngine;

namespace SixCity.Street
{
    /// <summary>A tram on rails: Toronto's streetcar of five linked sections, or a single cable car. It calls at stops and waits for the cart.</summary>
    public sealed class Streetcar : MonoBehaviour
    {
        public Rigidbody[] sections;
        public float cruise = 8.5f, stopSpacing = 320f, dwell = 6f, from = 420f;
        const float Pitch = 6.05f;
        Route east, west, route;
        float s, speed, waitUntil, nextStop;
        public float Speed => speed;
        public Vector3 Front => sections[0].position;
        public static Streetcar Current { get; private set; }

        void Awake() => Current = this;
        void OnDestroy() { if (Current == this) Current = null; }

        void Start()
        {
            east = new Route(CityMap.Current.kingEast); west = new Route(CityMap.Current.kingWest);
            route = east; s = from; nextStop = from + 220;
            Pose(true);
        }

        void FixedUpdate()
        {
            var dt = Time.fixedDeltaTime;
            var want = Time.time < waitUntil ? 0 : cruise;
            var toStop = nextStop - s;
            if (toStop < 40) want = Mathf.Min(want, Mathf.Sqrt(Mathf.Max(0, 2 * 1.1f * toStop)) + .15f);
            if (toStop < .3f && waitUntil < Time.time) { waitUntil = Time.time + dwell; nextStop += stopSpacing; Game.Play("tram_bell"); }

            // Anything on the track ahead that is the cart makes it brake.
            var cart = Cart.Current;
            if (cart)
            {
                var nose = route.At(s + 3.2f); var fwd = (route.At(s + 6) - nose).normalized;
                var d = cart.transform.position - nose;
                float ahead = Vector3.Dot(d, fwd), side = Mathf.Abs(Vector3.Dot(d, Vector3.Cross(Vector3.up, fwd)));
                if (ahead > -2 && ahead < 26 && side < 2.5f && Mathf.Abs(d.y) < 5) want = Mathf.Min(want, Mathf.Sqrt(Mathf.Max(0, 2 * 2.6f * (ahead - 5))));
            }
            speed = Mathf.MoveTowards(speed, want, (want < speed ? 3.4f : .9f) * dt);
            s += speed * dt;
            if (s > route.Length - 4)
            {
                route = route == east ? west : east;
                s = Pitch * 5; nextStop = s + stopSpacing; speed = 0;
                Pose(true);
            }
            else Pose(false);
        }

        void Pose(bool jump)
        {
            for (var i = 0; i < sections.Length; i++)
            {
                Vector3 a = route.At(s - i * Pitch + 2), b = route.At(s - i * Pitch - 2);
                var dir = a - b;
                if (dir.sqrMagnitude < .01f) dir = transform.forward;
                var rot = Quaternion.LookRotation(i > 0 && i == sections.Length - 1 ? -dir : dir);
                if (jump) { sections[i].transform.SetPositionAndRotation((a + b) / 2, rot); sections[i].position = (a + b) / 2; sections[i].rotation = rot; }
                else { sections[i].MovePosition((a + b) / 2); sections[i].MoveRotation(rot); }
            }
        }
    }
}
