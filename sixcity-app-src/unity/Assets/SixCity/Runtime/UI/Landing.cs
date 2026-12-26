using SixCity.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace SixCity.UI
{
    /// <summary>The first screen, held upright on a phone: two adventures to pick from. Sideways screens get the cards side by side.</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class Landing : MonoBehaviour
    {
        public StyleSheet style;
        public Font display, text, bold;
        public Texture2D day, night;

        readonly Button[] cards = new Button[2];
        VisualElement root, page, veil; Label wait;
        PanelSettings own;
        int chosen; bool moved, picked, marked; Vector2Int screen; Rect area;

        T Add<T>(VisualElement parent, string css, Font font = null) where T : VisualElement, new()
        {
            var e = new T();
            foreach (var c in css.Split(' ')) e.AddToClassList(c);
            if (font) e.style.unityFontDefinition = FontDefinition.FromFont(font);
            if (e is not Button) e.pickingMode = PickingMode.Ignore;
            parent.Add(e);
            return e;
        }

        void Text(VisualElement parent, string css, string words, Font font) => Add<Label>(parent, css, font).text = words;

        void OnEnable()
        {
            var doc = GetComponent<UIDocument>();
            own = Television.Fit(doc);
            root = doc.rootVisualElement;
            root.Clear(); root.styleSheets.Add(style); root.AddToClassList("land");
            page = Add<VisualElement>(root, "page");
            var top = Add<VisualElement>(page, "top");
            Text(top, "brand", Words.Get("title"), display);
            Text(top, "ask", Words.Get("land.head"), text);
            var list = Add<VisualElement>(page, "cards");
            Card(list, 0, Adventure.Day, day, "land.day"); Card(list, 1, Adventure.Night, night, "land.night");
            var n = SaveGame.Current.data.stamps.Count;
            Text(page, "foot", n == 0 ? Words.Get("credit") : n == 1 ? Words.Get("land.one") : Words.Get("land.stamps", n), text);
            veil = Add<VisualElement>(root, "veil"); veil.style.opacity = 0;
            wait = Add<Label>(veil, "wait", display); wait.text = Words.Get("land.wait");
        }

        void Card(VisualElement list, int i, Adventure a, Texture2D picture, string key)
        {
            var b = cards[i] = Add<Button>(list, a == Adventure.Night ? "card card-night" : "card");
            b.focusable = false; b.text = ""; b.name = key;
            if (picture) b.style.backgroundImage = new StyleBackground(picture);
            b.clicked += () => Pick(a);
            var words = Add<VisualElement>(b, "words");
            Text(words, "name", Words.Get("land.name"), display);
            Text(words, "mode", Words.Get(key), bold);
            Text(words, "about", Words.Get(key + ".sub"), text);
            Text(b, "go", Words.Get("land.go"), bold);
        }

        void OnDisable() { if (own) Destroy(own); }

        void Pick(Adventure a)
        {
            if (picked) return;
            picked = true;
            veil.style.opacity = 1;
            Game.Pick(a);
        }

        void Update()
        {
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
            var c = Controls.Now;
            // The stronger direction counts: left and a little down is left.
            var along = Mathf.Abs(c.pan.x) > Mathf.Abs(c.pan.y) ? c.pan.x : -c.pan.y;
            var step = along > .5f ? 1 : along < -.5f ? -1 : 0;
            var mark = !Controls.Touching && (marked || step != 0 || c.confirm || Gamepad.current != null || !Television.Touch);
            if (step != 0 && !moved) chosen = Mathf.Clamp(chosen + (marked ? step : 0), 0, 1);
            moved = step != 0; marked = mark;
            for (var i = 0; i < 2; i++) cards[i].EnableInClassList("chosen", mark && i == chosen);
            if (c.confirm && !picked) Pick((Adventure)chosen);
        }
    }
}
