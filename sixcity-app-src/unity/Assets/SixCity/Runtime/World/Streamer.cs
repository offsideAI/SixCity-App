using System.Collections.Generic;
using SixCity.Core;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace SixCity.World
{
    /// <summary>Keeps full-detail tiles loaded round the player. Far versions are always in the scene and hide while the near one shows.</summary>
    public sealed class Streamer : MonoBehaviour
    {
        enum State { Loading, Placing, Ready }

        sealed class Slot
        {
            public State state;
            public AsyncOperationHandle<GameObject> asset;
            public AsyncInstantiateOperation<GameObject> placing;
            public GameObject go;
        }

        public Transform target;
        public GameObject[] far;          // every far tile in the scene
        public Vector2Int[] farKeys;
        public string prefix = "";       // of this city's addresses

        readonly Dictionary<Vector2Int, Slot> slots = new();
        readonly Dictionary<Vector2Int, GameObject> farMap = new();
        readonly List<Vector2Int> gone = new();
        Vector2Int centre = new(int.MinValue, 0);
        int radius = 2;

        public static Streamer Current { get; private set; }
        public int Loaded { get; private set; }
        public int Pending { get; private set; }

        public static Vector2Int TileOf(Vector3 p) => new(Mathf.FloorToInt(p.x / Tile.Size), Mathf.FloorToInt(p.z / Tile.Size));
        public bool Exists(Vector2Int k) => farMap.ContainsKey(k);
        public bool ReadyAt(Vector3 p) { var k = TileOf(p); return !farMap.ContainsKey(k) || slots.TryGetValue(k, out var s) && s.state == State.Ready; }

        void Awake()
        {
            Current = this;
            for (var i = 0; i < far.Length; i++) farMap[farKeys[i]] = far[i];
            if (QualityTier.Active) radius = QualityTier.Active.nearRadius;
        }

        void Update()
        {
            if (!target) return;
            var p = target.position;
            var c = TileOf(p);
            if (c != centre) { centre = c; Request(); }

            // One tile changes state per frame, so that loading never piles up in a single frame.
            Pending = 0;
            var budget = 1;
            foreach (var pair in slots)
            {
                var s = pair.Value;
                if (s.state == State.Ready) continue;
                Pending++;
                if (budget == 0) continue;
                if (s.state == State.Loading && s.asset.IsDone)
                {
                    if (s.asset.Status != AsyncOperationStatus.Succeeded) { Debug.LogError($"[SixCity] tile {pair.Key} failed to load"); s.state = State.Ready; continue; }
                    s.placing = InstantiateAsync(s.asset.Result, transform);
                    s.state = State.Placing;
                    budget--;
                }
                else if (s.state == State.Placing && s.placing.isDone)
                {
                    if (s.placing.Result is not { Length: > 0 }) continue; // called off: the city is being left
                    s.go = s.placing.Result[0];
                    s.placing = null;
                    s.state = State.Ready;
                    if (farMap.TryGetValue(pair.Key, out var f)) f.SetActive(false);
                    Loaded++;
                    budget--;
                }
            }
        }

        void Request()
        {
            for (var ring = 0; ring <= radius; ring++)
            for (var x = -ring; x <= ring; x++)
            for (var y = -ring; y <= ring; y++)
            {
                if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)) != ring) continue;
                var k = centre + new Vector2Int(x, y);
                if (slots.ContainsKey(k) || !farMap.ContainsKey(k)) continue;
                slots[k] = new Slot { asset = Addressables.LoadAssetAsync<GameObject>($"{prefix}tile/{k.x}_{k.y}") };
            }
            // Tiles unload one ring farther out than they load, so driving along an edge does not reload them.
            gone.Clear();
            foreach (var pair in slots)
                if (pair.Value.state == State.Ready && Mathf.Max(Mathf.Abs(pair.Key.x - centre.x), Mathf.Abs(pair.Key.y - centre.y)) > radius + 1) gone.Add(pair.Key);
            foreach (var k in gone)
            {
                var s = slots[k];
                if (farMap.TryGetValue(k, out var f)) f.SetActive(true);
                if (s.go) Destroy(s.go);
                Addressables.Release(s.asset);
                slots.Remove(k);
                Loaded--;
            }
        }

        void OnDestroy()
        {
            foreach (var s in slots.Values)
            {
                if (s.placing is { isDone: false }) s.placing.Cancel();
                if (s.asset.IsValid()) Addressables.Release(s.asset);
            }
            slots.Clear();
            if (Current == this) Current = null;
        }
    }
}
