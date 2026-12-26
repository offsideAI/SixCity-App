using SixCity.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace SixCity.UI
{
    /// <summary>What every screen needs on a television: larger text, room at the edges, and prompts for the remote or controller in hand.</summary>
    public static class Television
    {
        public static readonly Vector2Int Layout = new(1360, 765); // against 1600 x 900 in the hand
        /// <summary>True if a finger can touch this screen. An Apple TV reports a touchscreen for its remote.</summary>
        public static bool Touch => !Controls.Television && Touchscreen.current != null;

        /// <summary>True if the player asked their phone or tablet for larger text. -large-text asks for it in a check.</summary>
        public static bool Large => !Controls.Television && (UnityEngine.Accessibility.AccessibilitySettings.fontScale > 1.15f || System.Array.IndexOf(Launch.Options, "-large-text") >= 0);

        /// <summary>Gives this screen its own, larger layout. Returns the copy to destroy, or null when the normal one will do.</summary>
        public static PanelSettings Fit(UIDocument doc)
        {
            if (!Controls.Television && !Large) return null;
            var p = Object.Instantiate(doc.panelSettings);
            p.referenceResolution = Layout;
            doc.panelSettings = p;
            return p;
        }
    }

    public enum Sign { Click, PlayPause, Back, Fly, Go, Map, Menu }

    /// <summary>A row of "button: what it does now", drawn for the remote or named for a controller.</summary>
    public sealed class Prompts : VisualElement
    {
        readonly Font bold;
        public Prompts(Font font) { bold = font; AddToClassList("prompts"); pickingMode = PickingMode.Ignore; }

        public Prompts Set(params (Sign sign, string key)[] list)
        {
            Clear();
            foreach (var (sign, key) in list)
            {
                var row = new VisualElement { pickingMode = PickingMode.Ignore }; row.AddToClassList("prompt");
                if (Controls.Remote || Gamepad.current == null) row.Add(new Glyph(sign));
                else { var name = new Label(Button(Gamepad.current, sign)) { pickingMode = PickingMode.Ignore }; name.AddToClassList("prompt-key"); name.style.unityFontDefinition = FontDefinition.FromFont(bold); row.Add(name); }
                var words = new Label(Words.Get(key)) { pickingMode = PickingMode.Ignore, name = key }; words.AddToClassList("prompt-words"); row.Add(words);
                Add(row);
            }
            return this;
        }

        static string Button(Gamepad pad, Sign sign) => sign switch
        {
            Sign.Click => pad.buttonSouth.displayName, Sign.Go => pad.rightTrigger.displayName, Sign.Back => pad.buttonEast.displayName, Sign.Map => pad.buttonNorth.displayName,
            Sign.Menu => pad.startButton.displayName, _ => pad.buttonWest.displayName
        };

        /// <summary>The marks printed on a Siri Remote.</summary>
        sealed class Glyph : VisualElement
        {
            public Glyph(Sign sign)
            {
                AddToClassList("prompt-glyph"); pickingMode = PickingMode.Ignore;
                generateVisualContent += c =>
                {
                    var p = c.painter2D; var r = contentRect.width / 2; var m = new Vector2(r, r);
                    p.fillColor = new Color(.957f, .918f, .835f); p.strokeColor = new Color(.165f, .149f, .125f); p.lineWidth = 3.2f; p.lineCap = LineCap.Round; p.lineJoin = LineJoin.Round;
                    p.BeginPath(); p.Arc(m, r, 0, 360); p.Fill();
                    p.BeginPath();
                    if (sign is Sign.Back or Sign.Menu) { p.MoveTo(m + new Vector2(r * .2f, -r * .42f)); p.LineTo(m + new Vector2(-r * .25f, 0)); p.LineTo(m + new Vector2(r * .2f, r * .42f)); p.Stroke(); }
                    else if (sign is Sign.PlayPause or Sign.Fly)
                    {
                        p.fillColor = p.strokeColor; p.MoveTo(m + new Vector2(-r * .52f, -r * .36f)); p.LineTo(m + new Vector2(r * .02f, 0)); p.LineTo(m + new Vector2(-r * .52f, r * .36f)); p.ClosePath(); p.Fill();
                        p.BeginPath(); p.MoveTo(m + new Vector2(r * .22f, -r * .32f)); p.LineTo(m + new Vector2(r * .22f, r * .32f)); p.MoveTo(m + new Vector2(r * .5f, -r * .32f)); p.LineTo(m + new Vector2(r * .5f, r * .32f)); p.Stroke();
                    }
                    else { p.Arc(m, r * .52f, 0, 360); p.Stroke(); p.fillColor = p.strokeColor; p.BeginPath(); p.Arc(m, r * .2f, 0, 360); p.Fill(); }
                };
            }
        }
    }
}
