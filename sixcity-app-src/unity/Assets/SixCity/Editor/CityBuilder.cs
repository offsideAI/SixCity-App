using System.Collections.Generic;
using System.IO;
using System.Linq;
using SixCity.Audio;
using SixCity.Core;
using SixCity.Places;
using SixCity.Platform;
using SixCity.Story;
using SixCity.Street;
using SixCity.UI;
using SixCity.Vehicle;
using SixCity.World;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace SixCity.Editor
{
    /// <summary>Builds the Boot and City scenes and packs the tiles as addressable content.</summary>
    public static class CityBuilder
    {
        static string CityPath => Town.Generated + "/City.unity";
        const string BootPath = ProjectSetup.Scenes + "/Boot.unity";

        /// <summary>Everything after the tiles: scenes and content groups.</summary>
        public static void Run()
        {
            Materials.Build();
            City();
            Boot();
            Groups();
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(BootPath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("CITY_OK");
        }

        /// <summary>Everything, then the fixed-camera captures, in one Editor session.</summary>
        public static void AllAndLook() { ProjectSetup.Look(); Everything(); }

        static void Everything()
        {
            All();
            CityScenes.QA();
            Capture.Run();
        }

        public static void All() { TileBuilder.Run(); Run(); }

        static T Asset<T>(string path) where T : Object
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!a) Debug.LogError($"[SixCity] missing {path}");
            return a;
        }

        static void BootObject()
        {
            var b = new GameObject("Boot").AddComponent<Boot>();
            b.high = Asset<QualityTier>($"{ProjectSetup.Settings}/High_Tier.asset");
            b.standard = Asset<QualityTier>($"{ProjectSetup.Settings}/Standard_Tier.asset");
            b.tv = Asset<QualityTier>($"{ProjectSetup.Settings}/TV_Tier.asset");
            b.vision = Asset<QualityTier>($"{ProjectSetup.Settings}/Vision_Tier.asset");
        }

        static void Boot()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            BootObject();
            var cam = new GameObject("Camera", typeof(Camera)).GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.055f, .05f, .043f); cam.cullingMask = 0;
            new GameObject("Loader").AddComponent<Loader>();
            new GameObject("Input").AddComponent<InputReader>().landing = true;
            var ui = new GameObject("Landing", typeof(UIDocument), typeof(Landing));
            ui.GetComponent<UIDocument>().panelSettings = PanelAsset();
            var l = ui.GetComponent<Landing>();
            l.style = Asset<StyleSheet>("Assets/SixCity/UI/Landing.uss"); l.display = Asset<Font>("Assets/SixCity/UI/Fonts/Fraunces-SemiBold.ttf"); l.text = Asset<Font>("Assets/SixCity/UI/Fonts/HankenGrotesk-Medium.ttf"); l.bold = Asset<Font>("Assets/SixCity/UI/Fonts/HankenGrotesk-Bold.ttf");
            const string art = "Assets/SixCity/UI/Adventures/";
            l.pictures = new[]
            {
                new Landing.Pictures { city = Core.City.Toronto, day = Asset<Texture2D>(art + "day.jpg"), night = Asset<Texture2D>(art + "night.jpg") },
                new Landing.Pictures { city = Core.City.SanFrancisco, day = AssetDatabase.LoadAssetAtPath<Texture2D>(art + "sanfrancisco-day.jpg"), night = AssetDatabase.LoadAssetAtPath<Texture2D>(art + "sanfrancisco-night.jpg") },
            }.Where(p => Town.Built(p.city)).ToArray();
            EditorSceneManager.SaveScene(scene, BootPath);
        }

        static void City()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            BootObject();
            Lighting.CreateSunAndSky();
            CityScenes.Lake();
            CityScenes.Landmarks();

            var cart = CartObject();
            var cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener), typeof(UniversalAdditionalCameraData), typeof(CameraRig)) { tag = "MainCamera" };
            cam.GetComponent<Camera>().farClipPlane = 11000;
            var extra = cam.GetComponent<UniversalAdditionalCameraData>();
            extra.renderPostProcessing = true;
            extra.antialiasing = AntialiasingMode.TemporalAntiAliasing;

            var streamer = new GameObject("Streamer").AddComponent<Streamer>();
            streamer.target = cart.transform; streamer.prefix = Town.City.Prefix();
            var far = new GameObject("Far").transform;
            var list = new List<GameObject>(); var keys = new List<Vector2Int>();
            foreach (var path in Directory.GetFiles(TileBuilder.Out, "*_far.prefab").OrderBy(p => p))
            {
                var id = Path.GetFileNameWithoutExtension(path).Replace("_far", "").Split('_').Select(int.Parse).ToArray();
                list.Add((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), far));
                keys.Add(new Vector2Int(id[0], id[1]));
            }
            streamer.far = list.ToArray(); streamer.farKeys = keys.ToArray();

            var kiosk = (GameObject)PrefabUtility.InstantiatePrefab(Asset<GameObject>("Assets/SixCity/Art/Hero/kiosk.fbx"));
            kiosk.name = "Kiosk"; Repaint(kiosk);
            foreach (var f in kiosk.GetComponentsInChildren<MeshFilter>()) f.gameObject.AddComponent<MeshCollider>();
            var holder = new GameObject("Rental"); kiosk.transform.SetParent(holder.transform, true); holder.SetActive(false);

            var game = new GameObject("Game");
            var director = game.AddComponent<Director>();
            director.map = Asset<TextAsset>(Town.Generated + "/Map/map.bytes");
            director.kiosk = holder.transform;
            director.city = Town.City;
            if (!Town.Home) { var g = CityScenes.Find("golden_gate"); director.bridge = new Vector3(g.x, g.y, g.z); director.bridgeYaw = g.yaw; }
            game.AddComponent<Passport>();
            game.AddComponent<InputReader>();
            game.AddComponent<ScriptedRun>();
            new GameObject("Audio").AddComponent<AudioDirector>().bay = !Town.Home;
            People();
            Tram();
            Interface();
            EditorSceneManager.SaveScene(scene, CityPath);
        }

        static void Repaint(GameObject go)
        {
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
                r.sharedMaterials = r.sharedMaterials.Select(m => { var n = Materials.Get(m.name.Split('.')[0]); if (!n) Debug.LogError($"[SixCity] no material {m.name}"); return n; }).ToArray();
        }

        static Material Lit(string name, Color c, float smooth, float metal = 0)
        {
            var m = Materials.Make(name, "SixCity/Prop");
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
            return m;
        }

        static Material Night(string name, Color c, Color glow) { var m = Lit(name, c, .85f); m.SetColor("_Night", glow); return m; }

        static Cart CartObject()
        {
            Lit("cart_paint", new Color(.16f, .3f, .24f), .86f); Lit("cart_roof", new Color(.86f, .83f, .76f), .6f); Lit("cart_seat", new Color(.6f, .47f, .32f), .38f);
            Lit("cart_floor", new Color(.05f, .05f, .05f), .4f); Lit("cart_mat", new Color(.09f, .09f, .09f), .1f); Lit("cart_tag", new Color(.92f, .87f, .74f), .15f); Lit("kiosk_sign", new Color(.88f, .39f, .23f), .4f);
            var screen = Lit("cart_screen", new Color(.02f, .03f, .03f), .9f); screen.EnableKeyword("_EMISSION"); screen.SetColor("_EmissionColor", new Color(.25f, .32f, .28f));
            Materials.Transparent(Materials.Make("cart_glass", "Universal Render Pipeline/Lit"), new Color(.8f, .88f, .86f, .1f), .96f);

            var go = new GameObject("Cart", typeof(Rigidbody), typeof(BoxCollider), typeof(Cart)) { layer = 2 };
            var body = go.GetComponent<Rigidbody>(); body.mass = 450; body.linearDamping = .02f;
            var box = go.GetComponent<BoxCollider>(); box.center = new Vector3(0, 1.17f, 0); box.size = new Vector3(1.2f, 1.5f, 2.35f);
            const string slip = "Assets/Generated/Props/Slip.asset";
            var pm = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(slip);
            if (!pm) AssetDatabase.CreateAsset(pm = new PhysicsMaterial("Slip"), slip);
            pm.dynamicFriction = pm.staticFriction = 0; pm.bounciness = 0; pm.frictionCombine = PhysicsMaterialCombine.Minimum;
            box.sharedMaterial = pm;

            var model = (GameObject)PrefabUtility.InstantiatePrefab(Asset<GameObject>("Assets/SixCity/Art/Hero/cart.fbx"), go.transform);
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            model.name = "Model"; Repaint(model);
            Transform Part(string n) { var t = model.GetComponentsInChildren<Transform>().FirstOrDefault(x => x.name == n); if (!t) Debug.LogError($"[SixCity] cart has no {n}"); return t; }
            var v = model.AddComponent<CartVisual>();
            v.wheels = new[] { "wheel_FL", "wheel_FR", "wheel_RL", "wheel_RR" }.Select(Part).ToArray();
            v.arms = Enumerable.Range(0, 4).Select(i => Part($"arm_{i}")).ToArray();
            v.fans = Enumerable.Range(0, 4).Select(i => Part($"fan_{i}")).ToArray();
            for (var i = 0; i < 4; i++) v.fans[i].SetParent(v.arms[i], true);
            v.steering = Part("steering");
            Debug.Log($"[SixCity] cart FL={v.wheels[0].localPosition} rot={v.wheels[0].localEulerAngles} arm0={v.arms[0].localPosition} steering={v.steering.localPosition}");

            // Two headlights in one wide beam, used after dark.
            var beam = new GameObject("Headlights", typeof(Light)).GetComponent<Light>();
            beam.transform.SetParent(go.transform, false); beam.transform.SetLocalPositionAndRotation(new Vector3(0, .95f, 1.25f), Quaternion.Euler(9, 0, 0));
            beam.type = LightType.Spot; beam.range = 42; beam.spotAngle = 78; beam.innerSpotAngle = 26; beam.color = new Color(1f, .9f, .74f); beam.intensity = 130; beam.shadows = LightShadows.None; beam.enabled = false;
            v.headlights = beam;
            foreach (var x in model.GetComponentsInChildren<MeshRenderer>(true))
                x.sharedMaterials = x.sharedMaterials.Select(m => m.name switch
                {
                    "prop_headlight" => Night("cart_headlight", new Color(.8f, .82f, .85f), new Color(7, 6.2f, 5)), "prop_lens" => Night("cart_headlight", new Color(.8f, .82f, .85f), new Color(7, 6.2f, 5)),
                    "prop_taillight" => Night("cart_taillight", new Color(.35f, .01f, .01f), new Color(2.6f, .06f, .04f)), _ => m
                }).ToArray();
            Debug.Log("[SixCity] cart materials " + string.Join(",", model.GetComponentsInChildren<MeshRenderer>(true).SelectMany(x => x.sharedMaterials).Select(m => m.name).Distinct()));
            return go.GetComponent<Cart>();
        }

        static void People()
        {
            Color[] tops = { new(.25f, .33f, .42f), new(.62f, .6f, .55f), new(.35f, .1f, .09f), new(.09f, .1f, .12f), new(.5f, .42f, .2f), new(.2f, .28f, .2f) }, legs = { new(.05f, .06f, .1f), new(.32f, .28f, .22f), new(.03f, .03f, .035f), new(.12f, .16f, .24f) },
                skins = { new(.55f, .36f, .27f), new(.33f, .19f, .12f), new(.14f, .075f, .045f), new(.44f, .28f, .18f) }, hairs = { new(.02f, .016f, .013f), new(.1f, .055f, .03f), new(.28f, .18f, .09f), new(.25f, .24f, .23f) };
            var src = (GameObject)PrefabUtility.InstantiatePrefab(Asset<GameObject>("Assets/SixCity/Art/Props/walker.fbx"));
            PrefabUtility.UnpackPrefabInstance(src, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            src.name = "Walker"; Repaint(src);
            Transform P(string n) => src.GetComponentsInChildren<Transform>().First(t => t.name == n);
            var w = src.AddComponent<Walker>();
            w.thighL = P("thighL"); w.thighR = P("thighR"); w.shinL = P("shinL"); w.shinR = P("shinR"); w.armL = P("armL"); w.armR = P("armR"); w.foreL = P("foreL"); w.foreR = P("foreR"); w.head = P("head");
            var hips = new GameObject("Hips").transform; hips.SetParent(src.transform, false);
            foreach (var t in new[] { P("torso"), w.thighL, w.thighR, w.armL, w.armR, w.head }) t.SetParent(hips, true);
            w.shinL.SetParent(w.thighL, true); w.shinR.SetParent(w.thighR, true); w.foreL.SetParent(w.armL, true); w.foreR.SetParent(w.armR, true);
            w.body = hips;
            src.SetActive(false);
            var all = new GameObject("Walkers").AddComponent<Walkers>();
            src.transform.SetParent(all.transform, false);
            all.prefab = w;
            Material[] Set(string n, Color[] c, float s) => c.Select((k, i) => Lit($"{n}_{i}", k, s)).ToArray();
            all.tops = Set("top", tops, .12f); all.trousers = Set("legs", legs, .15f); all.skins = Set("skin", skins, .4f); all.hairs = Set("hair", hairs, .35f);
        }

        /// <summary>Streetcar windows, lit from inside after dark.</summary>
        static Material Cabin() { var m = Night("tram_glass", new Color(.012f, .015f, .016f), new Color(1.5f, 1.25f, .92f)); m.SetFloat("_Coat", 1.3f); return m; }

        static void Tram()
        {
            var lib = Asset<PropLibrary>(PropBuilder.Library);
            var tram = new GameObject("Streetcar").AddComponent<Streetcar>();
            if (!Town.Home) { tram.cruise = 4.6f; tram.stopSpacing = 230; tram.dwell = 7; tram.from = 60; }
            tram.sections = Enumerable.Range(0, Town.Home ? 5 : 1).Select(i =>
            {
                var lod = lib.Find(!Town.Home ? "tram_cable" : i is 0 or 4 ? "tram_front" : "tram_mid").lods[0];
                var go = new GameObject($"Section{i}", typeof(MeshFilter), typeof(MeshRenderer), typeof(Rigidbody), typeof(BoxCollider));
                go.transform.SetParent(tram.transform, false);
                go.GetComponent<MeshFilter>().sharedMesh = lod.mesh;
                go.GetComponent<MeshRenderer>().sharedMaterials = lod.materials.Select(m => m.name == "prop_glass" ? Cabin() : m).ToArray();
                var b = go.GetComponent<BoxCollider>(); b.center = new Vector3(0, 1.95f, 0); b.size = Town.Home ? new Vector3(2.54f, 3.2f, 6f) : new Vector3(2.4f, 3f, 8.2f);
                var rb = go.GetComponent<Rigidbody>(); rb.isKinematic = true; rb.interpolation = RigidbodyInterpolation.Interpolate;
                return rb;
            }).ToArray();
        }

        static PanelSettings PanelAsset()
        {
            const string path = ProjectSetup.Settings + "/Panel.asset";
            var ps = AssetDatabase.LoadAssetAtPath<PanelSettings>(path);
            if (!ps) AssetDatabase.CreateAsset(ps = ScriptableObject.CreateInstance<PanelSettings>(), path);
            ps.themeStyleSheet = Asset<ThemeStyleSheet>("Assets/SixCity/UI/Theme.tss");
            ps.scaleMode = PanelScaleMode.ScaleWithScreenSize; ps.referenceResolution = new Vector2Int(1600, 900); ps.match = .5f;
            EditorUtility.SetDirty(ps);
            return ps;
        }

        static void Interface()
        {
            var ps = PanelAsset();
            var ui = new GameObject("Hud", typeof(UIDocument), typeof(Hud));
            ui.GetComponent<UIDocument>().panelSettings = ps;
            var h = ui.GetComponent<Hud>();
            h.style = Asset<StyleSheet>("Assets/SixCity/UI/Hud.uss");
            h.display = Asset<Font>("Assets/SixCity/UI/Fonts/Fraunces-SemiBold.ttf"); h.text = Asset<Font>("Assets/SixCity/UI/Fonts/HankenGrotesk-Medium.ttf"); h.bold = Asset<Font>("Assets/SixCity/UI/Fonts/HankenGrotesk-Bold.ttf");
            h.mapPicture = Asset<Texture2D>(Town.Generated + "/Map/map.png");
        }

        /// <summary>One bundle per tile, one for each city's scene, and one for everything they share. Cities after the first go into a pack that is downloaded.</summary>
        static void Groups()
        {
            var s = AddressableAssetSettingsDefaultObject.GetSettings(true);
            AddressableAssetGroup Group(string name, BundledAssetGroupSchema.BundlePackingMode mode)
            {
                var g = s.FindGroup(name) ?? s.CreateGroup(name, false, false, false, null, typeof(BundledAssetGroupSchema), typeof(ContentUpdateGroupSchema));
                foreach (var e in g.entries.ToArray()) g.RemoveAssetEntry(e, false);
                var b = g.GetSchema<BundledAssetGroupSchema>();
                b.BundleMode = mode; b.Compression = BundledAssetGroupSchema.BundleCompressionMode.LZ4;
                b.IncludeGUIDInCatalog = b.IncludeLabelsInCatalog = false;
                return g;
            }
            void Put(AddressableAssetGroup g, string path, string address) => s.CreateOrMoveEntry(AssetDatabase.AssetPathToGUID(path), g, false, false).SetAddress(address, false);

            var was = Town.City;
            foreach (Core.City c in System.Enum.GetValues(typeof(Core.City)))
            {
                if (!Town.Built(c)) continue;
                Town.Go(c);
                var name = Town.Home ? "" : c.Id() + " ";
                var tiles = Group(name + "Tiles", BundledAssetGroupSchema.BundlePackingMode.PackSeparately);
                foreach (var p in Directory.GetFiles(TileBuilder.Out, "*.prefab").Where(p => !p.EndsWith("_far.prefab"))) Put(tiles, p, c.Prefix() + "tile/" + Path.GetFileNameWithoutExtension(p));
                var scene = Group(name + "City", BundledAssetGroupSchema.BundlePackingMode.PackSeparately);
                Put(scene, CityPath, c.Scene());
                if (!Town.Home) foreach (var g in new[] { tiles, scene }) Packs.Aside(s, g, c);
            }
            Town.Go(was);
            var shared = Group("Shared", BundledAssetGroupSchema.BundlePackingMode.PackTogether);
            foreach (var p in Directory.GetFiles(Materials.Dir, "*.mat")) Put(shared, p, "material/" + Path.GetFileNameWithoutExtension(p));
            Put(shared, PropBuilder.Library, "props");
            EditorUtility.SetDirty(s);
        }
    }
}
