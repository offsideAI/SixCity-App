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
            if (Time.time < nextSpawn || me.y > 60 || cart.Held) return;
            nextSpawn = Time.time + .12f;
            foreach (var w in pool) if (!w.gameObject.activeSelf) { Spawn(w, me); break; }
        }

        void Spawn(Walker w, Vector3 me)
        {
            var a = (float)rnd.NextDouble() * Mathf.PI * 2;
            var p = me + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (22 + (float)rnd.NextDouble() * 65);
            if (!CityMap.Current.NearestRoad(p, out var road, out var at, out _, 3, 1) || road.name == "") return;
            var side = rnd.Next(2) == 0 ? 1 : -1;
            w.Begin(road, at, side, rnd.Next(2) == 0, 1.05f + (float)rnd.NextDouble() * .5f, (float)rnd.NextDouble() * 1.2f);
        }
    }
}
