using System;
using UnityEngine;

namespace SixCity.Core
{
    /// <summary>What the player wants this frame, whatever device they use.</summary>
    public struct DriveInput
    {
        public float steer, drive;          // -1..1
        public Vector2 look, pan;
        public float zoom;
        public bool horn, confirm;          // held / pressed this frame
        public bool fly, reset, view, map, passport, photo, back;
    }

    /// <summary>The one place gameplay reads input from. Scripted runs write here too.</summary>
    public static class Controls
    {
        public static DriveInput Now;
        /// <summary>When set, device input is ignored.</summary>
        public static bool Scripted;
        /// <summary>True while the player is using a touchscreen, so menus need no highlight.</summary>
        public static bool Touching;
        /// <summary>Set by the UI: true if a touch at this screen point belongs to a button.</summary>
        public static Func<Vector2, bool> TouchTaken;
        public static bool AnyPressed => Now.confirm || Now.fly || Now.back || Now.map || Now.passport;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Clear() { Now = default; Scripted = false; Touching = false; TouchTaken = null; }
    }
}
