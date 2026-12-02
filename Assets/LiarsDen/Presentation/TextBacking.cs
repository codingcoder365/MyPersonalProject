using UnityEngine;
using UnityEngine.UI;

namespace LiarsDen.Presentation
{
    /// <summary>
    /// A rounded pill drawn behind an existing label and sized to the text actually shown, so no table text floats bare over
    /// the barn. It is inserted just before the label as a sibling (so it draws behind it), ignores layout groups, follows the
    /// label's alignment, hides when the label is hidden or empty, and fades with a CanvasGroup on the label itself.
    /// The label keeps its own object, name and path.
    /// </summary>
    public sealed class TextBacking : MonoBehaviour
    {
        /// <summary>The default dark pill: the HUD panel color, slightly see-through.</summary>
        public static Color Dark => new Color(PlaceholderArt.Panel.r, PlaceholderArt.Panel.g, PlaceholderArt.Panel.b, .82f);

        Text label;
        Image back;
        RectTransform rect, labelRect;
        CanvasGroup labelGroup;
        Color baseColor;
        Vector2 pad;
        string measuredText;
        int measuredSize = -1;
        Vector2 measuredRect;
        float textW, textH;

        public Text Label => label;
        public Image Back => back;
        public Vector2 Padding => pad;
        /// <summary>True while the pill is drawn.</summary>
        public bool Showing => back && back.enabled;

        /// <summary>The pill's color before any fade from the label's CanvasGroup.</summary>
        public Color Color
        {
            get => baseColor;
            set { baseColor = value; Refresh(); }
        }

        public static TextBacking Attach(Text label, Color color, float padX = 14, float padY = 5)
        {
            var img = Ui.Panel(label.transform.parent, label.name + " Pill", color);
            img.raycastTarget = false;
            // Same parent, one index earlier: drawn first, so the label sits on top of it.
            img.transform.SetSiblingIndex(label.transform.GetSiblingIndex());
            img.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var r = img.rectTransform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(.5f, .5f);
            var backing = img.gameObject.AddComponent<TextBacking>();
            backing.label = label;
            backing.back = img;
            backing.rect = r;
            backing.labelRect = label.rectTransform;
            backing.baseColor = color;
            backing.pad = new Vector2(padX, padY);
            backing.Refresh();
            return backing;
        }

        // LateUpdate fits the size to text set this frame; the canvas pass runs after layout groups have placed the label
        // (the pile count lives in a layout row), so the pill is never a frame behind its text.
        void LateUpdate() => Refresh();
        void OnEnable() => Canvas.willRenderCanvases += Refresh;
        void OnDisable() => Canvas.willRenderCanvases -= Refresh;

        /// <summary>Re-fit now (normally once per frame, after the label's text was set this frame).</summary>
        public void Refresh()
        {
            if (!label || !back) return;
            if (!labelGroup) label.TryGetComponent(out labelGroup); // Some callers add the fade group after attaching.
            float alpha = labelGroup ? labelGroup.alpha : 1f;
            bool show = label.isActiveAndEnabled && !string.IsNullOrEmpty(label.text) && alpha > .01f;
            if (back.enabled != show) back.enabled = show;
            if (!show) return;
            var c = baseColor; c.a *= alpha;
            if (back.color != c) back.color = c;
            Measure();
            var local = rect.parent.InverseTransformPoint(labelRect.TransformPoint(AlignedCenter(label.alignment, labelRect.rect, textW, textH)));
            rect.localPosition = new Vector3(local.x, local.y, 0);
            rect.localScale = labelRect.localScale;
            var size = new Vector2(textW + pad.x * 2, textH + pad.y * 2);
            if (rect.sizeDelta != size) rect.sizeDelta = size;
        }

        /// <summary>World-space center of the text a label actually draws, given its alignment inside its box.</summary>
        public static Vector3 DrawnCenter(Text label)
        {
            var lr = label.rectTransform.rect;
            return label.rectTransform.TransformPoint(AlignedCenter(label.alignment, lr, Mathf.Min(label.preferredWidth, lr.width), label.preferredHeight));
        }

        static Vector3 AlignedCenter(TextAnchor anchor, Rect box, float width, float height)
        {
            int h = (int)anchor % 3, v = (int)anchor / 3; // TextAnchor: Upper/Middle/Lower × Left/Center/Right.
            float x = h == 0 ? box.xMin + width * .5f : h == 2 ? box.xMax - width * .5f : box.center.x;
            float y = v == 0 ? box.yMax - height * .5f : v == 2 ? box.yMin + height * .5f : box.center.y;
            return new Vector3(x, y, 0);
        }

        void Measure()
        {
            var lr = labelRect.rect.size;
            if (label.text == measuredText && label.fontSize == measuredSize && lr == measuredRect) return;
            measuredText = label.text; measuredSize = label.fontSize; measuredRect = lr;
            // Hug the text that is drawn: its single-line width, capped at the label's box when it wraps.
            textW = Mathf.Min(label.preferredWidth, lr.x);
            textH = label.preferredHeight;
        }
    }
}
