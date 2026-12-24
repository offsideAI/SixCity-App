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
            sun.color = Mathf.CorrelatedColorTemperatureToRGB(5100f);
            sun.intensity = 2.6f;
            sun.shadows = LightShadows.Soft;
            sun.shadowBias = 0.6f;
            sun.shadowNormalBias = 0.6f;

            var path = $"{ProjectSetup.Settings}/Sky.mat";
            var sky = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!sky)
            {
                sky = new Material(Shader.Find("Skybox/Procedural"));
                AssetDatabase.CreateAsset(sky, path);
            }
            RenderSettings.skybox = sky;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.00022f;
            RenderSettings.fogColor = new Color(0.68f, 0.76f, 0.84f);

            var vol = new GameObject("Look", typeof(Volume)).GetComponent<Volume>();
            vol.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>($"{ProjectSetup.Settings}/Look.asset");
            DynamicGI.UpdateEnvironment();
            return sun;
        }
    }
}
