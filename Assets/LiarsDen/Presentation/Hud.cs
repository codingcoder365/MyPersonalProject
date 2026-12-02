using System;
using System.Collections.Generic;
using LiarsDen.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LiarsDen.Presentation
{
    /// <summary>
    /// The always-on table HUD (port of ui.js updateSeats / renderTable / bubbles / toast): name plates on the
    /// felt, speech bubbles over heads, the table read-out, the House line, the message line, the BANG! flag,
    /// the screen flash, and the toast for rejected actions.
    /// </summary>
    public sealed class Hud : MonoBehaviour
    {
        sealed class Plate
        {
            public RectTransform Root;
            public Image Bg, Active;
            public Text Name, Meta, Odds;
            public PlayerPlateDetails Details;
        }

        sealed class SpeechBubble
        {
            public CanvasGroup Group;
            public Text Text;
            public float Timer;
        }

        readonly Plate[] plates = new Plate[4];
        readonly SpeechBubble[] bubbles = new SpeechBubble[4];
        readonly List<CardWidget> readoutCards = new List<CardWidget>();
        RectTransform root, worldLayer, tableLayer, readout, readoutRow;
        CanvasGroup tableLayerGroup;
        bool focus;
        GameMode? readoutMode;
        Text house, message, readoutTitle, readoutClaim, deckComposition, pileLabel, toastText;
        Text room;
        CanvasGroup toastGroup, bangGroup;
        RectTransform bangRoot;
        Image flash;
        Button muteButton, inviteButton;
        float toastT, flashA, bangT;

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
            deckComposition = Ui.Label(readout,"Deck Composition","",17,PlaceholderArt.Bone,TextAnchor.MiddleCenter);
            deckComposition.rectTransform.Place(Vector2.one*.5f,new Vector2(.5f,1),new Vector2(0,-130),new Vector2(650,26));
            deckComposition.supportRichText = false;

            // Name plates on the table edge, speech bubbles over heads.
            for (int i = 0; i < 4; i++)
            {
                var ch = chars[i];
                var plate = new Plate { Bg = Ui.Panel(tableLayer, "Plate " + i, Color.clear) };
                plate.Root = plate.Bg.rectTransform;
                plate.Root.sizeDelta = new Vector2(228, 52);
                // Keep the type below the ornamental cocktail feet and held-card silhouettes.
                WorldAnchor.Attach(plate.Root, () => ch.TableSpot, new Vector2(0, -32));
                plate.Active = Ui.Panel(plate.Root, "Active", PlaceholderArt.Brass);
                plate.Active.sprite = PlaceholderArt.Circle;
                plate.Active.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(-112, -13), new Vector2(7, 7));
                plate.Name = Ui.Label(plate.Root, "Name", "", 24, PlaceholderArt.Bone, TextAnchor.UpperCenter, FontStyle.Normal, true);
                plate.Name.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(8, 0), new Vector2(174, 28));
                plate.Name.resizeTextForBestFit = true; plate.Name.resizeTextMinSize = 18; plate.Name.resizeTextMaxSize = 24;
                plate.Name.verticalOverflow = VerticalWrapMode.Truncate;
                plate.Meta = Ui.Label(plate.Root, "Meta", "", 19, PlaceholderArt.Bone, TextAnchor.MiddleCenter, FontStyle.Normal, true);
                plate.Meta.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-55, 2), new Vector2(110, 22));
                plate.Odds = Ui.Label(plate.Root, "Odds", "", 19, PlaceholderArt.Bone, TextAnchor.MiddleCenter, FontStyle.Normal, true);
                plate.Odds.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(55, 2), new Vector2(120, 22));
                plate.Details = PlayerPlateDetails.Attach(plate.Root);
                plates[i] = plate;

                var anchor = Ui.Rect("Bubble " + i, worldLayer);
                anchor.sizeDelta = new Vector2(250, 10);
                WorldAnchor.Attach(anchor, () => ch.Head, new Vector2(0, 96));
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
            house.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28, -22), new Vector2(1200, 40));
            room = Ui.Label(root, "Room", "", 18, PlaceholderArt.Bone, TextAnchor.UpperLeft, FontStyle.Bold, true);
            room.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28, -62), new Vector2(1250, 38));
            var lookHint = Ui.Label(root, "Look Hint", "Right-drag to look  ·  Home to center", 16, new Color(.8f,.78f,.68f,.75f), TextAnchor.UpperRight);
            lookHint.rectTransform.Place(new Vector2(1,1),new Vector2(1,1),new Vector2(-26,-82),new Vector2(460,26));
            var leave = Ui.Button(root, "Leave", "Leave", PlaceholderArt.Panel, PlaceholderArt.Bone, () => OnLeave?.Invoke(), 22);
            ((RectTransform)leave.transform).Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24, -18), new Vector2(120, 48));
            muteButton = Ui.Button(root, "Mute", "Sound: on", PlaceholderArt.Panel, PlaceholderArt.Bone, ToggleMute, 22);
            ((RectTransform)muteButton.transform).Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-156, -18), new Vector2(160, 48));
            inviteButton = Ui.Button(root, "Invite", "Invite", PlaceholderArt.Panel, PlaceholderArt.Bone, () => OnInvite?.Invoke(), 21);
            ((RectTransform)inviteButton.transform).Place(Vector2.one, Vector2.one, new Vector2(-540, -18), new Vector2(168, 48));
            inviteButton.gameObject.SetActive(false);
            message = Ui.Label(root, "Message", "", 21, PlaceholderArt.Bone, TextAnchor.MiddleCenter, FontStyle.Normal, true);
            message.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 216), new Vector2(1000, 30));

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
            Ui.SetButton(muteButton, muted ? "Sound: off" : "Sound: on", true);
            OnMute?.Invoke(muted);
        }

        public void SetVisible(bool on)
        {
            root.gameObject.SetActive(on);
            focus = false;
            tableLayerGroup.blocksRaycasts = on;
            foreach (var plate in plates) plate?.Details.SetAvailable(on);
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
            for (int i = 0; i < 4 && i < v.Players.Length; i++)
            {
                var p = v.Players[i];
                var pl = plates[i];
                pl.Root.gameObject.SetActive(p.Participating);
                if (!p.Participating) { pl.Details.Close(); continue; }
                bool active = v.Turn == p.Pid && p.Alive && !v.Over && v.Phase == Phase.Turn;
                pl.Bg.color = Color.clear;
                pl.Active.enabled = active;
                pl.Name.color = active || p.Pid == v.Me ? PlaceholderArt.Brass : p.Alive ? PlaceholderArt.Bone : new Color(.66f,.77f,.82f);
                pl.Name.text = Ui.Esc(p.Name) + (p.Pid == v.Me && p.Name != "You" ? " (you)" : "");
                pl.Meta.color = !p.Alive ? new Color(.66f,.77f,.82f) : p.Coward ? PlaceholderArt.Good : PlaceholderArt.Bone;
                pl.Odds.color = PlaceholderArt.Bone;
                string state = "", risk = "";
                if (!p.Alive) state = "GHOST";
                else if (v.Mode == GameMode.Poker && v.Poker != null)
                {
                    state = p.Coward ? "SAFE FOLD" : p.Folded ? "FOLDED" : p.AllIn ? "ALL IN" : "";
                    risk = p.Coward ? "" : p.Bet + (PunishmentSettings.Style == PunishmentStyle.Moonshine ? "/8 spiked" : "/8 loaded");
                }
                else risk = "1/" + Mathf.Clamp(6 - p.Shots, 1, 6) + " risk";
                string detail = !p.Alive ? "GHOST\nWatching the table"
                    : v.Mode == GameMode.Poker && v.Poker != null
                        ? (p.Coward ? "Safe fold — no risk" : p.Bet + " of 8 "
                            + (PunishmentSettings.Style == PunishmentStyle.Moonshine ? "shots spiked" : "chambers loaded"))
                            + (state.Length > 0 ? "\n" + state : "\nStill in the hand")
                        : "1 in " + Mathf.Clamp(6 - p.Shots, 1, 6) + " risk\n"
                            + Mathf.Clamp(p.Shots, 0, 5) + " survived · " + p.Cards + (p.Cards == 1 ? " card" : " cards");
                pl.Details.SetContent(detail);
                // The current risk and escalated danger stay obvious; other Deck odds are available on demand.
                bool highRisk = v.Mode == GameMode.Deck && p.Alive && p.Shots >= 3;
                if (v.Mode == GameMode.Deck && !active && !highRisk) risk = "";
                if (highRisk) pl.Odds.color = new Color(.91f, .63f, .58f);
                pl.Meta.text = state;
                pl.Odds.text = risk;
                bool both = state.Length > 0 && risk.Length > 0;
                pl.Meta.rectTransform.anchoredPosition = new Vector2(both ? -58 : 0, 2);
                pl.Odds.rectTransform.anchoredPosition = new Vector2(both ? 58 : 0, 2);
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
                    readoutRow.anchoredPosition = new Vector2(0, -3);
                    readoutTitle.rectTransform.Place(new Vector2(.5f, .5f), new Vector2(.5f, 1), new Vector2(0, -66), new Vector2(520, 30));
                    readoutClaim.rectTransform.Place(new Vector2(.5f, .5f), new Vector2(.5f, 1), new Vector2(0, -98), new Vector2(650, 30));
                }
                else
                {
                    readoutRow.anchoredPosition = new Vector2(0, -42);
                    readoutTitle.rectTransform.Place(new Vector2(.5f, .5f), new Vector2(.5f, 1), new Vector2(0, -105), new Vector2(520, 30));
                    readoutClaim.rectTransform.Place(new Vector2(.5f, .5f), new Vector2(.5f, 1), new Vector2(0, -137), new Vector2(650, 30));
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
            if (v.Mode == GameMode.Deck)
            {
                var d = v.Deck;
                if (d == null)
                {
                    readoutTitle.text = "Shuffling…";
                    readoutClaim.text = "";
                    return;
                }
                readoutTitle.text = "TABLE · " + Names.DeckPlural(d.Table).ToUpperInvariant();
                var composition = d.Composition;
                int kings = composition == null ? 6 : composition.Kings, queens = composition == null ? 6 : composition.Queens,
                    aces = composition == null ? 6 : composition.Aces;
                deckComposition.text = $"Full 20-card deck: {kings} Kings · {queens} Queens · {aces} Aces · 2 Jokers (wild)";
                readoutCards[0].gameObject.SetActive(true);
                readoutCards[0].ShowFace(d.Table);
                pileLabel.gameObject.SetActive(d.Pile > 0);
                pileLabel.text = d.Pile > 0 ? $"{d.Pile} in pile" : "";
                if (d.Last != null)
                {
                    string claim = d.Last.N == 1 ? Names.DeckSingular(d.Table) : Names.DeckPlural(d.Table);
                    string who = d.Last.Pid == v.Me ? "You claim" : $"{Ui.Esc(v.Players[d.Last.Pid].Name)} claims";
                    readoutClaim.text = $"{who} <b>{d.Last.N} {claim}</b>";
                }
                else readoutClaim.text = "";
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
            foreach (var plate in plates) plate?.Details.SetAvailable(!on && root && root.gameObject.activeSelf);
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
