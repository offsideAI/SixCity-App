using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SixCity.Editor
{
    /// <summary>Builds the scenes used for look checks: near tiles round a point, far tiles everywhere else.</summary>
    public static class CityScenes
    {
        public static void QA()
        {
            if (Town.Home) Make("QA_KingBay", 0, 1, 2); else Make("QA_Wharf", 0, -2, 2, new(4, -7), new(3, -5), new(7, -7), new(8, -8), new(5, -9), new(-12, -3), new(-19, -2), new(-3, -13), new(0, 0), new(1, 1), new(7, -6));
            Debug.Log("SCENES_OK");
        }

        /// <summary>Import, scenes and captures in one Editor session.</summary>
        public static void Look()
        {
            TileBuilder.Run();
            ProjectSetup.Look();
            QA();
            Capture.Run();
        }

        /// <summary>Materials, grading and captures over the tiles as they stand. With -night, after dark.</summary>
        public static void Relight()
        {
            ProjectSetup.Look();
            Materials.Build();
            PropBuilder.Build();
            QA();
            Capture.Run();
        }

        /// <summary>The tiles given by -tiles, then the captures given by -shots.</summary>
        public static void Block()
        {
            TileBuilder.Run();
            ProjectSetup.Look();
            QA();
            Capture.Run();
        }

        static readonly (string name, float x, float y, float z, float yaw)[] LandmarkList =
        {
            ("cn_tower", -518.6f, 4.5f, -309.7f, 17f), ("stadium", -682f, 4.5f, -432f, 17f),
            // Anchors and ground heights are printed by city.py (LANDMARK_REPORT).
            ("city_hall", -289f, 14.33f, 905f, 0f), ("union_columns", -6f, 4.38f, 8f, 0f),
            ("old_city_hall_clock", -108f, 13.56f, 774f, 0f), ("flatiron_cone", 498f, 3.78f, 352f, 0f),
        };

        [System.Serializable] public sealed class Spot { public string name; public float x, y, z, yaw; }
        [System.Serializable] sealed class Spots { public Spot[] list; }
        /// <summary>Later cities get their places from the pipeline, which reads them off the map.</summary>
        static Spot[] All() => Town.Home ? LandmarkList.Select(l => new Spot { name = l.name, x = l.x, y = l.y, z = l.z, yaw = l.yaw }).ToArray() : JsonUtility.FromJson<Spots>(File.ReadAllText(Town.Build + "/landmarks.json")).list;
        public static Spot Find(string name) => All().First(s => s.name == name);

        static void Tones()
        {
            Materials.Trim("lm_orange", "metal", 5f, new Color(1.7f, .27f, .12f), .3f);
            Materials.Trim("lm_steel", "metal", 5f, new Color(.95f, 1f, 1.03f), .4f, .1f);
            Materials.Trim("lm_metal", "metal", 4f, new Color(.62f, .64f, .66f), .5f, .5f);
            Materials.Trim("lm_ochre", "stone", 4f, new Color(1.75f, 1.2f, .78f), .25f);
            Materials.Trim("lm_rose", "stone", 4f, new Color(1.5f, .85f, .6f), .3f);
            Materials.Trim("lm_terracotta", "stone", 5f, new Color(1.5f, .78f, .46f), .25f);
            Materials.Trim("lm_rock", "stone", 9f, new Color(.42f, .4f, .33f), .15f);
            Materials.Get("lm_orange").SetColor("_Night", new Color(.17f, .055f, .035f)); Materials.Get("lm_steel").SetColor("_Night", new Color(.16f, .15f, .13f));
            foreach (var n in new[] { "lm_ochre", "lm_rose", "lm_terracotta" }) Materials.Get(n).SetColor("_Night", new Color(.2f, .14f, .09f));
            var lamp = Materials.Make("lm_lamp", "SixCity/Prop");
            lamp.SetColor("_BaseColor", new Color(.7f, .68f, .6f)); lamp.SetFloat("_Smoothness", .5f); lamp.SetColor("_Night", new Color(7f, 4.6f, 2.2f));
        }

        /// <summary>Hand-modelled landmarks are part of the scene, because they are visible from everywhere.</summary>
        public static void Landmarks()
        {
            Materials.Trim("lm_concrete", "stone", 6f, new Color(.9f, .88f, .83f), .3f);
            Materials.Trim("lm_white", "stone", 9f, new Color(1.45f, 1.45f, 1.43f), .5f);
            Materials.Trim("lm_stone", "stone", 4f, new Color(.95f, .9f, .8f), .3f);
            Materials.Trim("lm_dark", "metal", 3f, new Color(.16f, .17f, .18f), .5f, .4f);
            // Floodlit after dark.
            Materials.Get("lm_concrete").SetColor("_Night", new Color(.62f, .5f, .42f)); Materials.Get("lm_white").SetColor("_Night", new Color(.55f, .6f, .66f)); Materials.Get("lm_stone").SetColor("_Night", new Color(.75f, .54f, .34f));
            var glass = Materials.Make("lm_glass", "SixCity/Prop");
            glass.SetColor("_BaseColor", new Color(.03f, .04f, .045f)); glass.SetFloat("_Smoothness", .94f); glass.SetFloat("_Metallic", .1f); glass.SetFloat("_Coat", 1); glass.SetColor("_Night", new Color(.8f, .5f, .26f));
            var beacon = Materials.Make("lm_beacon", "Universal Render Pipeline/Lit");
            beacon.SetColor("_BaseColor", new Color(.5f, .03f, .02f)); beacon.EnableKeyword("_EMISSION"); beacon.SetColor("_EmissionColor", new Color(3f, .15f, .1f));
            Tones();
            var suburbs = AssetDatabase.LoadAssetAtPath<GameObject>(TileBuilder.Suburbs);
            if (suburbs) PrefabUtility.InstantiatePrefab(suburbs);
            var root = new GameObject("Landmarks").transform;
            foreach (var l in All())
            {
                var src = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/SixCity/Art/Landmarks/{l.name}.fbx");
                if (!src) { Debug.LogError($"[SixCity] no model {l.name}"); continue; }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(src, root);
                go.name = l.name;
                go.transform.SetPositionAndRotation(new Vector3(l.x, l.y, l.z), Quaternion.Euler(0, l.yaw, 0) * go.transform.rotation);
                foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
                {
                    r.sharedMaterials = r.sharedMaterials.Select(m => Materials.Get(m.name.Split('.')[0])).ToArray();
                    r.gameObject.AddComponent<MeshCollider>();
                }
            }
        }

        public static void Lake()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Plane);
            go.name = "Lake";
            Object.DestroyImmediate(go.GetComponent<Collider>());
            // The lake lies south of Toronto; the bay goes round San Francisco, under everything.
            go.transform.position = Town.Home ? new Vector3(0, .25f, -6000) : new Vector3(-1000, .25f, 0);
            go.transform.localScale = Town.Home ? new Vector3(2400, 1, 1300) : new Vector3(2400, 1, 2400);
            go.GetComponent<Renderer>().sharedMaterial = Materials.Get("water");
        }

        static void Make(string name, int cx, int cy, int radius, params Vector2Int[] also)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Lighting.CreateSunAndSky();
            Lake();
            Landmarks();
            foreach (var path in Directory.GetFiles(TileBuilder.Out, "*_far.prefab"))
            {
                var id = Path.GetFileNameWithoutExtension(path).Replace("_far", "");
                var p = id.Split('_').Select(int.Parse).ToArray();
                var near = Mathf.Max(Mathf.Abs(p[0] - cx), Mathf.Abs(p[1] - cy)) <= radius || also.Any(a => Mathf.Max(Mathf.Abs(p[0] - a.x), Mathf.Abs(p[1] - a.y)) <= 1);
                PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(near ? $"{TileBuilder.Out}/{id}.prefab" : path));
            }
            EditorSceneManager.SaveScene(scene, $"{Town.Generated}/{name}.unity");
        }
    }
}
