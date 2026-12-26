using System.IO;
using System.Linq;
using NUnit.Framework;
using SixCity.Core;
using SixCity.Platform;
using SixCity.World;
using UnityEditor;
using UnityEngine;

namespace SixCity.Tests.EditMode
{
    public class CityTests
    {
        static CityMap Map(City c = City.Toronto) => CityMap.Load(File.ReadAllBytes(c == City.Toronto ? "Assets/Generated/Map/map.bytes" : $"Assets/Generated/{c.Id()}/Map/map.bytes"));

        [Test] public void SanFrancisco_PagesCanBeFilled_AndNamesAreNeutral()
        {
            var m = Map(City.SanFrancisco);
            Assert.AreEqual(15, m.hoods.Length);
            for (var i = 0; i < m.hoods.Length; i++) Assert.Greater(m.places.Count(p => p.hood == i), CityMap.PageSize, m.hoods[i].name);
            foreach (var p in m.places)
            {
                if (p.real) CollectionAssert.Contains(new[] { "park", "garden", "square", "library", "museum", "attraction", "townhall", "aquarium", "zoo", "theatre", "viewpoint", "gallery", "arts centre" }, p.kind, p.name);
                StringAssert.DoesNotMatch("(?i)oracle|chase|salesforce|transamerica|pg&?e|ucsf|alchemy|visa|uber|ghirardelli|hospital|church|clinic", p.name);
            }
        }

        [Test] public void SanFrancisco_TilesAreCompleteAndInBudget()
        {
            var paths = Directory.GetFiles("Assets/Generated/sanfrancisco/Tiles", "*.prefab").Where(p => !p.EndsWith("_far.prefab")).ToArray();
            Assert.Greater(paths.Length, 450);
            foreach (var path in paths.Where((_, i) => i % 9 == 0))
            {
                var t = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<SixCity.World.Tile>();
                Assert.IsTrue(t.sky && t.dir && t.ground && t.roofs, path);
                // Open water has no ground to stand on; every other tile must have some.
                var info = File.ReadAllText($"../data/sanfrancisco/tiles/{Path.GetFileNameWithoutExtension(path)}.json");
                if (!System.Text.RegularExpressions.Regex.IsMatch(info, "\"water\": ?1(\\.0)?[,}\\s]")) Assert.IsNotEmpty(t.GetComponentsInChildren<MeshCollider>(), path);
                foreach (var r in t.GetComponentsInChildren<MeshRenderer>())
                {
                    Assert.IsTrue(r.sharedMaterials.All(m => m), $"{path}: material missing");
                    Assert.Less(r.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3, 90000, path);
                }
            }
        }

