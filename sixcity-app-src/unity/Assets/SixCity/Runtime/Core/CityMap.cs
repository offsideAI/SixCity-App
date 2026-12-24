using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace SixCity.Core
{
    /// <summary>Roads, places, passport pages and routes, read once from map.bytes.</summary>
    public sealed class CityMap
    {
        public sealed class Road { public string name; public int rank, lanes; public float curb; public Vector3[] points; }
        public sealed class Place { public long id; public string name, kind, address; public int hood; public bool real; public Vector3 pos; }
        public sealed class Hood { public string name; public Vector3[] outline; public int places; }

        const float Cell = 100f;
        public const int PageSize = 8;

        public Road[] roads;
        public Place[] places;
        public Hood[] hoods;
        public Vector3[] kingEast, kingWest, guide, pads;
        /// <summary>Closed walking paths. Each stays at least WalkInset inside its sidewalk.</summary>
        public Vector3[][] walks;
        public const float WalkInset = .75f;
        public Vector2 pictureCorner;
        public float picturePixelsPerMetre;

        readonly Dictionary<long, List<Vector2Int>> roadCells = new(); // x: road, y: first point of the segment
        readonly Dictionary<long, List<Vector2Int>> walkCells = new();
        readonly Dictionary<long, List<int>> placeCells = new();

        public static CityMap Current { get; private set; }

        public static CityMap Load(byte[] data)
        {
            var m = new CityMap();
            using var r = new BinaryReader(new MemoryStream(data));
            if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "SIXM") throw new InvalidDataException("map.bytes");
            if (r.ReadUInt32() != 2) throw new InvalidDataException("map.bytes has another version");
            var names = new string[r.ReadUInt32()];
            for (var i = 0; i < names.Length; i++) names[i] = Encoding.UTF8.GetString(r.ReadBytes(r.ReadUInt16()));
            m.roads = new Road[r.ReadUInt32()];
            for (var i = 0; i < m.roads.Length; i++)
                m.roads[i] = new Road { name = names[r.ReadInt32()], rank = r.ReadByte(), lanes = r.ReadByte(), curb = r.ReadSingle(), points = Line(r) };
            m.hoods = new Hood[r.ReadUInt32()];
            for (var i = 0; i < m.hoods.Length; i++) m.hoods[i] = new Hood { name = names[r.ReadInt32()], outline = Line(r) };
            m.places = new Place[r.ReadUInt32()];
            for (var i = 0; i < m.places.Length; i++)
            {
                var p = m.places[i] = new Place { id = r.ReadInt64(), name = names[r.ReadInt32()], kind = names[r.ReadInt32()], address = names[r.ReadInt32()], hood = r.ReadByte(), real = r.ReadByte() != 0, pos = Vec(r) };
                if (p.hood == 255) p.hood = -1; else m.hoods[p.hood].places++;
                Bucket(m.placeCells, Key(p.pos)).Add(i);
            }
            m.kingEast = Line(r); m.kingWest = Line(r); m.guide = Line(r);
            m.pads = new Vector3[r.ReadUInt32()];
            for (var i = 0; i < m.pads.Length; i++) m.pads[i] = Vec(r);
            m.pictureCorner = new Vector2(r.ReadSingle(), r.ReadSingle());
            m.picturePixelsPerMetre = r.ReadSingle();

            m.walks = new Vector3[r.ReadUInt32()][];
            for (var i = 0; i < m.walks.Length; i++) { m.walks[i] = Line(r); Spread(m.walkCells, i, m.walks[i]); }
            for (var i = 0; i < m.roads.Length; i++) Spread(m.roadCells, i, m.roads[i].points);
            return Current = m;
        }

        /// <summary>Lists every segment of a line under each cell it passes through.</summary>
        static void Spread(Dictionary<long, List<Vector2Int>> cells, int i, Vector3[] q)
        {
            for (var k = 0; k + 1 < q.Length; k++)
            {
                var steps = Mathf.CeilToInt((q[k + 1] - q[k]).magnitude / (Cell * .5f));
                var last = long.MinValue;
                for (var s = 0; s <= steps; s++)
                {
                    var key = Key(Vector3.Lerp(q[k], q[k + 1], s / (float)Mathf.Max(steps, 1)));
                    if (key != last) Bucket(cells, last = key).Add(new Vector2Int(i, k));
                }
            }
        }

        /// <summary>The walking-path segments in the cell around a point, or null. x: path, y: first point.</summary>
        public List<Vector2Int> WalksNear(Vector3 p) => walkCells.TryGetValue(Key(p), out var l) ? l : null;

        static Vector3 Vec(BinaryReader r) => new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        static Vector3[] Line(BinaryReader r) { var a = new Vector3[r.ReadUInt16()]; for (var i = 0; i < a.Length; i++) a[i] = Vec(r); return a; }
        static long Key(Vector3 p) => Key(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.z / Cell));
        static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;
        static List<T> Bucket<T>(Dictionary<long, List<T>> d, long k) { if (!d.TryGetValue(k, out var l)) d[k] = l = new List<T>(); return l; }

        /// <summary>The closest point on any drivable road, looking a few cells out.</summary>
        public bool NearestRoad(Vector3 p, out Road road, out Vector3 point, out Vector3 along, int maxRank = 5, int reach = 3)
        {
            road = null; point = p; along = Vector3.forward;
            var best = float.MaxValue;
            int cx = Mathf.FloorToInt(p.x / Cell), cz = Mathf.FloorToInt(p.z / Cell);
            for (var ring = 0; ring <= reach; ring++)
            {
                for (var x = -ring; x <= ring; x++)
                for (var z = -ring; z <= ring; z++)
                {
                    if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) != ring || !roadCells.TryGetValue(Key(cx + x, cz + z), out var list)) continue;
                    foreach (var s in list)
                    {
                        var r = roads[s.x];
                        if (r.rank > maxRank) continue;
                        Vector3 a = r.points[s.y], d = r.points[s.y + 1] - a;
                        var flat = new Vector2(d.x, d.z);
                        var t = Mathf.Clamp01(Vector2.Dot(new Vector2(p.x - a.x, p.z - a.z), flat) / Mathf.Max(flat.sqrMagnitude, 1e-4f));
                        var q = a + d * t;
                        var dist = (q.x - p.x) * (q.x - p.x) + (q.z - p.z) * (q.z - p.z);
                        if (dist >= best) continue;
                        best = dist; road = r; point = q; along = new Vector3(d.x, 0, d.z).normalized;
                    }
                }
                if (road != null && best < ring * Cell * ring * Cell) break;
            }
            return road != null;
        }

        /// <summary>The closest place within range that passes the filter, or null.</summary>
        public Place NearestPlace(Vector3 p, float range)
        {
            Place best = null;
            var limit = range * range;
            int cx = Mathf.FloorToInt(p.x / Cell), cz = Mathf.FloorToInt(p.z / Cell);
            for (var x = -1; x <= 1; x++)
            for (var z = -1; z <= 1; z++)
            {
                if (!placeCells.TryGetValue(Key(cx + x, cz + z), out var list)) continue;
                foreach (var i in list)
                {
                    var q = places[i];
                    var d = (q.pos.x - p.x) * (q.pos.x - p.x) + (q.pos.z - p.z) * (q.pos.z - p.z);
                    if (d < limit) { limit = d; best = q; }
                }
            }
            return best;
        }

        public int HoodAt(Vector3 p)
        {
            for (var i = 0; i < hoods.Length; i++)
            {
                var o = hoods[i].outline;
                var inside = false;
                for (int a = 0, b = o.Length - 1; a < o.Length; b = a++)
                    if (o[a].z > p.z != o[b].z > p.z && p.x < (o[b].x - o[a].x) * (p.z - o[a].z) / (o[b].z - o[a].z) + o[a].x) inside = !inside;
                if (inside) return i;
            }
            return -1;
        }
    }
}
