using System;
using UnityEngine;

namespace SixCity.World
{
    [Serializable] public struct PropItem { public Vector3 pos; public float yaw, scale; }
    [Serializable] public sealed class PropGroup { public string kind; public PropItem[] items; }

    /// <summary>One full-detail 250 m tile. Its props are drawn instanced by <see cref="PropRenderer"/>.</summary>
    [ExecuteAlways]
    public sealed class Tile : MonoBehaviour
    {
        public const float Size = 250f;
        public int x, y;
        public PropLibrary library;
        public PropGroup[] props = Array.Empty<PropGroup>();

        void OnEnable() => PropRenderer.Add(this);
        void OnDisable() => PropRenderer.Remove(this);
    }
}
