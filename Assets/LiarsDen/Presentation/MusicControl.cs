using UnityEngine;
using UnityEngine.UI;

namespace LiarsDen.Presentation
{
    /// <summary>Visible in menus, lobby and play; mirrors the physical jukebox rather than hiding a second mute.</summary>
    public sealed class MusicControl : MonoBehaviour
    {
        AdaptiveMusic music;
        ToolbarButton button;
        string shown;
        bool tutorialLayout;
        public RectTransform Root { get; private set; }

        public void Build(RectTransform canvasRoot, AdaptiveMusic source)
        {
            music = source;
            Root = Ui.Rect("Music Settings", canvasRoot);
            Root.Place(Vector2.one, Vector2.one, ToolbarButton.Slot(ToolbarButton.MusicSlot), Vector2.one * ToolbarButton.Size);
            var layer = Root.gameObject.AddComponent<Canvas>();
            layer.overrideSorting = true;
            layer.sortingOrder = 300;
            Root.gameObject.AddComponent<GraphicRaycaster>();
            // A note icon; when the jukebox is off it turns oxblood with a slash, so silence is never a mystery.
            button = ToolbarButton.Create(Root, "Music toggle", GlyphShape.Note, "", Toggle, 0);
            ((RectTransform)button.transform).Fill();
            Refresh();
        }

        public void Toggle()
        {
            if (!music) return;
            // A master mute remains authoritative; the label explains it rather than silently unmuting effects/voice.
            music.SetJukeboxEnabled(!music.JukeboxEnabled);
            Refresh();
        }

        /// <summary>The compact icon row already clears the lesson panel and its Next/Skip buttons, so it stays put.</summary>
        public void AvoidTutorial(bool active)
        {
            if (!Root || tutorialLayout == active) return;
            tutorialLayout = active;
            Root.Place(Vector2.one, Vector2.one, ToolbarButton.Slot(ToolbarButton.MusicSlot), Vector2.one * ToolbarButton.Size);
        }

        void Update() => Refresh();

        void Refresh()
        {
            if (!button || !music) return;
            string text = !music.JukeboxEnabled ? "Music: off" : music.Muted ? "Music: muted" : "Music: on";
            if (text == shown) return;
            shown = text;
            button.Set(text, !music.JukeboxEnabled || music.Muted);
        }
    }
}
