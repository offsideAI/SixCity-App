using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace SixCity.World
{
    /// <summary>
    /// Baked sky light and one bounce of sun for the loaded tiles. Each tile brings a small grid, which is copied into
    /// one wrapped texture of 8 x 8 tiles that every city shader reads. The layout matches SixAmbient in SixCityCommon.hlsl.
    /// </summary>
    public static class LightGrid
    {
        public const int Cells = 50, Layers = 8, Span = 8;
        public const GraphicsFormat SkyFormat = GraphicsFormat.E5B9G9R9_UFloatPack32, DirFormat = GraphicsFormat.R8G8B8A8_SNorm, GroundFormat = GraphicsFormat.R16_SFloat;

        static Texture3D sky, dir;
        static Texture2D ground, owner;
        static readonly Vector2[] owners = new Vector2[Span * Span];

        /// <summary>Metres above the ground of a layer: close together near the street, far apart at the top.</summary>
        public static float Height(int layer) => 4 * (Mathf.Pow(2, .46f + layer / 7f * 4.61f) - 1);

        static int Slot(int v) => (v % Span + Span) % Span;

        static void Make()
        {
            if (sky) return;
            const int n = Cells * Span;
            sky = new Texture3D(n, n, Layers, SkyFormat, TextureCreationFlags.None) { wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Repeat, wrapModeW = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            dir = new Texture3D(n, n, Layers, DirFormat, TextureCreationFlags.None) { wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Repeat, wrapModeW = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            ground = new Texture2D(n, n, GroundFormat, TextureCreationFlags.None) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            owner = new Texture2D(Span, Span, GraphicsFormat.R32G32_SFloat, TextureCreationFlags.None) { filterMode = FilterMode.Point, hideFlags = HideFlags.HideAndDontSave };
            sky.Apply(false, true); dir.Apply(false, true); ground.Apply(false, true);
            for (var i = 0; i < owners.Length; i++) owners[i] = Vector2.one * 1e6f;
            Shader.SetGlobalTexture("_SixSky", sky); Shader.SetGlobalTexture("_SixDir", dir);
            Shader.SetGlobalTexture("_SixGround", ground); Shader.SetGlobalTexture("_SixOwner", owner);
            Shader.SetGlobalFloat("_SixLightOn", 1);
        }

        static void Own(int x, int y, Vector2 v)
        {
            owners[Slot(y) * Span + Slot(x)] = v;
            owner.SetPixelData(owners, 0);
            owner.Apply(false, false);
        }

        public static void Add(Tile t)
        {
            if (!t.sky || !t.dir || !t.ground) return;
            Make();
            int x = Slot(t.x) * Cells, y = Slot(t.y) * Cells;
            for (var z = 0; z < Layers; z++)
            {
                Graphics.CopyTexture(t.sky, z, 0, 0, 0, Cells, Cells, sky, z, 0, x, y);
                Graphics.CopyTexture(t.dir, z, 0, 0, 0, Cells, Cells, dir, z, 0, x, y);
            }
            Graphics.CopyTexture(t.ground, 0, 0, 0, 0, Cells, Cells, ground, 0, 0, x, y);
            Own(t.x, t.y, new Vector2(t.x, t.y));
        }

        public static void Remove(Tile t)
        {
            if (owner && owners[Slot(t.y) * Span + Slot(t.x)] == new Vector2(t.x, t.y)) Own(t.x, t.y, Vector2.one * 1e6f);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { sky = dir = null; ground = owner = null; Shader.SetGlobalFloat("_SixLightOn", 0); }
    }
}
