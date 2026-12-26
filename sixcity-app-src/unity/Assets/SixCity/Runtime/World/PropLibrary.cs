using System;
using System.Collections.Generic;
using UnityEngine;

namespace SixCity.World
{
    /// <summary>The modelled props a tile can place, by name, with their levels of detail.</summary>
    public sealed class PropLibrary : ScriptableObject
    {
        [Serializable] public struct Lod { public Mesh mesh; public Material[] materials; public float distance; }
        [Serializable] public sealed class Kind
        {
            public string name;
            public Lod[] lods;
            public float height = 1;     // authored height; a placement's scale is metres when byHeight is set
            public bool byHeight, shadows = true;
        }

        public List<Kind> kinds = new();
        Dictionary<string, Kind> map;

        public Kind Find(string name)
        {
            if (map == null || map.Count != kinds.Count)
            {
                map = new Dictionary<string, Kind>();
                foreach (var k in kinds) map[k.name] = k;
            }
            return map.TryGetValue(name, out var r) ? r : null;
        }
    }
}
