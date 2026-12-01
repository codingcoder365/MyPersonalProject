using System;
using System.Collections.Generic;
using LiarsDen.Core;
using UnityEngine;

namespace LiarsDen.Presentation
{
    public enum CardStyle { Classic, House, Moonshine, Gilded }

    /// <summary>Visual-only card pack choice. Card values and the network protocol never change.</summary>
    public static class CardArtwork
    {
        const string PreferenceKey = "LiarsDen.CardStyle";
        public const float HeightPerWidth = 712f / 512f;
        static readonly string[] SuitCodes = { "C", "D", "H", "S" };
        static readonly Dictionary<string, Sprite> classic = new Dictionary<string, Sprite>();
        static CardStyle style = (CardStyle)Mathf.Clamp(PlayerPrefs.GetInt(PreferenceKey, 0), 0, 3);
        static Sprite silhouette;
        public static CardStyle CurrentStyle => style;
        public static bool IsTraditional => style != CardStyle.House;
        public static string StyleLabel => style == CardStyle.House ? "House illustrated" : style.ToString();
        public static int Revision { get; private set; }
        public static event Action<CardStyle> Changed;

        public static void SetStyle(CardStyle value)
        {
            if ((int)value < 0 || (int)value > 3) throw new ArgumentOutOfRangeException(nameof(value));
            if (style == value) return;
            style = value;
            Revision++;
            PlayerPrefs.SetInt(PreferenceKey, (int)value);
            PlayerPrefs.Save();
            Changed?.Invoke(value);
        }

        public static string ClassicCode(Card card)
        {
            if (card.IsJoker) return "Joker";
            string rank = card.Rank == 14 ? "A" : card.Rank == 13 ? "K" : card.Rank == 12 ? "Q" : card.Rank == 11 ? "J" : card.Rank.ToString();
            string suit = card.IsDeckCard ? "S" : card.Suit >= 0 && card.Suit < SuitCodes.Length ? SuitCodes[card.Suit] : "S";
            return rank + suit;
        }

        /// <summary>Licensed complete traditional face, or null when a simple pip fallback is needed.</summary>
        public static Sprite Face(Card card) => IsTraditional ? Load(ClassicCode(card)) : null;
        public static Sprite Back => style == CardStyle.House ? PlaceholderArt.HouseCardBack
            : Load("Back") ?? PlaceholderArt.ClassicCardBack;

        static Sprite Load(string code)
        {
            string path = "Cards/" + style + "/" + code;
            if (classic.TryGetValue(path, out var cached) && cached) return cached;
            var texture = Resources.Load<Texture2D>(path);
            if (!texture && style != CardStyle.Classic) texture = Resources.Load<Texture2D>("Cards/Classic/" + code);
            if (!texture) return null;
            // The original back is 128 px at 100 PPU; preserve its 1.28-unit world width
            // even when the licensed artwork is exported at a higher resolution.
            var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f), texture.width / 1.28f, 0, SpriteMeshType.FullRect);
            sprite.name = path;
            classic[path] = sprite;
            return sprite;
        }

        /// <summary>A card's small paper corners, distinct from the much rounder general UI panels.</summary>
        public static Sprite Silhouette
        {
            get
            {
                if (silhouette) return silhouette;
                const int width = 256, height = 356;
                const float radius = 12;
                var pixels = new Color32[width * height];
                for (int y = 0; y < height; y++)
                    for (int x = 0; x < width; x++)
                    {
                        float dx = Mathf.Abs(x + .5f - width * .5f) - (width * .5f - radius);
                        float dy = Mathf.Abs(y + .5f - height * .5f) - (height * .5f - radius);
                        float distance = new Vector2(Mathf.Max(dx, 0), Mathf.Max(dy, 0)).magnitude
                            + Mathf.Min(Mathf.Max(dx, dy), 0) - radius;
                        pixels[y * width + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(.5f - distance) * 255));
                    }
                var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
                    { name = "Card silhouette", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                texture.SetPixels32(pixels);
                texture.Apply(false, true);
                silhouette = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect);
                return silhouette;
            }
        }
    }
}
