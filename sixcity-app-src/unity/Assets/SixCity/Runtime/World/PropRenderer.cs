using System.Collections.Generic;
using SixCity.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace SixCity.World
{
    /// <summary>Draws every tile's props with GPU instancing. Culls in small clusters and allocates nothing per frame.</summary>
    public static class PropRenderer
    {
        const int Batch = 512, Clusters = 5;

        sealed class Cluster { public Bounds bounds; public Matrix4x4[] matrices; }
        sealed class Set { public PropLibrary.Kind kind; public List<Cluster> clusters = new(); }

        static readonly Dictionary<Tile, List<Set>> tiles = new();
        static readonly Dictionary<PropLibrary.Kind, List<Matrix4x4>[]> buckets = new();
        static readonly Matrix4x4[] scratch = new Matrix4x4[Batch];
        static readonly Plane[] planes = new Plane[6];
        static bool hooked;

        public static int Drawn { get; private set; }

        public static void Add(Tile t)
        {
            if (!t.library || tiles.ContainsKey(t)) return;
            var sets = new List<Set>();
            foreach (var g in t.props)
            {
                var kind = t.library.Find(g.kind);
                if (kind == null || kind.lods.Length == 0) continue;
                var cells = new List<Matrix4x4>[Clusters * Clusters];
                foreach (var p in g.items)
                {
                    var i = Mathf.Clamp((int)(p.pos.x / Tile.Size * Clusters), 0, Clusters - 1) + Clusters * Mathf.Clamp((int)(p.pos.z / Tile.Size * Clusters), 0, Clusters - 1);
                    var s = kind.byHeight ? p.scale / kind.height : p.scale;
                    (cells[i] ??= new List<Matrix4x4>()).Add(Matrix4x4.TRS(t.transform.position + p.pos, Quaternion.Euler(0, p.yaw, 0), Vector3.one * s));
                }
                var set = new Set { kind = kind };
                foreach (var c in cells)
                {
                    if (c == null) continue;
                    var b = new Bounds(c[0].GetPosition(), Vector3.zero);
                    foreach (var m in c) b.Encapsulate(m.GetPosition());
                    b.Expand(new Vector3(24, 60, 24));
                    set.clusters.Add(new Cluster { bounds = b, matrices = c.ToArray() });
                }
                sets.Add(set);
                if (!buckets.ContainsKey(kind))
                {
                    var l = new List<Matrix4x4>[kind.lods.Length];
                    for (var i = 0; i < l.Length; i++) l[i] = new List<Matrix4x4>(4096);
                    buckets[kind] = l;
                }
            }
            tiles[t] = sets;
            if (hooked) return;
            hooked = true;
            RenderPipelineManager.beginCameraRendering += Draw;
        }

        public static void Remove(Tile t) => tiles.Remove(t);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            if (hooked) RenderPipelineManager.beginCameraRendering -= Draw;
            hooked = false;
            tiles.Clear();
            buckets.Clear();
        }

        static void Draw(ScriptableRenderContext _, Camera cam)
        {
            if (cam.cameraType == CameraType.Preview || cam.cameraType == CameraType.Reflection) return;
            GeometryUtility.CalculateFrustumPlanes(cam, planes);
            var eye = cam.transform.position;
            var scale = QualityTier.Active ? QualityTier.Active.treeDistance / 420f : 1f;
            foreach (var pair in buckets)
                foreach (var l in pair.Value) l.Clear();

            foreach (var pair in tiles)
                foreach (var set in pair.Value)
                {
                    var lods = set.kind.lods;
                    var max = lods[^1].distance * scale;
                    foreach (var c in set.clusters)
                    {
                        var near = c.bounds.SqrDistance(eye);
                        if (near > max * max) continue;
                        // Shadows can fall into view from outside it, so close clusters are kept.
                        if (near > 60 * 60 && !GeometryUtility.TestPlanesAABB(planes, c.bounds)) continue;
                        var target = buckets[set.kind];
                        foreach (var m in c.matrices)
                        {
                            var d = new Vector3(m.m03 - eye.x, m.m13 - eye.y, m.m23 - eye.z).sqrMagnitude;
                            for (var i = 0; i < lods.Length; i++)
                            {
                                var r = lods[i].distance * scale;
                                if (d > r * r) continue;
                                target[i].Add(m);
                                break;
                            }
                        }
                    }
                }

            Drawn = 0;
            foreach (var pair in buckets)
                for (var i = 0; i < pair.Value.Length; i++)
                {
                    var list = pair.Value[i];
                    if (list.Count == 0) continue;
                    var lod = pair.Key.lods[i];
                    for (var start = 0; start < list.Count; start += Batch)
                    {
                        var n = Mathf.Min(Batch, list.Count - start);
                        list.CopyTo(start, scratch, 0, n);
                        Drawn += n;
                        for (var s = 0; s < lod.materials.Length; s++)
                        {
                            var rp = new RenderParams(lod.materials[s])
                            {
                                camera = cam, receiveShadows = true, worldBounds = new Bounds(eye, Vector3.one * 4000),
                                shadowCastingMode = pair.Key.shadows && i < 2 ? ShadowCastingMode.On : ShadowCastingMode.Off
                            };
                            Graphics.RenderMeshInstanced(rp, lod.mesh, s, scratch, n);
                        }
                    }
                }
        }
    }
}
