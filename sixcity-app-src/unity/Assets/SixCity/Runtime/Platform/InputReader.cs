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
        InputAction steer, drive, press, look, zoom, horn, confirm, fly, reset, view, map, passport, photo, back, pan;
        int cameraFinger = -1, driveFinger = -1;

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

        /// <summary>Two round D-pads. A finger that starts on one keeps it until it lifts, even if it slides off.</summary>
        void ReadTouch(ref DriveInput c)
        {
            Vector2 cam = default, go = default;
            var touches = Touch.activeTouches;
            foreach (var t in touches)
            {
                Controls.Touching = true;
                var id = t.touchId;
                if (t.phase == UnityEngine.InputSystem.TouchPhase.Began)
                {
                    if (Controls.TouchTaken != null && Controls.TouchTaken(t.screenPosition)) continue;
                    if (cameraFinger < 0 && On(Controls.CameraPad, t.screenPosition)) cameraFinger = id;
                    else if (driveFinger < 0 && On(Controls.DrivePad, t.screenPosition)) driveFinger = id;
                }
                var ended = t.phase is UnityEngine.InputSystem.TouchPhase.Ended or UnityEngine.InputSystem.TouchPhase.Canceled;
                if (id == cameraFinger) { if (ended) cameraFinger = -1; else cam = Press(Controls.CameraPad, t.screenPosition); }
                else if (id == driveFinger) { if (ended) driveFinger = -1; else go = Press(Controls.DrivePad, t.screenPosition); }
            }
            if (touches.Count == 0) cameraFinger = driveFinger = -1;
            Controls.CameraPress = cam; Controls.DrivePress = go;
            if (cam != Vector2.zero) c.look = cam;
            if (go == Vector2.zero) return;
            if (Game.Panel == Panel.Photo) c.pan = go; // in photo mode the driving pad moves the camera about
            else { c.steer = go.x; c.drive = go.y; }
        }

        static bool On(Pad p, Vector2 at) => p.radius > 0 && (at - p.centre).sqrMagnitude < p.radius * p.radius * 1.3f;

        /// <summary>Nothing in the middle, full by two thirds of the way out, so corners give both directions in full.</summary>
        static Vector2 Press(Pad p, Vector2 at)
        {
            if (p.radius <= 0) return default;
            var d = (at - p.centre) / p.radius;
            return new Vector2(Axis(d.x), Axis(d.y));
        }

        static float Axis(float v) => Mathf.Sign(v) * Mathf.InverseLerp(.16f, .66f, Mathf.Abs(v));
    }
}
