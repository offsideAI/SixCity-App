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

    /// <summary>A round on-screen D-pad, in screen pixels. A radius of zero means it is hidden.</summary>
    public struct Pad { public Vector2 centre; public float radius; }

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
        /// <summary>Where the UI has put the D-pads: camera on the left, driving on the right.</summary>
        public static Pad CameraPad, DrivePad;
        /// <summary>How far each D-pad is pressed, -1..1 each way, for the UI to draw.</summary>
        public static Vector2 CameraPress, DrivePress;
        public static bool AnyPressed => Now.confirm || Now.fly || Now.back || Now.map || Now.passport;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Clear() { Now = default; Scripted = false; Touching = false; TouchTaken = null; CameraPad = DrivePad = default; CameraPress = DrivePress = default; }
    }
}
