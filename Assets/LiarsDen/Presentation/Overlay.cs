using System;
using System.Collections.Generic;
using LiarsDen.Core;
using LiarsDen.Net;
using UnityEngine;
using UnityEngine.UI;

namespace LiarsDen.Presentation
{
    /// <summary>
    /// The big moments (port of ui.js renderOverlay): the Liar's Deck reveal, the poker showdown,
    /// the revolver banner, and the game-over card. Redraws only when the scene id/stage changes.
    /// </summary>
    public sealed class Overlay : MonoBehaviour
    {
        RectTransform root, panel, rows, buttons, banner;
        Text title, body, footer, bannerWho, bannerResult;
        RoomLeaderboard roomScore;
        bool showingGameOver;
        CanvasGroup panelGroup, bannerGroup;
        string key = "";
        float panelIn, bannerIn;
        bool panelOn, bannerOn;
        float verdictAt = -1, verdictIn = -1, resultIn = -1;
        string verdictTitle, verdictFooter;
        Color verdictColor;
        readonly List<CardWidget> verdictCards = new List<CardWidget>();
        readonly List<Color> verdictRings = new List<Color>();

        public Action OnAgain, OnLeave;
        static bool Moonshine => PunishmentSettings.Style == PunishmentStyle.Moonshine;

        static string Odds(string value) => !Moonshine || string.IsNullOrEmpty(value) ? value
            : value.Replace("loaded", "spiked").Replace("jams 5% of the time", "5% chance to spit it out");
        /// <summary>Moonshine is shot-glass roulette: the Devil spiked the shots and shuffled them (ShotGlassRow).</summary>
        static string Pays => Moonshine ? "drinks a shot" : "takes the gun";
        ShotGlassRow glasses;

        public void Build(RectTransform canvasRoot)
        {
            root = Ui.Rect("Overlay", canvasRoot);
            root.Fill();

            // Opaque, so the brass Outline (drawn as offset copies behind) doesn't tint the panel.
            var bg = Ui.Panel(root, "Panel", new Color(PlaceholderArt.Panel.r, PlaceholderArt.Panel.g, PlaceholderArt.Panel.b, 1f));
            panel = bg.rectTransform;
            panel.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 90), new Vector2(820, 300));
            var outline = bg.gameObject.AddComponent<Outline>();
            outline.effectColor = PlaceholderArt.Brass;
            outline.effectDistance = new Vector2(3, -3);
            var col = Ui.Column(panel, 12f, TextAnchor.UpperCenter);
            col.padding = new RectOffset(32, 32, 26, 28);
            col.childControlWidth = col.childControlHeight = true;
            col.childForceExpandWidth = true;
            panel.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            panelGroup = panel.gameObject.AddComponent<CanvasGroup>();

            title = Ui.Label(panel, "Title", "", 64, PlaceholderArt.Brass, TextAnchor.MiddleCenter, FontStyle.Bold, true);
            title.font = Ui.DisplayFont; title.fontSize = 52;
            body = Ui.Label(panel, "Body", "", 28, PlaceholderArt.Bone, TextAnchor.MiddleCenter);
            roomScore = RoomLeaderboard.Create(panel, "Room Score", 756, 8);
            roomScore.gameObject.SetActive(false);
            rows = Ui.Rect("Rows", panel);
            var rowsCol = Ui.Column(rows, 10f, TextAnchor.UpperCenter);
            rowsCol.childControlWidth = rowsCol.childControlHeight = true;
            rowsCol.childForceExpandWidth = true;
            footer = Ui.Label(panel, "Footer", "", 28, PlaceholderArt.Bone, TextAnchor.MiddleCenter);
            buttons = Ui.Rect("Buttons", panel);
            Ui.Row(buttons, 18f);

