using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LiarsDen.Presentation
{
    /// <summary>
    /// One round icon in the top-right row (fullscreen, music, sound, leave). The icon carries the state: an "off"
    /// control turns oxblood with a red slash so a muted jukebox is obvious at a glance. Its words ("Music: off")
    /// appear in a small label on hover, keyboard focus or tap, so the row stays quiet during play.
    /// </summary>
    public sealed class ToolbarButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        public const float Size = 52f, Gap = 10f, Edge = 24f, Top = 18f;
        // Slots from the right edge: the two controls that exist on every screen sit outermost so they never move.
        public const int FullscreenSlot = 0, MusicSlot = 1, SoundSlot = 2, LeaveSlot = 3, RowSlots = 4;
        static readonly Color Back = new Color(.07f, .035f, .04f, .86f), OffBack = new Color(.33f, .07f, .06f, .94f);
        /// <summary>Background for a text pill (Invite) that sits in the same row.</summary>
        public static readonly Color PillBack = Back;
        static readonly Color TipBack = new Color(.05f, .025f, .03f, .94f);
        const float TipFade = .12f;

        Image back;
        CanvasGroup tip;
        RectTransform tipRect;
        bool hovered, selected;
        float tipAlpha;

        public Button Button { get; private set; }
        public VectorGlyph Glyph { get; private set; }
        public Text Label { get; private set; }
        public bool Off { get; private set; }
        public bool TipVisible => hovered || selected;

        /// <summary>Anchored position of a slot, counted from the right edge.</summary>
        public static Vector2 Slot(int index) => new Vector2(-Edge - index * (Size + Gap), -Top);
        /// <summary>Right edge for a text pill (Invite) placed left of the whole icon row.</summary>
        public static Vector2 LeftOfRow => new Vector2(-Edge - RowSlots * (Size + Gap), -Top);

        public static ToolbarButton Create(RectTransform parent, string name, GlyphShape shape, string label, Action onClick, int slot)
        {
            var button = Ui.Button(parent, name, label, Back, PlaceholderArt.Bone, onClick, 18);
            var rt = (RectTransform)button.transform;
            rt.Place(Vector2.one, Vector2.one, Slot(slot), Vector2.one * Size);
            var image = button.GetComponent<Image>();
            image.sprite = PlaceholderArt.Circle;
            image.type = Image.Type.Simple;
            var view = button.gameObject.AddComponent<ToolbarButton>();
            view.Button = button;
            view.back = image;
            view.Glyph = VectorGlyph.Create(rt, "Icon", shape, PlaceholderArt.Bone);
            view.Glyph.rectTransform.Fill(14);

            // The button's own label becomes the hover/focus caption, hanging below and right-aligned with the icon.
            var caption = Ui.Panel(rt, "Tip", TipBack);
            view.tipRect = caption.rectTransform.Place(new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, -8), new Vector2(120, 32));
            view.tip = caption.gameObject.AddComponent<CanvasGroup>();
            view.tip.alpha = 0; view.tip.blocksRaycasts = false; view.tip.interactable = false;
            view.Label = button.GetComponentInChildren<Text>();
            view.Label.transform.SetParent(caption.transform, false);
            view.Label.rectTransform.Fill(4);
            view.Label.fontStyle = FontStyle.Normal;
            view.Label.supportRichText = false;
            view.Label.horizontalOverflow = HorizontalWrapMode.Overflow;
            view.Set(label, false);
            return view;
        }

        public void Set(string label, bool off, bool interactable = true)
        {
            Button.interactable = interactable;
            if (label != null && Label.text != label) Label.text = label;
            tipRect.sizeDelta = new Vector2(Mathf.Max(Size, Label.preferredWidth + 24), 32);
            if (Off == off && Glyph.Slashed == off && back.color == (off ? OffBack : Back)) return;
            Off = off;
            back.color = off ? OffBack : Back;
            Glyph.color = off ? PlaceholderArt.Brass : PlaceholderArt.Bone;
            Glyph.SlashGap = new Color(back.color.r, back.color.g, back.color.b, 1);
            Glyph.Slashed = off;
        }

        public void SetShape(GlyphShape shape) => Glyph.Shape = shape;

        void Update()
        {
            float target = TipVisible ? 1 : 0;
            if (Mathf.Approximately(tipAlpha, target)) return;
            tipAlpha = Mathf.MoveTowards(tipAlpha, target, Time.unscaledDeltaTime / TipFade);
            tip.alpha = tipAlpha;
        }

        void OnDisable() { hovered = selected = false; tipAlpha = 0; if (tip) tip.alpha = 0; }

        public void OnPointerEnter(PointerEventData data) => hovered = true;
        public void OnPointerExit(PointerEventData data) => hovered = false;
        public void OnSelect(BaseEventData data) => selected = true;
        public void OnDeselect(BaseEventData data) => selected = false;
    }
}
