using System.Collections.Generic;
using SixCity.Core;
using SixCity.Places;
using SixCity.Story;
using SixCity.Vehicle;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace SixCity.UI
{
    /// <summary>Every screen: title, rental, driving HUD, name card, passport, map, photo mode and settings.</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class Hud : MonoBehaviour
    {
        public StyleSheet style;
        public Font display, text, bold;
        public Texture2D mapPicture;

        VisualElement root, safe, hud, fade, titleBox, rental, card, passport, pages, map, photo, settings, credits, arrow, mini;
        MapView miniMap, bigMap;
        PadView cameraPad, drivePad;
        VisualElement padRow, controlRow;
        Label controlText; Button controlButton;
        PanelSettings own; Prompts prompts; int prompted = -1;
        Rect safeArea; Vector2Int screen; bool hadController, flyShown = true;
        Label street, speed, unit, hint, cardName, cardKind, cardStamp, tag, passportSub, skip, horn;
        Button fly, shoot; Reader reader;
        readonly List<(VisualElement box, List<VisualElement> stamps, Label count)> pageViews = new();
        // The settings sheet doubles as the menu for a remote or controller: one item is highlighted, confirm presses it.
        readonly List<(Button button, System.Action act)> menu = new();
        int chosen; bool moved;
        float hintUntil, slow;
        int shownSpeed = -1; string shownStreet; bool shownFlying, shownLanding;

        // --- building ---
        T Add<T>(VisualElement parent, string css, Font font = null) where T : VisualElement, new()
        {
            var e = new T();
            foreach (var c in css.Split(' ')) if (c != "") e.AddToClassList(c);
            if (font) e.style.unityFontDefinition = FontDefinition.FromFont(font);
            parent.Add(e);
            if (e is not Button) e.pickingMode = PickingMode.Ignore;
            return e;
        }

        Label Text(VisualElement parent, string css, string words = "", Font font = null) { var l = Add<Label>(parent, css, font); l.text = words; return l; }

        Button Press(VisualElement parent, string css, string key, System.Action act)
        {
            var b = Add<Button>(parent, "button " + css, bold);
            b.text = Words.Get(key); b.focusable = false; b.name = key;
            b.clicked += () => { Game.Play("tap"); act(); };
            return b;
        }

        void OnEnable()
        {
            var doc = GetComponent<UIDocument>();
            own = Television.Fit(doc);
            root = doc.rootVisualElement;
            root.Clear();
            root.styleSheets.Add(style);
            root.AddToClassList("root");
            root.EnableInClassList("large", Television.Large);
            root.style.unityFontDefinition = FontDefinition.FromFont(text);
            root.pickingMode = PickingMode.Ignore;

            reader = new Reader(doc);
            safe = Add<VisualElement>(root, "root"); // clear of the camera cut-out
            hud = Add<VisualElement>(safe, "root");
            mini = Add<VisualElement>(hud, "mini");
            miniMap = Add<MapView>(mini, "mini-map");
            miniMap.Setup(mapPicture, false);
            arrow = Add<MapArrow>(mini, "arrow");
            street = Text(hud, "panel street");
            var s = Add<VisualElement>(hud, "panel speed");
            speed = Text(s, "speed-value", "0", bold); unit = Text(s, "speed-unit", Words.Get("km"));
            var bar = Add<VisualElement>(hud, "buttons");
            Press(bar, "", "home", Game.Home);
            Press(bar, "", "passport", () => Game.Show(Panel.Passport));
            Press(bar, "", "map", () => Game.Show(Panel.Map));
            if (Game.CanPhoto) Press(bar, "", "photo", () => Game.Show(Panel.Photo));
            Press(bar, "", "settings", () => Game.Show(Panel.Settings));
            fly = Press(hud, "fly main", "fly", () => Cart.Current.ToggleFlight());
            horn = Text(safe, "horn", Words.Get("horn"), bold); horn.name = "horn"; Shown(horn, false); // held like a D-pad, and read in the same place
            tag = Text(hud, "tag", "", bold);

            cameraPad = Add<PadView>(safe, "pad pad-left"); drivePad = Add<PadView>(safe, "pad pad-right");
            Reader.Name(cameraPad, Words.Get("set.camera")); Reader.Name(drivePad, Words.Get("set.drive"));

            card = Add<VisualElement>(safe, "panel card card-off");
            cardName = Text(card, "card-name", "", display); cardKind = Text(card, "card-kind"); cardStamp = Text(card, "card-stamp", "", bold);
            hint = Text(safe, "panel hint"); hint.style.opacity = 0;

            rental = Add<VisualElement>(safe, "panel rental");
            Text(rental, "rental-head", Words.Get("rental.head"), display); Text(rental, "rental-body", Words.Get("rental.body"));
            Press(rental, "main", "rental.go", () => Director.Current.Rent());

            BuildPassport(); BuildMap(); BuildSettings(); BuildCredits();
            photo = Add<VisualElement>(safe, "root");
            var pb = Add<VisualElement>(photo, "buttons");
            shoot = Press(pb, "main", "shoot", Shoot);
            Press(pb, "", "close", () => Game.Show(Panel.None));

            if (Controls.Television)
            {
                // Nobody can tap here, so the buttons give way to one line that says what the remote does.
                root.AddToClassList("tv");
                Shown(bar, false); Shown(fly, false); flyShown = false; Shown(pb, false); Shown(cameraPad, false); Shown(drivePad, false);
                safe.Add(prompts = new Prompts(bold));
            }
            fade = Add<VisualElement>(root, "fade");
            titleBox = Add<VisualElement>(root, "title-box");
            Text(titleBox, "title", Words.Get("title"), display); Text(titleBox, "title-sub", Words.Get(Game.Night ? "title.sub.night" : "title.sub"));
            skip = Text(root, "credit", Words.Get("credit"));

            Game.PhaseChanged += OnPhase; Game.PanelChanged += OnPanel; Game.Stopped += OnStop; Game.LeftPlace += OnLeave; Game.Hint += OnHint; Game.PageFilled += OnPage;
            Controls.TouchTaken = p => root.panel?.Pick(RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(p.x, UnityEngine.Screen.height - p.y))) != null;
            OnPhase(Game.Phase); OnPanel(Game.Panel);
        }

        void OnDisable()
        {
            Game.PhaseChanged -= OnPhase; Game.PanelChanged -= OnPanel; Game.Stopped -= OnStop; Game.LeftPlace -= OnLeave; Game.Hint -= OnHint; Game.PageFilled -= OnPage;
            Controls.CameraPad = Controls.DrivePad = Controls.HornPad = default; Controls.Horn = false; reader?.Close();
            if (own) Destroy(own);
        }

        VisualElement Sheet(string key, out VisualElement body)
        {
            var sheet = Add<VisualElement>(safe, "sheet");
            var top = Add<VisualElement>(sheet, "sheet-top");
            Text(top, "sheet-title", Words.Get(key), display);
            if (!Controls.Television) Press(top, "", "close", () => Game.Show(Panel.None));
            sheet.pickingMode = PickingMode.Position;
            body = sheet;
            return sheet;
        }

        void BuildPassport()
        {
            passport = Sheet("passport", out var body);
            passportSub = Text(body, "card-kind");
            pages = Add<VisualElement>(body, "pages");
        }

        void FillPassport()
        {
            var m = CityMap.Current;
            if (pageViews.Count == 0)
                foreach (var h in m.hoods)
                {
                    var box = Add<VisualElement>(pages, "page");
                    Text(box, "page-name", h.name, bold);
                    var row = Add<VisualElement>(box, "stamps");
                    var list = new List<VisualElement>();
                    for (var i = 0; i < CityMap.PageSize; i++) list.Add(Add<VisualElement>(row, "stamp"));
                    pageViews.Add((box, list, Text(box, "card-kind")));
                }
            var p = Passport.Current;
            p.Recount();
            var here = m.HoodAt(Cart.Current.transform.position);
            var started = 0;
            for (var i = 0; i < m.hoods.Length; i++)
            {
                var n = p.Count(i);
                if (n > 0) started++;
                var v = pageViews[i];
                v.box.EnableInClassList("page-here", i == here);
                v.box.EnableInClassList("page-full", n >= CityMap.PageSize);
                for (var k = 0; k < v.stamps.Count; k++) v.stamps[k].EnableInClassList("stamp-on", k < n);
                v.count.text = Words.Get("passport.page", Mathf.Min(n, CityMap.PageSize), CityMap.PageSize);
            }
            passportSub.text = Words.Get("passport.sub", p.Total, started);
        }

        void BuildMap()
        {
            map = Sheet("map", out var body);
            var view = Add<VisualElement>(body, "map-view");
            bigMap = Add<MapView>(view, "mini-map");
            bigMap.Setup(mapPicture, true);
            view.pickingMode = PickingMode.Position;
            view.RegisterCallback<PointerMoveEvent>(e => { if (e.pressedButtons != 0) bigMap.Drag(e.deltaPosition); });
            view.RegisterCallback<GeometryChangedEvent>(_ => bigMap.Apply()); // it has no size until first shown
            view.RegisterCallback<WheelEvent>(e => bigMap.Zoom(e.delta.y > 0 ? .9f : 1.1f));
            Text(body, "card-kind", Words.Get("credit"));
        }

        void BuildSettings()
        {
            menu.Clear();
            settings = Sheet("settings", out var body);
            var go = Add<VisualElement>(body, "row");
            Item(go, "passport", () => Game.Show(Panel.Passport));
            Item(go, "map", () => Game.Show(Panel.Map));
            if (Game.CanPhoto) Item(go, Controls.Television ? "photo.tv" : "photo", () => Game.Show(Panel.Photo));
            Item(go, "home.long", Game.Home);
            padRow = Add<VisualElement>(body, "row");
            Toggle(padRow, "set.camera", () => SaveGame.Current.data.cameraPad, v => SaveGame.Current.data.cameraPad = v);
            Toggle(padRow, "set.drive", () => SaveGame.Current.data.drivePad, v => SaveGame.Current.data.drivePad = v);
            controlRow = Add<VisualElement>(body, "row");
            var about = Add<VisualElement>(controlRow, "grow");
            Text(about, "", Words.Get("set.control")); controlText = Text(about, "card-kind");
            controlButton = Item(controlRow, "set.touch", SwitchControl);
            var both = Add<VisualElement>(body, "row");
            if (!Controls.Television) Toggle(both, "set.fly", () => SaveGame.Current.data.flyButton, v => SaveGame.Current.data.flyButton = v);
            Toggle(both, "set.motion", () => SaveGame.Current.data.reduceMotion, v => SaveGame.Current.data.reduceMotion = v);
            Toggle(both, "set.volume", () => SaveGame.Current.data.volume > 0, v => AudioListener.volume = SaveGame.Current.data.volume = v ? 1 : 0);
            var row = Add<VisualElement>(body, "row");
            if (!Controls.Television) Item(row, "view", () => { Game.Show(Panel.None); Controls.Now.view = true; });
            Item(row, "reset", () => { Game.Show(Panel.None); Cart.Current.ResetToRoad(); });
            Item(row, "credits", () => Game.Show(Panel.Credits));
            Text(body, "card-kind", Words.Get("credit"));
        }

        void BuildCredits()
        {
            credits = Sheet("credits", out var body);
            var columns = Add<VisualElement>(body, "columns");
            foreach (var part in new[] { "maps", "art", "tools" })
            {
                var box = Add<VisualElement>(columns, "column");
                if (part == "maps") box.AddToClassList("column-wide");
                Text(box, "page-name", Words.Get("credits." + part), bold);
                Text(box, "card-kind", Words.Get($"credits.{part}.text"));
            }
        }

        Button Item(VisualElement row, string key, System.Action act)
        {
            var b = Press(row, "", key, act);
            menu.Add((b, act));
            return b;
        }

        void Choose(int i, int step = 1)
        {
            chosen = (i + menu.Count) % menu.Count;
            while (menu[chosen].button.parent.style.display == DisplayStyle.None) chosen = (chosen + step + menu.Count) % menu.Count;
            for (var k = 0; k < menu.Count; k++) menu[k].button.EnableInClassList("chosen", k == chosen && !Controls.Touching);
        }

        /// <summary>Up or down: the nearest button in the next row that shows.</summary>
        void Row(int step)
        {
            var from = menu[chosen].button; var i = chosen;
            do i = (i + step + menu.Count) % menu.Count; while (i != chosen && (menu[i].button.parent == from.parent || menu[i].button.parent.style.display == DisplayStyle.None));
            var row = menu[i].button.parent; var best = i; var near = float.MaxValue;
            for (var k = 0; k < menu.Count; k++)
            {
                if (menu[k].button.parent != row) continue;
                var d = Mathf.Abs(menu[k].button.worldBound.center.x - from.worldBound.center.x);
                if (d < near) { near = d; best = k; }
            }
            Choose(best);
        }

        void Menu(in DriveInput c)
        {
            int across = c.pan.x > .5f ? 1 : c.pan.x < -.5f ? -1 : 0, down = c.pan.y < -.5f ? 1 : c.pan.y > .5f ? -1 : 0;
            if (Mathf.Abs(c.pan.x) > Mathf.Abs(c.pan.y)) down = 0; else across = 0;
            if (!moved && across != 0) Choose(chosen + across, across);
            if (!moved && down != 0) Row(down);
            moved = across != 0 || down != 0;
            if (c.confirm) { Game.Play("tap"); menu[chosen].act(); }
        }

        void Toggle(VisualElement row, string key, System.Func<bool> get, System.Action<bool> set)
        {
            Reader.Name(Text(row, row.childCount == 0 ? "grow label first" : "grow label", Words.Get(key)), ""); // the switch itself says it
            Button b = null;
            void Show() { b.text = Words.Get(get() ? "set.on" : "set.off"); Reader.Name(b, $"{Words.Get(key)}: {b.text}"); }
            b = Item(row, "set.on", () => { set(!get()); SaveGame.Current.Write(); Show(); });
            Show();
        }

        // --- D-pads and controllers ---
        /// <summary>Changes between the touchscreen and a paired controller, but only if there is one.</summary>
        void SwitchControl()
        {
            var d = SaveGame.Current.data;
            d.controller = !d.controller && Gamepad.current != null;
            SaveGame.Current.Write();
            ShowControl();
        }

        void ShowControl()
        {
            var touch = Television.Touch; // a television has none, so these rows would mean nothing
            Shown(padRow, touch); Shown(controlRow, touch);
            var pad = Gamepad.current;
            var on = SaveGame.Current.data.controller;
            controlButton.text = Words.Get(on ? "set.pad" : "set.touch");
            controlText.text = pad == null ? Words.Get("set.pad.none") : Words.Get(on ? "set.pad.on" : "set.pad.found", pad.displayName);
        }

        /// <summary>Says what the remote or controller does at this moment. Rebuilt only when that changes.</summary>
        void Prompt()
        {
            var cart = Cart.Current; var d = Director.Current;
            bool skip = Game.Phase == Phase.Arrival && d && d.Skippable, air = cart && cart.Flying, landing = air && cart.Landing;
            var pad = Gamepad.current;
            var now = (int)Game.Phase | (int)Game.Panel << 3 | (skip ? 64 : 0) | (air ? 128 : 0) | (landing ? 256 : 0) | (Controls.Remote ? 512 : 0) | (Controls.Rolling ? 1024 : 0) | (pad == null ? 0 : pad.deviceId << 11);
            if (now == prompted) return;
            prompted = now;
            if (Game.Panel == Panel.Settings) prompts.Set((Sign.Click, "do.choose"), (Sign.Back, "close"));
            else if (Game.Panel == Panel.Map) prompts.Set((Sign.Click, "do.zoom"), (Sign.Back, "close"));
            else if (Game.Panel != Panel.None) prompts.Set((Sign.Back, "close"));
            else if (Game.Phase == Phase.Rental) prompts.Set((Sign.Click, "rental.go"));
            else if (skip) prompts.Set((Sign.Click, "skip"));
            else if (Game.Phase is not (Phase.FirstDrive or Phase.Free)) prompts.Set();
            else if (air) prompts.Set((Sign.Go, "do.climb"), (Sign.Fly, landing ? "landing" : "land"), (Sign.Menu, "do.menu"));
            else if (Controls.Remote) prompts.Set((Sign.Go, Controls.Rolling ? "do.stop" : "do.go"), (Sign.Fly, "fly"), (Sign.Menu, "do.menu"));
            else prompts.Set((Sign.Fly, "fly"), (Sign.Map, "map"), (Sign.Menu, "do.menu"));
        }

        void Pads()
        {
            if (Controls.Television) { Prompt(); return; }
            var area = UnityEngine.Screen.safeArea; var size = new Vector2Int(UnityEngine.Screen.width, UnityEngine.Screen.height);
            var k = root.worldBound.width / size.x; // panel units in a pixel
            if (k > 0 && (area != safeArea || size != screen))
            {
                safeArea = area; screen = size;
                safe.style.left = area.xMin * k; safe.style.right = (size.x - area.xMax) * k;
            }
            var pad = Gamepad.current != null; var d = SaveGame.Current.data;
            if (pad != hadController)
            {
                hadController = pad;
                if (Game.Panel == Panel.Settings) ShowControl();
                // Losing the controller must never leave the player without controls.
                if (!pad && d.controller && Game.Phase is Phase.FirstDrive or Phase.Free) Say(Words.Get("hint.pad.lost"));
            }
            var playing = (Game.Phase is Phase.FirstDrive or Phase.Free) && Game.Panel is Panel.None or Panel.Photo && Television.Touch;
            Place(cameraPad, playing && (d.controller ? !pad : d.cameraPad), k, ref Controls.CameraPad, Controls.CameraPress);
            // With no Fly button the pad takes the corner. In the air the button stays, or there would be no way down.
            var button = d.flyButton || Cart.Current && Cart.Current.Flying;
            if (button != flyShown) { flyShown = button; Shown(fly, button); drivePad.EnableInClassList("pad-corner", !button); horn.EnableInClassList("horn-corner", !button); }
            Place(drivePad, playing && (d.controller ? !pad : d.drivePad), k, ref Controls.DrivePad, Controls.DrivePress);
            var honk = Controls.DrivePad.radius > 0 && Game.CanDrive;
            if (honk != hornShown) { hornShown = honk; Shown(horn, honk); }
            Controls.HornPad = honk ? Spot(horn, k) : default;
            if (Controls.Horn != hornHeld) { hornHeld = Controls.Horn; horn.EnableInClassList("horn-held", hornHeld); }
        }
        bool hornShown, hornHeld;

        /// <summary>Where a round element is, in screen pixels.</summary>
        Pad Spot(VisualElement e, float k) { var b = e.worldBound; return k > 0 && b.width > 0 ? new Pad { centre = new Vector2(b.center.x / k, screen.y - b.center.y / k), radius = b.width * .5f / k } : default; }

        void Place(PadView view, bool on, float k, ref Pad pad, Vector2 press)
        {
            view.Show(on, press);
            pad = on ? Spot(view, k) : default;
        }

        // --- events ---
        static void Shown(VisualElement e, bool on) => e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;

        void OnPhase(Phase p)
        {
            Shown(rental, p == Phase.Rental);
            Refresh();
            var on = SaveGame.Current.RentedOn;
            tag.text = Words.Get("tag", on);
            Shown(tag, p == Phase.FirstDrive && on != "");
        }

        void OnPanel(Panel s)
        {
            Shown(passport, s == Panel.Passport); Shown(map, s == Panel.Map); Shown(photo, s == Panel.Photo); Shown(settings, s == Panel.Settings); Shown(credits, s == Panel.Credits);
            if (s == Panel.Passport) FillPassport();
            if (s == Panel.Settings) { moved = true; ShowControl(); Choose(0); }
            if (s == Panel.None && Television.Touch && Gamepad.current == null && !SaveGame.Current.data.drivePad && !SaveGame.Current.data.controller) Say(Words.Get("hint.pad.off"));
            if (s == Panel.Map) bigMap.Centre(Cart.Current.transform.position);
            Refresh();
        }

        void Refresh() => Shown(hud, Game.Phase is Phase.FirstDrive or Phase.Free && Game.Panel == Panel.None);

        void OnStop(CityMap.Place p, bool isNew)
        {
            cardName.text = p.name;
            var kind = char.ToUpperInvariant(p.kind[0]) + p.kind.Substring(1);
            cardKind.text = p.address == "" ? kind : $"{kind} · {p.address}";
            var n = p.hood >= 0 ? Mathf.Min(Passport.Current.Count(p.hood), CityMap.PageSize) : 0;
            cardStamp.text = !isNew || p.hood < 0 ? Words.Get("card.old") : $"{Words.Get("card.new")} · {Words.Get("card.count", n, CityMap.PageSize, CityMap.Current.hoods[p.hood].name)}";
            card.RemoveFromClassList("card-off");
            Reader.Say($"{cardName.text}. {cardStamp.text}");
        }

        void OnLeave() => card.AddToClassList("card-off");
        void OnPage(int hood) => Say(Words.Get("page.full", CityMap.Current.hoods[hood].name));
        void OnHint(string key)
        {
            var pad = Gamepad.current;
            if (Controls.Television && key is "hint.drive" or "hint.fly") Say(Controls.Remote || pad == null ? Words.Get(key + ".remote") : Words.Get(key + ".pad", pad.buttonWest.displayName));
            else Say(Words.Get(key == "hint.drive" && pad != null ? "hint.drive.pad" : key));
        }
        void Say(string t) { hint.text = t; hint.style.opacity = 1; hintUntil = Time.time + 6; Reader.Say(t); }

        // --- every frame ---
        void Update()
        {
            var d = Director.Current;
            if (d)
            {
                fade.style.opacity = Mathf.Clamp01(d.Fade); titleBox.style.opacity = d.Title; skip.style.opacity = d.Title;
            }
            if (hintUntil > 0 && Time.time > hintUntil) { hint.style.opacity = 0; hintUntil = 0; }
            Shortcuts(); Pads(); reader.Tick();
            var cart = Cart.Current;
            if (!cart || CityMap.Current == null) return;
            if (Game.Panel == Panel.Map)
            {
                bigMap.Drag(new Vector2(-Controls.Now.pan.x, Controls.Now.pan.y) * (700 * Time.deltaTime));
                if (Controls.Television && Controls.Now.confirm) bigMap.Step();
                bigMap.Zoom(1 + Controls.Now.zoom * Time.deltaTime * 1.5f);
            }
            if (hud.style.display == DisplayStyle.None) return;
            miniMap.Follow(cart.transform.position, 105, 105);
            arrow.style.rotate = new Rotate(cart.Yaw);
            if (Time.time < slow) return;
            slow = Time.time + .1f;
            if (cart.Flying != shownFlying || cart.Landing != shownLanding)
            {
                shownFlying = cart.Flying; shownLanding = cart.Landing;
                fly.text = Words.Get(!shownFlying ? "fly" : shownLanding ? "landing" : "land"); unit.text = Words.Get(shownFlying ? "m" : "km");
            }
            var v = Mathf.RoundToInt(cart.Flying ? cart.Altitude : Mathf.Abs(cart.Speed) * 3.6f);
            if (v != shownSpeed) { shownSpeed = v; speed.text = v.ToString(); }
            var name = CityMap.Current.NearestRoad(cart.transform.position, out var r, out _, out _, 4, 1) && r.name != "" ? r.name : shownStreet;
            if (name != shownStreet) { shownStreet = name; street.text = name; }
        }

        void Shortcuts()
        {
            var c = Controls.Now;
            if (Game.Phase is not (Phase.FirstDrive or Phase.Free)) return;
            if (Game.Panel != Panel.None)
            {
                if (Game.Panel == Panel.Photo && c.confirm && !Controls.Television) Shoot();
                if (Game.Panel == Panel.Settings) { Menu(c); if (Game.Panel != Panel.Settings) return; }
                if (c.back || c.map && Game.Panel == Panel.Map || c.passport && Game.Panel == Panel.Passport || c.photo && Game.Panel == Panel.Photo) Game.Show(Panel.None);
            }
            else if (c.map) Game.Show(Panel.Map);
            else if (c.passport) Game.Show(Panel.Passport);
            else if (c.photo && Game.CanPhoto) Game.Show(Panel.Photo);
            else if (c.back) Game.Show(Panel.Settings);
        }

        void Shoot() => StartCoroutine(TakePhoto());

        System.Collections.IEnumerator TakePhoto()
        {
            Shown(safe, false); // the D-pads must not be in the picture either
            yield return new WaitForEndOfFrame();
            var shot = ScreenCapture.CaptureScreenshotAsTexture();
            var png = shot.EncodeToPNG();
            Destroy(shot);
            Shown(safe, true);
            Game.Play("shutter");
            if (Album.Save != null) Album.Save(png, kept => { if (this) Say(Words.Get(kept ? "saved" : "saved.no")); });
            else { System.IO.File.WriteAllBytes(System.IO.Path.Combine(Application.persistentDataPath, $"SixCity-{System.DateTime.Now:yyyyMMdd-HHmmss}.png"), png); Say(Words.Get("saved")); }
        }
    }

    /// <summary>A plain rounded cross on a soft glass disc. The arm being pressed glows and the centre leans with the thumb. Input is read elsewhere.</summary>
    public sealed class PadView : VisualElement
    {
        static readonly Color Disc = new(.086f, .078f, .067f, .34f), Rim = new(.957f, .918f, .835f, .16f), Cross = new(.957f, .918f, .835f, .2f), Edge = new(.957f, .918f, .835f, .34f),
            Lit = new(.878f, .388f, .227f, .92f), Dish = new(.086f, .078f, .067f, .3f), Thumb = new(.957f, .918f, .835f, .6f);
        const float Reach = .8f, Half = .25f, Corner = .1f; // of the radius: arm length, half its width, and its rounding
        Vector2 press;
        bool shown = true;

        public PadView() => generateVisualContent += Draw;

        public void Show(bool on, Vector2 now)
        {
            if (on != shown) { shown = on; style.display = on ? DisplayStyle.Flex : DisplayStyle.None; }
            if (on && now != press) { press = now; MarkDirtyRepaint(); }
        }

        void Draw(MeshGenerationContext c)
        {
            var p = c.painter2D; var r = contentRect.width / 2; var mid = new Vector2(r, r);
            p.fillColor = Disc; p.strokeColor = Rim; p.lineWidth = 2;
            p.BeginPath(); p.Arc(mid, r - 2, 0, 360); p.Fill(); p.Stroke();

            // The cross is one outline, so its arms never show a seam where they meet.
            p.fillColor = Cross; p.strokeColor = Edge; p.BeginPath();
            for (var i = 0; i < 4; i++)
            {
                var dir = i switch { 0 => Vector2.up, 1 => Vector2.left, 2 => Vector2.down, _ => Vector2.right }; var side = new Vector2(-dir.y, dir.x);
                Vector2 a = mid + (dir * Reach - side * Half) * r, b = mid + (dir * Reach + side * Half) * r, inner = mid + (dir + side) * (Half * r);
                if (i == 0) p.MoveTo(mid + (dir * .5f - side * Half) * r);
                p.ArcTo(a, b, Corner * r); p.ArcTo(b, inner, Corner * r); p.ArcTo(inner, inner + side * r, Corner * .6f * r);
            }
            p.ClosePath(); p.Fill(); p.Stroke();

            Arm(p, mid, r, Vector2.right, press.x); Arm(p, mid, r, Vector2.left, -press.x);
            Arm(p, mid, r, Vector2.up, -press.y); Arm(p, mid, r, Vector2.down, press.y); // the panel's y runs down
            p.fillColor = Dish; p.BeginPath(); p.Arc(mid, r * .19f, 0, 360); p.Fill();
            p.fillColor = Thumb; p.BeginPath(); p.Arc(mid + new Vector2(press.x, -press.y) * (r * .09f), r * .1f, 0, 360); p.Fill();
        }

        static void Arm(Painter2D p, Vector2 mid, float r, Vector2 dir, float amount)
        {
            if (amount <= .02f) return;
            var side = new Vector2(-dir.y, dir.x); var ink = Lit; ink.a *= Mathf.Clamp01(amount * 1.6f);
            Vector2 a = mid + (dir * Reach - side * Half) * r, b = mid + (dir * Reach + side * Half) * r;
            p.fillColor = ink; p.BeginPath(); p.MoveTo(mid + (dir - side) * (Half * r));
            p.ArcTo(a, b, Corner * r); p.ArcTo(b, mid + (dir + side) * (Half * r), Corner * r); p.LineTo(mid + (dir + side) * (Half * r)); p.ClosePath(); p.Fill();
        }
    }

    /// <summary>The player marker.</summary>
    public sealed class MapArrow : VisualElement
    {
        public MapArrow()
        {
            style.width = style.height = 34; style.left = style.top = 105 - 17 - 3;
            generateVisualContent += c =>
            {
                var p = c.painter2D;
                p.fillColor = new Color(.878f, .388f, .227f); p.strokeColor = new Color(1, .97f, .92f); p.lineWidth = 2.5f; p.lineJoin = LineJoin.Round;
                p.BeginPath(); p.MoveTo(new Vector2(17, 3)); p.LineTo(new Vector2(28, 30)); p.LineTo(new Vector2(17, 24)); p.LineTo(new Vector2(6, 30)); p.ClosePath(); p.Fill(); p.Stroke();
            };
        }
    }

    /// <summary>The city picture, moved under a window. The big version also marks places, pads and the player.</summary>
    public sealed class MapView : VisualElement
    {
        float scale = .62f, w, h;
        Vector2 at;
        bool big;

        public void Setup(Texture2D picture, bool isBig)
        {
            big = isBig; w = picture.width; h = picture.height; scale = isBig ? 1f : .62f;
            style.backgroundImage = picture;
            style.width = w; style.height = h;
            style.transformOrigin = new TransformOrigin(0, 0);
            pickingMode = PickingMode.Ignore;
            if (big) generateVisualContent += Marks;
        }

        static Vector2 Pixel(Vector3 p, float height) { var m = CityMap.Current; return new Vector2((p.x - m.pictureCorner.x) * m.picturePixelsPerMetre, height - (p.z - m.pictureCorner.y) * m.picturePixelsPerMetre); }

        public void Follow(Vector3 p, float cx, float cy)
        {
            var q = Pixel(p, h) * scale;
            style.scale = new Scale(new Vector2(scale, scale));
            style.translate = new Translate(cx - q.x, cy - q.y);
        }

        public void Centre(Vector3 p) { at = Pixel(p, h); MarkDirtyRepaint(); schedule.Execute(Apply); }
        public void Drag(Vector2 d) { if (d == Vector2.zero) return; at -= d / scale; Apply(); }
        public void Zoom(float k) { if (Mathf.Approximately(k, 1)) return; scale = Mathf.Clamp(scale * k, .18f, 2.6f); Apply(); }

        /// <summary>For a remote, which has one button to spare: closer, closer still, then the whole city.</summary>
        public void Step() { scale = scale < .3f ? 1 : scale < 1.5f ? 2 : .22f; Apply(); }

        public void Apply()
        {
            at.x = Mathf.Clamp(at.x, 0, w); at.y = Mathf.Clamp(at.y, 0, h);
            var r = parent.contentRect;
            style.scale = new Scale(new Vector2(scale, scale));
            style.translate = new Translate(r.width / 2 - at.x * scale, r.height / 2 - at.y * scale);
        }

        void Marks(MeshGenerationContext c)
        {
            var m = CityMap.Current;
            if (m == null || !Cart.Current) return;
            var p = c.painter2D;
            void Dot(Vector3 q, float r, Color col) { var x = Pixel(q, h); p.fillColor = col; p.BeginPath(); p.Arc(x, r, 0, 360); p.Fill(); }
            foreach (var q in m.places) if (!SaveGame.Current.Has(q.id)) Dot(q.pos, 2.4f, new Color(.957f, .918f, .835f, .5f));
            foreach (var q in m.places) if (SaveGame.Current.Has(q.id)) Dot(q.pos, 5, new Color(.949f, .702f, .239f));
            p.strokeColor = new Color(.957f, .918f, .835f); p.lineWidth = 2;
            foreach (var q in m.pads) { p.BeginPath(); p.Arc(Pixel(q, h), 6, 0, 360); p.Stroke(); }
            Dot(Cart.Current.transform.position, 12, new Color(1, .97f, .92f)); Dot(Cart.Current.transform.position, 8.5f, new Color(.878f, .388f, .227f));
        }
    }
}
