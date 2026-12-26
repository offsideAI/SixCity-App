using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace SixCity.Editor
{
    /// <summary>Renders the fixed cameras in qa/cameras.json. Args: -shots name,name -out folder.</summary>
    public static class Capture
    {
        [Serializable] public class Shot { public string name, scene, city; public float[] pos, look; public float fov = 50; public int w = 1600, h = 900; }
        [Serializable] public class ShotList { public List<Shot> shots; }

        public static string Arg(string key, string fallback = null)
        {
            var a = Environment.GetCommandLineArgs();
            var i = Array.IndexOf(a, key);
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : fallback;
        }

        public static void Run()
        {
            var list = JsonUtility.FromJson<ShotList>(File.ReadAllText("../qa/cameras.json"));
            var only = Arg("-shots")?.Split(',');
            var dir = Arg("-out", "../qa/captures/latest");
            Directory.CreateDirectory(dir);
            string open = null; var night = Array.IndexOf(Environment.GetCommandLineArgs(), "-night") >= 0;
            foreach (var s in list.shots)
            {
                if (only != null && Array.IndexOf(only, s.name) < 0 || (string.IsNullOrEmpty(s.city) ? "toronto" : s.city) != Core.Cities.Id(Town.City)) continue;
                if (open != s.scene) {
                    open = s.scene;
                    var made = $"{Town.Generated}/{open}.unity";
                    EditorSceneManager.OpenScene(File.Exists(made) ? made : $"{ProjectSetup.Scenes}/{open}.unity");
                    foreach (var t in UnityEngine.Object.FindObjectsByType<World.TimeOfDay>(FindObjectsSortMode.None)) t.Apply(night);
                    if (night) DynamicGI.UpdateEnvironment();
                }
                Render(new Vector3(s.pos[0], s.pos[1], s.pos[2]), new Vector3(s.look[0], s.look[1], s.look[2]), s.fov, $"{dir}/{s.name}.png", s.w, s.h);
            }
            Shader.SetGlobalFloat("_SixNight", 0);
            Debug.Log("CAPTURE_OK");
        }

        public static void Render(Vector3 pos, Vector3 look, float fov, string file, int w = 1600, int h = 900)
        {
            var go = new GameObject("CaptureCamera", typeof(Camera), typeof(UniversalAdditionalCameraData));
            var cam = go.GetComponent<Camera>();
            cam.transform.position = pos;
            cam.transform.LookAt(look);
            cam.fieldOfView = fov;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 12000;
            var extra = go.GetComponent<UniversalAdditionalCameraData>();
            extra.renderPostProcessing = true;
            extra.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            // Captures judge the look, so they are supersampled and ignore the device upscaler.
            var asset = (UniversalRenderPipelineAsset)UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
            var scale = asset.renderScale; asset.renderScale = 1;
            var small = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var rt = new RenderTexture(w * 2, h * 2, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            cam.targetTexture = rt;
            for (var i = 0; i < 3; i++) cam.Render();
            Graphics.Blit(rt, small);
            asset.renderScale = scale;
            RenderTexture.active = small;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            File.WriteAllBytes(file, tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(go);
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(small);
            UnityEngine.Object.DestroyImmediate(tex);
        }
    }
}
