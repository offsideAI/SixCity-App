using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using SixCity.Core;
using UnityEditor;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;
using UnityEngine;

namespace SixCity.Editor
{
    /// <summary>Cities that are downloaded: their bundles are built aside, joined into one file for the web host, and listed in the app.</summary>
    public static class Packs
    {
        const string Listing = "Assets/Generated/Resources/Packs";
        static string Bundles(City c) => $"../Builds/packs/{c.Id()}/{EditorUserBuildSettings.activeBuildTarget}";
        /// <summary>dlc-content at the root of the repository. Build clones have a link to it beside them.</summary>
        static string Shelf(City c) => (Directory.Exists("../dlc-content") ? "../dlc-content/" : "../../dlc-content/") + c.Id();
        static string Platform(BuildTarget t) => t switch { BuildTarget.iOS => "ios", BuildTarget.tvOS => "tvos", BuildTarget.VisionOS => "visionos", _ => "mac" };

        /// <summary>Makes a group build into its own folder and load from where CityPack puts its files.</summary>
        public static void Aside(AddressableAssetSettings s, AddressableAssetGroup g, City c)
        {
            string to = $"{c.Id()}.BuildPath", from = $"{c.Id()}.LoadPath";
            void Value(string name, string v) { if (!s.profileSettings.GetVariableNames().Contains(name)) s.profileSettings.CreateValue(name, v); s.profileSettings.SetValue(s.activeProfileId, name, v); }
            Value(to, $"../Builds/packs/{c.Id()}/[BuildTarget]"); Value(from, "{SixCity.Core.CityPack." + c + "Folder}");
            var b = g.GetSchema<BundledAssetGroupSchema>();
            b.BuildPath.SetVariableByName(s, to); b.LoadPath.SetVariableByName(s, from);
            b.BundleNaming = BundledAssetGroupSchema.BundleNamingStyle.OnlyHash; // a file is named after what is in it, so an update fetches only what changed
            b.UseAssetBundleCache = b.UseAssetBundleCrc = false;                // CityPack has checked every file already
            EditorUtility.SetDirty(g);
        }

        public static void Clean() { foreach (City c in Enum.GetValues(typeof(City))) if (c != City.Toronto && Directory.Exists(Bundles(c))) Directory.Delete(Bundles(c), true); }

        /// <summary>After the content build, before the app build.</summary>
        public static void Write(BuildTarget target)
        {
            foreach (City c in Enum.GetValues(typeof(City)))
            {
                if (c == City.Toronto || !Directory.Exists(Bundles(c))) continue;
                var files = Directory.GetFiles(Bundles(c), "*.bundle").OrderBy(Path.GetFileName, StringComparer.Ordinal).ToArray();
                using var sha = SHA256.Create();
                static string Hex(byte[] b) => BitConverter.ToString(b).Replace("-", "").ToLowerInvariant();
                long at = 0;
                var items = files.Select(f => { var b = File.ReadAllBytes(f); var i = new CityPack.Item { name = Path.GetFileName(f), offset = at, size = b.Length, sha = Hex(sha.ComputeHash(b)) }; at += b.Length; return i; }).ToArray();
                var tag = Hex(sha.ComputeHash(System.Text.Encoding.ASCII.GetBytes(string.Concat(items.Select(i => i.sha))))).Substring(0, 8);
                var list = new CityPack.Contents { file = $"{c.Id()}-{Platform(target)}-{tag}.pack", size = at, items = items };
                Directory.CreateDirectory(Shelf(c)); Directory.CreateDirectory(Listing);
                foreach (var old in Directory.GetFiles(Shelf(c), $"{c.Id()}-{Platform(target)}-*.pack")) if (Path.GetFileName(old) != list.file) File.Delete(old); // made by an earlier build
                using (var o = File.Create($"{Shelf(c)}/{list.file}")) foreach (var f in files) { using var i = File.OpenRead(f); i.CopyTo(o); }
                File.WriteAllText($"{Listing}/{c.Id()}.json", JsonUtility.ToJson(list));
                AssetDatabase.ImportAsset($"{Listing}/{c.Id()}.json", ImportAssetOptions.ForceUpdate);
                Debug.Log($"PACK_OK {list.file} files={items.Length} MB={at / 1e6:F0} largest={items.Max(i => i.size) / 1e6:F0}");
            }
        }
    }
}