        [Test] public void Credits_GiveTheDateOfTheMapData()
        {
            var words = Words.Get("credits.maps.text");
            foreach (var file in new[] { "../data/sources.json", "../data/sanfrancisco/sources.json" })
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(file), "\"fetched\": \"([0-9-]+)\""))
                    StringAssert.Contains(System.DateTime.Parse(m.Groups[1].Value).ToString("d MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture), words, file);
        }

        [Test] public void Map_EveryPageCanBeFilled()
        {
            var m = Map();
            Assert.AreEqual(17, m.hoods.Length);
            foreach (var h in m.hoods) Assert.GreaterOrEqual(h.places, CityMap.PageSize, h.name);
        }

        [Test] public void Map_FindsRoadsAndPlaces()
        {
            var m = Map();
            Assert.IsTrue(m.NearestRoad(new Vector3(20, 0, 374), out var road, out var p, out _, 2));
            Assert.That(road.name, Is.EqualTo("King Street West").Or.EqualTo("Bay Street"));
            Assert.Less(new Vector2(p.x - 20, p.z - 374).magnitude, 4);
            Assert.AreEqual("Financial District", m.hoods[m.HoodAt(new Vector3(20, 0, 374))].name);
            var place = m.places[100];
            Assert.IsNotNull(m.NearestPlace(place.pos, 1));
        }

        [Test] public void Map_HasNoBusinessNames()
        {
            // Names that are kept must be parks, squares, public libraries or listed landmarks.
            foreach (var p in Map().places.Where(p => p.real))
                CollectionAssert.Contains(new[] { "park", "garden", "square", "library", "museum", "attraction", "townhall", "aquarium", "zoo", "theatre", "viewpoint" }, p.kind, p.name);
        }

        [Test] public void Route_MeasuresAndProjects()
        {
            var r = new Route(new[] { Vector3.zero, new Vector3(0, 0, 10), new Vector3(10, 0, 10) });
            Assert.AreEqual(20, r.Length, 1e-4);
            Assert.AreEqual(15, r.Project(new Vector3(5, 3, 12)), 1e-3);
            Assert.AreEqual(new Vector3(5, 0, 10), r.At(15));
        }

        /// <summary>Apple TV gives an app no folder, so the passport lives in the settings store.</summary>
        [Test] public void Save_WorksWithoutAFolder()
        {
            var before = PlayerPrefs.GetString(SaveGame.Key, null);
            try
            {
                PlayerPrefs.DeleteKey(SaveGame.Key);
                SaveGame.Path = ""; SaveGame.Forget();
                Assert.IsTrue(SaveGame.Current.Stamp(7));
                SaveGame.Forget();
                Assert.IsTrue(SaveGame.Current.Has(7));
                // Every place in the city must fit: tvOS allows 500 KB.
                foreach (var p in Map().places) SaveGame.Current.data.stamps.Add(p.id);
                Assert.Less(JsonUtility.ToJson(SaveGame.Current.data).Length, 200000);
                PlayerPrefs.SetString(SaveGame.Key, "{broken"); SaveGame.Forget();
                Assert.AreEqual(0, SaveGame.Current.data.stamps.Count);
            }
            finally { if (string.IsNullOrEmpty(before)) PlayerPrefs.DeleteKey(SaveGame.Key); else PlayerPrefs.SetString(SaveGame.Key, before); SaveGame.Path = null; SaveGame.Forget(); }
        }

        [Test] public void Save_RoundTripsAndMerges()
        {
            SaveGame.Path = Path.Combine(Application.temporaryCachePath, "edit-test.json");
            File.Delete(SaveGame.Path);
            SaveGame.Forget();
            Assert.IsTrue(SaveGame.Current.Stamp(5));
            Assert.IsFalse(SaveGame.Current.Stamp(5));
            SaveGame.Forget();
            Assert.IsTrue(SaveGame.Current.Has(5));
            SaveGame.Current.Merge("{\"stamps\":[5,9],\"towerSeen\":true}");
            Assert.AreEqual(2, SaveGame.Current.data.stamps.Count);
            Assert.IsTrue(SaveGame.Current.data.towerSeen);
            SaveGame.Current.Merge("not json");
            File.WriteAllText(SaveGame.Path, "{broken");
            SaveGame.Forget();
            Assert.AreEqual(0, SaveGame.Current.data.stamps.Count, "a damaged save starts fresh");
            File.Delete(SaveGame.Path); File.Delete(SaveGame.Path + ".bad"); SaveGame.Path = null; SaveGame.Forget();
        }

        [TestCase("iPhone16,1", 8000, true)]   // 15 Pro
        [TestCase("iPhone17,2", 8000, true)]   // 16 Pro Max
        [TestCase("iPhone15,4", 6000, false)]  // 15
        [TestCase("iPhone14,5", 4000, false)]  // 13
        [TestCase("iPad14,5", 8000, true)]
        [TestCase("iPad13,18", 4000, false)]
        public void Tier_ByModel(string model, int memory, bool high) => Assert.AreEqual(high, Boot.ForModel(model, memory));

        [Test] public void Tiles_AreCompleteAndInBudget()
        {
            var paths = Directory.GetFiles("Assets/Generated/Tiles", "*.prefab").Where(p => !p.EndsWith("_far.prefab")).ToArray();
            Assert.Greater(paths.Length, 500);
            foreach (var path in paths.Where((_, i) => i % 7 == 0))
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
                {
                    Assert.IsTrue(r.sharedMaterials.All(m => m), $"{path}: material missing");
                    Assert.Less(r.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3, 90000, path);
                }
                Assert.IsNotNull(go.GetComponent<Tile>().library, path);
            }
        }

        [Test] public void Hud_UsesNoForbiddenColours()
        {
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(File.ReadAllText("Assets/SixCity/UI/Hud.uss"), "#([0-9A-Fa-f]{6})"))
            {
                ColorUtility.TryParseHtmlString(m.Value, out var c);
                Color.RGBToHSV(c, out var h, out var s, out var v);
                if (s > .35f && v > .3f) Assert.IsFalse(h > .47f && h < .87f, $"{m.Value} is cyan, indigo or purple");
            }
        }
    }
}
