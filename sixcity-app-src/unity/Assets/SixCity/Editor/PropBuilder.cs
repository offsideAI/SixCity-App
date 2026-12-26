using System.Collections.Generic;
using System.IO;
using System.Linq;
using SixCity.World;
using UnityEditor;
using UnityEngine;

namespace SixCity.Editor
{
    /// <summary>Bakes the Blender props into plain meshes with our own materials, and lists them in the PropLibrary.</summary>
    public static class PropBuilder
    {
        const string Src = "Assets/SixCity/Art/Props", Out = "Assets/Generated/Props";
        public const string Library = "Assets/Generated/Props/Library.asset";

        static readonly Dictionary<string, float> Trees = new() { ["tree0"] = 12, ["tree1"] = 11, ["tree2"] = 12, ["tree3"] = 14, ["tree4"] = 13, ["tree5"] = 12, ["tree6"] = 14 };

        static void PropMaterials()
        {
            Lit("prop_dark", new Color(.045f, .05f, .05f), .45f, .3f);
            Lit("prop_steel", new Color(.5f, .51f, .52f), .5f, .8f);
            Lit("prop_grey", new Color(.3f, .32f, .33f), .4f);
            Lit("prop_black", new Color(.015f, .015f, .016f), .35f);
            Lit("prop_yellow", new Color(.75f, .5f, .04f), .45f);
            Lit("prop_plate", new Color(.75f, .77f, .8f), .5f);
            Lit("prop_tyre", new Color(.022f, .022f, .023f), .2f);
            Lit("prop_rim", new Color(.55f, .56f, .58f), .72f, .9f);
            Lit("prop_glass", new Color(.012f, .015f, .016f), .6f).SetFloat("_Coat", 1.3f);
            Materials.Make("contact", "SixCity/Contact");
            Lit("prop_flower", new Color(.62f, .1f, .16f), .2f);
            Lit("prop_leaf", new Color(.1f, .2f, .05f), .25f);
            Glow("prop_headlight", new Color(.8f, .82f, .85f), .1f, .9f);
            Glow("prop_lens", new Color(.8f, .8f, .75f), .1f, .6f); Materials.Get("prop_lens").SetColor("_Night", new Color(9f, 5.6f, 3f));
            Glow("prop_taillight", new Color(.35f, .01f, .01f), .25f, .85f); Materials.Get("prop_taillight").SetFloat("_Coat", 1);
            Glow("light_red", new Color(.9f, .05f, .03f), 3f, .5f);
            Glow("light_amber", new Color(.16f, .08f, .01f), 0, .5f);
            Glow("light_green", new Color(.01f, .12f, .05f), 0, .5f);
            var paint = Lit("paint_car", Color.white, .5f, .35f); // the shader picks each car's colour
            paint.SetFloat("_Coat", 1); paint.SetFloat("_Palette", 1);
            Lit("prop_lamp", new Color(.3f, .32f, .34f), .85f, .5f).SetFloat("_Coat", 1);
            Lit("tram_red", new Color(.55f, .03f, .03f), .8f);
            Lit("cable_red", new Color(.33f, .035f, .03f), .7f); Lit("cable_cream", new Color(.72f, .6f, .38f), .6f);
            Lit("boat_blue", new Color(.03f, .1f, .22f), .6f); Lit("sealion", new Color(.2f, .12f, .065f), .55f); Lit("sealion_dark", new Color(.07f, .05f, .035f), .65f);
            Lit("flower_pink", new Color(.5f, .25f, .33f), .1f); Lit("flower_blue", new Color(.3f, .32f, .47f), .2f); Lit("flower_white", new Color(.6f, .59f, .52f), .1f); Lit("palm_leaf", new Color(.1f, .16f, .045f), .35f);
            Lit("tram_white", new Color(.78f, .78f, .76f), .75f);
            Lit("skin", new Color(.5f, .32f, .23f), .35f);
            Lit("hair", new Color(.06f, .04f, .03f), .3f);
            Lit("cloth_a", new Color(.25f, .33f, .42f), .15f);
            Lit("cloth_b", new Color(.07f, .08f, .11f), .15f);
            Lit("shoe", new Color(.6f, .6f, .58f), .3f);
            Materials.Trim("prop_wood", "bark", .8f, new Color(1.1f, .8f, .5f), .3f);
            Materials.Trim("dock_wood", "bark", .8f, new Color(.95f, .9f, .82f), .2f);
            Materials.Trim("prop_concrete", "stone", 1.5f, new Color(.8f, .79f, .76f), .3f);
            Materials.Trim("bark", "bark", 1f, new Color(.8f, .77f, .72f), .2f);
            var l = Materials.Make("leaves", "SixCity/Foliage");
            l.SetTexture("_Map", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/SixCity/Art/Textures/leaves.png"));
            l.SetColor("_Color", new Color(.74f, .68f, .7f)); l.SetColor("_Trans", new Color(.5f, .58f, .22f));
        }

        static Material Lit(string name, Color c, float smooth, float metal = 0)
        {
            var m = Materials.Make(name, "SixCity/Prop");
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal); m.SetFloat("_Coat", 0); m.SetFloat("_Palette", 0);
            return m;
        }

