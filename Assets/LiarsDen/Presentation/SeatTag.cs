using System;
using LiarsDen.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LiarsDen.Presentation
{
    /// <summary>
    /// A compact tag that floats over a character's head: the player's name and one public risk chip
    /// ("1 in 6", "3 in 8", "SAFE", "OUT"). It replaces the three-line plate that sat on the felt, so the table
    /// itself stays clear for cards and props. Reads public seat data only (<see cref="PublicRiskText"/>); the chip
    /// is colored by that public risk and pops whenever it goes up. The player whose turn it is gets a brass ring and
    /// a pointer down at their head.
    /// </summary>
    public sealed class SeatTag : MonoBehaviour
    {
        public const float Height = 50f;
        const float NamePad = 18f, Gap = 10f, ChipHeight = 36f, ChipPad = 13f, MaxNameWidth = 320f;
        static readonly Color Copper = new Color(.83f, .47f, .25f, 1f);

        static readonly Color Back = new Color(.04f, .03f, .03f, .78f);
        static readonly Color ActiveBack = new Color(.19f, .12f, .02f, .92f);
        static readonly Color Calm = new Color(.22f, .2f, .18f, 1f);
        static readonly Color Warm = new Color(.96f, .65f, .16f, 1f);
        static readonly Color Hot = new Color(.86f, .19f, .14f, 1f);
        static readonly Color SafeColor = new Color(.16f, .55f, .32f, 1f);
        static readonly Color OutColor = new Color(.3f, .36f, .42f, .92f);
        static readonly Color GhostName = new Color(.66f, .77f, .82f);
        static readonly Color DimName = new Color(1f, .95f, .86f, .72f);
        static Sprite glass;

        RectTransform root, chip, pointer;
        Image back, chipBack, icon, bulletTip;
        Outline ring;
        Text nameText, chipText;
        Color chipColor = Calm;
        string layoutKey;
        float pulse, lastDanger = -1;

        public RectTransform Root => root;
        public PlayerPlateDetails Details { get; private set; }
        public WorldAnchor Anchor { get; private set; }
        public Text NameLabel => nameText;
        public Text ChipLabel => chipText;
        public Image ChipBack => chipBack;
        public bool Active { get; private set; }
        /// <summary>1 right after the public risk rose, easing back to 0.</summary>
        public float Pulse => pulse;

        static Sprite Glass => glass ? glass : (glass = ShotGlassRow.MakeGlassSprite(GlassState.Full, 100f, new Vector2(.5f, .5f)));

        /// <summary>Danger bands: calm under 25%, amber under 45%, red from there (Deck 1 in 2, Poker 4 in 8).</summary>
        public static Color ChipColor(PublicRiskText risk)
        {
            switch (risk.Kind)
            {
                case RiskChipKind.Safe: return SafeColor;
                case RiskChipKind.Out: return OutColor;
                case RiskChipKind.Risk: return risk.Danger >= .45f ? Hot : risk.Danger >= .25f ? Warm : Calm;
                default: return Calm;
            }
        }

        /// <param name="lift">Canvas units from the head point to the tag's lower edge.</param>
        public static SeatTag Create(RectTransform layer, string name, Func<Vector3> head, Vector2 lift)
        {
            var background = Ui.Panel(layer, name, Back);
            background.pixelsPerUnitMultiplier = .7f; // the rounded sprite's corners become a full pill at this height
            var tag = background.gameObject.AddComponent<SeatTag>();
            tag.back = background;
            tag.root = background.rectTransform;
            tag.root.sizeDelta = new Vector2(220, Height);
            tag.Anchor = WorldAnchor.Attach(tag.root, head, lift);
            tag.Anchor.KeepOnScreen = true;
            tag.root.pivot = new Vector2(.5f, 0f); // grows upward from just above the head
            tag.ring = background.gameObject.AddComponent<Outline>();
            tag.ring.effectColor = PlaceholderArt.Brass;
            tag.ring.effectDistance = new Vector2(2.5f, -2.5f);
            tag.ring.enabled = false;

            // A brass diamond half-tucked under the tag reads as a pointer at whoever must act.
            tag.pointer = Ui.Panel(tag.root, "Turn pointer", PlaceholderArt.Brass, false).rectTransform;
            tag.pointer.Place(new Vector2(.5f, 0f), new Vector2(.5f, .5f), new Vector2(0, -3), new Vector2(15, 15));
            tag.pointer.localRotation = Quaternion.Euler(0, 0, 45);
            tag.pointer.gameObject.SetActive(false);

            tag.nameText = Ui.Label(tag.root, "Name", "", 34, PlaceholderArt.Bone, TextAnchor.MiddleLeft, FontStyle.Bold, true);
            tag.nameText.supportRichText = false;
            tag.nameText.horizontalOverflow = HorizontalWrapMode.Overflow;

            tag.chipBack = Ui.Panel(tag.root, "Risk", Calm);
            tag.chip = tag.chipBack.rectTransform;
            // Moonshine shows a tiny shot glass; the revolver a brass cartridge with a copper tip.
            tag.icon = Ui.Panel(tag.chip, "Icon", PlaceholderArt.Brass, false);
            tag.bulletTip = Ui.Panel(tag.icon.transform, "Tip", Copper, false);
            tag.bulletTip.sprite = PlaceholderArt.Circle;
            tag.bulletTip.rectTransform.Place(new Vector2(.5f, 1f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(10, 13));
            tag.chipText = Ui.Label(tag.chip, "Text", "", 25, PlaceholderArt.Bone, TextAnchor.MiddleLeft, FontStyle.Bold);
            tag.chipText.supportRichText = false;
            tag.chipText.horizontalOverflow = HorizontalWrapMode.Overflow;

            tag.Details = PlayerPlateDetails.Attach(tag.root, false);
            return tag;
        }

        public void Render(PlayerView p, bool me, bool active, PublicRiskText risk, bool moonshine)
        {
            Active = active;
            bool ghost = !p.Alive, quiet = ghost || p.Folded || p.Coward;
            back.color = active ? ActiveBack : ghost ? new Color(Back.r, Back.g, Back.b, .55f) : Back;
            ring.enabled = active;
            pointer.gameObject.SetActive(active);
            nameText.color = active || me ? PlaceholderArt.Brass : ghost ? GhostName : quiet ? DimName : PlaceholderArt.Bone;

            chipColor = ChipColor(risk);
            chipText.color = risk.Kind == RiskChipKind.Risk && risk.Danger >= .25f && risk.Danger < .45f ? PlaceholderArt.Ink : PlaceholderArt.Bone;
            if (pulse <= 0f) chipBack.color = chipColor;

            bool showIcon = risk.Kind == RiskChipKind.Risk;
            string label = p.Name + (me && p.Name != "You" ? " (you)" : "");
            string key = label + "\n" + risk.Chip + "\n" + showIcon + moonshine;
            if (key != layoutKey)
            {
                layoutKey = key;
                nameText.text = Fit(label);
                chipText.text = risk.Chip ?? "";
                if (showIcon)
                {
                    icon.sprite = moonshine ? Glass : null;
                    icon.preserveAspect = moonshine;
                    icon.color = moonshine ? Color.white : PlaceholderArt.Brass;
                }
                icon.enabled = showIcon;
                bulletTip.enabled = showIcon && !moonshine;
                Layout(showIcon, moonshine);
            }

            // Pop only when the public risk rises (a survived shot, a raised bet), never on a fresh deal.
            float danger = risk.Kind == RiskChipKind.Risk ? risk.Danger : -1f;
            if (lastDanger >= 0f && danger > lastDanger + .001f) pulse = 1f;
            lastDanger = danger;
        }

        string Fit(string label)
        {
            nameText.text = label;
            if (nameText.preferredWidth <= MaxNameWidth) return label;
            for (int n = label.Length - 1; n > 1; n--)
            {
                if (char.IsLowSurrogate(label[n])) continue; // never split an emoji pair
                nameText.text = label.Substring(0, n).TrimEnd() + "…";
                if (nameText.preferredWidth <= MaxNameWidth) return nameText.text;
            }
            return nameText.text;
        }

        void Layout(bool showIcon, bool moonshine)
        {
            float nameW = Mathf.Ceil(Mathf.Min(nameText.preferredWidth, MaxNameWidth)) + 2;
            bool hasChip = chipText.text.Length > 0;
            chip.gameObject.SetActive(hasChip);
            var iconSize = moonshine ? new Vector2(17, 23) : new Vector2(10, 13);
            float iconW = showIcon ? iconSize.x + 7 : 0;
            float textW = hasChip ? Mathf.Ceil(chipText.preferredWidth) + 2 : 0;
            float chipW = hasChip ? ChipPad + iconW + textW + ChipPad : 0;
            float width = NamePad + nameW + (hasChip ? Gap + chipW + 7 : NamePad);
            root.sizeDelta = new Vector2(width, Height);
            nameText.rectTransform.Place(new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(NamePad, 1), new Vector2(nameW, Height));
            if (!hasChip) return;
            // Centered pivot so the rise pop grows from the chip's middle.
            chip.Place(new Vector2(1, .5f), new Vector2(.5f, .5f), new Vector2(-7 - chipW / 2, 0), new Vector2(chipW, ChipHeight));
            // The cartridge body sits low so body + tip together stay centered in the chip.
            if (showIcon) icon.rectTransform.Place(new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(ChipPad, moonshine ? 0 : -4), iconSize);
            chipText.rectTransform.Place(new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(ChipPad + iconW, 1), new Vector2(textW, ChipHeight));
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (pulse > 0f)
            {
                pulse = Mathf.MoveTowards(pulse, 0f, dt * 1.4f);
                chip.localScale = Vector3.one * (1f + .3f * pulse * pulse);
                chipBack.color = Color.Lerp(chipColor, Color.white, .55f * pulse * pulse);
            }
            else if (chip.localScale != Vector3.one)
            {
                chip.localScale = Vector3.one;
                chipBack.color = chipColor;
            }
            if (Active) pointer.anchoredPosition = new Vector2(0, -3 + Mathf.Sin(Time.unscaledTime * 5f) * 2.5f);
        }
    }
}
