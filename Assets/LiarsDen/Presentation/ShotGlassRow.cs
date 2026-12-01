using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace LiarsDen.Presentation
{
    /// <summary>
    /// Moonshine's odds made literal: a row of shot glasses. Liar's Deck: six glasses, one is poisoned, and the ones
    /// you already survived sit empty (1 in 6, then 1 in 5...). Liar's Poker: eight glasses, and your bet is how many
    /// are poisoned. During the spin a highlight ticks along the full glasses and slows down; on the result it lands
    /// on one, which shows clean or poisoned. Presentation only: the engine decides, this widget just shows the
    /// public result.
    /// </summary>
    public sealed class ShotGlassRow : MonoBehaviour
    {
        static Sprite[] sprites;
        static Sprite softDot;

        readonly List<Image> glasses = new List<Image>();
        RectTransform rt, ringRt;
        Image ring;
        float glassHeight;
        int total, drunk, poisoned, cursor = -1, landed = -1;
        bool spinning, landedPoisoned;
        float nextTick, interval, landPop;

        public int Total => total;
        public int Drunk => drunk;
        public int Poisoned => poisoned;
        /// <summary>The glass under the highlight (-1 before the first tick).</summary>
        public int Cursor => cursor;
        /// <summary>The glass that was drunk (-1 until <see cref="Land"/>).</summary>
        public int Landed => landed;
        public bool Spinning => spinning;
        public bool LandedPoisoned => landedPoisoned;
        public GlassState StateOf(int i) => i < 0 || i >= glasses.Count ? GlassState.Empty
            : i == landed ? (landedPoisoned ? GlassState.Poisoned : GlassState.Clean) : i < drunk ? GlassState.Empty : GlassState.Full;
        /// <summary>Plain-language odds for the current row, e.g. "Drink 1 of 5 shots. 1 is poisoned."</summary>
        public string Caption => Describe(total, drunk, poisoned);

        public static ShotGlassRow Create(Transform parent, float glassHeight = 60f)
        {
            var rect = Ui.Rect("Shot Glasses", parent);
            var row = rect.gameObject.AddComponent<ShotGlassRow>();
            row.rt = rect;
            row.glassHeight = glassHeight;
            row.ring = Ui.Panel(rect, "Pick", new Color(PlaceholderArt.Brass.r, PlaceholderArt.Brass.g, PlaceholderArt.Brass.b, .55f), false);
            row.ring.sprite = SoftDot;
            row.ringRt = row.ring.rectTransform;
            row.ringRt.anchorMin = row.ringRt.anchorMax = new Vector2(.5f, 0f);
            row.ringRt.pivot = new Vector2(.5f, .5f);
            row.ring.enabled = false;
            rect.gameObject.SetActive(false);
            return row;
        }

        /// <summary>
        /// Deck: Present(6, shotsSurvivedBeforeThisPull, 1). Poker: Present(8, 0, bet).
        /// Calling it again with the same numbers keeps the current pick, so a re-render between spin and result is safe.
        /// </summary>
        public void Present(int totalGlasses, int alreadyDrunk, int poisonedGlasses)
        {
            int t = Mathf.Clamp(totalGlasses, 1, 8);
            int d = Mathf.Clamp(alreadyDrunk, 0, t - 1);
            int p = Mathf.Clamp(poisonedGlasses, 0, t - d);
            gameObject.SetActive(true);
            if (t == total && d == drunk && p == poisoned && glasses.Count == t) return;
            total = t; drunk = d; poisoned = p;
            cursor = landed = -1;
            spinning = landedPoisoned = false;
            foreach (var g in glasses) if (g) Destroy(g.gameObject);
            glasses.Clear();
            float w = glassHeight * ShotGlassArt.Width / ShotGlassArt.Height, gap = glassHeight * .2f;
            rt.sizeDelta = new Vector2(t * w + (t - 1) * gap, glassHeight);
            for (int i = 0; i < t; i++)
            {
                var img = Ui.Panel(rt, "Glass " + i, Color.white, false);
                img.sprite = Sprites[(int)(i < d ? GlassState.Empty : GlassState.Full)];
                img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(.5f, 0f);
                img.rectTransform.pivot = new Vector2(.5f, 0f);
                img.rectTransform.anchoredPosition = new Vector2((i - (t - 1) * .5f) * (w + gap), 0f);
                img.rectTransform.sizeDelta = new Vector2(w, glassHeight);
                glasses.Add(img);
            }
            ring.enabled = false;
            ring.transform.SetAsFirstSibling();
        }

        /// <summary>Start the highlight ticking along the full glasses.</summary>
        public void Spin()
        {
            if (spinning || landed >= 0 || glasses.Count == 0) return;
            spinning = true;
            interval = .06f;
            nextTick = Time.unscaledTime;
        }

        /// <summary>Stop on the highlighted glass and show the public result.</summary>
        public void Land(bool wasPoisoned)
        {
            if (landed >= 0 || glasses.Count == 0) return;
            spinning = false;
            if (cursor < drunk) cursor = drunk;
            landed = cursor;
            landedPoisoned = wasPoisoned;
            glasses[landed].sprite = Sprites[(int)(wasPoisoned ? GlassState.Poisoned : GlassState.Clean)];
            landPop = 1f;
        }

        public void Clear()
        {
            spinning = false;
            gameObject.SetActive(false);
        }

        /// <summary>Poisoned glasses from a pull scene's public odds text: Poker "3 of 8 loaded…" gives 3, Deck "1 in 5" gives 1.</summary>
        public static int PoisonedFromOdds(string odds, int fallback = 1)
        {
            if (string.IsNullOrEmpty(odds)) return fallback;
            int n = 0, i = 0;
            while (i < odds.Length && char.IsWhiteSpace(odds[i])) i++;
            int start = i;
            while (i < odds.Length && char.IsDigit(odds[i])) n = n * 10 + (odds[i++] - '0');
            return i > start ? n : fallback;
        }

        public static string Describe(int totalGlasses, int alreadyDrunk, int poisonedGlasses)
        {
            int left = Mathf.Max(1, totalGlasses - alreadyDrunk);
            if (poisonedGlasses <= 0) return $"Drink 1 of {left} shots. None are poisoned.";
            if (poisonedGlasses >= left) return left == 1 ? "One shot left, and it's poisoned." : $"All {left} shots are poisoned.";
            return $"Drink 1 of {left} shots. {poisonedGlasses} {(poisonedGlasses == 1 ? "is" : "are")} poisoned.";
        }

        void Update()
        {
            if (glasses.Count == 0) return;
            float now = Time.unscaledTime, dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            if (spinning && now >= nextTick)
            {
                int full = total - drunk;
                cursor = cursor < drunk ? drunk : drunk + (cursor - drunk + 1) % full;
                nextTick = now + interval;
                interval = Mathf.Min(.3f, interval * 1.13f);
            }
            landPop = Mathf.Max(0f, landPop - dt * 2.5f);
            for (int i = 0; i < glasses.Count; i++)
            {
                bool lit = i == cursor && (spinning || i == landed);
                float target = lit ? 1.16f + Mathf.Sin(landPop * Mathf.PI) * .18f : 1f;
                var s = glasses[i].rectTransform.localScale.x;
                glasses[i].rectTransform.localScale = Vector3.one * Mathf.Lerp(s, target, 1f - Mathf.Exp(-dt * 18f));
                glasses[i].color = i < drunk && i != landed ? new Color(1f, 1f, 1f, .55f) : Color.white;
            }
            ring.enabled = cursor >= 0;
            if (ring.enabled)
            {
                var g = glasses[cursor].rectTransform;
                ringRt.anchoredPosition = new Vector2(g.anchoredPosition.x, glassHeight * .5f);
                float size = glassHeight * (1.55f + Mathf.Sin(now * 9f) * .05f);
                ringRt.sizeDelta = new Vector2(size, size);
                var tint = landed >= 0 ? (landedPoisoned ? PlaceholderArt.HellRed : PlaceholderArt.Good) : PlaceholderArt.Brass;
                ring.color = new Color(tint.r, tint.g, tint.b, .55f);
            }
        }

        static Sprite[] Sprites
        {
            get
            {
                if (sprites != null && sprites[0]) return sprites;
                sprites = new Sprite[4];
                for (int i = 0; i < 4; i++)
                {
                    var state = (GlassState)i;
                    var tex = new Texture2D(ShotGlassArt.Width, ShotGlassArt.Height, TextureFormat.RGBA32, false)
                        { name = "Shot glass " + state, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                    tex.LoadRawTextureData(ShotGlassArt.Paint(state));
                    tex.Apply(false, true);
                    sprites[i] = Sprite.Create(tex, new Rect(0, 0, ShotGlassArt.Width, ShotGlassArt.Height), new Vector2(.5f, 0f), 100f);
                    sprites[i].name = tex.name;
                }
                return sprites;
            }
        }

        static Sprite SoftDot
        {
            get
            {
                if (softDot) return softDot;
                const int s = 64;
                var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { name = "Shot glass pick glow", wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[s * s];
                for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float r = new Vector2(x + .5f - s * .5f, y + .5f - s * .5f).magnitude / (s * .5f);
                    float a = Mathf.Clamp01(1f - r);
                    px[y * s + x] = new Color32(255, 255, 255, (byte)(255 * a * a));
                }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                softDot = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(.5f, .5f), 100f);
                return softDot;
            }
        }
    }
}
