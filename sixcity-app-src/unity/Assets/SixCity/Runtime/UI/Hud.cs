using System.Collections.Generic;
using SixCity.Core;
using SixCity.Places;
using SixCity.Story;
using SixCity.Vehicle;
using UnityEngine;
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

        VisualElement root, hud, fade, titleBox, rental, card, passport, pages, map, photo, settings, arrow, mini;
        MapView miniMap, bigMap;
        Label street, speed, unit, hint, cardName, cardKind, cardStamp, tag, passportSub, skip;
        Button fly, shoot;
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
            root = doc.rootVisualElement;
            root.Clear();
            root.styleSheets.Add(style);
            root.AddToClassList("root");
            root.style.unityFontDefinition = FontDefinition.FromFont(text);
            root.pickingMode = PickingMode.Ignore;

            hud = Add<VisualElement>(root, "root");
            mini = Add<VisualElement>(hud, "mini");
            miniMap = Add<MapView>(mini, "mini-map");
            miniMap.Setup(mapPicture, false);
            arrow = Add<MapArrow>(mini, "arrow");
            street = Text(hud, "panel street");
            var s = Add<VisualElement>(hud, "panel speed");
            speed = Text(s, "speed-value", "0", bold); unit = Text(s, "speed-unit", Words.Get("km"));
            var bar = Add<VisualElement>(hud, "buttons");
            Press(bar, "", "passport", () => Game.Show(Panel.Passport));
            Press(bar, "", "map", () => Game.Show(Panel.Map));
            Press(bar, "", "photo", () => Game.Show(Panel.Photo));
            Press(bar, "", "settings", () => Game.Show(Panel.Settings));
            fly = Press(hud, "fly main", "fly", () => Cart.Current.ToggleFlight());
            tag = Text(hud, "tag", "", bold);

            card = Add<VisualElement>(root, "panel card card-off");
            cardName = Text(card, "card-name", "", display); cardKind = Text(card, "card-kind"); cardStamp = Text(card, "card-stamp", "", bold);
            hint = Text(root, "panel hint"); hint.style.opacity = 0;

            rental = Add<VisualElement>(root, "panel rental");
            Text(rental, "rental-head", Words.Get("rental.head"), display); Text(rental, "rental-body", Words.Get("rental.body"));
            Press(rental, "main", "rental.go", () => Director.Current.Rent());

            BuildPassport(); BuildMap(); BuildSettings();
            photo = Add<VisualElement>(root, "root");
            var pb = Add<VisualElement>(photo, "buttons");
            shoot = Press(pb, "main", "shoot", Shoot);
            Press(pb, "", "close", () => Game.Show(Panel.None));

            fade = Add<VisualElement>(root, "fade");
            titleBox = Add<VisualElement>(root, "title-box");
            Text(titleBox, "title", Words.Get("title"), display); Text(titleBox, "title-sub", Words.Get("title.sub"));
            skip = Text(root, "credit", Words.Get("credit"));

            Game.PhaseChanged += OnPhase; Game.PanelChanged += OnPanel; Game.Stopped += OnStop; Game.LeftPlace += OnLeave; Game.Hint += OnHint; Game.PageFilled += OnPage;
            Controls.TouchTaken = p => root.panel?.Pick(RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(p.x, UnityEngine.Screen.height - p.y))) != null;
            OnPhase(Game.Phase); OnPanel(Game.Panel);
        }

        void OnDisable()
        {
            Game.PhaseChanged -= OnPhase; Game.PanelChanged -= OnPanel; Game.Stopped -= OnStop; Game.LeftPlace -= OnLeave; Game.Hint -= OnHint; Game.PageFilled -= OnPage;
        }

        VisualElement Sheet(string key, out VisualElement body)
        {
            var sheet = Add<VisualElement>(root, "sheet");
            var top = Add<VisualElement>(sheet, "sheet-top");
            Text(top, "sheet-title", Words.Get(key), display);
            Press(top, "", "close", () => Game.Show(Panel.None));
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
            Item(go, "photo", () => Game.Show(Panel.Photo));
            Toggle(body, "set.motion", () => SaveGame.Current.data.reduceMotion, v => SaveGame.Current.data.reduceMotion = v);
            Toggle(body, "set.volume", () => SaveGame.Current.data.volume > 0, v => AudioListener.volume = SaveGame.Current.data.volume = v ? 1 : 0);
            var row = Add<VisualElement>(body, "row");
            Item(row, "view", () => { Game.Show(Panel.None); Controls.Now.view = true; });
            Item(row, "reset", () => { Game.Show(Panel.None); Cart.Current.ResetToRoad(); });
            Text(body, "card-kind", Words.Get("credit"));
        }

        Button Item(VisualElement row, string key, System.Action act)
        {
            var b = Press(row, "", key, act);
            menu.Add((b, act));
            return b;
        }

        void Choose(int i)
        {
            chosen = (i + menu.Count) % menu.Count;
            for (var k = 0; k < menu.Count; k++) menu[k].button.EnableInClassList("chosen", k == chosen && !Controls.Touching);
        }

        void Menu(in DriveInput c)
        {
            var step = c.pan.x > .5f || c.pan.y < -.5f ? 1 : c.pan.x < -.5f || c.pan.y > .5f ? -1 : 0;
            if (step != 0 && !moved) Choose(chosen + step);
            moved = step != 0;
            if (c.confirm) { Game.Play("tap"); menu[chosen].act(); }
        }

        void Toggle(VisualElement body, string key, System.Func<bool> get, System.Action<bool> set)
        {
            var row = Add<VisualElement>(body, "row");
            Text(row, "grow", Words.Get(key));
            Button b = null;
            b = Item(row, "set.on", () => { set(!get()); SaveGame.Current.Write(); b.text = Words.Get(get() ? "set.on" : "set.off"); });
            b.text = Words.Get(get() ? "set.on" : "set.off");
        }

        // --- events ---
        static void Shown(VisualElement e, bool on) => e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;

        void OnPhase(Phase p)
        {
            Shown(rental, p == Phase.Rental);
            Refresh();
            var on = SaveGame.Current.data.rentedOn;
            tag.text = Words.Get("tag", on);
            Shown(tag, p == Phase.FirstDrive && on != "");
        }

        void OnPanel(Panel s)
        {
            Shown(passport, s == Panel.Passport); Shown(map, s == Panel.Map); Shown(photo, s == Panel.Photo); Shown(settings, s == Panel.Settings);
            if (s == Panel.Passport) FillPassport();
            if (s == Panel.Settings) { moved = true; Choose(0); }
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
        }

        void OnLeave() => card.AddToClassList("card-off");
        void OnPage(int hood) => Say(Words.Get("page.full", CityMap.Current.hoods[hood].name));
        void OnHint(string key) => Say(Words.Get(key == "hint.drive" && UnityEngine.InputSystem.Gamepad.current != null ? "hint.drive.pad" : key));
        void Say(string t) { hint.text = t; hint.style.opacity = 1; hintUntil = Time.time + 6; }

        // --- every frame ---
        void Update()
        {
            var d = Director.Current;
            if (d)
            {
                fade.style.opacity = Mathf.Clamp01(d.Fade); titleBox.style.opacity = d.Title; skip.style.opacity = d.Title;
            }
            if (hintUntil > 0 && Time.time > hintUntil) { hint.style.opacity = 0; hintUntil = 0; }
            Shortcuts();
            var cart = Cart.Current;
            if (!cart || CityMap.Current == null) return;
            if (Game.Panel == Panel.Map)
            {
                bigMap.Drag(new Vector2(-Controls.Now.pan.x, Controls.Now.pan.y) * (700 * Time.deltaTime));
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
                if (Game.Panel == Panel.Photo && c.confirm) Shoot();
                if (Game.Panel == Panel.Settings) { Menu(c); if (Game.Panel != Panel.Settings) return; }
                if (c.back || c.map && Game.Panel == Panel.Map || c.passport && Game.Panel == Panel.Passport || c.photo && Game.Panel == Panel.Photo) Game.Show(Panel.None);
            }
            else if (c.map) Game.Show(Panel.Map);
            else if (c.passport) Game.Show(Panel.Passport);
            else if (c.photo) Game.Show(Panel.Photo);
            else if (c.back) Game.Show(Panel.Settings);
        }

        void Shoot() => StartCoroutine(TakePhoto());

        System.Collections.IEnumerator TakePhoto()
        {
            Shown(photo, false);
            yield return new WaitForEndOfFrame();
            var name = System.IO.Path.Combine(Application.persistentDataPath, $"SixCity-{System.DateTime.Now:yyyyMMdd-HHmmss}.png");
            ScreenCapture.CaptureScreenshot(Application.isMobilePlatform ? System.IO.Path.GetFileName(name) : name);
            yield return null;
            Shown(photo, Game.Panel == Panel.Photo);
            Game.Play("shutter");
            Say(Words.Get("saved"));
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