            var bannerBg = Ui.Panel(root, "Revolver Banner", PlaceholderArt.Panel);
            banner = bannerBg.rectTransform;
            banner.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -78), new Vector2(1000, 150));
            bannerWho = Ui.Label(banner, "Who", "", 30, PlaceholderArt.Bone, TextAnchor.UpperCenter);
            bannerWho.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -16), new Vector2(960, 40));
            bannerResult = Ui.Label(banner, "Result", "", 58, PlaceholderArt.Bone, TextAnchor.MiddleCenter, FontStyle.Bold, true);
            bannerResult.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 14), new Vector2(960, 76));
            bannerGroup = banner.gameObject.AddComponent<CanvasGroup>();
            glasses = ShotGlassRow.Create(banner, 58f);
            ((RectTransform)glasses.transform).Place(new Vector2(.5f, 1f), new Vector2(.5f, 1f), new Vector2(0, -62), Vector2.zero);

            Hide();
        }

        public void Hide()
        {
            key = "";
            panelOn = bannerOn = false;
            panelIn = bannerIn = 0f;
            verdictAt = verdictIn = resultIn = -1;
            verdictCards.Clear(); verdictRings.Clear();
            panel.gameObject.SetActive(false);
            banner.gameObject.SetActive(false);
            if (glasses) glasses.Clear();
            showingGameOver = false;
            // Lobby/round transitions hide this panel but retain the previous rank baseline.
            // A new room or solo mode explicitly clears it through SetRoomScore(null, 0).
            if (roomScore) roomScore.gameObject.SetActive(false);
        }

        public void SetRoomScore(IReadOnlyList<ScoreEntry> scores, int matches)
        {
            if (!roomScore) return;
            roomScore.SetScores(scores, matches);
            // Room metadata can arrive after the final game snapshot. Refresh only the score;
            // keep the existing buttons, keyboard selection and result entrance animation intact.
            if (showingGameOver && roomScore)
            {
                roomScore.gameObject.SetActive(roomScore.Count > 0 && roomScore.Matches > 0);
            }
        }

        public void Render(GameView v)
        {
            var s = v.Scene;
            string k = v.Over ? "over:" + PunishmentSettings.Style : s != null ? s.Id + ":" + s.Stage + ":" + PunishmentSettings.Style : "";
            if (k == key) return;
            key = k;
            showingGameOver = v.Over;
            verdictAt = verdictIn = resultIn = -1;
            verdictCards.Clear(); verdictRings.Clear();
            title.rectTransform.localScale = Vector3.one;
            bannerResult.rectTransform.localScale = Vector3.one;

            panelOn = bannerOn = false;
            if (v.Over) ShowOver(v);
            else if (s != null && s.Kind == SceneKind.DeckReveal) ShowReveal(v, s);
            else if (s != null && s.Kind == SceneKind.Showdown) ShowShowdown(v, s);
            else if (s != null && s.Kind == SceneKind.Pull) ShowPull(v, s);

            if (panelOn && !panel.gameObject.activeSelf) panelIn = 0f;
            if (bannerOn && !banner.gameObject.activeSelf) bannerIn = 0f;
            panel.gameObject.SetActive(panelOn);
            banner.gameObject.SetActive(bannerOn);
        }

        string Name(GameView v, int pid) => pid >= 0 && pid < v.Players.Length ? Ui.Esc(v.Players[pid].Name) : "?";

        void Reset(string t, Color c, string b)
        {
            Ui.Clear(rows);
            Ui.Clear(buttons);
            title.text = t;
            title.color = c;
            body.text = b;
            body.gameObject.SetActive(!string.IsNullOrEmpty(b));
            roomScore.gameObject.SetActive(false);
            footer.text = "";
            footer.gameObject.SetActive(false);
            rows.gameObject.SetActive(false);
            buttons.gameObject.SetActive(false);
            panelOn = true;
        }

        void ShowReveal(GameView v, Scene s)
        {
            string claim = s.Cards.Count == 1 ? Names.DeckSingular(s.Table) : Names.DeckPlural(s.Table);
            Reset(s.Lied ? "Liar!" : "Truth!", s.Lied ? PlaceholderArt.HellRed : PlaceholderArt.Good,
                $"<b>{Name(v, s.Accused)}</b> claimed {s.Cards.Count} {claim}:");
            var row = NewRow(150f);
            for (int i = 0; i < s.Cards.Count; i++)
            {
                var c = CardWidget.Create(row, 100f);
                c.Deal(i * .055f, (i - (s.Cards.Count - 1) * .5f) * 2);
                c.ShowFace(s.Cards[i]);
                c.SetRing(Color.clear);
                verdictCards.Add(c); verdictRings.Add(s.Truth[i] ? PlaceholderArt.Good : PlaceholderArt.HellRed);
            }
            SetFooter(s.Lied ? $"<b>{Name(v, s.Accused)}</b> {Pays}." : $"<b>{Name(v, s.Caller)}</b> was wrong and {Pays}.");
            verdictTitle = title.text; verdictColor = title.color; verdictFooter = footer.text;
            title.text = "Let's see…"; title.color = PlaceholderArt.Bone; footer.gameObject.SetActive(false);
            verdictAt = Time.unscaledTime + .30f + (s.Cards.Count - 1) * .055f;
        }

        void ShowShowdown(GameView v, Scene s)
        {
            Reset("Showdown", PlaceholderArt.Brass, null);
            var board = NewRow(96f);
            foreach (var c in s.Board)
            {
                var w = CardWidget.Create(board, 64f);
                w.ShowFace(c);
            }
            foreach (var r in s.Rows)
            {
                var row = NewRow(96f);
                var who = Ui.Label(row, "Who", Name(v, r.Pid), 26, r.Win ? PlaceholderArt.Brass : PlaceholderArt.Bone, TextAnchor.MiddleRight, FontStyle.Bold);
                who.rectTransform.sizeDelta = new Vector2(220, 60);
                foreach (var c in r.Hand)
                {
                    var w = CardWidget.Create(row, 64f);
                    w.ShowFace(c);
                    w.SetRing(r.Win ? PlaceholderArt.Good : new Color(0, 0, 0, 0));
                }
                var hn = Ui.Label(row, "Hand", Ui.Esc(r.Name), 24, r.Win ? PlaceholderArt.Brass : PlaceholderArt.Bone, TextAnchor.MiddleLeft, r.Win ? FontStyle.Bold : FontStyle.Normal);
                hn.rectTransform.sizeDelta = new Vector2(260, 60);
            }
            var names = new List<string>();
            foreach (int id in s.Winners) names.Add(Name(v, id));
            SetFooter($"<b>{string.Join(" & ", names)}</b> {(s.Winners.Count > 1 ? "split the hand" : "takes the hand")}.");
        }

        void ShowPull(GameView v, Scene s)
        {
            bool you = s.Pid == v.Me, result = s.Stage == PullStage.Result;
            bannerWho.fontSize = 30;
            bannerWho.rectTransform.sizeDelta = new Vector2(960, 40);
            bannerWho.rectTransform.anchoredPosition = new Vector2(0, -16);
            bannerResult.fontSize = 58;
            bannerResult.rectTransform.sizeDelta = new Vector2(960, 76);
            bannerResult.rectTransform.anchoredPosition = new Vector2(0, 14);
            string who = you ? $"You {Ui.Esc(s.Why)}." : $"<b>{Name(v, s.Pid)}</b> {Ui.Esc(s.Why)}.";
            if (Moonshine)
            {
                // Shot-glass roulette, built only from the public odds text so it always matches the banner.
                bool poker = v.Mode == GameMode.Poker || (s.Odds != null && s.Odds.Contains(" of "));
                if (poker) glasses.Present(8, 0, ShotGlassRow.PoisonedFromOdds(s.Odds, 1));
                else glasses.Present(6, 6 - ShotGlassRow.LeftFromDeckOdds(s.Odds), 1);
                if (!result) { if (poker) glasses.SpikeThenSpin(); else glasses.Spin(); }
                else glasses.Land(s.Dead);
                string jam = poker && glasses.Poisoned >= 8 ? " 5% chance to spit it out." : "";
                bannerWho.text = $"{who}  <b>{glasses.Caption}</b>{jam}";
                // Deck already has one physical tray. Keep its odds readable without a second set of glasses
                // or a tall panel covering the House's shadow and the actual serving action.
                glasses.gameObject.SetActive(poker);
                banner.sizeDelta = new Vector2(1000, poker ? 236 : 104);
                if (!poker)
                {
                    bannerWho.fontSize = 26;
                    bannerWho.rectTransform.sizeDelta = new Vector2(960, 34);
                    bannerWho.rectTransform.anchoredPosition = new Vector2(0, -10);
                    bannerResult.fontSize = 38;
                    bannerResult.rectTransform.sizeDelta = new Vector2(960, 50);
                    bannerResult.rectTransform.anchoredPosition = new Vector2(0, 6);
                }
            }
            else
            {
                glasses.Clear();
                bannerWho.text = $"{who}  Odds: <b>{Ui.Esc(Odds(s.Odds))}</b>";
                banner.sizeDelta = new Vector2(1000, 150);
            }
            if (!result)
            {
                bannerResult.text = Moonshine ? "Bottoms up…" : "…";
                bannerResult.color = PlaceholderArt.Bone;
            }
            else if (s.Dead)
            {
                bannerResult.text = Moonshine ? "SPIKED!" : Ui.Esc(s.Line);
                bannerResult.color = PlaceholderArt.HellRed;
            }
            else
            {
                bannerResult.text = Moonshine ? (s.Jam ? "Spat it out!" : "Clean shot.") : (s.Jam ? "It JAMMED!" : "*click*");
                bannerResult.color = PlaceholderArt.Good;
            }
            bannerOn = true;
            if (result) resultIn = 0;
        }

        void ShowOver(GameView v)
        {
            var r = v.Result;
            bool iWon = v.Me >= 0 && r.Winner == v.Me;
            bool iDied = v.Me >= 0 && v.Me < v.Players.Length && !v.Players[v.Me].Alive;
            string t = iWon ? "You win" : r.Winner < 0 ? "The House wins" : $"{Ui.Esc(r.Name)} wins";
            string b = iWon ? "The Devil tips his hat. <b>For now.</b>"
                : iDied ? "The House collects your soul. <b>It was a pretty small soul.</b>"
                : "Another night at the Devil’s table.";
            if (r.Winner >= 0) b = "“" + CharacterMannerisms.VictoryLine(r.Emoji) + "”\n" + b;
            Reset(t, iWon ? PlaceholderArt.Brass : PlaceholderArt.HellRed, b);
            roomScore.gameObject.SetActive(roomScore.Count > 0 && roomScore.Matches > 0);
            buttons.gameObject.SetActive(true);
            var again = Ui.Button(buttons, "Again", "Play again", PlaceholderArt.Brass, PlaceholderArt.Ink, () => OnAgain?.Invoke(), 28);
            ((RectTransform)again.transform).sizeDelta = new Vector2(240, 64);
            var leave = Ui.Button(buttons, "Leave", "Leave", new Color(1, 1, 1, 0.12f), PlaceholderArt.Bone, () => OnLeave?.Invoke(), 28);
            ((RectTransform)leave.transform).sizeDelta = new Vector2(200, 64);
        }

        RectTransform NewRow(float height)
        {
            rows.gameObject.SetActive(true);
            var row = Ui.Rect("Row", rows);
            row.sizeDelta = new Vector2(0, height);
            Ui.Row(row, 12f);
            var le = row.gameObject.AddComponent<LayoutElement>();
            le.minHeight = le.preferredHeight = height;
            return row;
        }

        void SetFooter(string text)
        {
            // "<b>You</b> takes" → "You take" (see Ui.FixYou).
            footer.text = Ui.FixYou(text.Replace("<b>You</b>", "You"));
            footer.gameObject.SetActive(true);
        }

        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            if (verdictAt >= 0 && Time.unscaledTime >= verdictAt)
            {
                verdictAt = -1; verdictIn = 0;
                title.text = verdictTitle; title.color = verdictColor; SetFooter(verdictFooter);
                for (int i = 0; i < verdictCards.Count; i++) if (verdictCards[i]) verdictCards[i].SetRing(verdictRings[i]);
            }
            if (verdictIn >= 0)
            {
                verdictIn = Mathf.Min(1, verdictIn + dt * 3.8f);
                title.rectTransform.localScale = Vector3.one * (1 + Mathf.Sin(verdictIn * Mathf.PI) * .065f);
            }
            if (resultIn >= 0)
            {
                resultIn = Mathf.Min(1, resultIn + dt * 4.5f);
                bannerResult.rectTransform.localScale = Vector3.one * (1 + Mathf.Sin(resultIn * Mathf.PI) * .07f);
            }
            if (panelOn)
            {
                panelIn = Mathf.MoveTowards(panelIn, 1f, dt * 5f);
                panelGroup.alpha = panelIn;
                panel.localScale = Vector3.one * Mathf.Lerp(0.85f, 1f, Mathf.SmoothStep(0, 1, panelIn));
            }
            if (bannerOn)
            {
                bannerIn = Mathf.MoveTowards(bannerIn, 1f, dt * 5f);
                bannerGroup.alpha = bannerIn;
            }
        }
    }
}
