using System;
using UnityEngine;
using UnityEngine.UI;

namespace LiarsDen.Presentation
{
    /// <summary>Shared ink-and-paper UI primitives, built without external UI packages.</summary>
    public static class Ui
    {
        static Font font, displayFont;

        /// <summary>Bundled readable body face; built-in fallback keeps missing-asset previews usable.</summary>
        public static Font Font => font ? font : (font = Resources.Load<Font>("Fonts/BarlowSemiCondensed-Medium") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
        public static Font DisplayFont => displayFont ? displayFont : (displayFont = Resources.Load<Font>("Fonts/AlfaSlabOne-Regular") ?? Font);

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        /// <summary>Anchor + pivot + position + size in one call.</summary>
        public static RectTransform Place(this RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        /// <summary>Stretch to fill the parent, with optional insets.</summary>
        public static RectTransform Fill(this RectTransform rt, float inset = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
            return rt;
        }

        public static Image Panel(Transform parent, string name, Color color, bool rounded = true)
        {
            var rt = Rect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false; // decoration by default; buttons and cards turn it back on
            if (rounded)
            {
                img.sprite = PlaceholderArt.Rounded;
                img.type = Image.Type.Sliced;
            }
            return img;
        }

        public static Text Label(Transform parent, string name, string text, int size, Color color,
            TextAnchor anchor = TextAnchor.MiddleCenter, FontStyle style = FontStyle.Normal, bool shadow = false)
        {
            var rt = Rect(name, parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = anchor;
            t.fontStyle = style;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            if (shadow)
            {
                var s = rt.gameObject.AddComponent<Shadow>();
                s.effectColor = new Color(0, 0, 0, 0.75f);
                s.effectDistance = new Vector2(1, -1);
            }
            return t;
        }

        public static Button Button(Transform parent, string name, string text, Color bg, Color fg, Action onClick, int fontSize = 26)
        {
            var img = Panel(parent, name, bg);
            img.raycastTarget = true;
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var colors = b.colors;
            colors.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.55f);
            colors.fadeDuration = 0.09f;
            b.colors = colors;
            var edge = img.gameObject.AddComponent<Shadow>();
            edge.effectColor = new Color(0.025f, 0.018f, 0.025f, 0.8f);
            edge.effectDistance = new Vector2(0, -5);
            img.gameObject.AddComponent<UiMotion>();
            var label = Label(img.transform, "Label", text, fontSize, fg, TextAnchor.MiddleCenter, FontStyle.Bold);
            label.rectTransform.Fill(6f);
            if (onClick != null) b.onClick.AddListener(() => onClick());
            return b;
        }

        public static void SetButton(Button b, string text, bool interactable, bool visible = true)
        {
            b.gameObject.SetActive(visible);
            if (!visible) return;
            b.interactable = interactable;
            var label = b.GetComponentInChildren<Text>();
            if (label && text != null) label.text = text;
        }

        public static HorizontalLayoutGroup Row(RectTransform rt, float spacing, TextAnchor align = TextAnchor.MiddleCenter)
        {
            var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.childAlignment = align;
            h.childControlWidth = h.childControlHeight = false;
            h.childForceExpandWidth = h.childForceExpandHeight = false;
            return h;
        }

        public static VerticalLayoutGroup Column(RectTransform rt, float spacing, TextAnchor align = TextAnchor.UpperCenter)
        {
            var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.childAlignment = align;
            v.childControlWidth = v.childControlHeight = false;
            v.childForceExpandWidth = v.childForceExpandHeight = false;
            return v;
        }

        public static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--)
            {
                var child = t.GetChild(i).gameObject;
                child.SetActive(false); // layout groups skip it this frame; Destroy happens at frame end
                UnityEngine.Object.Destroy(child);
            }
        }

        public static string Hex(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);
        public static string Colored(string text, Color c) => $"<color={Hex(c)}>{text}</color>";

        /// <summary>
        /// Solo names the local player "You", so engine lines read "You is dead." / "You picks up the revolver…".
        /// Patch the verb forms the engine uses (display only; the engine's messages are shared by every seat).
        /// </summary>
        public static string FixYou(string s)
        {
            if (string.IsNullOrEmpty(s) || !s.Contains("You ")) return s;
            return s.Replace("You is ", "You are ")
                .Replace("You picks ", "You pick ")
                .Replace("You survives", "You survive")
                .Replace("You calls ", "You call ")
                .Replace("You takes ", "You take ")
                .Replace("You claims ", "You claim ")
                .Replace("You was ", "You were ")
                // Moonshine wording (PunishmentSettings.PresentMessage) and drink/pull phrasings.
                .Replace("You reaches ", "You reach ")
                .Replace("You drinks ", "You drink ")
                .Replace("You pulls ", "You pull ");
        }

        /// <summary>Escape text so player names can't inject rich-text tags.</summary>
        public static string Esc(string s) => string.IsNullOrEmpty(s) ? "" : s.Replace("<", "‹").Replace(">", "›");
    }
}
