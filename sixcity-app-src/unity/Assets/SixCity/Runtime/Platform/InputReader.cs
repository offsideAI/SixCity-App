using SixCity.Core;
using SixCity.Vehicle;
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
        /// <summary>Set in the first scene: this is the landing screen.</summary>
        public bool landing;
        int cameraFinger = -1, driveFinger = -1, hornFinger = -1;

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
            reset = Make("reset", InputActionType.Button, "<Keyboard>/r");
            view = Make("view", InputActionType.Button, "<Gamepad>/rightShoulder", "<Keyboard>/c");
            map = Make("map", InputActionType.Button, "<Gamepad>/buttonNorth", "<Keyboard>/m");
            passport = Make("passport", InputActionType.Button, "<Gamepad>/leftShoulder", "<Keyboard>/p");
            photo = Make("photo", InputActionType.Button, "<Gamepad>/rightStickPress", "<Keyboard>/o");
            back = Make("back", InputActionType.Button, "<Gamepad>/buttonEast", "<Gamepad>/start", "<Gamepad>/select", "<Keyboard>/escape");
            foreach (var a in new[] { steer, drive, press, look, pan, zoom, horn, confirm, fly, reset, view, map, passport, photo, back }) a.Enable();
        }

        void OnEnable() { EnhancedTouchSupport.Enable(); steers = null; }
        void OnDisable() { EnhancedTouchSupport.Disable(); Controls.Rolling = false; }

        void Update()
        {
            if (Controls.Scripted) return;
            var c = new DriveInput
            {
                steer = steer.ReadValue<float>(), drive = drive.ReadValue<float>(), look = look.ReadValue<Vector2>(), pan = pan.ReadValue<Vector2>(), zoom = zoom.ReadValue<float>(),
                horn = horn.IsPressed(), confirm = confirm.WasPressedThisFrame(), fly = fly.WasPressedThisFrame(), reset = reset.WasPressedThisFrame(), view = view.WasPressedThisFrame(),
                map = map.WasPressedThisFrame(), passport = passport.WasPressedThisFrame(), photo = photo.WasPressedThisFrame(), back = back.WasPressedThisFrame()
            };
            // Unity reports a controller's Menu button as Options too, sometimes a frame apart. That is one press.
            if (c.back) { var again = Time.frameCount - lastBack <= 2; lastBack = Time.frameCount; c.back = !again; }
            // The remote has no triggers: its click means go. On a controller A does the same, which is easier for some players.
            if (Game.CanDrive && c.drive == 0) c.drive = press.ReadValue<float>();
            if (c.confirm || c.back || c.pan != Vector2.zero) Controls.Touching = false;
            if (Controls.Television) ReadRemote(ref c); else ReadTouch(ref c);
            Controls.Now = c;
        }

        // --- the Siri Remote ---
        const float Tap = .4f;
        int known = -1; bool isRemote = true, stopping, lift, told; bool? steers;
        float pressed = -1; int lastBack = -9;

        /// <summary>
        /// The clickpad works like the D-pad on a phone: forward goes, back brakes and then reverses, the sides steer. In the air forward climbs and back sinks.
        /// Clicking the centre keeps the cart rolling with the thumb free to steer, and another click stops it. A longer press goes only while held.
        /// A click on the edge of the ring arrives as a direction, not as a click: only the exact centre is buttonSouth.
        /// </summary>
        void ReadRemote(ref DriveInput c)
        {
            var can = Game.CanDrive;
            var pad = InHand();
            Controls.Remote = IsRemote(pad);
            if (steers != can) { steers = can; AppleTv.Mode(landing); }
            if (pad == null || !Controls.Remote) { Controls.Rolling = stopping = false; pressed = -1; return; }

            // The direction buttons come on at the lightest touch beside the centre, so they only tell up from down. Where the thumb is decides.
            var thumb = pad.leftStick.ReadUnprocessedValue();
            thumb.y = Mathf.Abs(thumb.y) * (pad.dpad.up.isPressed ? 1 : pad.dpad.down.isPressed ? -1 : Mathf.Sign(thumb.y));
            var swipe = Swipe(thumb, c.confirm);
            if (!can)
            {
                Controls.Rolling = stopping = false; pressed = -1;
                c.pan = Game.Panel is Panel.Map or Panel.Photo ? thumb.sqrMagnitude < .06f ? Vector2.zero : thumb : swipe;
                c.steer = 0;
                if (Game.Panel == Panel.Photo) { c.steer = c.pan.x; c.pan.x = 0; }
                return;
            }
            bool up = thumb.y > .45f, down = thumb.y < -.6f && Mathf.Abs(thumb.x) < .7f;
            if (!told && (up || down)) { told = true; Debug.Log($"[SixCity] remote: thumb {thumb}, up {pad.dpad.up.isPressed}, down {pad.dpad.down.isPressed}"); }
            if (!up) lift = false;
            c.steer = Mathf.Sign(thumb.x) * Mathf.InverseLerp(.2f, .85f, Mathf.Abs(thumb.x));

            var go = pad.buttonSouth;
            if (Cart.Current && Cart.Current.Flying)
            {
                Controls.Rolling = stopping = false; pressed = -1;
                c.drive = go.isPressed || up ? 1 : down ? -1 : 0;
                return;
            }
            if (go.wasPressedThisFrame)
            {
                stopping = Controls.Rolling;
                lift = stopping && up; // a thumb left forward after the stopping click must not start the cart again
                pressed = stopping ? -1 : Time.unscaledTime;
                Controls.Rolling = false;
            }
            if (go.wasReleasedThisFrame && pressed >= 0) { Controls.Rolling = Time.unscaledTime - pressed < Tap; pressed = -1; }
            if (down) Controls.Rolling = stopping = false;
            if (stopping && Cart.Current && Cart.Current.Speed < .5f) stopping = false;
            c.drive = down || stopping ? -1 : Controls.Rolling || pressed >= 0 || up && !lift ? 1 : 0;
        }

        /// <summary>
        /// One step in a menu, for one frame: a slide of the thumb, wherever it began, or a tap or press on one side of the pad.
        /// </summary>
        Vector2 Swipe(Vector2 thumb, bool click)
        {
            if (thumb == Vector2.zero)
            {
                var tap = touching && !swiped && Time.unscaledTime - since < .6f ? Way(from, .55f) : Vector2.zero;
                touching = false;
                return tap;
            }
            if (!touching) { touching = true; swiped = click; from = thumb; since = Time.unscaledTime; return Vector2.zero; }
            if (click) swiped = true; // this touch chose something; lifting it must not move the highlight
            var way = Way(thumb - from, .5f);
            if (way != Vector2.zero) { swiped = true; from = thumb; }
            return way;
        }
        bool touching, swiped; Vector2 from; float since;

        static Vector2 Way(Vector2 v, float least) => Mathf.Abs(v.x) > Mathf.Abs(v.y)
            ? Mathf.Abs(v.x) > least ? new Vector2(Mathf.Sign(v.x), 0) : Vector2.zero
            : Mathf.Abs(v.y) > least ? new Vector2(0, Mathf.Sign(v.y)) : Vector2.zero;

        /// <summary>
        /// The remote or controller being used. Unity calls the last one that sent anything current, and the sticks of a controller lying on the table never rest,
        /// so it would keep taking over from the remote. Here one takes over only with a button or a clear push.
        /// </summary>
        Gamepad InHand()
        {
            if (hand != null && !hand.added) hand = null;
            var all = Gamepad.all;
            for (var i = 0; i < all.Count; i++) if (all[i] != hand && (hand == null || !Used(hand)) && Used(all[i])) hand = all[i];
            hand ??= Gamepad.current;
            if (hand != null && hand != Gamepad.current) hand.MakeCurrent(); // the prompts name its buttons
            return hand;
        }
        Gamepad hand;

        static bool Used(Gamepad p) => p.leftStick.ReadValue().sqrMagnitude > .09f || p.rightStick.ReadValue().sqrMagnitude > .09f || p.buttonSouth.isPressed || p.buttonWest.isPressed || p.buttonEast.isPressed || p.buttonNorth.isPressed
            || p.startButton.isPressed || p.selectButton.isPressed || p.dpad.up.isPressed || p.dpad.down.isPressed || p.dpad.left.isPressed || p.dpad.right.isPressed || p.leftTrigger.isPressed || p.rightTrigger.isPressed || p.leftShoulder.isPressed || p.rightShoulder.isPressed;

        /// <summary>The remote poses as a gamepad with few buttons. Anything called a controller, or that uses a button no remote has, is not one.</summary>
        bool IsRemote(Gamepad pad)
        {
            if (pad == null) return true;
            if (pad.deviceId != known)
            {
                known = pad.deviceId; steers = null; // a remote that wakes up later needs its settings again
                var name = pad.description.product ?? "";
                isRemote = name.IndexOf("controller", System.StringComparison.OrdinalIgnoreCase) < 0;
                Debug.Log($"[SixCity] playing with '{name}' ({pad.layout}), remote={isRemote}");
            }
            if (isRemote && (pad.rightStick.ReadValue().sqrMagnitude > .1f || pad.leftTrigger.isPressed || pad.rightTrigger.isPressed || pad.buttonNorth.isPressed || pad.leftShoulder.isPressed || pad.rightShoulder.isPressed)) isRemote = false;
            return isRemote;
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
                    if (hornFinger < 0 && On(Controls.HornPad, t.screenPosition)) hornFinger = id;
                    else if (cameraFinger < 0 && On(Controls.CameraPad, t.screenPosition)) cameraFinger = id;
                    else if (driveFinger < 0 && On(Controls.DrivePad, t.screenPosition)) driveFinger = id;
                }
                var ended = t.phase is UnityEngine.InputSystem.TouchPhase.Ended or UnityEngine.InputSystem.TouchPhase.Canceled;
                if (id == hornFinger) { if (ended) hornFinger = -1; }
                else if (id == cameraFinger) { if (ended) cameraFinger = -1; else cam = Press(Controls.CameraPad, t.screenPosition); }
                else if (id == driveFinger) { if (ended) driveFinger = -1; else go = Press(Controls.DrivePad, t.screenPosition); }
            }
            if (touches.Count == 0) cameraFinger = driveFinger = hornFinger = -1;
            Controls.Horn = hornFinger >= 0 && Controls.HornPad.radius > 0; c.horn |= Controls.Horn;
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
