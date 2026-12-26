using SixCity.Core;
using SixCity.Vehicle;
using UnityEngine;

namespace SixCity.Street
{
    /// <summary>A small pool of people on the sidewalks near the player. They step away from the cart and cannot be hit.</summary>
    public sealed class Walkers : MonoBehaviour
    {
        public Walker prefab;
        public Material[] tops, trousers, skins, hairs;
        Walker[] pool;
        System.Random rnd = new(7);
        float nextSpawn;
        public int Active { get; private set; }

        void Start()
        {
            pool = new Walker[QualityTier.Active ? QualityTier.Active.walkers : 16];
            for (var i = 0; i < pool.Length; i++)
            {
                pool[i] = Instantiate(prefab, transform);
                pool[i].Dress(tops[rnd.Next(tops.Length)], trousers[rnd.Next(trousers.Length)], skins[rnd.Next(skins.Length)], hairs[rnd.Next(hairs.Length)], .94f + (float)rnd.NextDouble() * .12f);
                pool[i].gameObject.SetActive(false);
            }
        }

        void Update()
        {
            var cart = Cart.Current;
            if (!cart) return;
            var me = cart.transform.position;
            var dt = Time.deltaTime;
            Active = 0;
            for (var i = 0; i < pool.Length; i++)
            {
                var w = pool[i];
                if (!w.gameObject.activeSelf) continue;
                Active++;
                w.Tick(dt, me, (i + Time.frameCount) % 12 == 0);
                if (w.Finished || (w.transform.position - me).sqrMagnitude > 110 * 110) w.gameObject.SetActive(false);
            }
            if (Time.time < nextSpawn || cart.Held) return;
            nextSpawn = Time.time + .12f;
            if (!Physics.Raycast(me + Vector3.up, Vector3.down, 45, ~4, QueryTriggerInteraction.Ignore)) return; // too high up to see anyone
            foreach (var w in pool) if (!w.gameObject.activeSelf) { Spawn(w, me); break; }
        }

        void Spawn(Walker w, Vector3 me)
        {
            var a = (float)rnd.NextDouble() * Mathf.PI * 2;
            var p = me + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (22 + (float)rnd.NextDouble() * 45);
            var list = CityMap.Current.WalksNear(p);
            if (list == null) return;
            // The nearest spot on any walking path. Starting from a random point spreads people evenly around the player.
            var pick = list[0]; var t = 0f; var best = float.MaxValue;
            foreach (var s in list)
            {
                var q = CityMap.Current.walks[s.x];
                Vector3 d = q[s.y + 1] - q[s.y], e = p - q[s.y]; d.y = e.y = 0;
                var k = Mathf.Clamp01(Vector3.Dot(e, d) / Mathf.Max(d.sqrMagnitude, 1e-6f));
                var far = (e - d * k).sqrMagnitude;
                if (far < best) { best = far; pick = s; t = k; }
            }
            var path = CityMap.Current.walks[pick.x];
            var away = Vector3.Lerp(path[pick.y], path[pick.y + 1], t) - me; away.y = 0;
            if (away.sqrMagnitude < 20 * 20 || away.sqrMagnitude > 90 * 90) return;
            w.Begin(path, pick.y, t, rnd.Next(2) == 0, 1.05f + (float)rnd.NextDouble() * .5f, (float)rnd.NextDouble() * .5f - .25f);
        }
    }
}
