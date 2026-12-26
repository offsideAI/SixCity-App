using SixCity.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace SixCity.Editor
{
    /// <summary>The one late-summer afternoon light rig used by every scene.</summary>
    public static class Lighting
    {
        public static Light CreateSunAndSky()
        {
            var sun = new GameObject("Sun", typeof(Light)).GetComponent<Light>();
            sun.type = LightType.Directional;
            // 21 August, about 16:45 in Toronto: azimuth 252 degrees, elevation 34 degrees.
            sun.transform.rotation = Quaternion.Euler(34f, 252f - 180f, 0f);
            sun.color = new Color(1f, .945f, .87f);
            sun.intensity = 2.9f;
            sun.shadows = LightShadows.Soft;
            sun.shadowBias = 0.6f;
            sun.shadowNormalBias = 0.6f;

            var path = $"{ProjectSetup.Settings}/Sky.mat";
            var sky = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!sky)
            {
                sky = new Material(Shader.Find("SixCity/Sky"));
                AssetDatabase.CreateAsset(sky, path);
            }
            sky.shader = Shader.Find("SixCity/Sky");
            sky.SetTexture("_Tex", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/SixCity/Art/Textures/sky.hdr"));
            sky.SetFloat("_Turn", -0.1004f); // puts the photographed sun at the light's azimuth
            sky.SetFloat("_Exposure", 1.45f); sky.SetFloat("_Max", 1.35f);
            EditorUtility.SetDirty(sky);
            RenderSettings.skybox = sky;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.00022f;
            RenderSettings.fogColor = new Color(0.44f, 0.52f, 0.62f);

            var vol = new GameObject("Look", typeof(Volume)).GetComponent<Volume>();
            vol.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>($"{ProjectSetup.Settings}/Look.asset");
            var time = new GameObject("TimeOfDay", typeof(TimeOfDay)).GetComponent<TimeOfDay>();
            time.sun = sun; time.look = vol; time.dayLook = vol.sharedProfile;
            time.nightLook = AssetDatabase.LoadAssetAtPath<VolumeProfile>($"{ProjectSetup.Settings}/NightLook.asset");
            time.lights = AssetDatabase.LoadAssetAtPath<TextAsset>(Town.Generated + "/Map/lights.bytes");
            time.fog = AssetDatabase.LoadAssetAtPath<TextAsset>(Town.Generated + "/Map/fog.bytes"); // none for Toronto
            if (!Town.Home) time.downtown = new Vector2(1500, -1900);
            time.glow = Materials.Make("glow", "SixCity/Glow");
            Shader.SetGlobalFloat("_SixNight", 0);
            DynamicGI.UpdateEnvironment();
            return sun;
        }
    }
}
