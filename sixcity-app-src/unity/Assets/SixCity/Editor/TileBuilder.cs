using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using SixCity.World;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace SixCity.Editor
{
    /// <summary>Turns data/build/tiles/*.tile and data/tiles/*.json into prefabs. Args: -tiles 0_1,0_2 (default: all).</summary>
    public static class TileBuilder
    {
        public static string Out => Town.Generated + "/Tiles";
        [Serializable] class Sub { public string material; public int start, count; }
        [Serializable] class MeshHead { public string name; public int vertices, indices; public Sub[] submeshes; }
        [Serializable] class Head { public int x, y, version; public MeshHead[] meshes; }
        [Serializable] public class Place { public long id, building; public string name, kind, street, number; public bool @public; public float x, y, z, sx, sy, nx, ny; }
        [Serializable] public class Info { public int x, y, buildings; public float water; public PropRow[] props; public Place[] places; }
        [Serializable] public class PropRow { public string kind; public float[] flat, tilt; }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        struct Vert { public Vector3 p; public uint n, c; public Vector2 u; public uint w; }
        static readonly VertexAttributeDescriptor[] Layout =
        {
            new(VertexAttribute.Position), new(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4), new(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
            new(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2), new(VertexAttribute.TexCoord1, VertexAttributeFormat.Float16, 2)
        };

        public static void Run()
        {
            Materials.Build();
            var lib = PropBuilder.Build();
            var arg = Capture.Arg("-tiles");
            var names = arg != null ? arg.Split(',') : Directory.GetFiles(Town.Build + "/tiles", "*.tile").Select(Path.GetFileNameWithoutExtension).ToArray();
            Directory.CreateDirectory(Out);
            var t0 = DateTime.Now;
            AssetDatabase.StartAssetEditing();
            try { foreach (var n in names) Meshes(n); }
            finally { AssetDatabase.StopAssetEditing(); }
            if (!Environment.GetCommandLineArgs().Contains("-keeplight")) LightBaker.Run(names);
            if (File.Exists(Town.Build + "/outer.tile")) Outer();
            AssetDatabase.StartAssetEditing();
            // -places: the meshes and light of the other tiles stand, only what is placed on them has changed.
            if (Environment.GetCommandLineArgs().Contains("-places")) names = Directory.GetFiles(Town.Build + "/tiles", "*.tile").Select(Path.GetFileNameWithoutExtension).ToArray();
            try { foreach (var n in names) Prefabs(n, lib); }
            finally { AssetDatabase.StopAssetEditing(); }
            AssetDatabase.SaveAssets();
            Debug.Log($"TILES_OK {names.Length} in {(DateTime.Now - t0).TotalSeconds:F0}s");
        }

        static void Meshes(string name)
        {
            var bytes = File.ReadAllBytes(name == "outer" ? $"{Town.Build}/outer.tile" : $"{Town.Build}/tiles/{name}.tile");
            if (Encoding.ASCII.GetString(bytes, 0, 4) != "SIXT") throw new InvalidDataException(name);
            var len = BitConverter.ToInt32(bytes, 4);
            var head = JsonUtility.FromJson<Head>(Encoding.UTF8.GetString(bytes, 8, len));
            var at = 8 + len;
            Span<T> Read<T>(int n) where T : struct { var s = MemoryMarshal.Cast<byte, T>(bytes.AsSpan(at, n * Marshal.SizeOf<T>())); at += n * Marshal.SizeOf<T>(); return s; }
            foreach (var mh in head.meshes)
            {
                var p = Read<Vector3>(mh.vertices); var n = Read<uint>(mh.vertices); var u = Read<Vector2>(mh.vertices); var w = Read<uint>(mh.vertices); var c = Read<uint>(mh.vertices);
                var idx = Read<uint>(mh.indices);
                var v = new NativeArray<Vert>(mh.vertices, Allocator.Temp);
                for (var i = 0; i < mh.vertices; i++) v[i] = new Vert { p = p[i], n = n[i], c = c[i], u = u[i], w = w[i] };
                var mesh = new Mesh { name = $"{name}_{mh.name}" };
                mesh.SetVertexBufferParams(mh.vertices, Layout);
                mesh.SetVertexBufferData(v, 0, 0, mh.vertices);
                var small = mh.vertices < 65536;
                mesh.SetIndexBufferParams(mh.indices, small ? IndexFormat.UInt16 : IndexFormat.UInt32);
                if (small) { var s = new ushort[mh.indices]; for (var i = 0; i < s.Length; i++) s[i] = (ushort)idx[i]; mesh.SetIndexBufferData(s, 0, 0, s.Length); }
                else mesh.SetIndexBufferData(idx.ToArray(), 0, 0, mh.indices);
                mesh.subMeshCount = mh.submeshes.Length;
                for (var i = 0; i < mh.submeshes.Length; i++) mesh.SetSubMesh(i, new SubMeshDescriptor(mh.submeshes[i].start, mh.submeshes[i].count));
                mesh.RecalculateBounds();
                if (!mh.name.EndsWith("collider")) { MeshUtility.Optimize(mesh); mesh.UploadMeshData(false); }
                else MeshUtility.SetMeshCompression(mesh, ModelImporterMeshCompression.Medium);
                var path = $"{Out}/{name}_{mh.name}.asset";
                AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(mesh, path);
                File.WriteAllText($"{Town.Build}/tiles/{name}_{mh.name}.mats", string.Join(",", mh.submeshes.Select(s => s.material)));
            }
        }

        public static Info ReadInfo(string name)
        {
            // JsonUtility cannot read nested arrays, so the item rows are flattened first.
            var json = File.ReadAllText($"{Town.Data}/tiles/{name}.json");
            json = System.Text.RegularExpressions.Regex.Replace(json, "\"items\":\\[\\[(.*?)\\]\\]", m => "\"flat\":[" + m.Groups[1].Value.Replace("],[", ",") + "]");
            return JsonUtility.FromJson<Info>(json);
        }

        static void Prefabs(string name, PropLibrary lib)
        {
            var info = ReadInfo(name);
            var root = new GameObject($"Tile_{name}");
            root.transform.position = new Vector3(info.x * Tile.Size, 0, info.y * Tile.Size);
            Part(root, name, "near", ShadowCastingMode.On);
            Collider(root, name, "ground_collider", "Ground");
            Collider(root, name, "building_collider", "Building");
            var tile = root.AddComponent<Tile>();
            tile.x = info.x; tile.y = info.y; tile.library = lib;
            tile.sky = AssetDatabase.LoadAssetAtPath<Texture3D>($"{Out}/{name}_sky.asset"); tile.dir = AssetDatabase.LoadAssetAtPath<Texture3D>($"{Out}/{name}_dir.asset"); tile.ground = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Out}/{name}_ground.asset"); tile.roofs = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Out}/{name}_roofs.asset");
            var o = root.transform.position;
            tile.props = info.props.Select(r => new PropGroup
            {
                kind = r.kind,
                items = Enumerable.Range(0, r.flat.Length / 5).Select(i => new PropItem { pos = new Vector3(r.flat[i * 5], r.flat[i * 5 + 1], r.flat[i * 5 + 2]) - o, yaw = r.flat[i * 5 + 3], scale = r.flat[i * 5 + 4], tilt = r.tilt is { Length: > 0 } ? new Vector2(r.tilt[i * 2], r.tilt[i * 2 + 1]) : default }).ToArray()
            }).ToArray();
            var solids = new GameObject("Solids").transform;
            solids.SetParent(root.transform, false);
            foreach (var g in tile.props)
            {
                var car = g.kind.StartsWith("car"); var tree = g.kind.StartsWith("tree");
                if (!car && !tree && g.kind != "signal" && g.kind != "lamp") continue;
                foreach (var p in g.items)
                {
                    var s = new GameObject("s") { layer = 0 };
                    s.transform.SetParent(solids, false);
                    s.transform.SetLocalPositionAndRotation(p.pos, p.Turn);
                    var b = s.AddComponent<BoxCollider>();
                    b.size = car ? new Vector3(1.85f, 1.5f, 4.6f) : new Vector3(.35f, 3f, .35f);
                    b.center = Vector3.up * b.size.y * .5f;
                }
            }
            PrefabUtility.SaveAsPrefabAsset(root, $"{Out}/{name}.prefab");
            UnityEngine.Object.DestroyImmediate(root);

            var far = new GameObject($"Far_{name}");
            far.transform.position = o;
            Part(far, name, "far", ShadowCastingMode.On);
            PrefabUtility.SaveAsPrefabAsset(far, $"{Out}/{name}_far.prefab");
            UnityEngine.Object.DestroyImmediate(far);
        }

        /// <summary>The foggy suburbs round a city: one mesh to see and one to stand on, both in the city scene.</summary>
        static void Outer()
        {
            Meshes("outer");
            var go = new GameObject("Suburbs");
            Part(go, "outer", "outer", ShadowCastingMode.Off);
            Collider(go, "outer", "outer_collider", "Ground");
            PrefabUtility.SaveAsPrefabAsset(go, Suburbs);
            UnityEngine.Object.DestroyImmediate(go);
        }
        public static string Suburbs => Town.Generated + "/Suburbs.prefab";

        static void Part(GameObject root, string tile, string part, ShadowCastingMode shadows)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>($"{Out}/{tile}_{part}.asset");
            if (!mesh) return;
            var go = new GameObject(part, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(root.transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterials = File.ReadAllText($"{Town.Build}/tiles/{tile}_{part}.mats").Split(',').Select(Materials.Get).ToArray();
            r.shadowCastingMode = shadows;
        }

        static void Collider(GameObject root, string tile, string part, string label)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>($"{Out}/{tile}_{part}.asset");
            if (!mesh) return;
            var go = new GameObject(label);
            go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }
    }
}
