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
            Make("QA_KingBay", 0, 1, 2);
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
            var root = new GameObject("Landmarks").transform;
            foreach (var l in LandmarkList)
            {
                var src = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/SixCity/Art/Landmarks/{l.name}.fbx");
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
            go.transform.position = new Vector3(0, .25f, -6000);
            go.transform.localScale = new Vector3(2400, 1, 1300);
            go.GetComponent<Renderer>().sharedMaterial = Materials.Get("water");
        }

        static void Make(string name, int cx, int cy, int radius)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Lighting.CreateSunAndSky();
            Lake();
            Landmarks();
            foreach (var path in Directory.GetFiles(TileBuilder.Out, "*_far.prefab"))
            {
                var id = Path.GetFileNameWithoutExtension(path).Replace("_far", "");
                var p = id.Split('_').Select(int.Parse).ToArray();
                var near = Mathf.Max(Mathf.Abs(p[0] - cx), Mathf.Abs(p[1] - cy)) <= radius;
                PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(near ? $"{TileBuilder.Out}/{id}.prefab" : path));
            }
            EditorSceneManager.SaveScene(scene, $"Assets/Generated/{name}.unity");
        }
    }
}
