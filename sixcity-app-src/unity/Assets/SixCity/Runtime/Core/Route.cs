using UnityEngine;

namespace SixCity.Core
{
    /// <summary>A polyline measured by distance.</summary>
    public sealed class Route
    {
        readonly Vector3[] p;
        readonly float[] s;
        public float Length => s[^1];

        public Route(Vector3[] points)
        {
            p = points;
            s = new float[p.Length];
            for (var i = 1; i < p.Length; i++) s[i] = s[i - 1] + Vector3.Distance(p[i - 1], p[i]);
        }

        public Vector3 At(float d)
        {
            d = Mathf.Clamp(d, 0, Length);
            int lo = 0, hi = p.Length - 1;
            while (hi - lo > 1) { var m = (lo + hi) / 2; if (s[m] <= d) lo = m; else hi = m; }
            return Vector3.Lerp(p[lo], p[hi], Mathf.InverseLerp(s[lo], s[hi], d));
        }

        /// <summary>Distance along the route of the point closest to q, on the ground plane.</summary>
        public float Project(Vector3 q)
        {
            float best = float.MaxValue, at = 0;
            for (var i = 0; i + 1 < p.Length; i++)
            {
                var d = new Vector2(p[i + 1].x - p[i].x, p[i + 1].z - p[i].z);
                var t = Mathf.Clamp01(Vector2.Dot(new Vector2(q.x - p[i].x, q.z - p[i].z), d) / Mathf.Max(d.sqrMagnitude, 1e-4f));
                var r = Vector3.Lerp(p[i], p[i + 1], t);
                var e = (r.x - q.x) * (r.x - q.x) + (r.z - q.z) * (r.z - q.z);
                if (e >= best) continue;
                best = e; at = Mathf.Lerp(s[i], s[i + 1], t);
            }
            return at;
        }
    }
}
