using System;
using UnityEngine;

namespace SixCity.World
{
    [Serializable] public struct PropItem { public Vector3 pos; public float yaw, scale; public Vector2 tilt; public Quaternion Turn => Quaternion.Euler(tilt.x, yaw, tilt.y); }
    [Serializable] public sealed class PropGroup { public string kind; public PropItem[] items; }

    /// <summary>One full-detail 250 m tile. Its props are drawn instanced by <see cref="PropRenderer"/>.</summary>
    [ExecuteAlways]
    public sealed class Tile : MonoBehaviour
    {
        public const float Size = 250f;
        public int x, y;
        public PropLibrary library;
        public PropGroup[] props = Array.Empty<PropGroup>();
        public Texture3D sky, dir;   // baked light, see LightGrid
        public Texture2D ground, roofs;

        void OnEnable() { PropRenderer.Add(this); LightGrid.Add(this); }
        void OnDisable() { PropRenderer.Remove(this); LightGrid.Remove(this); }
    }
}
