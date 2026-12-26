using System;
using System.IO;
using System.Linq;
using SixCity.World;
using Unity.Collections;
using Unity.Jobs;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using Object = UnityEngine.Object;

namespace SixCity.Editor
{
    /// <summary>
    /// Bakes each tile's light grid: from every grid point, rays find how much sky is visible and what the walls and
    /// ground around it send back. Uses the tiles' own collision meshes, so it always matches the city.
    /// </summary>
    public static class LightBaker
    {
        const int Rays = 64, N = LightGrid.Cells, L = LightGrid.Layers;
        const float Step = Tile.Size / N, Reach = 450;

        public static void All() => Run(Directory.GetFiles("../data/build/tiles", "*.tile").Select(Path.GetFileNameWithoutExtension).ToArray());

        public static void Run(string[] names)
        {
            var t0 = DateTime.Now;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sun = Lighting.CreateSunAndSky();
            CityScenes.Landmarks();
            var keys = names.Select(Key).ToHashSet();
            foreach (var path in Directory.GetFiles(TileBuilder.Out, "*_building_collider.asset").Concat(Directory.GetFiles(TileBuilder.Out, "*_ground_collider.asset")))
            {
                var k = Key(Path.GetFileName(path));
                if (!keys.Any(q => Mathf.Abs(q.x - k.x) <= 2 && Mathf.Abs(q.y - k.y) <= 2)) continue;
                var go = new GameObject(path.Contains("ground") ? "Ground" : "Building") { transform = { position = new Vector3(k.x * Tile.Size, 0, k.y * Tile.Size) }, layer = path.Contains("ground") ? 4 : 0 };
                go.AddComponent<MeshCollider>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            }
            Physics.SyncTransforms();

            var dirs = new Vector3[Rays]; var skyAt = new Color[Rays];
            for (var i = 0; i < Rays; i++)
            {
                var y = 1 - 2 * (i + .5f) / Rays; var r = Mathf.Sqrt(1 - y * y); var a = i * 2.39996323f;
                dirs[i] = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
            }
            RenderSettings.ambientProbe.Evaluate(dirs, skyAt);
            var up = new Color[1]; RenderSettings.ambientProbe.Evaluate(new[] { Vector3.up }, up);
            var light = sun.color.linear * sun.intensity; var toSun = -sun.transform.forward;
            if (up[0].grayscale < .01f) { Debug.LogError("[SixCity] the sky has no light: ambient probe is empty"); return; }

            float lo = float.MaxValue, hi = 0, sum = 0; long count = 0;
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var n in names)
                {
                    var open = Bake(n, dirs, skyAt, up[0], light, toSun);
                    lo = Mathf.Min(lo, open); hi = Mathf.Max(hi, open); sum += open; count++;
                }
            }
            finally { AssetDatabase.StopAssetEditing(); }
            AssetDatabase.SaveAssets();
            Debug.Log($"LIGHT_OK {names.Length} tiles in {(DateTime.Now - t0).TotalSeconds:F0}s; street-level sky share min {lo:F2} mean {sum / count:F2} max {hi:F2}; sky up {up[0]}, sun {light}");
        }

        static Vector2Int Key(string name) { var p = name.Split('_'); return new Vector2Int(int.Parse(p[0]), int.Parse(p[1])); }

        /// <summary>Returns the mean share of open sky at the lowest layer.</summary>
        static float Bake(string name, Vector3[] dirs, Color[] skyAt, Color skyUp, Color light, Vector3 toSun)
        {
            var k = Key(name); var o = new Vector3(k.x * Tile.Size, 0, k.y * Tile.Size);
            const int cols = N * N, probes = cols * L;
            var ground = new float[cols]; var roof = new float[cols];
            using (var cmd = new NativeArray<RaycastCommand>(cols * 2, Allocator.TempJob))
            using (var hit = new NativeArray<RaycastHit>(cols * 2, Allocator.TempJob))
            {
                var c = cmd;
                for (var i = 0; i < cols; i++)
                {
                    var from = o + new Vector3((i % N + .5f) * Step, 600, (i / N + .5f) * Step);
                    c[i] = new RaycastCommand(from, Vector3.down, new QueryParameters(1 << 4), 700);
                    c[cols + i] = new RaycastCommand(from, Vector3.down, new QueryParameters(1), 700);
                }
                RaycastCommand.ScheduleBatch(cmd, hit, 64, 1).Complete();
                for (var i = 0; i < cols; i++)
                {
                    ground[i] = hit[i].normal != Vector3.zero ? hit[i].point.y : .3f;
                    roof[i] = hit[cols + i].normal != Vector3.zero ? hit[cols + i].point.y : float.MinValue;
                }
            }

            var pos = new Vector3[probes]; var solid = new bool[probes];
            for (var p = 0; p < probes; p++)
            {
                var i = p % cols; var y = ground[i] + LightGrid.Height(p / cols);
                pos[p] = o + new Vector3((i % N + .5f) * Step, y, (i / N + .5f) * Step);
                solid[p] = y < roof[i] + .3f;
            }

            var mean = new Vector3[probes]; var first = new Vector3[probes]; var open = new float[probes];
            using (var cmd = new NativeArray<RaycastCommand>(probes * Rays, Allocator.TempJob, NativeArrayOptions.UninitializedMemory))
            using (var hit = new NativeArray<RaycastHit>(probes * Rays, Allocator.TempJob, NativeArrayOptions.UninitializedMemory))
            using (var cmd2 = new NativeArray<RaycastCommand>(probes * Rays, Allocator.TempJob, NativeArrayOptions.UninitializedMemory))
            using (var hit2 = new NativeArray<RaycastHit>(probes * Rays, Allocator.TempJob, NativeArrayOptions.UninitializedMemory))
            {
                var c = cmd; var c2 = cmd2; var q = new QueryParameters(1 | 1 << 4);
                for (var p = 0; p < probes; p++) for (var r = 0; r < Rays; r++) c[p * Rays + r] = new RaycastCommand(pos[p], dirs[r], q, solid[p] ? 0 : Reach);
                RaycastCommand.ScheduleBatch(cmd, hit, 256, 1).Complete();
                for (var i = 0; i < hit.Length; i++)
                {
                    var h = hit[i];
                    var sunny = h.normal != Vector3.zero && Vector3.Dot(h.normal, toSun) > 0;
                    c2[i] = new RaycastCommand(sunny ? h.point + h.normal * .1f : Vector3.zero, toSun, q, sunny ? 700 : 0);
                }
                RaycastCommand.ScheduleBatch(cmd2, hit2, 256, 1).Complete();
                Vector3 wall = new(.36f, .35f, .335f), flat = new(.27f, .268f, .262f);
                for (var p = 0; p < probes; p++)
                {
                    if (solid[p]) continue;
                    Vector3 m = default, f = default; float seen = 0, above = 0;
                    for (var r = 0; r < Rays; r++)
                    {
                        var h = hit[p * Rays + r]; Vector3 c3;
                        if (dirs[r].y > 0) above += dirs[r].y;
                        if (h.normal == Vector3.zero) { c3 = V(skyAt[r]); if (dirs[r].y > 0) seen += dirs[r].y; }
                        else
                        {
                            var e = V(skyUp) * (h.normal.y > .7f ? .5f : .42f);
                            var facing = Vector3.Dot(h.normal, toSun);
                            if (facing > 0 && hit2[p * Rays + r].normal == Vector3.zero) e += V(light) * facing;
                            c3 = Vector3.Scale(h.normal.y > .7f ? flat : wall, e);
                        }
                        m += c3; f += dirs[r] * Lum(c3);
                    }
                    mean[p] = m / Rays; first[p] = f / Rays; open[p] = seen / above;
                }
            }
            Fill(solid, mean, first, open);

            var skyData = new uint[probes]; var dirData = new sbyte[probes * 4]; float street = 0; var streets = 0;
            for (var p = 0; p < probes; p++)
            {
                skyData[p] = Pack(mean[p]);
                var f = first[p] / Mathf.Max(Lum(mean[p]), 1e-5f); // twice the first moment, over two to fit
                dirData[p * 4] = S(f.x); dirData[p * 4 + 1] = S(f.y); dirData[p * 4 + 2] = S(f.z); dirData[p * 4 + 3] = S(open[p]);
                if (p < cols && !solid[p]) { street += open[p]; streets++; }
            }
            var sky = new Texture3D(N, N, L, LightGrid.SkyFormat, TextureCreationFlags.None) { name = $"{name}_sky" };
            sky.SetPixelData(skyData, 0); sky.Apply(false, true);
            var dir = new Texture3D(N, N, L, LightGrid.DirFormat, TextureCreationFlags.None) { name = $"{name}_dir" };
            dir.SetPixelData(dirData, 0); dir.Apply(false, true);
            var land = new Texture2D(N, N, LightGrid.GroundFormat, TextureCreationFlags.None) { name = $"{name}_ground" };
            land.SetPixelData(ground.Select(Mathf.FloatToHalf).ToArray(), 0); land.Apply(false, true);
            foreach (var t in new Object[] { sky, dir, land, Roofs(name, o, ground) })
            {
                var path = $"{TileBuilder.Out}/{t.name}.asset";
                AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(t, path);
            }
            return streets > 0 ? street / streets : 1;
        }

        /// <summary>
        /// The map that reflections are traced through, 2 m a cell: roof height above ground, distance to the nearest building, style with tint, and wall angle.
        /// </summary>
        static Texture2D Roofs(string name, Vector3 o, float[] ground)
        {
            const int n = LightGrid.RoofCells, pad = 32, w = n + 2 * pad; const float cell = Tile.Size / n;
            var tall = new float[w * w]; var far = new float[w * w];
            using (var cmd = new NativeArray<RaycastCommand>(w * w, Allocator.TempJob))
            using (var hit = new NativeArray<RaycastHit>(w * w, Allocator.TempJob))
            {
                var c = cmd;
                for (var i = 0; i < c.Length; i++) c[i] = new RaycastCommand(o + new Vector3((i % w - pad + .5f) * cell, 600, (i / w - pad + .5f) * cell), Vector3.down, new QueryParameters(1), 700);
                RaycastCommand.ScheduleBatch(cmd, hit, 256, 1).Complete();
                for (var i = 0; i < c.Length; i++)
                {
                    int gx = Mathf.Clamp((int)((i % w - pad + .5f) * cell / Step), 0, N - 1), gy = Mathf.Clamp((int)((i / w - pad + .5f) * cell / Step), 0, N - 1);
                    var h = hit[i].normal != Vector3.zero ? hit[i].point.y - ground[gy * N + gx] : 0;
                    tall[i] = h > 1.5f ? h : 0; far[i] = h > 1.5f ? 0 : 1e3f;
                }
            }
            const float diag = 1.4142f;
            float At(int x, int y) => x < 0 || y < 0 || x >= w || y >= w ? 1e3f : far[y * w + x];
            for (var y = 0; y < w; y++) for (var x = 0; x < w; x++) far[y * w + x] = Mathf.Min(far[y * w + x], Mathf.Min(Mathf.Min(At(x - 1, y), At(x, y - 1)) + 1, Mathf.Min(At(x - 1, y - 1), At(x + 1, y - 1)) + diag));
            for (var y = w - 1; y >= 0; y--) for (var x = w - 1; x >= 0; x--) far[y * w + x] = Mathf.Min(far[y * w + x], Mathf.Min(Mathf.Min(At(x + 1, y), At(x, y + 1)) + 1, Mathf.Min(At(x + 1, y + 1), At(x - 1, y + 1)) + diag));
            var styles = File.ReadAllBytes($"../data/build/tiles/{name}.roofs"); var data = new byte[n * n * 4];
            for (var i = 0; i < n * n; i++)
            {
                var j = (i / n + pad) * w + i % n + pad;
                data[i * 4] = (byte)Mathf.Clamp(Mathf.CeilToInt(Mathf.Sqrt(tall[j] / 400) * 255), 0, 255);
                // Chamfer distances run up to 8% long, and both cells have a width.
                data[i * 4 + 1] = (byte)Mathf.Clamp((far[j] * .92f - 1) * cell * 4, 0, 255);
                data[i * 4 + 2] = (byte)(styles[i] << 4 | styles[n * n + i] >> 4);
                data[i * 4 + 3] = styles[2 * n * n + i];
            }
            var t = new Texture2D(n, n, LightGrid.RoofFormat, TextureCreationFlags.None) { name = $"{name}_roofs", filterMode = FilterMode.Point };
            t.SetPixelData(data, 0); t.Apply(false, true);
            return t;
        }

        /// <summary>Points inside buildings take the light of their nearest open neighbours, so walls never blend with black.</summary>
        static void Fill(bool[] solid, Vector3[] mean, Vector3[] first, float[] open)
        {
            const int cols = N * N;
            var done = solid.Select(s => !s).ToArray();
            for (var pass = 0; pass < N; pass++)
            {
                var next = (bool[])done.Clone(); var left = false;
                for (var p = 0; p < done.Length; p++)
                {
                    if (done[p]) continue;
                    int i = p % cols, x = i % N, y = i / N, n = 0; Vector3 m = default, f = default; float o = 0;
                    void Take(int q) { if (!done[q]) return; m += mean[q]; f += first[q]; o += open[q]; n++; }
                    if (x > 0) Take(p - 1); if (x < N - 1) Take(p + 1); if (y > 0) Take(p - N); if (y < N - 1) Take(p + N);
                    if (n == 0 && p + cols < done.Length) Take(p + cols);
                    if (n == 0) { left = true; continue; }
                    mean[p] = m / n; first[p] = f / n; open[p] = o / n; next[p] = true;
                }
                done = next;
                if (!left) break;
            }
        }

        static Vector3 V(Color c) => new(c.r, c.g, c.b);
        static float Lum(Vector3 c) => c.x * .3f + c.y * .5f + c.z * .2f;
        static sbyte S(float v) => (sbyte)Mathf.RoundToInt(Mathf.Clamp(v, -1, 1) * 127);

        /// <summary>Shared-exponent colour: nine bits a channel and five for the exponent.</summary>
        static uint Pack(Vector3 c)
        {
            float r = Mathf.Clamp(c.x, 0, 65408), g = Mathf.Clamp(c.y, 0, 65408), b = Mathf.Clamp(c.z, 0, 65408), m = Mathf.Max(r, g, b);
            if (m < 1e-6f) return 0;
            var e = Mathf.Max(-16, Mathf.FloorToInt(Mathf.Log(m, 2))) + 16;
            var d = Mathf.Pow(2, e - 24);
            if (Mathf.FloorToInt(m / d + .5f) == 512) { d *= 2; e++; }
            return (uint)Mathf.FloorToInt(r / d + .5f) | (uint)Mathf.FloorToInt(g / d + .5f) << 9 | (uint)Mathf.FloorToInt(b / d + .5f) << 18 | (uint)e << 27;
        }
    }
}
