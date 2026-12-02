using System;
using System.Collections.Generic;
using LiarsDen.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LiarsDen.Presentation
{
    /// <summary>
    /// Your hand and your buttons along the bottom of the screen (port of ui.js renderControls).
    /// Deck: tap up to the room's public card limit, then Play or Liar!. Poker: Call / Fold / All in, or Match / Fold after an all-in,
    /// plus the once-per-game coward's fold and the once-per-hand switch.
    /// </summary>
    public sealed class Controls : MonoBehaviour
    {
        RectTransform root, handRow;
        Text flag, hint;
        Text handCaption;
        TextBacking flagPill;
        Image turnLine;
        readonly Button[] main = new Button[3];
        readonly Button[] chips = new Button[2];
        readonly List<CardWidget> cards = new List<CardWidget>();
        readonly List<int> selected = new List<int>();
        bool picking;
        bool dealHand;
        int lastHandCount = -1, lastDealEvent = -1;
        int notifiedSelectionCount;
        GameView view;

        public Action<GameAction> Send;
        public Action Tap;
        public Action<int> SelectionChanged;

        public void Build(RectTransform canvasRoot)
        {
            var bar = Ui.Panel(canvasRoot, "Controls", new Color(0.025f, 0.06f, 0.055f, 0.65f), false);
            root = bar.rectTransform;
            root.anchorMin = new Vector2(0f, 0f);
            root.anchorMax = new Vector2(1f, 0f);
            root.pivot = new Vector2(0.5f, 0f);
            root.anchoredPosition = Vector2.zero;
            root.sizeDelta = new Vector2(0f, 206f);

            turnLine = Ui.Panel(root, "TurnAccent", PlaceholderArt.Brass, false);
            turnLine.rectTransform.anchorMin = new Vector2(0, 1);
            turnLine.rectTransform.anchorMax = Vector2.one;
            turnLine.rectTransform.pivot = new Vector2(0.5f, 1);
            turnLine.rectTransform.anchoredPosition = Vector2.zero;
            turnLine.rectTransform.sizeDelta = new Vector2(0, 1);
            // A small tab under the hand, clear of the cards' lower edge (the hand row sits a few units higher for it).
            handCaption = Ui.Label(root, "HandCaption", "YOUR HAND", 13, new Color(0.65f, 0.77f, 0.72f), TextAnchor.MiddleCenter, FontStyle.Bold);
            handCaption.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0.5f), new Vector2(-450, 12), new Vector2(660, 18));
            TextBacking.Attach(handCaption, TextBacking.Dark, 10, 1);

            flag = Ui.Label(root, "Turn Flag", "", 28, PlaceholderArt.Bone, TextAnchor.MiddleCenter, FontStyle.Normal, false);
            flag.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(395, -11), new Vector2(820, 40));
            // The turn line is a pill: brass with dark text when it's your move, dark while you wait.
            flagPill = TextBacking.Attach(flag, TextBacking.Dark, 20, 2);

            handRow = Ui.Rect("Hand", root);
            handRow.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-450, 31), new Vector2(660, 168));
            Ui.Row(handRow, 10f, TextAnchor.LowerCenter);
            for (int i = 0; i < 5; i++)
            {
                var c = CardWidget.Create(handRow, 118f);
                c.SetReadableIndex(true);
                int idx = i;
                c.SetClick(() => OnCard(idx));
                cards.Add(c);
            }

            hint = Ui.Label(root, "Hint", "", 20, PlaceholderArt.Bone, TextAnchor.MiddleCenter, FontStyle.Normal);
            // Between the turn pill and the buttons, with a small gap to each.
            hint.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(395, 139), new Vector2(720, 28));
            TextBacking.Attach(hint, TextBacking.Dark, 14, 2);

            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                main[i] = Ui.Button(root, "Button " + i, "", PlaceholderArt.Brass, PlaceholderArt.Ink, () => OnMain(idx), 25);
                ((RectTransform)main[i].transform).Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(155 + i * 240, 96), new Vector2(218, 56));
            }
            for (int i = 0; i < 2; i++)
            {
                int idx = i;
                chips[i] = Ui.Button(root, "Chip " + i, "", new Color(1, 1, 1, 0.08f), PlaceholderArt.Bone, () => OnChip(idx), 20);
                ((RectTransform)chips[i].transform).Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(230 + i * 330, 36), new Vector2(290, 38));
            }
        }

        CanvasGroup focusGroup;
        bool focusHidden;

        /// <summary>The revolver/moonshine close-up: fade the bar out of the shot, then bring it back.</summary>
        public void SetFocus(bool hidden)
        {
            focusHidden = hidden;
            // TryGetComponent, not ??: Unity's fake-null components defeat the null-coalescing operator.
            if (!focusGroup && root && !root.TryGetComponent(out focusGroup)) focusGroup = root.gameObject.AddComponent<CanvasGroup>();
            if (focusGroup) focusGroup.blocksRaycasts = !hidden;
        }

        void Update()
        {
            if (!focusGroup) return;
            float target = focusHidden ? 0f : 1f;
            if (!Mathf.Approximately(focusGroup.alpha, target))
                focusGroup.alpha = Mathf.MoveTowards(focusGroup.alpha, target, Time.unscaledDeltaTime * 4f);
        }

        public void SetVisible(bool on)
        {
            SetFocus(false);
            if (focusGroup) focusGroup.alpha = 1f;
            root.gameObject.SetActive(on);
            if (!on)
            {
                view = null;
                selected.Clear();
                picking = false;
                NotifySelection();
                lastHandCount = -1;
                lastDealEvent = -1;
            }
        }

        public void Render(GameView v)
        {
            view = v;
            turnLine.color = v.MyTurn ? PlaceholderArt.Brass : new Color(0.22f, 0.37f, 0.33f, 1);
            handCaption.text = "YOUR PRIVATE HAND";
            var me = v.Me >= 0 && v.Me < v.Players.Length ? v.Players[v.Me] : null;
            int handCount = v.Hand?.Count ?? 0;
            bool freshDeal = v.Fx != null && v.Fx.Kind == FxKind.Deal && v.Fx.N != lastDealEvent
                && (v.Mode == GameMode.Deck || v.Poker != null && v.Poker.Stage == 0);
            dealHand = freshDeal || lastHandCount < 0 || handCount > lastHandCount;
            if (freshDeal) lastDealEvent = v.Fx.N;
            if (dealHand || !v.MyTurn || handCount != lastHandCount || FinalClaim(v) >= 0)
            {
                selected.Clear();
                if (dealHand || !v.MyTurn) picking = false;
                NotifySelection();
            }
            lastHandCount = handCount;
            int selectionLimit = v.Mode == GameMode.Deck ? TableReveal.PlayLimit(v) : 1;
            if (selected.Count > selectionLimit)
            {
                selected.RemoveRange(selectionLimit, selected.Count - selectionLimit);
                NotifySelection();
            }

            hint.text = "";
            bool hasHand = me != null && me.Alive && !v.Over;
            handCaption.enabled = hasHand && handCount > 0; // No tab under an empty hand (dealing, ghosts, game over).
            for (int i = 0; i < cards.Count; i++)
                if (!hasHand || i >= handCount) cards[i].gameObject.SetActive(false);

            if (!hasHand)
            {
                foreach (var b in main) b.gameObject.SetActive(false);
                foreach (var b in chips) b.gameObject.SetActive(false);
            }
            if (me == null || v.Over) { SetFlag("", false); return; }
            if (!me.Alive)
            {
                SetFlag("You’re a ghost · Enjoy the show.", false);
                return;
            }
            string waitTxt = v.Phase == Phase.Turn && v.Turn >= 0 && v.Turn < v.Players.Length
                ? $"Waiting on {Ui.Esc(v.Players[v.Turn].Name)}…" : "…";

            if (v.Mode == GameMode.Deck) RenderDeck(v, waitTxt);
            else RenderPoker(v, me, waitTxt);
        }

        void RenderDeck(GameView v, string waitTxt)
        {
            main[2].gameObject.SetActive(false);
            foreach (var b in chips) b.gameObject.SetActive(false);
            var d = v.Deck;
            if (d == null) { HideActions(); SetFlag("", false); return; }
            bool forced = v.MyTurn && v.Hand.Count == 0;
            bool canCall = v.MyTurn && d.Last != null && d.Last.Pid != v.Me;
            int finalClaim = FinalClaim(v);
            bool finalChallenge = finalClaim >= 0;
            string finisher = finalChallenge ? Ui.Esc(v.Players[finalClaim].Name) : "";
            SetFlag(v.MyTurn
                ? finalChallenge ? finisher + " is out · Call liar or let them win."
                    : forced ? "No cards left · Call liar." : selected.Count == 0 ? $"Your turn · Pick 1–{TableReveal.PlayLimit(v)} cards." : selected.Count + " selected · Make your claim."
                : waitTxt, v.MyTurn);

            for (int i = 0; i < v.Hand.Count && i < cards.Count; i++)
            {
                var c = cards[i];
                c.gameObject.SetActive(true);
                if (dealHand) c.Deal(i * 0.055f, (i - (v.Hand.Count - 1) * 0.5f) * 3);
                c.SetHandPosition(i, v.Hand.Count);
                c.ShowFace(v.Hand[i]);
                bool sel = selected.Contains(i);
                c.SetRing(sel ? PlaceholderArt.Brass : Color.clear);
                c.SetLift(sel ? 22f : 0f);
                c.SetDim(!v.MyTurn || finalChallenge);
            }
            int n = selected.Count;
            hint.text = "";
            string what = n == 1 ? Names.DeckSingular(d.Table) : Names.DeckPlural(d.Table);
            Ui.SetButton(main[0], finalChallenge ? $"Let {finisher} win" : n > 0 ? $"Claim {n} {what}" : "Play cards",
                v.MyTurn && (finalChallenge || n > 0 && !forced));
            var claimLabel = main[0].GetComponentInChildren<Text>();
            claimLabel.resizeTextForBestFit = finalChallenge;
            claimLabel.resizeTextMinSize = 17; claimLabel.resizeTextMaxSize = 25;
            if (!finalChallenge) claimLabel.fontSize = 25;
            Style(main[0], PlaceholderArt.Brass, PlaceholderArt.Ink);
            Ui.SetButton(main[1], "Liar!", canCall);
            Style(main[1], PlaceholderArt.HellRed, Color.white);
        }

        void RenderPoker(GameView v, PlayerView me, string waitTxt)
        {
            var P = v.Poker;
            if (P == null) { HideActions(); SetFlag("", false); return; }
            int n = me.Bet;
            bool moonshine = PunishmentSettings.Style == PunishmentStyle.Moonshine;
            if (me.Folded) SetFlag(me.Coward ? "Folded · Safe this hand." : $"Folded · {n}/8 " + (moonshine ? "spiked." : "loaded."), false);
            else if (v.MyTurn)
                SetFlag(P.AllIn >= 0 ? "All in · Match or fold."
                    : picking ? "Choose a card to swap." : "Your turn · Call or fold.", true);
            else SetFlag(waitTxt, false);

            for (int i = 0; i < v.Hand.Count && i < cards.Count; i++)
            {
                var c = cards[i];
                c.gameObject.SetActive(true);
                if (dealHand) c.Deal(i * 0.065f, i == 0 ? -5 : 5);
                c.SetHandPosition(i, v.Hand.Count);
                c.ShowFace(v.Hand[i]);
                c.SetRing(picking && v.MyTurn ? PlaceholderArt.Brass : Color.clear);
                c.SetLift(0f);
                c.SetDim(!v.MyTurn || me.Folded);
            }
            if (v.Hand.Count > 0)
            {
                var all = new List<Card>(v.Hand);
                all.AddRange(P.Board);
                hint.text = HandEvaluator.HandName(HandEvaluator.BestHand(all));
            }

            bool my = v.MyTurn;
            if (P.AllIn >= 0 && P.AllIn != v.Me)
            {
                main[2].gameObject.SetActive(false);
                Ui.SetButton(main[0], moonshine ? "Match: all 8 spiked" : "Match: 8 bullets", my);
                Style(main[0], PlaceholderArt.HellRed, Color.white);
                Ui.SetButton(main[1], moonshine ? $"Fold: {n}/8 spiked" : $"Fold, pull with {n}", my);
                Style(main[1], new Color(1, 1, 1, 0.15f), PlaceholderArt.Bone);
            }
            else
            {
                Ui.SetButton(main[0], $"Call: {n} → {Mathf.Min(8, n + 1)}", my);
                Style(main[0], PlaceholderArt.Brass, PlaceholderArt.Ink);
                Ui.SetButton(main[1], moonshine ? $"Fold: {n}/8 spiked" : $"Fold, pull with {n}", my);
                Style(main[1], new Color(1, 1, 1, 0.15f), PlaceholderArt.Bone);
                Ui.SetButton(main[2], "All in", my);
                Style(main[2], PlaceholderArt.HellRed, Color.white);
            }
            bool canSwitch = my && P.AllIn < 0 && P.Stage <= 1 && !v.Switched;
            Ui.SetButton(chips[0], v.CowardUsed ? "Safe fold · used" : "Safe fold · once per game", my && !v.CowardUsed);
            Ui.SetButton(chips[1], v.Switched ? "Switch card · used" : picking ? "Choose your card…" : "Switch card · once per hand", canSwitch);
            Style(chips[1], picking ? PlaceholderArt.Brass : new Color(1, 1, 1, 0.12f), picking ? PlaceholderArt.Ink : PlaceholderArt.Bone);
        }

        /// <summary>The turn line: a brass pill with dark text for your move, a dark pill with light text otherwise.</summary>
        void SetFlag(string text, bool yourMove)
        {
            flag.text = text;
            flag.color = yourMove ? PlaceholderArt.Ink : PlaceholderArt.Bone;
            if (flagPill) flagPill.Color = yourMove ? PlaceholderArt.Brass : TextBacking.Dark;
        }

        /// <summary>The pill behind the turn line (for tests).</summary>
        public TextBacking TurnPill => flagPill;

        void HideActions()
        {
            foreach (var b in main) b.gameObject.SetActive(false);
            foreach (var b in chips) b.gameObject.SetActive(false);
            foreach (var c in cards) c.gameObject.SetActive(false);
        }

        static void Style(Button b, Color bg, Color fg)
        {
            if (b.targetGraphic) b.targetGraphic.color = bg;
            var label = b.GetComponentInChildren<Text>();
            if (label) label.color = fg;
        }

        void OnCard(int i)
        {
            var v = view;
            if (v == null || !v.MyTurn || v.Hand == null || i >= v.Hand.Count || FinalClaim(v) >= 0) return;
            if (v.Mode == GameMode.Deck)
            {
                if (selected.Contains(i)) selected.Remove(i);
                else if (selected.Count < TableReveal.PlayLimit(v)) selected.Add(i);
                NotifySelection();
                Tap?.Invoke();
                Render(v);
            }
            else if (picking)
            {
                picking = false;
                NotifySelection();
                Send?.Invoke(GameAction.Switch(i));
            }
        }

        void OnMain(int i)
        {
            var v = view;
            if (v == null || !v.MyTurn) return;
            if (v.Mode == GameMode.Deck)
            {
                if (FinalClaim(v) >= 0)
                {
                    if (i == 0) Send?.Invoke(GameAction.Accept());
                    else if (i == 1) Send?.Invoke(GameAction.Liar());
                    return;
                }
                if (i == 0 && selected.Count > 0)
                {
                    var idx = selected.ToArray();
                    selected.Clear();
                    NotifySelection();
                    Send?.Invoke(GameAction.Play(idx));
                }
                else if (i == 1) Send?.Invoke(GameAction.Liar());
                return;
            }
            bool facingAllIn = v.Poker != null && v.Poker.AllIn >= 0 && v.Poker.AllIn != v.Me;
            if (facingAllIn) Send?.Invoke(i == 0 ? GameAction.Match() : GameAction.Fold());
            else Send?.Invoke(i == 0 ? GameAction.Call() : i == 1 ? GameAction.Fold() : GameAction.AllIn());
        }

        void OnChip(int i)
        {
            var v = view;
            if (v == null || !v.MyTurn) return;
            if (i == 0) Send?.Invoke(GameAction.Coward());
            else
            {
                picking = !picking;
                NotifySelection();
                Render(v);
            }
        }

        void NotifySelection()
        {
            int count = view != null && view.Mode == GameMode.Poker && picking ? 1 : selected.Count;
            if (count == notifiedSelectionCount) return;
            notifiedSelectionCount = count;
            SelectionChanged?.Invoke(count);
        }

        static int FinalClaim(GameView view)
        {
            int seat = view?.Mode == GameMode.Deck && TableReveal.PlayLimit(view) == 5 ? view.Deck.FinalClaim : -1;
            return seat >= 0 && view.Players != null && seat < view.Players.Length && view.Players[seat] != null &&
                view.Players[seat].Participating && view.Players[seat].Alive ? seat : -1;
        }
    }
}
