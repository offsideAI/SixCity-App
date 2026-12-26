using System.IO;
using SixCity.Core;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SixCity.Editor
{
    /// <summary>Creates every project-level asset from code, so the project can be rebuilt from an empty folder.</summary>
    public static class ProjectSetup
    {
        public const string Settings = "Assets/SixCity/Settings";
        public const string Scenes = "Assets/SixCity/Scenes";

        [MenuItem("SixCity/Set Up Project")]
        public static void Run()
        {
            Directory.CreateDirectory(Settings);
            Directory.CreateDirectory(Scenes);
            AssetDatabase.Refresh();
            Player();
            var high = Tier("High", 60, 2, 0.67f, 4, 4096, 24, 260);
            Tier("Standard", 30, 1, 0.60f, 2, 2048, 10, 170);
            // An Apple TV 4K has the chip of an iPhone 13 behind a far larger screen, so it draws fewer lines and enlarges them.
            var tv = Tier("TV", 30, 1, 0.67f, 2, 2048, 14, 200);
            tv.television = true; tv.maxHeight = 1440; EditorUtility.SetDirty(tv);
            Tier("Vision", 60, 1, 1f, 2, 2048, 12, 170);
            GraphicsSettings.defaultRenderPipeline = high.pipeline;
            QualityLevels("High", "Standard", "Vision", "TV");
            Icons();
            Look();
            AssetDatabase.SaveAssets();
            ToolchainScene();
            Debug.Log("SETUP_OK");
        }

        static void Player()
        {
            PlayerSettings.companyName = "OffsideAI";
            PlayerSettings.productName = "SixCity";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.insecureHttpOption = InsecureHttpOption.DevelopmentOnly; // for checks against a server on this Mac; downloads use https
            foreach (var t in new[] { NamedBuildTarget.iOS, NamedBuildTarget.tvOS, NamedBuildTarget.VisionOS, NamedBuildTarget.Standalone })
                PlayerSettings.SetApplicationIdentifier(t, "ai.offside.thesix");
            // The D-pads sit near the screen edge, so a system swipe needs a second try.
            PlayerSettings.iOS.deferSystemGesturesMode = UnityEngine.iOS.SystemGestureDeferMode.All;
            PlayerSettings.iOS.targetOSVersionString = "26.0";
            PlayerSettings.tvOS.targetOSVersionString = "26.0";
            PlayerSettings.VisionOS.targetOSVersionString = "26.0";
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            // The landing screen is upright; the city is played sideways. Loader turns the screen between them.
            PlayerSettings.allowedAutorotateToPortrait = true; PlayerSettings.iOS.requiresFullScreen = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            var so = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            so.FindProperty("activeInputHandler").intValue = 1;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>The Apple TV icon is two layers that drift apart as the remote moves. Pictures come from make tv-icons.</summary>
        static void Icons()
        {
            const string dir = "Assets/SixCity/Art/Icons/";
            foreach (var kind in PlayerSettings.GetSupportedIconKinds(NamedBuildTarget.tvOS))
            {
                var icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.tvOS, kind);
                foreach (var icon in icons)
                {
                    var wide = icon.width > icon.height * 2; Texture2D T(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>(dir + n + ".png");
                    Texture2D back = T(wide ? "tv_shelf" : "tv_back"), front = T("tv_front");
                    if (!back || !front) { Debug.LogWarning("[SixCity] Apple TV icon pictures are missing: run make tv-icons"); return; }
                    // Layers go from front to back.
                    icon.SetTextures(icon.maxLayerCount > 1 && !wide ? new[] { front, back } : new[] { back });
                }
                Debug.Log($"[SixCity] {kind}: {string.Join(" ", System.Linq.Enumerable.Select(icons, i => $"{i.width}x{i.height}/{i.minLayerCount}-{i.maxLayerCount}"))}");
                PlayerSettings.SetPlatformIcons(NamedBuildTarget.tvOS, kind, icons);
            }
        }

        static QualityTier Tier(string name, int fps, int near, float scale, int cascades, int shadowRes, int walkers, float modules)
        {
            var rendererPath = $"{Settings}/{name}_Renderer.asset";
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
            if (!data)
            {
                data = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(data, rendererPath);
                ResourceReloader.ReloadAllNullIn(data, "Packages/com.unity.render-pipelines.universal");
            }
            data.renderingMode = RenderingMode.ForwardPlus;
            // Without this, URP silently skips tone mapping, grading, bloom, temporal anti-aliasing and upscaling.
            data.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
            if (!data.postProcessData) Debug.LogError("[SixCity] post-processing data not found");
            if (name != "Vision" && !data.TryGetRendererFeature<ScreenSpaceAmbientOcclusion>(out _))
            {
                var ao = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>();
                ao.name = "SSAO";
                AssetDatabase.AddObjectToAsset(ao, data);
                data.rendererFeatures.Add(ao);
                data.SetDirty();
            }
            EditorUtility.SetDirty(data);

            var pipePath = $"{Settings}/{name}_URP.asset";
            var pipe = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pipePath);
            if (!pipe)
            {
                pipe = UniversalRenderPipelineAsset.Create(data);
                AssetDatabase.CreateAsset(pipe, pipePath);
            }
            pipe.renderScale = scale;
            pipe.supportsHDR = name != "Vision";
            pipe.msaaSampleCount = name == "Vision" ? 4 : 1;
            pipe.shadowDistance = name == "High" ? 320 : 180;
            pipe.shadowCascadeCount = cascades;
            pipe.mainLightShadowmapResolution = shadowRes;
            pipe.supportsCameraDepthTexture = name != "Vision";
            pipe.supportsCameraOpaqueTexture = false;
            var so = new SerializedObject(pipe);
            Set(so, "m_SoftShadowsSupported", p => p.boolValue = true);
            Set(so, "m_ReflectionProbeBlending", p => p.boolValue = true);
            Set(so, "m_ReflectionProbeBoxProjection", p => p.boolValue = true);
            Set(so, "m_UpscalingFilter", p => p.enumValueIndex = System.Array.IndexOf(p.enumNames, "STP") is var i && i >= 0 && name != "Vision" ? i : 0);
            so.ApplyModifiedPropertiesWithoutUndo();
            pipe.volumeProfile = name == "Vision" ? null : Motion();

            var tierPath = $"{Settings}/{name}_Tier.asset";
            var tier = AssetDatabase.LoadAssetAtPath<QualityTier>(tierPath);
            if (!tier)
            {
                tier = ScriptableObject.CreateInstance<QualityTier>();
                AssetDatabase.CreateAsset(tier, tierPath);
            }
            tier.pipeline = pipe;
            tier.targetFps = fps;
            tier.nearRadius = near;
            tier.walkers = walkers;
            tier.moduleDistance = modules;
            tier.raySteps = name == "High" ? 40 : name == "Standard" ? 20 : 14;
            tier.cinematicCamera = name != "Vision";
            EditorUtility.SetDirty(tier);
            return tier;
        }

        /// <summary>Mild motion blur, given only to the tiers that want it.</summary>
        static VolumeProfile Motion()
        {
            var path = $"{Settings}/Motion.asset";
            var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (!p) { p = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(p, path); }
            if (!p.TryGet<MotionBlur>(out var blur)) { blur = p.Add<MotionBlur>(true); blur.name = nameof(MotionBlur); AssetDatabase.AddObjectToAsset(blur, p); }
            blur.mode.Override(MotionBlurMode.CameraOnly); blur.quality.Override(MotionBlurQuality.Low); blur.intensity.Override(.12f); blur.clamp.Override(.025f);
            EditorUtility.SetDirty(p); EditorUtility.SetDirty(blur);
            return p;
        }

        static void Set(SerializedObject so, string name, System.Action<SerializedProperty> set)
        {
            var p = so.FindProperty(name);
            if (p != null) set(p);
            else Debug.LogWarning($"No property {name} on {so.targetObject.name}");
        }

        static void QualityLevels(params string[] names)
        {
            var so = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);
            var levels = so.FindProperty("m_QualitySettings");
            levels.arraySize = names.Length;
            for (var i = 0; i < names.Length; i++)
            {
                var l = levels.GetArrayElementAtIndex(i);
                l.FindPropertyRelative("name").stringValue = names[i];
                l.FindPropertyRelative("customRenderPipeline").objectReferenceValue =
                    AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>($"{Settings}/{names[i]}_URP.asset");
                l.FindPropertyRelative("lodBias").floatValue = 1.5f;
                l.FindPropertyRelative("anisotropicTextures").intValue = 2;
            }
            so.FindProperty("m_CurrentQuality").intValue = 0;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>One shared post-processing profile and one physically based sky.</summary>
        public static void Look() { Grade("Look", false); Grade("NightLook", true); }

        static void Grade(string name, bool night)
        {
            var path = $"{Settings}/{name}.asset";
            AssetDatabase.DeleteAsset(path);
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(p, path);
            T Add<T>() where T : VolumeComponent
            {
                var c = p.Add<T>(true);
                c.name = typeof(T).Name;
                AssetDatabase.AddObjectToAsset(c, p);
                return c;
            }
            var film = Capture.Arg("-tone") == "neutral" ? TonemappingMode.Neutral : TonemappingMode.AgX;
            Add<Tonemapping>().mode.Override(film);
            var bloom = Add<Bloom>();
            bloom.threshold.Override(night ? .95f : 1.1f); bloom.intensity.Override(night ? .5f : 0.18f); bloom.scatter.Override(night ? .68f : 0.6f);
            var grade = Add<ColorAdjustments>();
            grade.postExposure.Override(night ? 1.25f : film == TonemappingMode.AgX ? .98f : .75f); grade.contrast.Override(14f); grade.saturation.Override(night ? 20f : -4f);
            Add<WhiteBalance>().temperature.Override(night ? 0f : 3f);
            Add<Vignette>().intensity.Override(night ? .24f : 0.16f);
            EditorUtility.SetDirty(p);
        }

        static void ToolchainScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            Lighting.CreateSunAndSky();
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/SixCity/Art/QA/axis_test.fbx"));
            go.name = "AxisTest";
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = Vector3.one * 5;
            var cam = new GameObject("Main Camera", typeof(Camera), typeof(UniversalAdditionalCameraData)) { tag = "MainCamera" };
            cam.transform.SetPositionAndRotation(new Vector3(9, 4, -7), Quaternion.LookRotation(new Vector3(-7, -2.6f, 8)));
            cam.GetComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            EditorSceneManager.SaveScene(scene, $"{Scenes}/QA_Toolchain.unity");
        }
    }
}
