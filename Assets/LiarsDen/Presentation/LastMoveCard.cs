using LiarsDen.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LiarsDen.Presentation
{
    /// <summary>
    /// The felt's "last move" card in Liar's Deck: a brass rank chip ("TABLE · QUEENS"), then the portrait of whoever
    /// just played with their public claim in big type ("2 × Queens"). Built only from public view data — who played
    /// and how many cards, never which cards — so it is identical on the TV, every phone's table and every PC.
    /// Before the first play of a round only the chip shows.
    /// </summary>
    public sealed class LastMoveCard : MonoBehaviour
    {
        public const float Width = 360, BodyHeight = 80, ChipHeight = 26, PortraitSize = 64;
        const float PopTime = .24f;

        RectTransform root, body;
        Image face;
        CanvasGroup bodyGroup;
        string shownKey;
        float popAge = -1;

        public Text Header { get; private set; }
        public Text Who { get; private set; }
        public Text Claim { get; private set; }
        public Image Face => face;
        /// <summary>True when the card is showing a player's move (not only the rank chip).</summary>
        public bool HasMove => body && body.gameObject.activeSelf;
        public int ShownPid { get; private set; } = -1;
        /// <summary>Canvas height of the visible card below its top edge, for placing anything underneath.</summary>
        public float VisibleHeight => HasMove ? ChipHeight * .5f + BodyHeight : ChipHeight;

        public static LastMoveCard Create(RectTransform parent, string name = "Last Move")
        {
            var root = Ui.Rect(name, parent);
            root.sizeDelta = new Vector2(Width, BodyHeight + ChipHeight * .5f);
            var card = root.gameObject.AddComponent<LastMoveCard>();
            card.root = root;
            root.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;

            // Body first so the chip overlaps its top border like a tab. Opaque, so the brass Outline (offset copies drawn
            // behind) only shows at the rim instead of tinting the whole panel.
            var panel = Ui.Panel(root, "Body", new Color(PlaceholderArt.Panel.r, PlaceholderArt.Panel.g, PlaceholderArt.Panel.b, 1f));
            card.body = panel.rectTransform.Place(new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -ChipHeight * .5f), new Vector2(Width, BodyHeight));
            var rim = panel.gameObject.AddComponent<Outline>();
            rim.effectColor = new Color(PlaceholderArt.Brass.r, PlaceholderArt.Brass.g, PlaceholderArt.Brass.b, .55f);
            rim.effectDistance = new Vector2(1.5f, -1.5f);
            card.bodyGroup = panel.gameObject.AddComponent<CanvasGroup>();

            card.face = CastPortrait.CreateFrame(card.body, "Portrait", PortraitSize, out var frame);
            frame.Place(new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(12, -3), Vector2.one * PortraitSize);

            const float textX = 12 + PortraitSize + 12;
            card.Who = Ui.Label(card.body, "Who", "", 20, PlaceholderArt.Bone, TextAnchor.LowerLeft);
            card.Who.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(textX, -10), new Vector2(Width - textX - 12, 26));
            card.Who.supportRichText = false;
            card.Who.resizeTextForBestFit = true; card.Who.resizeTextMinSize = 13; card.Who.resizeTextMaxSize = 20;
            card.Claim = Ui.Label(card.body, "Claim", "", 32, PlaceholderArt.Bone, TextAnchor.UpperLeft, FontStyle.Normal, true);
            card.Claim.font = Ui.DisplayFont;
            card.Claim.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(textX, -35), new Vector2(Width - textX - 12, 42));
            card.Claim.supportRichText = false;
            card.Claim.horizontalOverflow = HorizontalWrapMode.Overflow;

            var chip = Ui.Panel(root, "Chip", PlaceholderArt.Brass);
            chip.rectTransform.Place(new Vector2(.5f, 1), new Vector2(.5f, 1), Vector2.zero, new Vector2(224, ChipHeight));
            card.Header = Ui.Label(chip.transform, "Header", "", 17, PlaceholderArt.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            card.Header.rectTransform.Fill(2);
            card.Header.supportRichText = false;

            card.Clear();
            return card;
        }

        /// <summary>The Deck claim text for a public play: "1 × Queen", "3 × Queens".</summary>
        public static string ClaimText(Card table, int count) =>
            count + " × " + (count == 1 ? Names.DeckSingular(table) : Names.DeckPlural(table));

        public static string Heading(Card table) => "TABLE · " + Names.DeckPlural(table).ToUpperInvariant();

        /// <summary>Shows the table rank and, when someone has played this round, their face and claim.</summary>
        public void Render(GameView view)
        {
            var deck = view?.Deck;
            if (view == null || view.Mode != GameMode.Deck || deck == null) { Clear(); return; }
            root.gameObject.SetActive(true);
            Header.text = Heading(deck.Table);
            var last = deck.Last;
            bool valid = last != null && view.Players != null && last.Pid >= 0 && last.Pid < view.Players.Length && last.N > 0;
            body.gameObject.SetActive(valid);
            if (!valid) { ShownPid = -1; shownKey = null; return; }
            var player = view.Players[last.Pid];
            bool me = last.Pid == view.Me;
            Who.text = me ? "You claim" : Ui.Esc(player.Name) + " claims";
            Claim.text = ClaimText(deck.Table, last.N);
            // A new play (a different player, count or pile) pops the card; keepalive repaints do not.
            string key = last.Pid + ":" + last.N + ":" + deck.Pile + ":" + deck.Table.Rank;
            if (key != shownKey)
            {
                if (ShownPid != last.Pid || face.sprite == null) face.sprite = CastPortrait.For(player.Emoji, "smug");
                face.enabled = face.sprite != null;
                popAge = shownKey == null ? -1 : 0;
                shownKey = key;
            }
            ShownPid = last.Pid;
        }

        public void Clear()
        {
            ShownPid = -1; shownKey = null; popAge = -1;
            if (Header) Header.text = "";
            if (Who) Who.text = "";
            if (Claim) Claim.text = "";
            if (face) { face.sprite = null; face.enabled = false; }
            if (body) { body.localScale = Vector3.one; body.gameObject.SetActive(false); }
            if (root) root.gameObject.SetActive(false);
        }

        void Update()
        {
            if (popAge < 0 || !body) return;
            popAge += Mathf.Min(Time.unscaledDeltaTime, .05f);
            float t = Mathf.Clamp01(popAge / PopTime);
            body.localScale = Vector3.one * (1 + Mathf.Sin(t * Mathf.PI) * .07f);
            if (bodyGroup) bodyGroup.alpha = Mathf.Lerp(.55f, 1, Mathf.Clamp01(t * 3));
            if (t >= 1) { popAge = -1; body.localScale = Vector3.one; if (bodyGroup) bodyGroup.alpha = 1; }
        }
    }
}
