using SixCity.Core;
using UnityEngine;

namespace SixCity.Street
{
    /// <summary>One person with swinging limbs, tied to a walking path so they can never leave the sidewalk.</summary>
    public sealed class Walker : MonoBehaviour
    {
        public Transform thighL, thighR, shinL, shinR, armL, armR, foreL, foreR, body, head;
        const float Sway = CityMap.WalkInset - .25f; // most a person may step off the path and still be on the sidewalk
        Vector3[] path;
        int seg, step;
        float t, lane, dodge, pace, stride, y;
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

        /// <summary>Puts the person on a closed path. Does nothing if the spot is not loaded or something stands there.</summary>
        public void Begin(Vector3[] loop, int segment, float at, bool forward, float speed, float sideways)
        {
            path = loop; seg = segment; t = at; step = forward ? 1 : -1; pace = speed; lane = sideways; dodge = 0; Finished = false;
            var p = Spot(out var along);
            if (!Physics.Raycast(p + Vector3.up * 3, Vector3.down, out var h, 6, ~4, QueryTriggerInteraction.Ignore) || Physics.CheckSphere(h.point + Vector3.up * 1.1f, .45f, ~4, QueryTriggerInteraction.Ignore)) return;
            y = h.point.y;
            transform.SetPositionAndRotation(new Vector3(p.x, y, p.z), Quaternion.LookRotation(along * step));
            gameObject.SetActive(true);
        }

        Vector3 Spot(out Vector3 along)
        {
            Vector3 a = path[seg], b = path[seg + 1];
            along = b - a; along.y = 0; along.Normalize();
            if (along == Vector3.zero) along = Vector3.forward;
            return Vector3.Lerp(a, b, t) + Vector3.Cross(Vector3.up, along) * Mathf.Clamp(lane + dodge, -Sway, Sway);
        }

        /// <summary>Moves along the path, round and round; the last point is the first one again.</summary>
        void Advance(float metres)
        {
            for (var guard = 0; guard < 32 && metres > 0; guard++)
            {
                var len = Mathf.Max((path[seg + 1] - path[seg]).magnitude, .01f);
                var left = (step > 0 ? 1 - t : t) * len;
                if (metres < left) { t += step * metres / len; return; }
                metres -= left;
                seg = (seg + step + path.Length - 1) % (path.Length - 1);
                t = step > 0 ? 0 : 1;
            }
        }

        public void Tick(float dt, Vector3 cart, bool probe)
        {
            var p = Spot(out var along);
            var gap = new Vector2(p.x - cart.x, p.z - cart.z);
            var level = Mathf.Abs(y - cart.y) < 3;
            var fear = level ? Mathf.Clamp01(1.2f - gap.magnitude / 5f) : 0;
            if (fear > 0)
            {
                // Hurry along the sidewalk away from the cart, and lean to the far side of it.
                var ahead = along.x * gap.x + along.z * gap.y;
                if (Mathf.Abs(ahead) > .4f) step = ahead > 0 ? 1 : -1;
                var right = Vector3.Cross(Vector3.up, along);
                dodge = Mathf.MoveTowards(dodge, right.x * gap.x + right.z * gap.y > 0 ? Sway * 2 : -Sway * 2, dt * 2.5f);
            }
            else dodge = Mathf.MoveTowards(dodge, 0, dt * .5f);
            Advance(Mathf.Lerp(pace, 3.6f, fear) * dt);
            p = Spot(out along);
            // Whatever happens, nobody is ever inside the cart: they are moved along the sidewalk, or taken away if that is not enough.
            var pushed = false;
            for (var i = 0; level && i < 12 && new Vector2(p.x - cart.x, p.z - cart.z).sqrMagnitude < 1.6f * 1.6f; i++) { Advance(.3f); p = Spot(out along); pushed = true; }
            if (pushed && new Vector2(p.x - cart.x, p.z - cart.z).sqrMagnitude < 1.5f * 1.5f) { Finished = true; return; }
            if (probe && Physics.Raycast(new Vector3(p.x, y + 2, p.z), Vector3.down, out var h, 5, ~4, QueryTriggerInteraction.Ignore)) y = Mathf.Abs(h.point.y - y) < .8f ? h.point.y : y;
            var now = transform.position;
            var follow = pushed ? 1 : 1 - Mathf.Exp(-25 * dt);
            transform.position = new Vector3(Mathf.Lerp(now.x, p.x, follow), Mathf.Lerp(now.y, y, .2f), Mathf.Lerp(now.z, p.z, follow));
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(along * step), dt * 6);

            stride += dt * Mathf.Lerp(pace, 3, fear) * 4.3f;
            float s = Mathf.Sin(stride), c = Mathf.Cos(stride);
            thighL.localRotation = Quaternion.Euler(-s * 25, 0, 0); thighR.localRotation = Quaternion.Euler(s * 25, 0, 0);
            shinL.localRotation = Quaternion.Euler(Mathf.Max(0, c) * 42 + 4, 0, 0); shinR.localRotation = Quaternion.Euler(Mathf.Max(0, -c) * 42 + 4, 0, 0);
            armL.localRotation = Quaternion.Euler(s * 21, 0, 0); armR.localRotation = Quaternion.Euler(-s * 21, 0, 0);
            foreL.localRotation = Quaternion.Euler(-14 + Mathf.Min(0, s) * 14, 0, 0); foreR.localRotation = Quaternion.Euler(-14 + Mathf.Min(0, -s) * 14, 0, 0);
            body.localPosition = Vector3.up * (Mathf.Abs(c) * .025f - .012f);
        }
    }
}
