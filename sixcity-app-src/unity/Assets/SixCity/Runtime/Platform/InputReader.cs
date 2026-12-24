using SixCity.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace SixCity.Platform
{
    /// <summary>Turns touch, game controller, Siri Remote and keyboard into one DriveInput.</summary>
    [DefaultExecutionOrder(-900)]
    public sealed class InputReader : MonoBehaviour
    {
        const float Travel = 70f; // points of thumb travel for full lock
        InputAction steer, drive, press, look, zoom, horn, confirm, fly, reset, view, map, passport, photo, back, pan;
        int steerFinger = -1, driveFinger = -1;
        Vector2 steerFrom, driveFrom;
        /// <summary>Thumb positions for the HUD to draw, in pixels; negative when not touched.</summary>
        public static Vector4 Thumbs { get; private set; }
        public static bool UsingTouch { get; private set; }

        InputAction Make(string name, InputActionType type, params string[] paths)
        {
            var a = new InputAction(name, type);
            foreach (var p in paths) a.AddBinding(p);
            return a;
        }

        void Awake()
        {
            steer = Make("steer", InputActionType.Value, "<Gamepad>/leftStick/x", "<Gamepad>/dpad/x");
            steer.AddCompositeBinding("1DAxis").With("Negative", "<Keyboard>/a").With("Positive", "<Keyboard>/d");
            steer.AddCompositeBinding("1DAxis").With("Negative", "<Keyboard>/leftArrow").With("Positive", "<Keyboard>/rightArrow");
            drive = new InputAction("drive", InputActionType.Value);
            drive.AddCompositeBinding("1DAxis").With("Negative", "<Gamepad>/leftTrigger").With("Positive", "<Gamepad>/rightTrigger");
            drive.AddCompositeBinding("1DAxis").With("Negative", "<Keyboard>/s").With("Positive", "<Keyboard>/w");
            drive.AddCompositeBinding("1DAxis").With("Negative", "<Keyboard>/downArrow").With("Positive", "<Keyboard>/upArrow");
            press = Make("press", InputActionType.Value, "<Gamepad>/buttonSouth");
            look = Make("look", InputActionType.Value, "<Gamepad>/rightStick");
            pan = Make("pan", InputActionType.Value, "<Gamepad>/leftStick", "<Gamepad>/dpad");
            pan.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow").With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
            zoom = new InputAction("zoom", InputActionType.Value);
            zoom.AddCompositeBinding("1DAxis").With("Negative", "<Gamepad>/leftTrigger").With("Positive", "<Gamepad>/rightTrigger");
            zoom.AddCompositeBinding("1DAxis").With("Negative", "<Keyboard>/minus").With("Positive", "<Keyboard>/equals");
            horn = Make("horn", InputActionType.Button, "<Gamepad>/leftStickPress", "<Keyboard>/h");
            confirm = Make("confirm", InputActionType.Button, "<Gamepad>/buttonSouth", "<Keyboard>/enter", "<Keyboard>/space");
            fly = Make("fly", InputActionType.Button, "<Gamepad>/buttonWest", "<Keyboard>/f");
            reset = Make("reset", InputActionType.Button, "<Gamepad>/select", "<Keyboard>/r");
            view = Make("view", InputActionType.Button, "<Gamepad>/rightShoulder", "<Keyboard>/c");
            map = Make("map", InputActionType.Button, "<Gamepad>/buttonNorth", "<Keyboard>/m");
            passport = Make("passport", InputActionType.Button, "<Gamepad>/leftShoulder", "<Keyboard>/p");
            photo = Make("photo", InputActionType.Button, "<Gamepad>/rightStickPress", "<Keyboard>/o");
            back = Make("back", InputActionType.Button, "<Gamepad>/buttonEast", "<Gamepad>/start", "<Keyboard>/escape");
            foreach (var a in new[] { steer, drive, press, look, pan, zoom, horn, confirm, fly, reset, view, map, passport, photo, back }) a.Enable();
        }

        void OnEnable() => EnhancedTouchSupport.Enable();
        void OnDisable() => EnhancedTouchSupport.Disable();

        void Update()
        {
            if (Controls.Scripted) return;
            var c = new DriveInput
            {
                steer = steer.ReadValue<float>(), drive = drive.ReadValue<float>(), look = look.ReadValue<Vector2>(), pan = pan.ReadValue<Vector2>(), zoom = zoom.ReadValue<float>(),
                horn = horn.IsPressed(), confirm = confirm.WasPressedThisFrame(), fly = fly.WasPressedThisFrame(), reset = reset.WasPressedThisFrame(), view = view.WasPressedThisFrame(),
                map = map.WasPressedThisFrame(), passport = passport.WasPressedThisFrame(), photo = photo.WasPressedThisFrame(), back = back.WasPressedThisFrame()
            };
            // The remote has no triggers: its click means go. On a controller A does the same, which is easier for some players.
            if (Game.CanDrive && c.drive == 0) c.drive = press.ReadValue<float>();
            if (c.confirm || c.back || c.pan != Vector2.zero) Controls.Touching = false;
            ReadTouch(ref c);
            Controls.Now = c;
        }

        void ReadTouch(ref DriveInput c)
        {
            var travel = Travel * Mathf.Max(Screen.dpi, 96f) / 163f;
            var thumbs = new Vector4(-1, -1, -1, -1);
            foreach (var t in Touch.activeTouches)
            {
                UsingTouch = Controls.Touching = true;
                var id = t.touchId;
                if (t.phase == UnityEngine.InputSystem.TouchPhase.Began)
                {
                    if (Controls.TouchTaken != null && Controls.TouchTaken(t.screenPosition)) continue;
                    if (t.screenPosition.x < Screen.width * .5f) { if (steerFinger < 0) { steerFinger = id; steerFrom = t.screenPosition; } }
                    else if (driveFinger < 0) { driveFinger = id; driveFrom = t.screenPosition; }
                }
                var ended = t.phase is UnityEngine.InputSystem.TouchPhase.Ended or UnityEngine.InputSystem.TouchPhase.Canceled;
                if (id == steerFinger)
                {
                    c.steer = Mathf.Clamp((t.screenPosition.x - steerFrom.x) / travel, -1, 1);
                    thumbs.x = steerFrom.x; thumbs.y = steerFrom.y;
                    if (ended) steerFinger = -1;
                }
                else if (id == driveFinger)
                {
                    var d = (t.screenPosition - driveFrom) / travel;
                    if (Game.Panel == Panel.Photo) c.look = Vector2.ClampMagnitude(d, 1);
                    // Resting the thumb goes gently; sliding up goes faster, sliding down brakes.
                    else c.drive = Mathf.Clamp(d.y < -.25f ? d.y : .55f + d.y * .6f, -1, 1);
                    thumbs.z = driveFrom.x; thumbs.w = driveFrom.y;
                    if (ended) driveFinger = -1;
                }
            }
            if (Touch.activeTouches.Count == 0) steerFinger = driveFinger = -1;
            Thumbs = thumbs;
        }
    }
}
