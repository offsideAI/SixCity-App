using SixCity.Core;
using SixCity.Vehicle;
using UnityEngine;

namespace SixCity.Places
{
    /// <summary>Notices when the cart stops by a place, stamps the passport and counts pages.</summary>
    public sealed class Passport : MonoBehaviour
    {
        public const float Range = 12f, StopSpeed = .8f;
        public static Passport Current { get; private set; }
        int[] counts;
        CityMap.Place at;
        float next;

        void Awake() => Current = this;
        void OnDestroy() { if (Current == this) Current = null; }

        public int Count(int hood) => counts[hood];
        public int Total { get; private set; }
        public int FullPages { get; private set; }

        public void Recount()
        {
            var map = CityMap.Current;
            counts = new int[map.hoods.Length];
            Total = FullPages = 0;
            foreach (var p in map.places)
            {
                if (!SaveGame.Current.Has(p.id)) continue;
                Total++;
                if (p.hood >= 0) counts[p.hood]++;
            }
            foreach (var c in counts) if (c >= CityMap.PageSize) FullPages++;
        }

        void Update()
        {
            if (Time.time < next || CityMap.Current == null || !Cart.Current) return;
            next = Time.time + .15f;
            if (counts == null) Recount();
            var cart = Cart.Current;
            var stopped = (Game.Phase is Phase.FirstDrive or Phase.Free) && !cart.Flying && cart.Grounded && Mathf.Abs(cart.Speed) < StopSpeed;
            if (at != null)
            {
                var d = at.pos - cart.transform.position; d.y = 0;
                if (d.sqrMagnitude > (Range + 4) * (Range + 4) || cart.Flying) { at = null; Game.Leave(); }
                else return;
            }
            if (!stopped) return;
            at = CityMap.Current.NearestPlace(cart.transform.position, Range);
            if (at == null) return;
            var isNew = SaveGame.Current.Stamp(at.id);
            if (isNew)
            {
                Total++;
                if (at.hood >= 0) counts[at.hood]++;
            }
            Game.StopAt(at, isNew);
            if (!isNew || at.hood < 0 || counts[at.hood] != CityMap.PageSize) return;
            FullPages++;
            Game.FillPage(at.hood);
        }
    }
}
