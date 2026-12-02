using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace LiarsDen.Presentation
{
    /// <summary>
    /// Round head-and-shoulders portraits of the original cast for table UI (the last-move card and the call/verdict
    /// strip). Uses the same front-facing crop as the standings rows, so a face reads the same everywhere. Only the
    /// public avatar choice selects a portrait; expressions are chosen by public events, never by hidden cards.
    /// </summary>
    public static class CastPortrait
    {
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        public static Sprite For(string emoji, string expression = "smug")
        {
            string id = DirectionalCharacterArt.ForEmoji(emoji).Id;
            string key = id + "/" + expression;
            if (cache.TryGetValue(key, out var cached) && cached) return cached;
            var source = DirectionalCharacterArt.Frame(id, 0, expression);
            if (!source) return null;
            var r = source.rect;
            var sprite = Sprite.Create(source.texture, new Rect(r.x + r.width * .16f, r.y + r.height * .33f, r.width * .68f, r.height * .65f),
                new Vector2(.5f, .5f), source.pixelsPerUnit, 0, SpriteMeshType.FullRect);
            sprite.name = "Cast portrait / " + key;
            cache[key] = sprite;
            return sprite;
        }

        /// <summary>A brass ring with a circular window; returns the face Image that fills it.</summary>
        public static Image CreateFrame(RectTransform parent, string name, float size, out RectTransform frame)
        {
            var ring = Ui.Panel(parent, name, PlaceholderArt.Brass, false);
            ring.sprite = PlaceholderArt.Circle;
            frame = ring.rectTransform;
            frame.sizeDelta = Vector2.one * size;
            var window = Ui.Panel(frame, "Window", new Color(.16f, .1f, .09f, 1), false);
            window.sprite = PlaceholderArt.Circle;
            window.rectTransform.Fill(size * .05f);
            window.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            var face = Ui.Panel(window.rectTransform, "Face", Color.white, false);
            face.preserveAspect = false;
            face.rectTransform.Fill(-size * .04f); // A touch of overscan so the crop fills the circle edge to edge.
            return face;
        }
    }
}
