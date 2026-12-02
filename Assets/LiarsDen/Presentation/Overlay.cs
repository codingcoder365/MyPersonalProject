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
        RectTransform root, panel, rows, buttons, banner, deckBanner;
        Text title, body, footer, bannerWho, bannerResult, deckTitle, deckFooter;
        RoomLeaderboard roomScore;
        bool showingGameOver;
        bool phoneControlled;
        string phoneHostName;
        CanvasGroup panelGroup, bannerGroup, deckGroup;
        string key = "";
        float panelIn, bannerIn, deckIn;
        bool panelOn, bannerOn, deckOn;
        float verdictAt = -1, verdictIn = -1, resultIn = -1;
        string verdictTitle, verdictFooter;
        Color verdictColor;
        int deckSceneId = -1;
        const float DeckStripWidth = 700, DeckFaceSize = 64;
        /// <summary>Title top offset: centered in the strip while it stands alone, raised above the footer at the verdict.</summary>
        const float CallTitleY = -21, VerdictTitleY = -5;
        float deckTextX;
        Image deckFace;
        Sprite verdictFace;
        /// <summary>The portrait on the Deck call/verdict strip (the caller, then whoever pays).</summary>
        public Image DeckFace => deckFace;

        public Action OnAgain, OnLeave;
        /// <summary>The table fan owns the flip clock; only show a verdict once its last face has settled.</summary>
        public Func<int, bool> DeckRevealReady;
        static bool Moonshine => PunishmentSettings.Style == PunishmentStyle.Moonshine;

        static string Odds(string value) => !Moonshine || string.IsNullOrEmpty(value) ? value
            : value.Replace("loaded", "spiked").Replace("jams 5% of the time", "5% chance to spit it out");
        /// <summary>Moonshine is shot-glass roulette: the Devil spiked the shots and shuffled them (ShotGlassRow).</summary>
        static string Pays => Moonshine ? "must drink a shot" : "must take the gun";
        ShotGlassRow glasses;
        ShotTrays dealerTray;
        RevolverView dealerGun;
        MoonshineView dealerJug;
        RectTransform dealerIntro;
        Text dealerIntroText;
        Scene publicPull;
        GameMode publicMode;
        bool hasPublicTable, publicScenePresent;

        /// <summary>Read the props' visible motion; no rules-engine state or hidden result is supplied.</summary>
        public void BindDealer(ShotTrays tray, RevolverView gun, MoonshineView jug)
        { dealerTray = tray; dealerGun = gun; dealerJug = jug; }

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

            var deckBg = Ui.Panel(root, "Deck Verdict", new Color(PlaceholderArt.Panel.r, PlaceholderArt.Panel.g, PlaceholderArt.Panel.b, .78f));
            deckBg.raycastTarget = false;
            deckBanner = deckBg.rectTransform;
            deckBanner.Place(new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 200), new Vector2(DeckStripWidth, 84));
            deckGroup = deckBanner.gameObject.AddComponent<CanvasGroup>();
            deckGroup.blocksRaycasts = false; deckGroup.interactable = false;
            // Who is on the spot: the caller while the cards turn, then whoever pays once the verdict lands.
            deckFace = CastPortrait.CreateFrame(deckBanner, "Face", DeckFaceSize, out var deckFaceFrame);
            deckFaceFrame.Place(new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(12, 0), Vector2.one * DeckFaceSize);
            const float textLeft = 12 + DeckFaceSize + 10, textWidth = DeckStripWidth - textLeft - 14;
            float textX = deckTextX = textLeft + textWidth * .5f - DeckStripWidth * .5f;
            deckTitle = Ui.Label(deckBanner, "Title", "", 34, PlaceholderArt.Bone, TextAnchor.MiddleCenter);
            deckTitle.font = Ui.DisplayFont;
            deckTitle.rectTransform.Place(new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(textX, VerdictTitleY), new Vector2(textWidth, 42));
            deckFooter = Ui.Label(deckBanner, "Footer", "", 23, PlaceholderArt.Bone, TextAnchor.MiddleCenter);
            deckFooter.rectTransform.Place(new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(textX, 6), new Vector2(textWidth, 31));
            deckFooter.resizeTextForBestFit = true; deckFooter.resizeTextMinSize = 16; deckFooter.resizeTextMaxSize = 23;

            dealerIntro = Ui.Panel(root, "House Action", new Color(.04f,.05f,.045f,.78f), false).rectTransform;
            dealerIntro.Place(new Vector2(.5f,0),new Vector2(.5f,0),new Vector2(0,246),new Vector2(650,44));
            dealerIntroText = Ui.Label(dealerIntro,"Action","",25,PlaceholderArt.Bone,TextAnchor.MiddleCenter,FontStyle.Bold);
            dealerIntroText.rectTransform.Fill(8);

            Hide();
        }

        public void Hide()
        {
            hasPublicTable = false; publicPull = null;
            if (dealerIntro) dealerIntro.gameObject.SetActive(false);
            key = "";
            panelOn = bannerOn = deckOn = false;
            panelIn = bannerIn = deckIn = 0f;
            verdictAt = verdictIn = resultIn = -1;
            deckSceneId = -1;
            verdictFace = null; SetDeckFace(null);
            panel.gameObject.SetActive(false);
            banner.gameObject.SetActive(false);
            deckBanner.gameObject.SetActive(false);
            deckFooter.gameObject.SetActive(false);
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

        public void SetPhoneControl(bool controlled, string hostName)
        {
            phoneControlled = controlled;
            phoneHostName = hostName;
            if (showingGameOver) UpdatePhoneResultControls();
        }

        void UpdatePhoneResultControls()
        {
            var again = buttons.Find("Again");
            if (again) again.gameObject.SetActive(!phoneControlled);
            if (phoneControlled)
                SetFooter((string.IsNullOrEmpty(phoneHostName) ? "The phone host" : Ui.Esc(phoneHostName)) + " chooses the next game on their phone.");
            else footer.gameObject.SetActive(false);
        }

        public void Render(GameView v)
        {
            var s = v.Scene;
            hasPublicTable = !v.Over;
            publicMode = v.Mode; publicScenePresent = s != null;
            publicPull = s != null && s.Kind == SceneKind.Pull ? new Scene { Id = s.Id, Kind = s.Kind, Pid = s.Pid, Stage = s.Stage,
                Dead = s.Stage == PullStage.Result && s.Dead, Jam = s.Stage == PullStage.Result && s.Jam } : null;
            if (dealerIntro) dealerIntro.anchoredPosition = new Vector2(0, v.Me >= 0 ? 246 : 82);
            string k = v.Over ? "over:" + PunishmentSettings.Style : s != null ? s.Id + ":" + s.Stage + ":" + PunishmentSettings.Style : "";
            if (k == key) return;
            key = k;
            showingGameOver = v.Over;
            verdictAt = verdictIn = resultIn = -1;
            deckSceneId = -1;
            title.rectTransform.localScale = Vector3.one;
            bannerResult.rectTransform.localScale = Vector3.one;
            deckTitle.rectTransform.localScale = Vector3.one;

            panelOn = bannerOn = deckOn = false;
            if (v.Over) ShowOver(v);
            else if (s != null && s.Kind == SceneKind.DeckReveal) ShowReveal(v, s);
            else if (s != null && s.Kind == SceneKind.Showdown) ShowShowdown(v, s);
            else if (s != null && s.Kind == SceneKind.Pull) ShowPull(v, s);

            if (panelOn && !panel.gameObject.activeSelf) panelIn = 0f;
            if (bannerOn && !banner.gameObject.activeSelf) bannerIn = 0f;
            if (deckOn && !deckBanner.gameObject.activeSelf) deckIn = 0f;
            panel.gameObject.SetActive(panelOn);
            banner.gameObject.SetActive(bannerOn);
            deckBanner.gameObject.SetActive(deckOn);
        }

        string Name(GameView v, int pid) => pid >= 0 && pid < v.Players.Length ? Ui.Esc(v.Players[pid].Name) : "?";

        static Sprite Face(GameView v, int pid, string expression) =>
            v.Players != null && pid >= 0 && pid < v.Players.Length ? CastPortrait.For(v.Players[pid].Emoji, expression) : null;

        void SetDeckFace(Sprite sprite)
        {
            if (!deckFace) return;
            deckFace.sprite = sprite;
            deckFace.enabled = sprite != null;
        }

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
            if (s.Cards == null || s.Cards.Count < 1 || s.Cards.Count > TableReveal.PlayLimit(v) || s.Truth == null || s.Truth.Count != s.Cards.Count) return;
            bool lied = false;
            for (int i = 0; i < s.Truth.Count; i++) if (!s.Truth[i]) lied = true;
            verdictTitle = lied ? "Lied." : "Truth.";
            verdictColor = lied ? PlaceholderArt.HellRed : PlaceholderArt.Good;
            verdictFooter = lied ? $"<b>{Name(v, s.Accused)}</b> {Pays}." : $"<b>{Name(v, s.Caller)}</b> called it wrong and {Pays}.";
            bool firstOut = !lied && TableReveal.PlayLimit(v) == 5 && s.Accused >= 0 && s.Accused < v.Players.Length &&
                v.Players[s.Accused].Participating && v.Players[s.Accused].Alive && v.Players[s.Accused].Cards == 0;
            if (firstOut) verdictFooter = $"<b>{Name(v, s.Accused)}</b> wins the round. " + verdictFooter;
            // Until the last card has turned only the public call is known: the caller looks pleased with themself.
            // Whoever pays is chosen from the verdict only after the flip, never earlier.
            int payer = lied ? s.Accused : s.Caller;
            SetDeckFace(Face(v, s.Caller, "smug"));
            verdictFace = Face(v, payer, "worried");
            string caller = s.Caller == v.Me ? "You call" : Name(v, s.Caller) + " calls";
            deckTitle.text = caller + " <color=#e0342b>Liar!</color>"; deckTitle.color = PlaceholderArt.Bone; deckTitle.fontSize = 30;
            deckTitle.rectTransform.anchoredPosition = new Vector2(deckTextX, CallTitleY);
            deckFooter.text = ""; deckFooter.gameObject.SetActive(false);
            deckSceneId = s.Id; deckOn = true;
            // Standalone previews have a bounded fallback. In a game, TableReveal is the sole timing authority.
            verdictAt = Time.unscaledTime + TableReveal.VerdictDelay(s.Cards.Count);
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
                bool poker = v.Mode == GameMode.Poker || (s.Odds != null && s.Odds.Contains(" of "));
                int loaded = ShotGlassRow.PoisonedFromOdds(s.Odds,1), left = ShotGlassRow.LeftFromDeckOdds(s.Odds);
                string count = poker ? loaded + " of 8 chambers loaded" + (loaded >= 8 ? " · 95% risk · 5% jam" : "")
                    : "1 bullet · " + left + " chambers left · 1 in " + left + " risk";
                bannerWho.text = $"{who}  <b>{count}</b>";
                banner.sizeDelta = new Vector2(1000, 150);
            }
            if (!result)
            {
                bannerResult.text = DealerActionText.DuringPull(publicPull, Moonshine, DealerActionBeat.Preparing);
                bannerResult.color = PlaceholderArt.Bone;
            }
            else if (s.Dead)
            {
                bannerResult.text = DealerActionText.DuringPull(publicPull, Moonshine, DealerActionBeat.Preparing);
                bannerResult.color = PlaceholderArt.HellRed;
            }
            else
            {
                bannerResult.text = DealerActionText.DuringPull(publicPull, Moonshine, DealerActionBeat.Preparing);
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
            UpdatePhoneResultControls();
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

        void LateUpdate()
        {
            if (dealerIntro)
            {
                bool intro = hasPublicTable && !publicScenePresent && publicMode == GameMode.Deck && Moonshine &&
                    dealerTray && dealerTray.Showing && dealerTray.IntroPlaying;
                dealerIntro.gameObject.SetActive(intro);
                if (intro) dealerIntroText.text = dealerTray.IntroShuffling ? "THE HOUSE · Shuffling the shots…"
                    : dealerTray.Devil && dealerTray.Devil.Busy ? "THE HOUSE · Spiking one of the six shots."
                    : dealerTray.SpikesLanded > 0 ? "THE HOUSE · One shot is spiked. Watch the shuffle."
                    : "THE HOUSE · Preparing six shots. One will be spiked.";
            }
            if (!hasPublicTable || publicPull == null || publicPull.Stage != PullStage.Spin || !bannerOn) return;
            var beat = DealerActionBeat.Preparing;
            if (!Moonshine)
            {
                if (dealerGun && dealerGun.Presented)
                    beat = dealerGun.CylinderSpinning ? DealerActionBeat.Spinning : dealerGun.Aiming ? DealerActionBeat.Aiming : DealerActionBeat.Lifting;
            }
            else if (publicMode == GameMode.Deck && dealerTray && dealerTray.Showing)
            {
                if (dealerTray.Shuffling) beat = DealerActionBeat.Shuffling;
                else if (dealerTray.Serving) beat = DealerActionBeat.Serving;
                else if (dealerTray.Drinking) beat = dealerTray.AtMouth ? DealerActionBeat.Drinking : DealerActionBeat.Lifting;
                else beat = DealerActionBeat.Choosing;
            }
            else if (dealerJug && dealerJug.IsDrinking)
                beat = dealerJug.AtMouth ? DealerActionBeat.Drinking : DealerActionBeat.Lifting;
            else if (glasses && glasses.Shuffling) beat = DealerActionBeat.Shuffling;
            bannerResult.text = DealerActionText.DuringPull(publicPull, Moonshine, beat);
        }

        void OnDisable()
        {
            hasPublicTable = false; publicPull = null;
            if (dealerIntro) dealerIntro.gameObject.SetActive(false);
        }

        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            if (verdictAt >= 0 && (DeckRevealReady != null ? DeckRevealReady(deckSceneId) : Time.unscaledTime >= verdictAt))
            {
                verdictAt = -1; verdictIn = 0;
                deckTitle.text = verdictTitle; deckTitle.color = verdictColor; deckTitle.fontSize = 34;
                deckTitle.rectTransform.anchoredPosition = new Vector2(deckTextX, VerdictTitleY);
                SetDeckFace(verdictFace);
                deckFooter.text = Ui.FixYou(verdictFooter.Replace("<b>You</b>", "You"));
                deckFooter.gameObject.SetActive(true);
            }
            if (verdictIn >= 0)
            {
                verdictIn = Mathf.Min(1, verdictIn + dt * 3.8f);
                deckTitle.rectTransform.localScale = Vector3.one * (1 + Mathf.Sin(verdictIn * Mathf.PI) * .045f);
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
            if (deckOn)
            {
                deckIn = Mathf.MoveTowards(deckIn, 1f, dt * 6f);
                deckGroup.alpha = deckIn;
            }
        }
    }
}
