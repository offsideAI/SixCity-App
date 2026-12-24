using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace SixCity.Tests
{
    public class ToolchainTests
    {
        [Test]
        public void BlenderExportKeepsMetresAndAxes()
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/SixCity/Art/QA/axis_test.fbx");
            var filter = go.GetComponentInChildren<MeshFilter>();
            var m = filter.sharedMesh;
            var min = Vector3.one * 1e9f; var max = -min; var tallX = 0f;
            foreach (var v in m.vertices)
            {
                var p = filter.transform.localToWorldMatrix.MultiplyPoint3x4(v);
                min = Vector3.Min(min, p); max = Vector3.Max(max, p);
                if (p.y > 2.9f) tallX = Mathf.Max(tallX, p.x);
            }
            Assert.That((min - Vector3.zero).magnitude, Is.LessThan(1e-3f), $"min {min}");
            Assert.That((max - new Vector3(4, 3, 2)).magnitude, Is.LessThan(1e-3f), $"max {max}");
            Assert.That(tallX, Is.EqualTo(1f).Within(1e-3f));
        }

        [TestCase("High"), TestCase("Standard"), TestCase("Vision")]
        public void Renderer_HasPostProcessing(string tier)
        {
            // When this reference is empty, URP skips tone mapping, grading and upscaling without a word.
            var data = AssetDatabase.LoadMainAssetAtPath($"Assets/SixCity/Settings/{tier}_Renderer.asset");
            Assert.IsTrue(new SerializedObject(data).FindProperty("postProcessData").objectReferenceValue);
        }

        [Test]
        public void EveryTile_HasItsLight()
        {
            var tiles = System.IO.Directory.GetFiles("../data/build/tiles", "*.tile");
            Assert.Greater(tiles.Length, 500);
            foreach (var n in tiles)
                foreach (var part in new[] { "sky", "dir", "ground", "roofs" })
                    Assert.IsTrue(System.IO.File.Exists($"Assets/Generated/Tiles/{System.IO.Path.GetFileNameWithoutExtension(n)}_{part}.asset"), $"{n} has no {part}");
        }
    }
}