        static void Glow(string name, Color c, float power, float smooth)
        {
            var m = Lit(name, c, smooth);
            if (power <= 0) return;
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.SetColor("_EmissionColor", c * power);
        }

        public static PropLibrary Build()
        {
            Directory.CreateDirectory(Out);
            PropMaterials();
            var lib = AssetDatabase.LoadAssetAtPath<PropLibrary>(Library);
            if (!lib) { lib = ScriptableObject.CreateInstance<PropLibrary>(); AssetDatabase.CreateAsset(lib, Library); }
            lib.kinds.Clear();
            foreach (var path in Directory.GetFiles(Src, "*.fbx").OrderBy(p => p))
            {
                var name = Path.GetFileNameWithoutExtension(path);
                var mi = (ModelImporter)AssetImporter.GetAtPath(path);
                if (mi.userData != "six1")
                {
                    mi.userData = "six1"; mi.isReadable = true; mi.importNormals = ModelImporterNormals.Import;
                    mi.importAnimation = false; mi.importCameras = mi.importLights = false; mi.SaveAndReimport();
                }
                if (name == "walker") continue; // built as a prefab with moving limbs
                var root = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var tree = Trees.ContainsKey(name);
                var reach = tree ? new[] { 45f, 130f, 650f } : name.StartsWith("car") ? new[] { 20f, 75f, 420f } : name.StartsWith("tram") || name.StartsWith("boat") ? new[] { 35f, 110f, 420f } : new[] { 25f, 70f, 230f };
                var lods = new List<PropLibrary.Lod>();
                foreach (var f in root.GetComponentsInChildren<MeshFilter>(true).OrderBy(f => f.name))
                {
                    var mesh = Bake(f, $"{name}_{lods.Count}");
                    var mats = f.GetComponent<MeshRenderer>().sharedMaterials.Select(m => Materials.Get(m.name.Split('.')[0])).ToArray();
                    if (mats.Any(m => !m)) Debug.LogError($"[SixCity] {name}: a material is missing");
                    lods.Add(new PropLibrary.Lod { mesh = mesh, materials = mats, distance = reach[Mathf.Min(lods.Count, 2)] });
                }
                var size = lods[0].mesh.bounds;
                Debug.Log($"PROP_REPORT {name} lods={lods.Count} tris={string.Join("/", lods.Select(l => l.mesh.triangles.Length / 3))} verts={lods[0].mesh.vertexCount} min={size.min} max={size.max}");
                lib.kinds.Add(new PropLibrary.Kind { name = name, lods = lods.ToArray(), byHeight = tree, height = tree ? Trees[name] : 1 });
                Object.DestroyImmediate(root);
            }
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            return lib;
        }

        static Mesh Bake(MeshFilter f, string name)
        {
            var src = f.sharedMesh;
            // CombineMeshes would store every vertex once per material, so the copy is moved into place by hand.
            var mesh = Object.Instantiate(src); mesh.name = name;
            var m = f.transform.localToWorldMatrix; var turn = m.inverse.transpose;
            mesh.vertices = src.vertices.Select(v => m.MultiplyPoint3x4(v)).ToArray();
            mesh.normals = src.normals.Select(v => turn.MultiplyVector(v).normalized).ToArray();
            if (m.determinant < 0) for (var i = 0; i < mesh.subMeshCount; i++) mesh.SetTriangles(mesh.GetTriangles(i).Reverse().ToArray(), i);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            MeshUtility.Optimize(mesh);
            var path = $"{Out}/{name}.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }
    }
}
