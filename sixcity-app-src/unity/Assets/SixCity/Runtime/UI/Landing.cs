using SixCity.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace SixCity.UI
{
    /// <summary>
    /// The first screen: a card for each city, with its day and its night. A city that does not come with the app shows a download first.
    /// Held upright on a phone; sideways screens get the cards side by side.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class Landing : MonoBehaviour
    {
        [System.Serializable] public sealed class Pictures { public City city; public Texture2D day, night; }
        public StyleSheet style;
        public Font display, text, bold;
        public Pictures[] pictures;

        sealed class Card
        {
            public City city; public Pictures art; public CityPack pack;
            public Button day, night, get, remove; public Label note; public VisualElement face, bar, fill, row;
            public CityPack.State shown = (CityPack.State)(-1); public string problem; public int step = -1; public bool sure, dark;
        }

        readonly System.Collections.Generic.List<Card> cards = new();
        readonly System.Collections.Generic.List<Button> stops = new(); // what a remote can reach, in order
        VisualElement root, page, veil; Label wait;
        PanelSettings own; Reader reader;
        Button chosen; bool moved, picked; Vector2Int screen; Rect area;

        T Add<T>(VisualElement parent, string css, Font font = null) where T : VisualElement, new()
        {
            var e = new T();
            foreach (var c in css.Split(' ')) e.AddToClassList(c);
            if (font) e.style.unityFontDefinition = FontDefinition.FromFont(font);
            if (e is not Button) e.pickingMode = PickingMode.Ignore;
            parent.Add(e);
            return e;
        }

        Label Text(VisualElement parent, string css, string words, Font font) { var l = Add<Label>(parent, css, font); l.text = words; return l; }

        void OnEnable()
        {
            var doc = GetComponent<UIDocument>();
            own = Television.Fit(doc);
            root = doc.rootVisualElement;
            reader = new Reader(doc);
            root.Clear(); root.styleSheets.Add(style); root.AddToClassList("land");
            page = Add<VisualElement>(root, "page");
            var top = Add<VisualElement>(page, "top");
            Text(top, "brand", Words.Get("title"), display);
            Text(top, "ask", Words.Get("land.head"), text);
            var list = Add<VisualElement>(page, "cards");
            cards.Clear();
            foreach (var p in pictures) if (p.city.Pack() is not { Offered: false }) Make(list, p);
            var n = SaveGame.Current.data.stamps.Count;
            Text(page, "foot", n == 0 ? Words.Get("credit") : n == 1 ? Words.Get("land.one") : Words.Get("land.stamps", n), text);
            veil = Add<VisualElement>(root, "veil"); veil.style.opacity = 0;
            wait = Add<Label>(veil, "wait", display); wait.text = Words.Get("land.wait");
            foreach (var c in cards) Refresh(c);
        }

        Button Press(VisualElement parent, Card c, string css, string key, System.Action act)
        {
            var b = Add<Button>(parent, css, bold);
            b.focusable = false; b.text = Words.Get(key); b.name = c.city == City.Toronto ? key : $"{key}@{c.city.Id()}";
            b.clicked += act;
            return b;
        }

        void Make(VisualElement list, Pictures art)
        {
            var c = new Card { city = art.city, art = art, pack = art.city.Pack() };
            cards.Add(c);
            c.face = Add<VisualElement>(list, "card");
            if (art.day) c.face.style.backgroundImage = new StyleBackground(art.day);
            Add<VisualElement>(c.face, "shade").style.backgroundImage = new StyleBackground(Shade());
            var words = Add<VisualElement>(c.face, "words");
            Text(words, "name", Words.Of(c.city, "land.name"), display);
            Text(words, "about", Words.Of(c.city, "land.sub"), text);
            c.row = Add<VisualElement>(c.face, "row");
            c.day = Press(c.row, c, "go", "land.day", () => Pick(Adventure.Day, c.city));
            c.night = Press(c.row, c, "go dark", "land.night", () => Pick(Adventure.Night, c.city));
            if (c.pack == null) return;
            c.bar = Add<VisualElement>(c.row, "bar"); c.fill = Add<VisualElement>(c.bar, "fill");
            c.get = Press(c.row, c, "go", "pack.get", () => Fetch(c));
            c.note = Text(c.face, "note", "", text);
            c.remove = Press(c.face, c, "remove", "pack.remove", () =>
            {
                if (!c.sure) { c.sure = true; c.remove.text = Words.Get("pack.sure", Mb(c.pack.Size)); return; }
                c.pack.Remove(); Refresh(c);
            });
        }

        static Texture2D shade;
        /// <summary>A soft dark fade behind the words, so that they read on any picture.</summary>
        static Texture2D Shade()
        {
            if (shade) return shade;
            const int n = 64;
            shade = new Texture2D(1, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            for (var i = 0; i < n; i++) shade.SetPixel(0, i, new Color(.055f, .052f, .045f, .9f * Mathf.SmoothStep(1, 0, i / (n - 1f))));
            shade.Apply(false, true);
            return shade;
        }

        static long Mb(double bytes) => (long)System.Math.Ceiling(bytes / 1e6);

        void Fetch(Card c)
        {
            if (c.pack.Now == CityPack.State.Loading) c.pack.Cancel();
            else c.pack.Begin();
        }

        static void Show(VisualElement e, bool on) { if (e != null) e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None; }

        /// <summary>Puts a card in step with its download.</summary>
        void Refresh(Card c)
        {
            var p = c.pack;
            var ready = p == null || p.Installed; var now = p?.Now ?? CityPack.State.Ready;
            if (now != c.shown || p?.Problem != c.problem)
            {
                c.shown = now; c.problem = p?.Problem; c.step = -1; c.sure = false;
                Show(c.day, ready); Show(c.night, ready); Show(c.get, !ready); Show(c.bar, now == CityPack.State.Loading);
                Show(c.remove, p is { contents: not null } && ready); Show(c.note, !ready);
                if (p != null)
                {
                    c.get.text = Words.Get(now switch { CityPack.State.Loading => "pack.stop", CityPack.State.Failed => "pack.again", _ => p.Progress > 0 ? "pack.on" : "pack.get" });
                    c.remove.text = Words.Get("pack.remove");
                    c.note.text = p.Problem != null ? Words.Get(p.Problem) : Words.Get("pack.size", Mb(p.Size));
                }
                stops.Clear();
                foreach (var k in cards) foreach (var b in new[] { k.day, k.night, k.get, k.remove }) if (b != null && b.style.display != DisplayStyle.None) stops.Add(b);
                if (chosen != null && !stops.Contains(chosen)) chosen = ready ? c.day : c.get ?? stops[0];
            }
            if (now != CityPack.State.Loading) return;
            var step = Mathf.FloorToInt(p.Progress * 400); if (step == c.step) return; // text changes a few times a second at most
            c.step = step;
            c.fill.style.width = Length.Percent(step / 4f);
            c.note.text = Words.Get("pack.progress", Mb(p.Progress * (double)p.Size), Mb(p.Size));
        }

        // Playing comes first: a download stops when a city opens and goes on from there next time.
        void OnDisable() { foreach (var c in cards) if (c.pack is { Now: CityPack.State.Loading }) c.pack.Cancel(); reader?.Close(); if (own) Destroy(own); }

        void Pick(Adventure a, City city)
        {
            if (picked || !city.Ready()) return;
            picked = true;
            veil.style.opacity = 1;
            Game.Pick(a, city);
        }

        void Update()
        {
            foreach (var c in cards) if (c.pack != null) Refresh(c);
            reader.Tick();
            var size = new Vector2Int(Screen.width, Screen.height);
            if ((size != screen || Screen.safeArea != area) && root.worldBound.width > 0)
            {
                screen = size; area = Screen.safeArea;
                var k = root.worldBound.width / size.x;
                page.style.paddingTop = (size.y - area.yMax) * k + 26; page.style.paddingBottom = area.yMin * k + 18;
                if (Controls.Television) { area = new Rect(size.x * .042f, size.y * .055f, size.x * .916f, size.y * .89f); page.style.paddingTop = page.style.paddingBottom = area.yMin * k; }
                page.style.paddingLeft = area.xMin * k + (Controls.Television ? 0 : 28); page.style.paddingRight = (size.x - area.xMax) * k + (Controls.Television ? 0 : 28);
                if (Controls.Television) area = Screen.safeArea; // compared again next frame
                root.EnableInClassList("wide", size.x > size.y);
            }
            // A remote, controller or keyboard moves a highlight; a finger needs none.
            var pad = Controls.Now;
            // The stronger direction counts: left and a little down is left.
            var along = Mathf.Abs(pad.pan.x) > Mathf.Abs(pad.pan.y) ? pad.pan.x : -pad.pan.y;
            var step2 = along > .5f ? 1 : along < -.5f ? -1 : 0;
            var marked = chosen != null;
            var mark = !Controls.Touching && (marked || step2 != 0 || pad.confirm || Gamepad.current != null || !Television.Touch);
            if (!mark) chosen = null;
            else if (chosen == null) chosen = stops[0];
            else if (step2 != 0 && !moved) chosen = stops[Mathf.Clamp(stops.IndexOf(chosen) + step2, 0, stops.Count - 1)];
            moved = step2 != 0;
            foreach (var b in stops) b.EnableInClassList("chosen", b == chosen);
            foreach (var c in cards)
            {
                // The card shows the time of day that is highlighted.
                var dark = chosen != null && chosen == c.night;
                if (dark != c.dark && c.art.night) { c.dark = dark; c.face.style.backgroundImage = new StyleBackground(dark ? c.art.night : c.art.day); }
                c.face.EnableInClassList("near", chosen != null && c.face.Contains(chosen));
            }
            if (!pad.confirm || picked || chosen == null) return;
            foreach (var c in cards)
                if (chosen == c.day) Pick(Adventure.Day, c.city);
                else if (chosen == c.night) Pick(Adventure.Night, c.city);
                else if (chosen == c.get) { Fetch(c); break; }
                else if (chosen == c.remove) { if (!c.sure) { c.sure = true; c.remove.text = Words.Get("pack.sure", Mb(c.pack.Size)); } else c.pack.Remove(); break; }
        }
    }
}
