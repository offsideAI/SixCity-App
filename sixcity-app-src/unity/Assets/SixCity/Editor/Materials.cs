using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace SixCity.Editor
{
    /// <summary>All city materials, defined in one place. Rebuilt on every import.</summary>
    public static class Materials
    {
        public const string Dir = "Assets/SixCity/Art/Materials";
        const string Tex = "Assets/SixCity/Art/Textures";

        public static Material Get(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{Dir}/{name}.mat");

        [MenuItem("SixCity/Build Materials")]
        public static void Build()
        {
            Directory.CreateDirectory(Dir);
            Textures();
            Ground("asphalt", "asphalt", 5f, new Color(.62f, .62f, .64f), .55f, smooth: .55f, second: "asphalt_worn", mix: .8f);
            Get("asphalt").SetFloat("_Road", 1);
            Ground("trackbed", "sidewalk", 5f, new Color(.70f, .73f, .77f), .6f, smooth: .35f).SetFloat("_Bias", -2);
            Ground("sidewalk", "sidewalk", 4.2f, new Color(.98f, 1.04f, 1.1f), .4f, smooth: .5f);
            Ground("ground", "sidewalk", 6f, new Color(.84f, .88f, .92f), .5f, smooth: .5f);
            Ground("grass", "grass", 3.2f, new Color(.55f, .62f, .42f), .6f, smooth: .25f);
            Ground("deck", "stone", 6f, new Color(.72f, .72f, .7f), .5f, smooth: .3f);
            Ground("roof", "roof", 5f, new Color(.6f, .66f, .74f), .7f, smooth: .3f);
            Trim("curb", "stone", 2f, new Color(.86f, .85f, .82f), .3f);
            Trim("trim_stone", "stone", 3f, new Color(.92f, .9f, .85f), .35f);
            Trim("trim_metal", "metal", 2.5f, new Color(.42f, .43f, .45f), .45f, .55f);
            Trim("trim_dark", "metal", 2.5f, new Color(.05f, .05f, .052f), .45f, .2f);
            Trim("roof_shingle", "roof", 1.6f, new Color(.36f, .33f, .32f), .2f);
            Trim("roof_copper", "roof", 2.4f, new Color(.60f, .76f, .70f), .3f);
            Trim("rail", "stone", 2f, new Color(.42f, .47f, .55f), .95f, .85f);
            Trim("rail_gap", "asphalt", 2f, new Color(.08f, .08f, .08f), .1f);
            Trim("wire", "metal", 2f, new Color(.03f, .03f, .035f), .2f).SetFloat("_Cull", 0);
            var paint = Trim("paint", "asphalt", 1.2f, new Color(2.6f, 2.6f, 2.55f), .35f);
            paint.SetFloat("_VertexTint", 1); paint.SetFloat("_Bias", -6); paint.SetFloat("_Macro", .5f);
            foreach (var n in new[] { "sidewalk", "ground" }) Get(n).SetFloat("_Spill", 1);
            foreach (var n in new[] { "rail", "rail_gap" }) Get(n).SetFloat("_Bias", -4);

            Facade("glass", "granite", 2.4f, .34f, .45f, .5f, .5f, bay: 1.5f, floor: 3.9f, w: .97f, sill: 0, head: 0, depth: .05f, panes: 1, mullion: .035f,
                glass: new Color(.62f, .67f, .69f), reflect: .3f, spandrel: .24f, frame: new Color(.16f, .17f, .18f));
            Facade("condo", "stone", 3f, .8f, .95f, .82f, .35f, bay: 3.1f, floor: 3f, w: .84f, sill: .06f, head: .1f, depth: .1f, panes: 2, mullion: .045f,
                glass: new Color(.62f, .69f, .69f), reflect: .2f, spandrel: .1f, frame: new Color(.22f, .23f, .24f));
            Facade("slab", "stone", 3.2f, .7f, 1.0f, .93f, .3f, bay: 3.4f, floor: 3.2f, w: .62f, sill: .26f, head: .12f, depth: .22f, panes: 2, mullion: .05f,
                glass: new Color(.6f, .66f, .66f), reflect: .1f, spandrel: 0, frame: new Color(.5f, .5f, .5f));
            Facade("limestone", "stone", 2.6f, .86f, 1.12f, .92f, .35f, bay: 2.9f, floor: 3.8f, w: .5f, sill: .2f, head: .14f, depth: .34f, panes: 2, mullion: .05f,
                glass: new Color(.6f, .66f, .64f), reflect: .1f, spandrel: 0, frame: new Color(.12f, .11f, .1f), joints: .7f);
            Facade("sandstone", "stone", 2.6f, .74f, .98f, .58f, .3f, bay: 2.9f, floor: 3.8f, w: .5f, sill: .2f, head: .14f, depth: .36f, panes: 2, mullion: .05f,
                glass: new Color(.6f, .64f, .6f), reflect: .1f, spandrel: 0, frame: new Color(.1f, .08f, .07f), joints: .8f);
            Facade("brick", "brick", 1.6f, .7f, 1.05f, .95f, .3f, bay: 3f, floor: 3.7f, w: .52f, sill: .22f, head: .16f, depth: .28f, panes: 3, mullion: .045f,
                glass: new Color(.62f, .67f, .64f), reflect: .08f, spandrel: 0, frame: new Color(.13f, .14f, .13f));
            Facade("victorian", "brick_orange", 2.2f, .62f, 1.0f, .92f, .25f, bay: 2.6f, floor: 3.3f, w: .4f, sill: .24f, head: .16f, depth: .2f, panes: 1, mullion: .06f,
                glass: new Color(.62f, .67f, .64f), reflect: .08f, spandrel: 0, frame: new Color(.78f, .76f, .7f));

            // San Francisco: painted wooden houses and stucco flats, each in its own light colour.
            Facade("painted", "stone", 2.2f, 1.35f, 1.7f, .95f, .3f, bay: 2.3f, floor: 3.3f, w: .46f, sill: .2f, head: .14f, depth: .16f, panes: 1, mullion: .06f,
                glass: new Color(.62f, .67f, .64f), reflect: .1f, spandrel: 0, frame: new Color(.86f, .85f, .8f), hue: 1, boards: 1);
            Facade("stucco", "stone", 3f, 1.35f, 1.65f, .94f, .25f, bay: 3f, floor: 3.1f, w: .56f, sill: .22f, head: .14f, depth: .18f, panes: 2, mullion: .05f,
                glass: new Color(.6f, .66f, .64f), reflect: .1f, spandrel: 0, frame: new Color(.7f, .69f, .66f), hue: .85f);

            // Downtown towers, matched to photos of King and Bay.
            Facade("steel", "granite", 2.4f, .12f, .16f, .95f, .4f, bay: 1.52f, floor: 3.7f, w: .9f, sill: 0, head: 0, depth: .12f, panes: 1, mullion: .04f,
                glass: new Color(.46f, .43f, .39f), reflect: .16f, spandrel: .3f, frame: new Color(.022f, .022f, .023f), span: new Color(.022f, .022f, .023f, 1), vary: 0, blinds: .16f, lit: .3f);
            Facade("white", "stone", 3f, 1.35f, 1.5f, .98f, .35f, bay: 3f, floor: 3.9f, w: .7f, sill: .3f, head: .14f, depth: .16f, panes: 2, mullion: .04f,
                glass: new Color(.5f, .55f, .56f), reflect: .12f, spandrel: 0, frame: new Color(.1f, .1f, .1f), joints: .5f, vary: 0, blinds: .3f);
            Facade("band", "metal", 3f, .9f, 1.05f, 1f, .5f, bay: 3f, floor: 3.8f, w: .99f, sill: 0, head: 0, depth: .08f, panes: 2, mullion: .03f,
                glass: new Color(.42f, .47f, .49f), reflect: .14f, spandrel: .46f, frame: new Color(.45f, .46f, .47f), span: new Color(.5f, .51f, .52f, 1), vary: 0, blinds: .4f);
            Facade("granite", "granite", 2.2f, .62f, .74f, .72f, .5f, bay: 2.1f, floor: 3.8f, w: .62f, sill: .26f, head: .16f, depth: .14f, panes: 1, mullion: .04f,
                glass: new Color(.48f, .5f, .5f), reflect: .16f, spandrel: 0, frame: new Color(.06f, .05f, .05f), joints: .6f, vary: 0);
            Facade("pier", "stone", 2.6f, .92f, 1.12f, .88f, .3f, bay: 2.5f, floor: 3.7f, w: .5f, sill: 0, head: 0, depth: .42f, panes: 2, mullion: .05f,
                glass: new Color(.55f, .6f, .58f), reflect: .1f, spandrel: .46f, frame: new Color(.07f, .065f, .06f), joints: .5f, span: new Color(.2f, .185f, .16f, 1), blinds: .4f);

            var signs = Trim("signs", "stone", 1f, new Color(1f, 1f, 1f), .5f);
            signs.SetTexture("_Map", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Tex}/signs.png")); signs.SetTexture("_MapN", null); signs.SetTexture("_MapM", null); signs.SetFloat("_Macro", 0); signs.SetFloat("_Smooth", 0); signs.SetColor("_Night", new Color(1.5f, 1.4f, 1.2f));
            Make("guide", "SixCity/Guide");

            var g = Make("balcony_glass", "Universal Render Pipeline/Lit");
            Transparent(g, new Color(.55f, .68f, .7f, .32f), .95f);
            var water = Make("water", "SixCity/Water");
            EditorUtility.SetDirty(water);
            var pond = Make("pond", "SixCity/Water");
            pond.SetFloat("_Pond", 1); pond.SetColor("_Deep", new Color(.05f, .085f, .08f)); pond.SetColor("_Shallow", new Color(.08f, .13f, .115f));
            AssetDatabase.SaveAssets();
        }

        public static void Transparent(Material m, Color c, float smooth)
        {
            m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0); m.SetFloat("_ZWrite", 0); m.SetFloat("_Cull", 0);
            m.SetFloat("_SrcBlend", 5); m.SetFloat("_DstBlend", 10); m.SetFloat("_SrcBlendAlpha", 1); m.SetFloat("_DstBlendAlpha", 10);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = 3000; m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.doubleSidedGI = true;
            m.SetShaderPassEnabled("ShadowCaster", false); m.SetShaderPassEnabled("DepthOnly", false);
        }

        public static Material Make(string name, string shader)
        {
            var path = $"{Dir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, path); }
            m.shader = Shader.Find(shader);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Texture2D T(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Tex}/{n}.jpg");

        static Material Ground(string name, string tex, float scale, Color c, float macro, float smooth, string second = null, float mix = 0)
        {
            var m = Trim(name, tex, scale, c, smooth);
            m.SetFloat("_World", 1); m.SetFloat("_Macro", macro);
            if (second != null) { m.SetTexture("_Map2", T(second + "_d")); m.SetFloat("_Mix2", mix); }
            return m;
        }

        public static Material Trim(string name, string tex, float scale, Color c, float smooth, float metal = 0)
        {
            var m = Make(name, "SixCity/Surface");
            m.SetTexture("_Map", T(tex + "_d")); m.SetTexture("_MapN", T(tex + "_n")); m.SetTexture("_MapM", T(tex + "_m"));
            m.SetColor("_Color", tex == "stone" ? c * Cool : c); m.SetFloat("_Scale", scale); m.SetFloat("_Smooth", smooth); m.SetFloat("_Metal", metal);
            m.SetColor("_Night", Color.clear); m.SetFloat("_Spill", 0);
            m.SetFloat("_World", 0); m.SetFloat("_Macro", .25f); m.SetFloat("_Mix2", 0);
            return m;
        }

        static readonly Color Cool = new(.93f, 1f, 1.13f);

        static void Facade(string name, string tex, float scale, float a, float b, float warm, float smooth, float bay, float floor, float w, float sill, float head, float depth,
            float panes, float mullion, Color glass, float reflect, float spandrel, Color frame, float joints = 0, Color span = default, float vary = 1, float blinds = .35f, float lit = .2f, float hue = 0, float boards = 0)
        {
            var m = Make("facade_" + name, "SixCity/Facade");
            m.SetTexture("_Wall", T(tex + "_d")); m.SetTexture("_WallN", T(tex + "_n")); m.SetTexture("_WallM", T(tex + "_m"));
            m.SetFloat("_WallScale", scale);
            var cool = tex == "stone" ? Cool : Color.white;
            m.SetColor("_TintA", new Color(a, a * Mathf.Lerp(warm, 1, .5f), a * warm) * cool); m.SetColor("_TintB", new Color(b, b * Mathf.Lerp(warm, 1, .7f), b * Mathf.Lerp(warm, 1, .4f)) * cool);
            m.SetFloat("_WallSmooth", smooth); m.SetFloat("_Bay", bay); m.SetFloat("_Floor", floor); m.SetFloat("_WinW", w); m.SetFloat("_Sill", sill); m.SetFloat("_Head", head);
            m.SetFloat("_Depth", depth); m.SetFloat("_Panes", panes); m.SetFloat("_Mullion", mullion); m.SetColor("_Glass", glass); m.SetFloat("_Reflect", reflect);
            m.SetFloat("_Spandrel", spandrel); m.SetColor("_Frame", frame); m.SetFloat("_Joints", joints);
            m.SetColor("_Span", span); m.SetFloat("_Vary", vary); m.SetFloat("_Blinds", blinds); m.SetFloat("_Lit", lit); m.SetFloat("_Hue", hue); m.SetFloat("_Boards", boards);
        }

        static void Textures()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture", new[] { Tex, "Assets/Generated/Map", Town.Generated + "/Map" }.Distinct().Where(AssetDatabase.IsValidFolder).ToArray()))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is not TextureImporter ti) continue;
                var file = Path.GetFileNameWithoutExtension(path);
                bool n = file.EndsWith("_n"), data = file.EndsWith("_m"), sky = file == "sky";
                var type = n ? TextureImporterType.NormalMap : TextureImporterType.Default;
                if (ti.userData == "six3") continue;
                ti.userData = "six3";
                ti.textureType = type;
                ti.sRGBTexture = !n && !data && !sky;
                ti.anisoLevel = 8;
                ti.streamingMipmaps = true;
                ti.wrapMode = TextureWrapMode.Repeat;
                if (sky) { ti.maxTextureSize = 4096; ti.mipmapEnabled = false; ti.wrapModeV = TextureWrapMode.Clamp; ti.streamingMipmaps = false; }
                if (file == "map") { ti.maxTextureSize = 4096; ti.mipmapEnabled = true; ti.streamingMipmaps = false; ti.npotScale = TextureImporterNPOTScale.None; ti.wrapMode = TextureWrapMode.Clamp; }
                if (file == "leaves") { ti.mipMapsPreserveCoverage = true; ti.alphaTestReferenceValue = .4f; ti.wrapMode = TextureWrapMode.Clamp; }
                foreach (var p in new[] { "iPhone", "tvOS", "VisionOS" })
                    ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = p, overridden = true, maxTextureSize = sky || file == "map" ? 4096 : 2048, format = sky ? TextureImporterFormat.ASTC_HDR_6x6 : n ? TextureImporterFormat.ASTC_5x5 : TextureImporterFormat.ASTC_6x6 });
                ti.SaveAndReimport();
            }
        }
    }
}
