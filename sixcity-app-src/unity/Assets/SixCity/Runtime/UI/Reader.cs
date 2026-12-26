using System.Collections.Generic;
using SixCity.Core;
using UnityEngine;
using UnityEngine.Accessibility;
using UnityEngine.UIElements;

namespace SixCity.UI
{
    /// <summary>
    /// Tells VoiceOver what is on the screen: every button and line of text that shows, in reading order. It works only while a screen reader is on.
    /// The D-pads take touches directly, so they can still be held.
    /// </summary>
    public sealed class Reader
    {
        readonly VisualElement root;
        readonly List<VisualElement> found = new();
        readonly List<string> said = new();
        AccessibilityHierarchy tree;
        float next;

        /// <summary>Takes the place of the tree Unity makes for a document, which cannot tell a switch from its label.</summary>
        public Reader(UIDocument doc) { root = doc.rootVisualElement; doc.generateAccessibilityHierarchy = false; }

        /// <summary>Gives an element words of its own to be read out, for a switch or a picture.</summary>
        public static void Name(VisualElement e, string words) => e.userData = words;

        public static void Say(string words) { if (AssistiveSupport.isScreenReaderEnabled) AssistiveSupport.notificationDispatcher.SendAnnouncement(words); }

        public void Tick()
        {
            if (!AssistiveSupport.isScreenReaderEnabled || Time.unscaledTime < next) return;
            next = Time.unscaledTime + .4f;
            Refresh();
        }

        public void Refresh()
        {
            found.Clear();
            Collect(root);
            var same = tree != null && AssistiveSupport.activeHierarchy == tree && found.Count == said.Count;
            for (var i = 0; same && i < found.Count; i++) same = said[i] == Words(found[i]);
            if (same) { tree.RefreshNodeFrames(); return; }
            said.Clear();
            tree = new AccessibilityHierarchy();
            foreach (var e in found)
            {
                var words = Words(e); said.Add(words);
                var node = tree.AddNode(words, null);
                node.role = e is Button ? AccessibilityRole.Button : AccessibilityRole.StaticText;
                node.frameGetter = () => Frame(e);
                node.allowsDirectInteraction = e is PadView;
                if (e is Button b) node.invoked += () => { using var press = NavigationSubmitEvent.GetPooled(); press.target = b; b.SendEvent(press); next = 0; return true; };
            }
            AssistiveSupport.activeHierarchy = tree;
            AssistiveSupport.notificationDispatcher.SendScreenChanged();
        }

        public void Close() { if (tree != null && AssistiveSupport.activeHierarchy == tree) AssistiveSupport.activeHierarchy = null; tree = null; }

        static string Words(VisualElement e) => e.userData as string ?? (e as TextElement)?.text;

        void Collect(VisualElement e)
        {
            if (e.resolvedStyle.display == DisplayStyle.None || e.resolvedStyle.opacity < .05f) return;
            if ((e is TextElement || e.userData is string) && !string.IsNullOrEmpty(Words(e))) found.Add(e);
            foreach (var k in e.Children()) Collect(k);
        }

        /// <summary>In screen pixels from the top left, as VoiceOver wants it.</summary>
        Rect Frame(VisualElement e)
        {
            var k = root.worldBound.width > 0 ? Screen.width / root.worldBound.width : 1; var b = e.worldBound;
            return new Rect(b.x * k, b.y * k, b.width * k, b.height * k);
        }
    }
}
