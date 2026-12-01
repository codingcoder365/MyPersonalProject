using System;
using LiarsDen.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LiarsDen.Presentation
{
    /// <summary>A crooked casino invitation: choose a game, then take a seat alone or with friends.</summary>
    public sealed class MenuScreen : MonoBehaviour
    {
        RectTransform root;
        Button deckButton, pokerButton, cardPackButton, punishmentButton;
        Text blurb, error, soloHint;
        GameMode mode;
        public Action<GameMode> OnPlay;
        public Action<GameMode> OnHost;
        public Action<GameMode> OnOnline;
        public Action OnPreview;
        public Action OnTutorial;

        public void Build(RectTransform canvasRoot, GameMode initial)
        {
            mode = initial;
            var shade = Ui.Panel(canvasRoot, "Menu", new Color(0.025f, 0.025f, 0.04f, 0.35f), false);
            shade.raycastTarget = true;
            root = shade.rectTransform.Fill();

            var paper = Ui.Panel(root, "Invitation", new Color(0.075f, 0.08f, 0.085f, 0.97f));
            paper.rectTransform.Place(Vector2.one * 0.5f, Vector2.one * 0.5f, new Vector2(-410, 0), new Vector2(970, 825));
            var border = paper.gameObject.AddComponent<Outline>();
            border.effectColor = new Color(PlaceholderArt.Brass.r, PlaceholderArt.Brass.g, PlaceholderArt.Brass.b, 0.6f);
            border.effectDistance = new Vector2(2, -2);
            var shadow = paper.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, 0.5f);
            shadow.effectDistance = new Vector2(12, -15);

            Label("Eyebrow", "THE DEVIL'S SOCIAL CLUB", 23, PlaceholderArt.Brass, -410, 335, 870, 40);
            var title = Label("Title", "THE RACKET", 118, PlaceholderArt.Bone, -410, 236, 930, 155, FontStyle.Bold);
            title.font = Ui.DisplayFont; title.fontStyle = FontStyle.Normal;
            title.resizeTextForBestFit = true; title.resizeTextMinSize = 62; title.resizeTextMaxSize = 118;
            title.rectTransform.localEulerAngles = new Vector3(0, 0, -2);
            var line = Ui.Panel(root, "TitleRule", PlaceholderArt.Brass, false);
            line.rectTransform.Place(Vector2.one * 0.5f, Vector2.one * 0.5f, new Vector2(-410, 151), new Vector2(700, 3));
            Label("Tagline", "Keep a straight face. Keep your seat.", 30, PlaceholderArt.Bone, -410, 107, 850, 55, FontStyle.Italic);
            Label("PickMode", "CHOOSE YOUR BAD IDEA", 20, new Color(0.65f, 0.75f, 0.72f), -410, 38, 850, 35);

            deckButton = Ui.Button(root, "Deck", "LIAR'S DECK", PlaceholderArt.Brass, PlaceholderArt.Ink, () => Select(GameMode.Deck), 29);
            Place(deckButton, -615, -24, 375, 76);
            pokerButton = Ui.Button(root, "Poker", "LIAR'S POKER", PlaceholderArt.Brass, PlaceholderArt.Ink, () => Select(GameMode.Poker), 29);
            Place(pokerButton, -205, -24, 375, 76);
            blurb = Label("Blurb", "", 24, PlaceholderArt.Bone, -410, -110, 850, 80);
            punishmentButton = Ui.Button(root, "Punishment", "", new Color(.15f,.19f,.17f,.92f), PlaceholderArt.Bone, () =>
            {
                PunishmentSettings.SetStyle(PunishmentSettings.Style == PunishmentStyle.Moonshine ? PunishmentStyle.Revolver : PunishmentStyle.Moonshine);
                Select(mode);
            }, 21);
            Place(punishmentButton, -410, -171, 500, 38);

            var play = Ui.Button(root, "Play", "Play solo", PlaceholderArt.Brass, PlaceholderArt.Ink, () => OnPlay?.Invoke(mode), 35);
            Place(play, -615, -230, 375, 86);
            var host = Ui.Button(root, "Host", "Host a table", PlaceholderArt.Hex("257c70"), Color.white,
                () => { ShowError(null); OnHost?.Invoke(mode); }, 35);
            Place(host, -205, -230, 375, 86);
            soloHint = Label("SoloHint", "ROOK + THREE SHADY BOTS", 18, new Color(0.65f, 0.75f, 0.72f), -615, -293, 390, 35);
            soloHint.resizeTextForBestFit = true; soloHint.resizeTextMinSize = 13; soloHint.resizeTextMaxSize = 18;
            Label("HostHint", "FRIENDS JOIN ON PHONES", 18, new Color(0.65f, 0.75f, 0.72f), -205, -293, 390, 35);
            var online = Ui.Button(root, "Online", "Play online · chat & voice", PlaceholderArt.Hex("334b44"), PlaceholderArt.Bone, () => OnOnline?.Invoke(mode), 22);
            Place(online, -410, -337, 580, 40);
            error = Label("HostError", "", 17, new Color(1, 0.65f, 0.4f), -410, -384, 860, 44);

            // Actual game cards double as the title's key art. Their original vector faces stay crisp at any size.
            var cardK = CardWidget.Create(root, 210);
            ((RectTransform)cardK.transform).Place(Vector2.one * 0.5f, Vector2.one * 0.5f, new Vector2(325, 35), new Vector2(210, 210 * CardArtwork.HeightPerWidth));
            cardK.transform.localEulerAngles = new Vector3(0, 0, 17);
            cardK.ShowFace(Card.King);
            var cardQ = CardWidget.Create(root, 210);
            ((RectTransform)cardQ.transform).Place(Vector2.one * 0.5f, Vector2.one * 0.5f, new Vector2(690, 35), new Vector2(210, 210 * CardArtwork.HeightPerWidth));
            cardQ.transform.localEulerAngles = new Vector3(0, 0, -17);
            cardQ.ShowFace(Card.Queen);
            var joker = CardWidget.Create(root, 245);
            ((RectTransform)joker.transform).Place(Vector2.one * 0.5f, Vector2.one * 0.5f, new Vector2(510, 65), new Vector2(245, 245 * CardArtwork.HeightPerWidth));
            joker.transform.localEulerAngles = new Vector3(0, 0, -4);
            joker.ShowFace(Card.Joker);
            Label("RightTitle", "FOUR SEATS.\nZERO HONEST PEOPLE.", 37, PlaceholderArt.Bone, 510, 330, 720, 110, FontStyle.Bold);
            var stamp = Ui.Panel(root, "Stamp", PlaceholderArt.HellRed);
            stamp.rectTransform.Place(Vector2.one * 0.5f, Vector2.one * 0.5f, new Vector2(540, -185), new Vector2(360, 67));
            stamp.rectTransform.localEulerAngles = new Vector3(0, 0, 6);
            var stampText = Ui.Label(stamp.transform, "Text", "NO REFUNDS", 31, PlaceholderArt.Bone, TextAnchor.MiddleCenter, FontStyle.Bold);
            stampText.rectTransform.Fill();
            Label("RightHint", "Bluff. Call. Survive.\nLast sinner standing wins.", 25, PlaceholderArt.Bone, 510, -268, 680, 66);
            // Optional guided round with the House. Never forced before a normal game.
            var tutorialButton = Ui.Button(root, "Tutorial", "New here? Learn from the Devil", PlaceholderArt.Hex("5b1a1f"), PlaceholderArt.Bone, () => OnTutorial?.Invoke(), 22);
            Place(tutorialButton, 510, -332, 350, 50);
            var preview = Ui.Button(root, "CharacterPreview", "Meet the cast / choose avatar", PlaceholderArt.Hex("24483f"), PlaceholderArt.Bone, () => OnPreview?.Invoke(), 23);
            Place(preview, 510, -394, 350, 52);
            cardPackButton = Ui.Button(root, "CardPack", "", new Color(.15f,.19f,.17f,.85f), PlaceholderArt.Bone, () =>
            {
                CardArtwork.SetStyle((CardStyle)(((int)CardArtwork.CurrentStyle + 1) % 4));
                UpdateCardPackLabel();
            }, 21);
            Place(cardPackButton, 510, -456, 350, 44);
            UpdateCardPackLabel();
            var footer = Ui.Label(root, "Footer", "THE HOUSE IS DELIGHTED TO HAVE YOU.", 18, new Color(1, 1, 1, 0.55f), TextAnchor.LowerCenter);
            footer.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 24), new Vector2(1500, 35));
            Select(mode);
        }

        Text Label(string name, string value, int size, Color color, float x, float y, float width, float height, FontStyle style = FontStyle.Normal)
        {
            var label = Ui.Label(root, name, value, size, color, TextAnchor.MiddleCenter, style, false);
            label.rectTransform.Place(Vector2.one * 0.5f, Vector2.one * 0.5f, new Vector2(x, y), new Vector2(width, height));
            return label;
        }
        static void Place(Button b, float x, float y, float width, float height) =>
            ((RectTransform)b.transform).Place(Vector2.one * 0.5f, Vector2.one * 0.5f, new Vector2(x, y), new Vector2(width, height));

        void Select(GameMode m)
        {
            mode = m;
            Highlight(deckButton, m == GameMode.Deck);
            Highlight(pokerButton, m == GameMode.Poker);
            bool moonshine = PunishmentSettings.Style == PunishmentStyle.Moonshine;
            blurb.text = m == GameMode.Deck
                ? "Play 1–3 cards face down. Tell a convincing lie.\n" + (moonshine ? "Losers drink 1 of 6 shots. One is spiked." : "Call the bluff — somebody takes the revolver.")
                : (moonshine ? "Texas Hold'em. Every bet spikes another of 8 shots." : "Texas Hold'em with bullets instead of chips.") + "\nCall, fold, or go all in. Keep your nerve.";
            Ui.SetButton(punishmentButton, "House rules: " + PunishmentSettings.Label + "  ›", true);
        }
        static void Highlight(Button b, bool on)
        {
            b.targetGraphic.color = on ? PlaceholderArt.Brass : PlaceholderArt.Hex("24483f");
            var label = b.GetComponentInChildren<Text>();
            if (label) label.color = on ? PlaceholderArt.Ink : PlaceholderArt.Bone;
        }
        public void SetVisible(bool on) { root.gameObject.SetActive(on); if (on) Select(mode); }
        void UpdateCardPackLabel() => Ui.SetButton(cardPackButton, "Cards: " + CardArtwork.StyleLabel + "  ›", true);
        public void SetAvatar(string name) => soloHint.text = Ui.Esc(name.ToUpperInvariant()) + " + THREE SHADY BOTS";
        public void ShowError(string message) => error.text = Ui.Esc(message);
    }
}
