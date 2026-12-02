using System;
using System.Collections.Generic;
using LiarsDen.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LiarsDen.Presentation
{
    /// <summary>
    /// The always-on table HUD (port of ui.js updateSeats / renderTable / bubbles / toast): seat tags over heads,
    /// speech bubbles above them, the table read-out, the House line, the message line, the BANG! flag,
    /// the screen flash, and the toast for rejected actions.
    /// </summary>
    public sealed class Hud : MonoBehaviour
    {
        /// <summary>Canvas units from a character's head point to the bottom of its seat tag (clears hats and ears).</summary>
        public const float TagLift = 100f;

        sealed class SpeechBubble
        {
            public CanvasGroup Group;
            public Text Text;
            public float Timer;
        }

        readonly SeatTag[] tags = new SeatTag[4];
        readonly SpeechBubble[] bubbles = new SpeechBubble[4];
        readonly List<CardWidget> readoutCards = new List<CardWidget>();
        RectTransform root, worldLayer, tableLayer, readout, readoutRow;
        CanvasGroup tableLayerGroup;
        bool focus;
        GameMode? readoutMode;
        Text house, message, readoutTitle, readoutClaim, deckComposition, pileLabel, toastText;
        LastMoveCard lastMove;
        /// <summary>Top of the Deck last-move card, below the pile card, relative to the felt's center.</summary>
        const float LastMoveTop = -68f;
        /// <summary>The felt's "who just played" card in Liar's Deck.</summary>
        public LastMoveCard LastMove => lastMove;
        Text room;
        CanvasGroup toastGroup, bangGroup;
        RectTransform bangRoot;
        Image flash;
        ToolbarButton muteButton;
        Button inviteButton;
        CanvasGroup hintGroup;
        float toastT, flashA, bangT, hintT;
        /// <summary>Seconds the camera tip stays up after the table appears, before it fades away.</summary>
        public const float LookHintSeconds = 8f;

        public Action OnLeave;
        public Action OnInvite;
        public Action<bool> OnMute;

        public void Build(RectTransform canvasRoot, CharacterView[] chars, RevolverView gun, Vector3 tableCenter)
        {
            root = Ui.Rect("HUD", canvasRoot);
            root.Fill();

            worldLayer = Ui.Rect("World Layer", root);
            worldLayer.Fill();
            // Plates and the read-out live in their own layer so the revolver close-up can fade them out.
            tableLayer = Ui.Rect("Table Layer", worldLayer);
            tableLayer.Fill();
            tableLayerGroup = tableLayer.gameObject.AddComponent<CanvasGroup>();
            tableLayerGroup.blocksRaycasts = true;

            // Table read-out, pinned to the middle of the felt.
            readout = Ui.Rect("Table Readout", tableLayer);
            // Only nameplates are interactive. Public cards and their labels must not steal table-toy clicks.
            readout.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
            readout.sizeDelta = new Vector2(520, 184);
            WorldAnchor.Attach(readout, () => tableCenter, new Vector2(0, -4));
            readoutTitle = Ui.Label(readout, "Title", "", 23, PlaceholderArt.Bone, TextAnchor.MiddleCenter, FontStyle.Normal, true);
            readoutTitle.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(520, 32));
            readoutRow = Ui.Rect("Cards", readout);
            readoutRow.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -3), new Vector2(520, 118));
            Ui.Row(readoutRow, 8f);
            for (int i = 0; i < 5; i++)
            {
                var card = CardWidget.Create(readoutRow, 84f);
                card.SetReadableIndex(true);
                readoutCards.Add(card);
            }
            pileLabel = Ui.Label(readoutRow, "Pile", "", 22, PlaceholderArt.Bone, TextAnchor.MiddleCenter, FontStyle.Normal, true);
            pileLabel.rectTransform.sizeDelta = new Vector2(88, 112);
            readoutClaim = Ui.Label(readout, "Claim", "", 22, PlaceholderArt.Bone, TextAnchor.MiddleCenter, FontStyle.Normal, true);
            readoutClaim.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(650, 30));
            deckComposition = Ui.Label(readout,"Deck Composition","",17,new Color(.94f,.88f,.76f,.78f),TextAnchor.MiddleCenter,FontStyle.Normal,true);
            deckComposition.rectTransform.Place(Vector2.one*.5f,new Vector2(.5f,1),new Vector2(0,-94),new Vector2(520,24));
            deckComposition.supportRichText = false;
            // No bare text on the felt: every readout line sits in a pill hugging its text. The title (a Poker stage or
            // "Shuffling…") is a brass chip like the last-move card's rank chip.
            readoutTitle.color = PlaceholderArt.Ink;
            if (readoutTitle.TryGetComponent<Shadow>(out var titleShadow)) titleShadow.enabled = false;
            TextBacking.Attach(readoutTitle, PlaceholderArt.Brass, 16, 3);
            TextBacking.Attach(readoutClaim, TextBacking.Dark, 16, 4);
            TextBacking.Attach(pileLabel, TextBacking.Dark, 12, 4);
            TextBacking.Attach(deckComposition, TextBacking.Dark, 12, 3);
            // Liar's Deck: the rank chip and who just played (face + claim) replace the plain title and claim lines.
            lastMove = LastMoveCard.Create(readout);
            lastMove.GetComponent<RectTransform>().Place(new Vector2(.5f, .5f), new Vector2(.5f, 1), new Vector2(0, LastMoveTop), lastMove.GetComponent<RectTransform>().sizeDelta);

            // One compact tag over each head (name + one risk chip); the felt stays free for cards and props.
            // Speech bubbles pop above the tag so neither hides the other.
            for (int i = 0; i < 4; i++)
            {
                var ch = chars[i];
                tags[i] = SeatTag.Create(tableLayer, "Plate " + i, () => ch.Head, new Vector2(0, TagLift));

                var anchor = Ui.Rect("Bubble " + i, worldLayer);
                anchor.sizeDelta = new Vector2(250, 10);
                WorldAnchor.Attach(anchor, () => ch.Head, new Vector2(0, TagLift + SeatTag.Height + 20));
                var panel = Ui.Panel(anchor, "Panel", PlaceholderArt.Bone);
                panel.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(250, 48));
                var v = Ui.Column(panel.rectTransform, 0f, TextAnchor.MiddleCenter);
                v.padding = new RectOffset(14, 14, 10, 10);
                v.childControlWidth = v.childControlHeight = true;
                v.childForceExpandWidth = true;
                panel.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                var text = Ui.Label(panel.transform, "Text", "", 20, PlaceholderArt.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
                var group = panel.gameObject.AddComponent<CanvasGroup>();
                group.alpha = 0f;
                bubbles[i] = new SpeechBubble { Group = group, Text = text };
            }

            // BANG! flag out of the barrel.
            bangRoot = Ui.Rect("Bang Flag", worldLayer);
            bangRoot.sizeDelta = new Vector2(300, 120);
            WorldAnchor.Attach(bangRoot, () => gun.Muzzle, new Vector2(40, 60));
            var flag = Ui.Panel(bangRoot, "Flag", PlaceholderArt.Bone);
            flag.rectTransform.Fill();
            var flagOutline = flag.gameObject.AddComponent<Outline>();
            flagOutline.effectColor = PlaceholderArt.HellRed;
            flagOutline.effectDistance = new Vector2(5, -5);
            var bangText = Ui.Label(flag.transform, "Text", "BANG!", 72, PlaceholderArt.HellRed, TextAnchor.MiddleCenter, FontStyle.Bold);
            bangText.rectTransform.Fill();
            bangGroup = flag.gameObject.AddComponent<CanvasGroup>();
            bangGroup.alpha = 0f;

            // Fixed HUD: the House at top-left, buttons top-right, message line above the controls.
            house = Ui.Label(root, "House", "", 24, PlaceholderArt.Bone, TextAnchor.UpperLeft, FontStyle.Normal, true);
            house.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28, -22), new Vector2(900, 40));
            room = Ui.Label(root, "Room", "", 18, PlaceholderArt.Bone, TextAnchor.UpperLeft, FontStyle.Bold, true);
            room.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28, -62), new Vector2(1250, 38));
            // The camera tip shows when the table appears, then gets out of the way (see Update).
            var lookHint = Ui.Label(root, "Look Hint", "Right-drag to look  ·  Home to center", 16, new Color(.8f,.78f,.68f,.75f), TextAnchor.UpperRight);
            lookHint.rectTransform.Place(new Vector2(1,1),new Vector2(1,1),new Vector2(-26,-82),new Vector2(460,26));
            hintGroup = lookHint.gameObject.AddComponent<CanvasGroup>();
            hintGroup.blocksRaycasts = false;
            hintT = LookHintSeconds;
            // Fixed HUD text sits in pills too; the hint's pill fades with the hint.
            TextBacking.Attach(house, TextBacking.Dark, 16, 5);
            TextBacking.Attach(room, TextBacking.Dark, 14, 5);
            TextBacking.Attach(lookHint, new Color(PlaceholderArt.Panel.r, PlaceholderArt.Panel.g, PlaceholderArt.Panel.b, .6f), 12, 3);
            // One quiet row of icons on the right (fullscreen and music are added by DisplaySettings/MusicControl).
            ToolbarButton.Create(root, "Leave", GlyphShape.Door, "Leave table", () => OnLeave?.Invoke(), ToolbarButton.LeaveSlot);
            muteButton = ToolbarButton.Create(root, "Mute", GlyphShape.Speaker, "Sound: on", ToggleMute, ToolbarButton.SoundSlot);
            inviteButton = Ui.Button(root, "Invite", "Invite", ToolbarButton.PillBack, PlaceholderArt.Bone, () => OnInvite?.Invoke(), 20);
            ((RectTransform)inviteButton.transform).Place(Vector2.one, Vector2.one, ToolbarButton.LeftOfRow, new Vector2(168, ToolbarButton.Size));
            inviteButton.gameObject.SetActive(false);
            message = Ui.Label(root, "Message", "", 21, PlaceholderArt.Bone, TextAnchor.MiddleCenter, FontStyle.Normal, true);
            message.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 216), new Vector2(1000, 30));
            TextBacking.Attach(message, TextBacking.Dark, 18, 6);

            var toast = Ui.Panel(root, "Toast", PlaceholderArt.HellRed);
            toast.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 224), new Vector2(720, 48));
            toastText = Ui.Label(toast.transform, "Text", "", 26, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            toastText.rectTransform.Fill(8);
            toastGroup = toast.gameObject.AddComponent<CanvasGroup>();
            toastGroup.alpha = 0f;
            toastGroup.blocksRaycasts = false;

            flash = Ui.Panel(root, "Flash", new Color(1, 1, 1, 0), false);
            flash.rectTransform.Fill();
            flash.raycastTarget = false;
        }

        bool muted;

        void ToggleMute()
        {
            muted = !muted;
            muteButton.Set(muted ? "Sound: off" : "Sound: on", muted);
            OnMute?.Invoke(muted);
        }

        public void SetVisible(bool on)
        {
            bool appearing = on && !root.gameObject.activeSelf;
            root.gameObject.SetActive(on);
            if (appearing) { hintT = LookHintSeconds; if (hintGroup) hintGroup.alpha = 1; }
            focus = false;
            tableLayerGroup.blocksRaycasts = on;
            foreach (var tag in tags) tag?.Details.SetAvailable(on);
            if (!on)
                foreach (var b in bubbles) { b.Timer = 0; b.Group.alpha = 0; }
        }

        public void SetRoom(string code, string url, bool tvOnly)
        {
            bool phoneRoom = !string.IsNullOrEmpty(code) && !string.IsNullOrEmpty(url);
            room.text = !phoneRoom && !string.IsNullOrEmpty(code) ? "Steam table " + Ui.Esc(code) : "";
            room.gameObject.SetActive(room.text.Length > 0);
            Ui.SetButton(inviteButton, "Invite · " + code, true, phoneRoom);
            message.rectTransform.anchoredPosition = new Vector2(0, tvOnly ? 24 : 216);
        }

        public void SetHouseLineVisible(bool visible) { if (house) house.enabled = visible; }

        public void Render(GameView v)
        {
            house.text = $"The House: “{Ui.Esc(v.House)}”";
            message.text = Ui.FixYou(Ui.Esc(PunishmentSettings.PresentMessage(v.Message)));
            // An accepted First Out finish retains Last while the fresh deal is scheduled.
            // Only this explicit public winner opens the notice; reveal/pull scenes retain their own timing.
            bool roundWon = v.Mode == GameMode.Deck && v.Phase == Phase.Busy && v.Deck != null
                && v.Deck.RoundWinner >= 0 && v.Deck.RoundWinner < v.Players.Length;
            message.enabled = v.Me < 0 && v.Scene == null && !v.Over
                && (v.Mode == GameMode.Poker || v.Deck?.Last == null || roundWon);
            RenderPlates(v);
            RenderReadout(v);
        }

        void RenderPlates(GameView v)
        {
            bool moonshine = PunishmentSettings.Style == PunishmentStyle.Moonshine;
            for (int i = 0; i < 4 && i < v.Players.Length; i++)
            {
                var p = v.Players[i];
                var tag = tags[i];
                tag.Root.gameObject.SetActive(p.Participating);
                if (!p.Participating) { tag.Details.Close(); continue; }
                bool active = v.Turn == p.Pid && p.Alive && !v.Over && v.Phase == Phase.Turn;
                var risk = PublicRiskText.For(v.Mode, p, moonshine);
                // The full public wording stays one hover/tap away; the tag carries only the name and the chip.
                tag.Details.SetContent(risk.Detail);
                tag.Render(p, p.Pid == v.Me, active, risk, moonshine);
            }
        }

        void RenderReadout(GameView v)
        {
            if (readoutMode != v.Mode)
            {
                readoutMode = v.Mode;
                // Keep captions below the cards, clear of the jug and inner seat details.
                if (v.Mode == GameMode.Deck)
                {
                    // Pile card, the last-move card (rank chip + who played what), then the one quiet deck fact.
                    // "Shuffling…" between rounds still uses the plain title line in the card's place.
                    readoutRow.anchoredPosition = new Vector2(0, -3);
                    readoutTitle.rectTransform.Place(new Vector2(.5f, .5f), new Vector2(.5f, 1), new Vector2(0, -66), new Vector2(520, 30));
                    readoutClaim.rectTransform.Place(new Vector2(.5f, .5f), new Vector2(.5f, 1), new Vector2(0, -120), new Vector2(650, 30));
                }
                else
                {
                    readoutRow.anchoredPosition = new Vector2(0, -42);
                    readoutTitle.rectTransform.Place(new Vector2(.5f, .5f), new Vector2(.5f, 1), new Vector2(0, -105), new Vector2(520, 30));
                    // A little lower than the old bare line so the stage chip and pot pill don't touch.
                    readoutClaim.rectTransform.Place(new Vector2(.5f, .5f), new Vector2(.5f, 1), new Vector2(0, -147), new Vector2(650, 30));
                }
            }
            // The public reveal owns the felt's center until its cards and verdict have finished.
            // Do not place a stale claim or pile count underneath that physical reveal.
            bool revealing = v.Scene != null && v.Scene.Kind == SceneKind.DeckReveal;
            readout.gameObject.SetActive(!revealing);
            if (revealing) return;
            foreach (var c in readoutCards) c.gameObject.SetActive(false);
            pileLabel.gameObject.SetActive(false);
            deckComposition.gameObject.SetActive(v.Mode == GameMode.Deck && v.Deck != null);
            bool deckCard = v.Mode == GameMode.Deck && v.Deck != null;
            readoutTitle.gameObject.SetActive(!deckCard);
            readoutClaim.gameObject.SetActive(!deckCard);
            if (deckCard) lastMove.Render(v); else lastMove.Clear();
            if (v.Mode == GameMode.Deck)
            {
                var d = v.Deck;
                if (d == null)
                {
                    readoutTitle.text = "Shuffling…";
                    readoutClaim.text = "";
                    return;
                }
                readoutTitle.text = "";
                readoutClaim.text = "";
                deckComposition.text = DeckCaption(d.Table, d.Composition);
                // The quiet deck fact sits just under whatever the card shows (only the chip before the first play).
                deckComposition.rectTransform.anchoredPosition = new Vector2(0, LastMoveTop - lastMove.VisibleHeight - 4);
                readoutCards[0].gameObject.SetActive(true);
                readoutCards[0].ShowFace(d.Table);
                pileLabel.gameObject.SetActive(d.Pile > 0);
                pileLabel.text = d.Pile > 0 ? $"{d.Pile} in pile" : "";
            }
            else
            {
                var P = v.Poker;
                if (P == null)
                {
                    readoutTitle.text = "Shuffling…";
                    readoutClaim.text = "";
                    return;
                }
                readoutTitle.text = Content.Stages[Mathf.Clamp(P.Stage, 0, 3)].ToUpperInvariant();
                for (int i = 0; i < 5; i++)
                {
                    readoutCards[i].gameObject.SetActive(true);
                    if (i < P.Board.Count) readoutCards[i].ShowFace(P.Board[i]);
                    else readoutCards[i].ShowBack();
                }
                readoutClaim.text = P.AllIn >= 0
                    ? $"<b>{Ui.Esc(v.Players[P.AllIn].Name)}</b> · ALL IN"
                    : $"POT  {P.Pot}" + (PunishmentSettings.Style == PunishmentStyle.Moonshine ? " shots" : " bullets");
            }
        }

        /// <summary>
        /// The one deck fact a caller needs: how many cards can honestly be the table rank. Shorter than listing the
        /// whole deck, and it follows non-standard compositions.
        /// </summary>
        public static string DeckCaption(Card table, DeckComposition composition)
        {
            composition = composition ?? new DeckComposition();
            int count = table.Rank == Card.King.Rank ? composition.Kings : table.Rank == Card.Queen.Rank ? composition.Queens
                : table.Rank == Card.Ace.Rank ? composition.Aces : -1;
            int jokers = composition.Jokers;
            string wild = jokers == 1 ? "1 wild Joker" : $"{jokers} wild Jokers";
            if (count < 0) return $"Deck: {composition.Kings} Kings · {composition.Queens} Queens · {composition.Aces} Aces · {wild}";
            string rank = count == 1 ? Names.DeckSingular(table) : Names.DeckPlural(table);
            return jokers > 0 ? $"Deck has {count} {rank} + {wild}" : $"Deck has {count} {rank}";
        }

        public void ShowBubble(int seat, string text)
        {
            if (seat < 0 || seat >= 4) return;
            bubbles[seat].Text.text = Ui.Esc(text);
            bubbles[seat].Timer = 2.4f;
        }

        public void Toast(string text)
        {
            toastText.text = Ui.Esc(text);
            toastT = 2.6f;
        }

        public void Flash() => flashA = 0.85f;

        /// <summary>Revolver close-up: fade out the name plates and the table read-out.</summary>
        public void SetFocus(bool on)
        {
            focus = on;
            if (tableLayerGroup) tableLayerGroup.blocksRaycasts = !on;
            foreach (var tag in tags) tag?.Details.SetAvailable(!on && root && root.gameObject.activeSelf);
        }

        public void Bang() => bangT = 1.9f;

        void Update()
        {
            float dt = Time.deltaTime;
            if (tableLayerGroup) tableLayerGroup.alpha = Mathf.MoveTowards(tableLayerGroup.alpha, focus ? 0f : 1f, dt * 4f);
            foreach (var b in bubbles)
            {
                if (b == null) continue;
                b.Timer = Mathf.Max(0f, b.Timer - dt);
                b.Group.alpha = Mathf.Clamp01(b.Timer / 0.25f);
                float age = 2.4f - b.Timer;
                b.Group.transform.localScale = Vector3.one * (b.Timer > 0f ? 1f + Mathf.Sin(Mathf.Clamp01(age / .24f) * Mathf.PI) * .1f : 1f);
            }
            if (hintGroup)
            {
                hintT = Mathf.Max(0f, hintT - Time.unscaledDeltaTime);
                hintGroup.alpha = Mathf.Clamp01(hintT / 1.2f);
            }
            if (toastGroup)
            {
                toastT = Mathf.Max(0f, toastT - dt);
                toastGroup.alpha = Mathf.Clamp01(toastT / 0.3f);
            }
            if (flash)
            {
                flashA = Mathf.MoveTowards(flashA, 0f, dt * 2.5f);
                flash.color = new Color(1f, 0.97f, 0.9f, flashA);
            }
            if (bangGroup)
            {
                bangT = Mathf.Max(0f, bangT - dt);
                bangGroup.alpha = Mathf.Clamp01(bangT / 0.3f);
                float age = 1.9f - bangT;
                float pop = age < 0.18f ? Mathf.Lerp(0.2f, 1.25f, age / 0.18f) : Mathf.Lerp(1.25f, 1f, Mathf.Clamp01((age - 0.18f) / 0.12f));
                bangRoot.localScale = Vector3.one * (bangT > 0f ? pop : 1f);
            }
        }
    }
}
