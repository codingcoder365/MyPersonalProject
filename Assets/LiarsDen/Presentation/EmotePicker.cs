using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

namespace LiarsDen.Presentation
{
    /// <summary>Cosmetic cast reactions. The host separately validates every send and owns its cooldown.</summary>
    public sealed class EmotePicker : MonoBehaviour
    {
        public const float CooldownSeconds = 2.5f;
        const string MuteKey = "racket.emotesMuted";
        static readonly string[] Ids = { "laugh", "suspect", "panic", "gg", "taunt", "cheers" };
        static readonly string[] Labels = { "Ha!", "Really?", "Uh-oh", "Nice play", "Your move", "Cheers" };
        static readonly string[] Cast = { "LuckyLou", "MadameVex", "Rook", "Rook", "Devil", "LuckyLou" };
        static readonly string[] Expressions = { "smug", "worried", "shocked", "smug", "smug", "angle" };
        static readonly string[] Marks = { "HA!", "?", "!", "GG", "…", "+" };
        static readonly Sprite[] Faces = new Sprite[6];
        static readonly Color Cream = PlaceholderArt.Hex("f4e7cc"), Teal = PlaceholderArt.Hex("28584f");
        public Action<string> OnEmote;
        public Action<bool> OnMuteChanged;
        public bool Muted { get; private set; }

        RectTransform root, popup;
        Button open, mute;
        readonly Button[] choices = new Button[6];
        Text hint;
        bool available, visible = true, cooldownShown;
        float nextSend;

        public static string Label(string id)
        {
            int index = Array.IndexOf(Ids, id);
            return index < 0 ? "" : Labels[index];
        }

        /// <summary>Original cast crop shared by the picker and the receiving seat bubble.</summary>
        public static Sprite Face(string id)
        {
            int index = Array.IndexOf(Ids, id);
            if (index < 0) return null;
            if (Faces[index]) return Faces[index];
            var source = DirectionalCharacterArt.Frame(Cast[index], 0, Expressions[index]);
            if (!source) return null;
            var r = source.rect;
            var crop = new Rect(r.x + r.width * .16f, r.y + r.height * .33f, r.width * .68f, r.height * .65f);
            var face = Sprite.Create(source.texture, crop, new Vector2(.5f, .5f), source.pixelsPerUnit, 0, SpriteMeshType.FullRect);
            face.name = "Emote " + id + " / " + Cast[index];
            return Faces[index] = face;
        }

        public void Build(RectTransform parent)
        {
            if (root) return;
            Muted = PlayerPrefs.GetInt(MuteKey, 0) == 1;
            root = Ui.Rect("Emotes", parent);
            root.Place(Vector2.right, Vector2.right, new Vector2(-20, 188), new Vector2(330, 40));
            open = Ui.Button(root, "Open", "☺ Emotes", Teal, Cream, Toggle, 18);
            ((RectTransform)open.transform).Place(Vector2.right, Vector2.right, Vector2.zero, new Vector2(112, 36));
            var panel = Ui.Panel(root, "Picker", new Color(.10f, .14f, .13f, .98f));
            panel.raycastTarget = true;
            popup = panel.rectTransform;
            popup.Place(Vector2.right, Vector2.right, new Vector2(0, 44), new Vector2(330, 208));
            var title = Ui.Label(popup, "Title", "SAY IT WITH A FACE", 15, Cream, TextAnchor.MiddleLeft, FontStyle.Bold);
            title.rectTransform.Place(Vector2.up, Vector2.up, new Vector2(14, -6), new Vector2(246, 28));
            var close = Ui.Button(popup, "Close", "×", Color.clear, Cream, () => popup.gameObject.SetActive(false), 20);
            ((RectTransform)close.transform).Place(Vector2.one, Vector2.one, new Vector2(-8, -6), new Vector2(28, 28));
            for (int i = 0; i < Ids.Length; i++)
            {
                int slot = i;
                var button = Ui.Button(popup, Ids[i], Labels[i], Cream, Teal, () => TrySend(Ids[slot]), 16);
                ((RectTransform)button.transform).Place(Vector2.up, Vector2.up,
                    new Vector2(12 + i % 3 * 104, -38 - i / 3 * 68), new Vector2(98, 62));
                var label = button.GetComponentInChildren<Text>();
                label.rectTransform.Place(new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 2), new Vector2(94, 20));
                var portrait = Ui.Panel(button.transform, "Face", Color.white, false);
                portrait.rectTransform.Place(new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(-5, -1), new Vector2(43, 40));
                portrait.sprite = Face(Ids[i]); portrait.preserveAspect = true; portrait.enabled = portrait.sprite != null;
                var mark = Ui.Label(button.transform, "Mark", Marks[i], 14, PlaceholderArt.Hex("9f4d65"), TextAnchor.MiddleCenter, FontStyle.Bold);
                mark.rectTransform.Place(Vector2.one, Vector2.one, new Vector2(-5, -4), new Vector2(26, 25));
                choices[i] = button;
            }
            hint = Ui.Label(popup, "Hint", "", 13, Cream, TextAnchor.MiddleLeft);
            hint.rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(14, 6), new Vector2(165, 25));
            mute = Ui.Button(popup, "Mute", "", Teal, Cream, () => SetMuted(!Muted), 14);
            ((RectTransform)mute.transform).Place(Vector2.right, Vector2.right, new Vector2(-12, 7), new Vector2(132, 25));
            popup.gameObject.SetActive(false);
            root.gameObject.SetActive(visible);
            Refresh();
        }

        void Toggle()
        {
            if (!popup) return;
            popup.gameObject.SetActive(!popup.gameObject.activeSelf);
            Refresh();
        }

        public void SetVisible(bool value)
        {
            visible = value;
            if (root) root.gameObject.SetActive(value);
            if (!value && popup) popup.gameObject.SetActive(false);
        }

        // All seated players may react, including ghosts. This is independent of whose turn it is.
        public void SetAvailable(bool seated)
        {
            available = seated;
            Refresh();
        }

        public void SetMuted(bool value)
        {
            if (Muted == value) return;
            Muted = value;
            PlayerPrefs.SetInt(MuteKey, value ? 1 : 0);
            Refresh();
            OnMuteChanged?.Invoke(value);
        }

        public bool TrySend(string id)
        {
            if (!isActiveAndEnabled || !root || !root.gameObject.activeInHierarchy || !visible || !available ||
                OnEmote == null || Array.IndexOf(Ids, id) < 0 || Time.unscaledTime < nextSend) return false;
            nextSend = Time.unscaledTime + CooldownSeconds;
            popup.gameObject.SetActive(false);
            Refresh();
            OnEmote(id);
            return true;
        }

        void Refresh()
        {
            if (!root) return;
            cooldownShown = Time.unscaledTime < nextSend;
            foreach (var button in choices) if (button) button.interactable = available && !cooldownShown;
            hint.text = !available ? "Watching the table" : cooldownShown ? "Give it a moment…" : "One face every 2.5 sec";
            mute.GetComponentInChildren<Text>().text = Muted ? "Emotes: muted" : "Mute emotes";
        }

        void Update()
        {
            if (cooldownShown && Time.unscaledTime >= nextSend) Refresh();
            if (popup && popup.gameObject.activeSelf && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                popup.gameObject.SetActive(false);
        }

        void OnDisable() { if (popup) popup.gameObject.SetActive(false); }
        void OnDestroy() { if (root && root.gameObject != gameObject) Destroy(root.gameObject); }
    }
}
