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
        public const GraphicsFormat SkyFormat = GraphicsFormat.E5B9G9R9_UFloatPack32, DirFormat = GraphicsFormat.R8G8B8A8_SNorm, GroundFormat = GraphicsFormat.R16_SFloat, RoofFormat = GraphicsFormat.R8G8B8A8_UNorm;
        /// <summary>2 m cells across a tile in the map that reflections are traced through.</summary>
        public const int RoofCells = 125;

        static Texture3D sky, dir;
        static Texture2D ground, owner, roofs;

        // Average wall colour by building style, in the order of FLOOR in tile.py. Zero is a modelled landmark.
        static readonly Vector4[] palette =
        {
            new(.62f, .6f, .57f, .2f), new(.16f, .19f, .22f, .9f), new(.42f, .41f, .38f, .4f), new(.33f, .17f, .115f, .3f), new(.38f, .19f, .11f, .25f), new(.5f, .47f, .42f, .3f),
            new(.38f, .4f, .4f, .7f), new(.035f, .036f, .04f, .85f), new(.72f, .72f, .7f, .4f), new(.45f, .46f, .47f, .55f), new(.3f, .18f, .15f, .4f), new(.47f, .44f, .39f, .4f), new(.44f, .31f, .21f, .3f),
            new(.6f, .56f, .49f, .3f), new(.6f, .57f, .51f, .3f), new(.5f, .5f, .5f, .3f),
        };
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
            const int m = RoofCells * Span;
            roofs = new Texture2D(m, m, RoofFormat, TextureCreationFlags.None) { filterMode = FilterMode.Point, hideFlags = HideFlags.HideAndDontSave };
            roofs.Apply(false, true);
            Shader.SetGlobalTexture("_SixRoofs", roofs); Shader.SetGlobalVectorArray("_SixPalette", palette);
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
            if (t.roofs) Graphics.CopyTexture(t.roofs, 0, 0, 0, 0, RoofCells, RoofCells, roofs, 0, 0, Slot(t.x) * RoofCells, Slot(t.y) * RoofCells);
            Own(t.x, t.y, new Vector2(t.x, t.y));
        }

        public static void Remove(Tile t)
        {
            if (owner && owners[Slot(t.y) * Span + Slot(t.x)] == new Vector2(t.x, t.y)) Own(t.x, t.y, Vector2.one * 1e6f);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { sky = dir = null; ground = owner = roofs = null; Shader.SetGlobalFloat("_SixLightOn", 0); }
    }
}
