using SixCity.Core;
using UnityEngine;

namespace SixCity.Street
{
    /// <summary>One person, walking along a road's sidewalk with swinging limbs.</summary>
    public sealed class Walker : MonoBehaviour
    {
        public Transform thighL, thighR, shinL, shinR, armL, armR, foreL, foreR, body, head;
        CityMap.Road road;
        int seg, step;
        float t, offset, dodge, pace, stride, y, side;
        public bool Finished { get; private set; }

        public void Dress(Material top, Material legs, Material skin, Material hair, float scale)
        {
            foreach (var r in GetComponentsInChildren<MeshRenderer>(true))
            {
                var m = r.sharedMaterials;
                for (var i = 0; i < m.Length; i++)
                    m[i] = m[i].name switch { "cloth_a" => top, "cloth_b" => legs, "skin" => skin, "hair" => hair, _ => m[i] };
                r.sharedMaterials = m;
            }
            transform.localScale = Vector3.one * scale;
        }

        public void Begin(CityMap.Road r, Vector3 near, int sideOfRoad, bool forward, float speed, float extra)
        {
            road = r; side = sideOfRoad; step = forward ? 1 : -1; pace = speed; offset = r.curb + 1.5f + extra; dodge = 0; Finished = false;
            var best = float.MaxValue;
            for (var i = 0; i + 1 < r.points.Length; i++)
            {
                Vector3 a = r.points[i], d = r.points[i + 1] - a;
                var k = Mathf.Clamp01(Vector3.Dot(near - a, d) / Mathf.Max(d.sqrMagnitude, 1e-4f));
                var e = (a + d * k - near).sqrMagnitude;
                if (e < best) { best = e; seg = i; t = k; }
            }
            var p = Spot(out var dir);
            y = p.y;
            // Skip spots that are inside a building or in the road of another street.
            if (!Physics.Raycast(p + Vector3.up * 3, Vector3.down, out var h, 6, ~4, QueryTriggerInteraction.Ignore) || Physics.CheckSphere(h.point + Vector3.up * 1.1f, .45f, ~4, QueryTriggerInteraction.Ignore)) return;
            y = h.point.y;
            transform.SetPositionAndRotation(new Vector3(p.x, y, p.z), Quaternion.LookRotation(dir));
            gameObject.SetActive(true);
        }

        Vector3 Spot(out Vector3 dir)
        {
            Vector3 a = road.points[seg], b = road.points[seg + 1];
            var along = b - a; along.y = 0; along.Normalize();
            dir = along * step;
            return Vector3.Lerp(a, b, t) + Vector3.Cross(Vector3.up, along) * (side * (offset + dodge));
        }

        public void Tick(float dt, Vector3 cart, bool probe)
        {
            var len = Mathf.Max((road.points[seg + 1] - road.points[seg]).magnitude, .1f);
            t += step * pace * dt / len;
            if (t > 1 || t < 0)
            {
                seg += step;
                if (seg < 0 || seg + 1 >= road.points.Length) { Finished = true; return; }
                t = step > 0 ? 0 : 1;
            }
            var p = Spot(out var dir);
            var gap = new Vector2(p.x - cart.x, p.z - cart.z);
            var fear = Mathf.Clamp01(1 - gap.magnitude / 5f);
            dodge = Mathf.MoveTowards(dodge, fear > 0 ? 3.2f : 0, dt * (fear > 0 ? 4.5f : .8f));
            if (probe && Physics.Raycast(new Vector3(p.x, y + 2, p.z), Vector3.down, out var h, 5, ~4, QueryTriggerInteraction.Ignore)) y = Mathf.Abs(h.point.y - y) < .8f ? h.point.y : y;
            // Whatever happens, nobody is ever inside the cart.
            if (gap.magnitude < 1.5f && Mathf.Abs(y - cart.y) < 3) { var push = (gap == Vector2.zero ? Vector2.right : gap.normalized) * 1.5f; p.x = cart.x + push.x; p.z = cart.z + push.y; }
            var now = transform.position;
            transform.position = new Vector3(Mathf.Lerp(now.x, p.x, .4f), Mathf.Lerp(now.y, y, .2f), Mathf.Lerp(now.z, p.z, .4f));
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), dt * 6);

            stride += dt * pace * 4.3f;
            float s = Mathf.Sin(stride), c = Mathf.Cos(stride);
            thighL.localRotation = Quaternion.Euler(-s * 25, 0, 0); thighR.localRotation = Quaternion.Euler(s * 25, 0, 0);
            shinL.localRotation = Quaternion.Euler(Mathf.Max(0, c) * 42 + 4, 0, 0); shinR.localRotation = Quaternion.Euler(Mathf.Max(0, -c) * 42 + 4, 0, 0);
            armL.localRotation = Quaternion.Euler(s * 21, 0, 0); armR.localRotation = Quaternion.Euler(-s * 21, 0, 0);
            foreL.localRotation = Quaternion.Euler(-14 + Mathf.Min(0, s) * 14, 0, 0); foreR.localRotation = Quaternion.Euler(-14 + Mathf.Min(0, -s) * 14, 0, 0);
            body.localPosition = Vector3.up * (Mathf.Abs(c) * .025f - .012f);
        }
    }
}
