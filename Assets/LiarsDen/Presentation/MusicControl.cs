using UnityEngine;
using UnityEngine.UI;

namespace LiarsDen.Presentation
{
    /// <summary>Visible in menus, lobby and play; mirrors the physical jukebox rather than hiding a second mute.</summary>
    public sealed class MusicControl : MonoBehaviour
    {
        AdaptiveMusic music;
        Button button;
        Text label;
        string shown;
        bool tutorialLayout;
        public RectTransform Root { get; private set; }

        public void Build(RectTransform canvasRoot, AdaptiveMusic source)
        {
            music = source;
            Root = Ui.Rect("Music Settings", canvasRoot);
            Root.Place(Vector2.one, Vector2.one, new Vector2(-328, -18), new Vector2(160, 48));
            var layer = Root.gameObject.AddComponent<Canvas>();
            layer.overrideSorting = true;
            layer.sortingOrder = 300;
            Root.gameObject.AddComponent<GraphicRaycaster>();
            button = Ui.Button(Root, "Music toggle", "", PlaceholderArt.Panel, PlaceholderArt.Bone, Toggle, 22);
            ((RectTransform)button.transform).Fill();
            label = button.GetComponentInChildren<Text>();
            label.fontStyle = FontStyle.Normal;
            Refresh();
        }

        public void Toggle()
        {
            if (!music) return;
            // A master mute remains authoritative; the label explains it rather than silently unmuting effects/voice.
            music.SetJukeboxEnabled(!music.JukeboxEnabled);
            Refresh();
        }

        public void AvoidTutorial(bool active)
        {
            if (!Root || tutorialLayout == active) return;
            tutorialLayout = active;
            var anchor = active ? Vector2.up : Vector2.one;
            Root.Place(anchor, anchor, active ? new Vector2(24, -78) : new Vector2(-328, -18), new Vector2(160, 48));
        }

        void Update() => Refresh();

        void Refresh()
        {
            if (!button || !music) return;
            string text = !music.JukeboxEnabled ? "Music: off" : music.Muted ? "Music: muted" : "Music: on";
            if (text == shown) return;
            shown = text;
            Ui.SetButton(button, text, true);
            label.color = music.JukeboxEnabled && !music.Muted ? PlaceholderArt.Bone : PlaceholderArt.Brass;
        }
    }
}
