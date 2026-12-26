using System;
using SixCity.Core;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace SixCity.World
{
    /// <summary>
    /// Turns the city's one afternoon into a moonlit night. Buildings, roads, water and sky read these values in their shaders;
    /// lamp positions for the whole city come from lights.bytes, written by pipeline/sixcity/lights.py.
    /// </summary>
    [DefaultExecutionOrder(-950)]
    public sealed class TimeOfDay : MonoBehaviour
    {
        public Light sun;
        public Volume look;
        public VolumeProfile dayLook, nightLook;
        public TextAsset lights;
        public Material glow;

        /// <summary>Full moon in the south-southwest, over the lake.</summary>
        public static readonly Vector3 Moon = Quaternion.Euler(-23, 202, 0) * Vector3.forward;
        static readonly Color LinearFog = new Color(.040f, .034f, .036f).gamma; // the glow along the horizon
        const int Cell = 4;
        const float Snap = 31.75f / 127; // lamp positions are stored in steps of 25 cm

        static readonly int Night = Shader.PropertyToID("_SixNight");
        Texture2D lamps, land; Cubemap mirror;
        Mesh heads;

        public static TimeOfDay Current { get; private set; }
        public int LampCount { get; private set; }

        void Awake() { Current = this; Apply(Game.Night); }

        void OnDestroy()
        {
            Shader.SetGlobalFloat(Night, 0);
            foreach (var o in new UnityEngine.Object[] { lamps, land, heads, mirror }) if (o) { if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }
            if (Current == this) Current = null;
        }

        public void Apply(bool night)
        {
            Shader.SetGlobalFloat(Night, night ? 1 : 0);
            if (!night) return; // the scene is saved as day
            if (!lamps) Build();
            sun.transform.rotation = Quaternion.LookRotation(-Moon);
            sun.color = new Color(.70f, .82f, 1f); sun.intensity = .22f;
            Shader.SetGlobalVector("_SixMoon", new Vector4(Moon.x, Moon.y, Moon.z, 1));
            look.sharedProfile = nightLook;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom; RenderSettings.customReflectionTexture = mirror;
            RenderSettings.fogColor = LinearFog; RenderSettings.fogDensity = .00017f;
            RenderSettings.ambientMode = AmbientMode.Trilight; // for the few materials that are not ours
            RenderSettings.ambientSkyColor = new Color(.19f, .22f, .28f); RenderSettings.ambientEquatorColor = new Color(.21f, .19f, .17f); RenderSettings.ambientGroundColor = new Color(.2f, .16f, .12f);
        }

        /// <summary>A plain dark sky for the soft reflections in walls and roads.</summary>
        static Cubemap Dark()
        {
            const int n = 16;
            var c = new Cubemap(n, TextureFormat.RGBAHalf, true) { hideFlags = HideFlags.HideAndDontSave };
            for (var f = 0; f < 6; f++)
                for (var y = 0; y < n; y++)
                    for (var x = 0; x < n; x++)
                    {
                        float v = (y + .5f) / n * 2 - 1, u = (x + .5f) / n * 2 - 1;
                        var up = (CubemapFace)f == CubemapFace.PositiveY ? 1 / Mathf.Sqrt(1 + u * u + v * v) : (CubemapFace)f == CubemapFace.NegativeY ? -1 / Mathf.Sqrt(1 + u * u + v * v) : -v / Mathf.Sqrt(1 + u * u + v * v);
                        var glow = Mathf.Exp(-Mathf.Abs(up) * 6); var sky = Mathf.Clamp01(up);
                        c.SetPixel((CubemapFace)f, x, y, new Color(.014f + .05f * glow - .008f * sky, .018f + .03f * glow - .006f * sky, .026f + .018f * glow, 1));
                    }
            c.Apply(true, true);
            return c;
        }

        void Build()
        {
            mirror = Dark();
            var b = lights.bytes; var at = 4;
            if (b[0] != 'S' || b[3] != 'L') { Debug.LogError("[SixCity] lights.bytes is not readable"); return; }
            int I() { var v = BitConverter.ToInt32(b, at); at += 4; return v; }
            float F() { var v = BitConverter.ToSingle(b, at); at += 4; return v; }
            I(); float x0 = F(), z0 = F(), step = F(); int w = I(), h = I();
            land = new Texture2D(w, h, GraphicsFormat.R16_SFloat, TextureCreationFlags.None) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            var ground = new byte[w * h * 2]; Buffer.BlockCopy(b, at, ground, 0, ground.Length); at += ground.Length;
            land.SetPixelData(ground, 0); land.Apply(false, true);
            Shader.SetGlobalTexture("_SixLand", land); Shader.SetGlobalVector("_SixLandMap", new Vector4(x0, z0, 1 / (w * step), 1 / (h * step)));

            int n = LampCount = I(), signals = I(), beacons = I(), all = n + signals + beacons;
            var p = new Vector3[all]; for (var i = 0; i < all; i++) p[i] = new Vector3(F(), F(), F());

            // For each cell, the way to its two nearest lamps, so a surface is lit by two lamps at most, whichever thousands there are.
            int cw = Mathf.CeilToInt(w * step / Cell), ch = Mathf.CeilToInt(h * step / Cell);
            var near = new sbyte[cw * ch * 4]; var best = new Vector2[cw * ch];
            for (var i = 0; i < near.Length; i++) near[i] = -127;
            for (var i = 0; i < best.Length; i++) best[i] = new Vector2(900, 900);
            for (var i = 0; i < n; i++)
            {
                float lx = Mathf.Round((p[i].x - x0) / Snap) * Snap, lz = Mathf.Round((p[i].z - z0) / Snap) * Snap;
                int cx = (int)(lx / Cell), cy = (int)(lz / Cell);
                for (var y = Mathf.Max(cy - 7, 0); y <= Mathf.Min(cy + 7, ch - 1); y++)
                for (var x = Mathf.Max(cx - 7, 0); x <= Mathf.Min(cx + 7, cw - 1); x++)
                {
                    float dx = lx - (x + .5f) * Cell, dz = lz - (y + .5f) * Cell, d = dx * dx + dz * dz; var c = y * cw + x;
                    if (d >= best[c].y) continue;
                    sbyte sx = (sbyte)Mathf.RoundToInt(dx / Snap), sz = (sbyte)Mathf.RoundToInt(dz / Snap); var k = c * 4;
                    if (d < best[c].x) { best[c].y = best[c].x; near[k + 2] = near[k]; near[k + 3] = near[k + 1]; best[c].x = d; near[k] = sx; near[k + 1] = sz; }
                    else { best[c].y = d; near[k + 2] = sx; near[k + 3] = sz; }
                }
            }
            lamps = new Texture2D(cw, ch, GraphicsFormat.R8G8B8A8_SNorm, TextureCreationFlags.None) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            lamps.SetPixelData(near, 0); lamps.Apply(false, true);
            Shader.SetGlobalTexture("_SixLamps", lamps); Shader.SetGlobalVector("_SixLampMap", new Vector4(x0, z0, cw, ch));

            var v = new Vector3[all * 4]; var uv = new Vector2[all * 4]; var col = new Color32[all * 4]; var tri = new int[all * 6];
            for (var i = 0; i < all; i++)
            {
                // Alpha carries the size: metres over four.
                Color32 c = i < n ? new Color32(255, (byte)(150 + i * 37 % 34), (byte)(74 + i * 53 % 40), 46) : i < n + signals ? new Color32(255, 34, 18, 16) : new Color32(255, 26, 16, 110);
                for (var k = 0; k < 4; k++) { v[i * 4 + k] = p[i]; uv[i * 4 + k] = new Vector2(k is 1 or 2 ? 1 : -1, k > 1 ? 1 : -1); col[i * 4 + k] = c; }
                int t = i * 6, q = i * 4; tri[t] = q; tri[t + 1] = q + 2; tri[t + 2] = q + 1; tri[t + 3] = q; tri[t + 4] = q + 3; tri[t + 5] = q + 2;
            }
            heads = new Mesh { indexFormat = IndexFormat.UInt32, hideFlags = HideFlags.HideAndDontSave };
            heads.vertices = v; heads.uv = uv; heads.colors32 = col; heads.triangles = tri; heads.UploadMeshData(true);
            var go = new GameObject("Lights", typeof(MeshFilter), typeof(MeshRenderer)) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = heads;
            var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = glow; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Current = null; Shader.SetGlobalFloat(Night, 0); }
    }
}
