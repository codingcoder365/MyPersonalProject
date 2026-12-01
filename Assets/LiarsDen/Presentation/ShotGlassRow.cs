using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace LiarsDen.Presentation
{
    /// <summary>
    /// Moonshine's odds made literal: a row of shot glasses that the Devil has spiked and shuffled. Liar's Deck: six
    /// glasses, one spiked, and the ones you already survived sit empty (1 in 6, then 1 in 5...). Liar's Poker: eight
    /// glasses, your bet is how many the Devil spikes. <see cref="SpikeThenSpin"/> shows the drops going in and the
    /// glasses swapping places; then a highlight ticks along the full glasses and slows; on the result it lands on
    /// one, which shows clean or spiked. Presentation only: the engine decides, this widget just shows the public result.
    /// Positions are "slots" (left to right); glasses move between slots when shuffled.
    /// </summary>
    public sealed class ShotGlassRow : MonoBehaviour
    {
        static Sprite[] sprites;
        static Sprite softDot;

        sealed class Glass
        {
            public Image Image;
            public int Slot;
            public float From, MoveT = 1f, Arc, Flash;
        }

        readonly List<Glass> glasses = new List<Glass>();
        readonly List<RectTransform> drops = new List<RectTransform>();
        RectTransform rt, ringRt;
        Image ring;
        float glassHeight, glassWidth, gap;
        int total, drunk, poisoned, cursor = -1, landed = -1;
        bool spinning, landedPoisoned;
        float nextTick, interval, landPop;
        // Spike-and-shuffle prelude.
        float preludeAt = -1f;
        readonly List<int> spikeSlots = new List<int>();
        int swapsDone;
        readonly System.Random shuffle = new System.Random();

        const float SpikeTime = .5f, SwapTime = .17f;
        const int Swaps = 4;

        public int Total => total;
        public int Drunk => drunk;
        public int Poisoned => poisoned;
        /// <summary>The slot under the highlight (-1 before the first tick).</summary>
        public int Cursor => cursor;
        /// <summary>The slot whose glass was drunk (-1 until <see cref="Land"/>).</summary>
        public int Landed => landed;
        public bool Spinning => spinning;
        public bool Shuffling => preludeAt >= 0f;
        public bool LandedPoisoned => landedPoisoned;
        public GlassState StateOf(int slot) => slot < 0 || slot >= total ? GlassState.Empty
            : slot == landed ? (landedPoisoned ? GlassState.Poisoned : GlassState.Clean) : slot < drunk ? GlassState.Empty : GlassState.Full;
        /// <summary>The glass image currently standing in a slot.</summary>
        public Image GlassAt(int slot) { foreach (var g in glasses) if (g.Slot == slot) return g.Image; return null; }
        /// <summary>Plain-language odds for the current row, e.g. "Drink 1 of 5 shots. One is spiked."</summary>
        public string Caption => Describe(total, drunk, poisoned);

        public static ShotGlassRow Create(Transform parent, float glassHeight = 60f)
        {
            var rect = Ui.Rect("Shot Glasses", parent);
            var row = rect.gameObject.AddComponent<ShotGlassRow>();
            row.rt = rect;
            row.glassHeight = glassHeight;
            row.glassWidth = glassHeight * ShotGlassArt.Width / ShotGlassArt.Height;
            row.gap = glassHeight * .2f;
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
        /// Calling it again with the same numbers keeps the current state, so a re-render between spin and result is safe.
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
            preludeAt = -1f;
            foreach (var g in glasses) if (g.Image) Destroy(g.Image.gameObject);
            glasses.Clear();
            foreach (var drop in drops) if (drop) drop.gameObject.SetActive(false);
            rt.sizeDelta = new Vector2(t * glassWidth + (t - 1) * gap, glassHeight);
            for (int i = 0; i < t; i++)
            {
                var img = Ui.Panel(rt, "Glass " + i, Color.white, false);
                img.sprite = Sprites[(int)(i < d ? GlassState.Empty : GlassState.Full)];
                var r = img.rectTransform;
                r.anchorMin = r.anchorMax = new Vector2(.5f, 0f);
                r.pivot = new Vector2(.5f, 0f);
                r.anchoredPosition = new Vector2(SlotX(i), 0f);
                r.sizeDelta = new Vector2(glassWidth, glassHeight);
                glasses.Add(new Glass { Image = img, Slot = i, From = SlotX(i) });
            }
            ring.enabled = false;
            ring.transform.SetAsFirstSibling();
        }

        /// <summary>Show the Devil spiking the poisoned glasses and shuffling, then start the ticker (Poker pulls).</summary>
        public void SpikeThenSpin()
        {
            if (spinning || landed >= 0 || glasses.Count == 0 || preludeAt >= 0f) return;
            preludeAt = Time.unscaledTime;
            swapsDone = 0;
            spikeSlots.Clear();
            var full = new List<int>();
            for (int s = drunk; s < total; s++) full.Add(s);
            for (int k = 0; k < poisoned && full.Count > 0; k++)
            {
                int pick = shuffle.Next(full.Count);
                spikeSlots.Add(full[pick]);
                full.RemoveAt(pick);
            }
            for (int k = 0; k < spikeSlots.Count; k++)
            {
                var drop = Drop(k);
                drop.gameObject.SetActive(true);
            }
        }

        /// <summary>Start the highlight ticking along the full glasses (Deck pulls: the trays were spiked at the start).</summary>
        public void Spin()
        {
            if (spinning || landed >= 0 || glasses.Count == 0 || preludeAt >= 0f) return;
            spinning = true;
            interval = .06f;
            nextTick = Time.unscaledTime;
        }

        /// <summary>Stop on the highlighted glass and show the public result.</summary>
        public void Land(bool wasSpiked)
        {
            if (landed >= 0 || glasses.Count == 0) return;
            if (preludeAt >= 0f) FinishPrelude();
            spinning = false;
            if (cursor < drunk) cursor = drunk;
            landed = cursor;
            landedPoisoned = wasSpiked;
            var glass = GlassAt(landed);
            if (glass) glass.sprite = Sprites[(int)(wasSpiked ? GlassState.Poisoned : GlassState.Clean)];
            landPop = 1f;
        }

        public void Clear()
        {
            spinning = false;
            preludeAt = -1f;
            foreach (var drop in drops) if (drop) drop.gameObject.SetActive(false);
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

        /// <summary>Shots left from a Liar's Deck pull's public odds: "1 in 4" gives 4 (so two of six were already drunk).</summary>
        public static int LeftFromDeckOdds(string odds, int fallback = 6)
        {
            if (string.IsNullOrEmpty(odds)) return fallback;
            int at = odds.IndexOf(" in ", System.StringComparison.Ordinal);
            if (at < 0) return fallback;
            int n = PoisonedFromOdds(odds.Substring(at + 4), -1);
            return n >= 1 && n <= 6 ? n : fallback;
        }

        public static string Describe(int totalGlasses, int alreadyDrunk, int spikedGlasses)
        {
            int left = Mathf.Max(1, totalGlasses - alreadyDrunk);
            if (spikedGlasses <= 0) return $"Drink 1 of {left} shots. None are spiked.";
            if (spikedGlasses >= left) return left == 1 ? "One shot left, and it's spiked." : $"All {left} shots are spiked.";
            return $"Drink 1 of {left} shots. {(spikedGlasses == 1 ? "One is" : spikedGlasses + " are")} spiked.";
        }

        float SlotX(int slot) => (slot - (total - 1) * .5f) * (glassWidth + gap);

        void Update()
        {
            if (glasses.Count == 0) return;
            float now = Time.unscaledTime, dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            if (preludeAt >= 0f) Prelude(now);
            if (spinning && now >= nextTick)
            {
                int full = total - drunk;
                cursor = cursor < drunk ? drunk : drunk + (cursor - drunk + 1) % full;
                nextTick = now + interval;
                interval = Mathf.Min(.3f, interval * 1.13f);
            }
            landPop = Mathf.Max(0f, landPop - dt * 2.5f);
            foreach (var g in glasses)
            {
                var r = g.Image.rectTransform;
                g.MoveT = Mathf.Min(1f, g.MoveT + dt / SwapTime);
                float e = Mathf.SmoothStep(0f, 1f, g.MoveT);
                r.anchoredPosition = new Vector2(Mathf.Lerp(g.From, SlotX(g.Slot), e), Mathf.Sin(e * Mathf.PI) * g.Arc);
                bool lit = g.Slot == cursor && (spinning || g.Slot == landed);
                float target = lit ? 1.16f + Mathf.Sin(landPop * Mathf.PI) * .18f : 1f;
                float s = r.localScale.x;
                r.localScale = Vector3.one * Mathf.Lerp(s, target, 1f - Mathf.Exp(-dt * 18f));
                g.Flash = Mathf.Max(0f, g.Flash - dt * 2.2f);
                var baseColor = g.Slot < drunk && g.Slot != landed ? new Color(1f, 1f, 1f, .55f) : Color.white;
                g.Image.color = Color.Lerp(baseColor, new Color(.55f, 1f, .35f, 1f), g.Flash);
            }
            ring.enabled = cursor >= 0;
            if (ring.enabled)
            {
                ringRt.anchoredPosition = new Vector2(SlotX(cursor), glassHeight * .5f);
                float size = glassHeight * (1.55f + Mathf.Sin(now * 9f) * .05f);
                ringRt.sizeDelta = new Vector2(size, size);
                var tint = landed >= 0 ? (landedPoisoned ? PlaceholderArt.HellRed : PlaceholderArt.Good) : PlaceholderArt.Brass;
                ring.color = new Color(tint.r, tint.g, tint.b, .55f);
            }
        }

        void Prelude(float now)
        {
            float age = now - preludeAt;
            // Drops fall into the spiked glasses one after another, each glass flashing green as it lands.
            float each = SpikeTime / Mathf.Max(1, spikeSlots.Count);
            for (int k = 0; k < spikeSlots.Count; k++)
            {
                var drop = Drop(k);
                float t = (age - k * each * .6f) / (each + .12f);
                bool falling = t >= 0f && t < 1f;
                drop.gameObject.SetActive(falling);
                if (falling) drop.anchoredPosition = new Vector2(SlotX(spikeSlots[k]), Mathf.Lerp(glassHeight * 1.9f, glassHeight * .75f, t * t));
                else if (t >= 1f)
                {
                    var glass = Find(spikeSlots[k]);
                    if (glass != null && glass.Flash <= 0f && t < 1.2f) glass.Flash = 1f;
                }
            }
            // Then the glasses swap places, quickly, so nobody can follow the drop.
            float shuffleAge = age - SpikeTime - .15f;
            int full = total - drunk;
            while (full > 1 && shuffleAge >= swapsDone * SwapTime && swapsDone < Swaps)
            {
                int a = drunk + shuffle.Next(full), b = drunk + shuffle.Next(full - 1);
                if (b >= a) b++;
                var ga = Find(a); var gb = Find(b);
                if (ga != null && gb != null)
                {
                    ga.From = ga.Image.rectTransform.anchoredPosition.x; gb.From = gb.Image.rectTransform.anchoredPosition.x;
                    ga.Slot = b; gb.Slot = a;
                    ga.MoveT = gb.MoveT = 0f;
                    ga.Arc = glassHeight * .35f; gb.Arc = -glassHeight * .12f;
                }
                swapsDone++;
            }
            if (shuffleAge >= Swaps * SwapTime + .1f || full <= 1 && age >= SpikeTime + .2f) { FinishPrelude(); Spin(); }
        }

        void FinishPrelude()
        {
            preludeAt = -1f;
            foreach (var drop in drops) if (drop) drop.gameObject.SetActive(false);
        }

        Glass Find(int slot) { foreach (var g in glasses) if (g.Slot == slot) return g; return null; }

        RectTransform Drop(int k)
        {
            while (drops.Count <= k)
            {
                var img = Ui.Panel(rt, "Spike drop", new Color(.56f, .88f, .29f, 1f), false);
                img.sprite = SoftDot;
                var r = img.rectTransform;
                r.anchorMin = r.anchorMax = new Vector2(.5f, 0f);
                r.pivot = new Vector2(.5f, .5f);
                r.sizeDelta = new Vector2(glassHeight * .2f, glassHeight * .28f);
                img.gameObject.SetActive(false);
                drops.Add(r);
            }
            return drops[k];
        }

        static Sprite[] Sprites
        {
            get
            {
                if (sprites != null && sprites[0]) return sprites;
                sprites = new Sprite[4];
                for (int i = 0; i < 4; i++) sprites[i] = MakeGlassSprite((GlassState)i, 100f, new Vector2(.5f, 0f));
                return sprites;
            }
        }

        /// <summary>Shared by the UI row and the table trays.</summary>
        public static Sprite MakeGlassSprite(GlassState state, float pixelsPerUnit, Vector2 pivot)
        {
            var tex = new Texture2D(ShotGlassArt.Width, ShotGlassArt.Height, TextureFormat.RGBA32, false)
                { name = "Shot glass " + state, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            tex.LoadRawTextureData(ShotGlassArt.Paint(state));
            tex.Apply(false, true);
            var sprite = Sprite.Create(tex, new Rect(0, 0, ShotGlassArt.Width, ShotGlassArt.Height), pivot, pixelsPerUnit);
            sprite.name = tex.name;
            return sprite;
        }

        internal static Sprite SoftDot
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
