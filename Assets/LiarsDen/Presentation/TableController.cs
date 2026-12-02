using LiarsDen.Core;
using LiarsDen.Net;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace LiarsDen.Presentation
{
    /// <summary>
    /// Solo or LAN host: ticks the authoritative game and renders the local player's view, or a public TV view.
    /// Phones receive their own private views through HostSession. Everything timing-related (bot
    /// thinking, reveals, the revolver spin) comes from the engine, exactly as in the web prototype.
    ///
    /// Scene contract: the scene provides "Seat0".."Seat3" (where characters stand), "TableTop" (the felt),
    /// "Revolver" (barrel along local +X) and a Main Camera. Missing pieces get simple fallbacks.
    /// </summary>
    public sealed partial class TableController : MonoBehaviour
    {
        int Seat => remote != null ? remote.LatestView?.Me ?? -1 : session != null ? session.HostSeat : 0;

        [Tooltip("Mode preselected on the menu.")]
        [SerializeField] GameMode startMode = GameMode.Deck;
        [Tooltip("0 = a new random game each time; anything else replays the same seed.")]
        [SerializeField] int seed;
        [Tooltip("Skip the menu and start this mode immediately (handy for testing).")]
        [SerializeField] bool autoStart;

        Game game;
        GameMode mode;
        readonly CharacterView[] chars = new CharacterView[4];
        RevolverView gun;
        MoonshineView moonshine;
        bool moonshineGame;
        CameraDirector director;
        TableCards tableCards;
        DealerShadow dealerShadow;
        Sfx sfx;
        AdaptiveMusic music;
        MusicControl musicControl;
        CasinoAtmosphere atmosphere;
        Hud hud;
        Overlay overlay;
        Controls controls;
        MenuScreen menu;
        LobbyScreen lobby;
        CharacterPreview characterPreview;
        CastReactions castReactions;
        string localAvatar = "🦝";
        PhoneServer server;
        HostSession session;
        string phoneUrl;
        int lastLobbyVersion = -1;

        int lastVersion = -1, lastFx = -1;
        readonly int[] lastBubble = new int[4];
        string lastSceneKey = "";
        bool dirty;

        /// <summary>The live game (read-only use: debugging, tests, tooling).</summary>
        public Game Game => game;
        public HostSession Session => session;
        public string PhoneUrl => phoneUrl;
        public int PhonePort => server != null ? server.Port : 0;

        static long NowMs() => (long)(Time.realtimeSinceStartupAsDouble * 1000.0);

        void Start()
        {
            PlayerDiagnostics.Mark(PlayerWorkStage.Startup);
            Application.targetFrameRate = 60;
            atmosphere = CasinoAtmosphere.Ensure();
            mode = startMode;
            var cam = Camera.main;
            if (!cam)
            {
                var camGo = new GameObject("Main Camera", typeof(Camera)) { tag = "MainCamera" };
                cam = camGo.GetComponent<Camera>();
                cam.transform.SetPositionAndRotation(new Vector3(0, 2.6f, -4.6f), Quaternion.Euler(18, 0, 0));
            }
            // (TryGetComponent, not ??: Unity's "fake null" components defeat the null-coalescing operator.)
            if (!cam.TryGetComponent(out director)) director = cam.gameObject.AddComponent<CameraDirector>();

            // Table geometry.
            float tableTop = 0.8f;
            var tableCenter = new Vector3(0, tableTop, 0.3f);
            var felt = GameObject.Find("TableTop");
            if (felt && felt.TryGetComponent<Renderer>(out var feltRenderer))
            {
                var b = feltRenderer.bounds;
                tableTop = b.max.y;
                tableCenter = new Vector3(b.center.x, tableTop, b.center.z);
            }

            // Seats and characters.
            var seatSpots = new Vector3[4];
            for (int i = 0; i < 4; i++)
            {
                var anchor = GameObject.Find("Seat" + i);
                if (!anchor)
                {
                    anchor = new GameObject("Seat" + i);
                    anchor.transform.position = new Vector3(-2.25f + i * 1.5f, 0.15f, 1.4f);
                }
                var a = anchor.transform.position;
                seatSpots[i] = new Vector3(Mathf.Lerp(a.x, tableCenter.x, 0.2f), tableTop + 0.001f, Mathf.Lerp(a.z, tableCenter.z, 0.55f) - 0.35f);
                chars[i] = CharacterView.Create(anchor.transform, seatSpots[i]);
                chars[i].gameObject.SetActive(false);
            }
            castReactions = new CastReactions(chars);

            var gunGo = GameObject.Find("Revolver");
            if (!gunGo)
            {
                gunGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
                gunGo.name = "Revolver";
                gunGo.transform.localScale = new Vector3(0.4f, 0.08f, 0.08f);
                gunGo.transform.position = tableCenter + new Vector3(0, 0.05f, -0.6f);
            }
            if (!gunGo.TryGetComponent(out gun)) gun = gunGo.AddComponent<RevolverView>();
            moonshine = MoonshineView.Create(tableCenter + new Vector3(.08f, .015f, -.55f));

            // The pile sits behind the middle of the felt; the UI read-out (table card / board) sits in front of it.
            tableCards = new GameObject("Table Cards").AddComponent<TableCards>();
            tableCards.Init(seatSpots, tableCenter + new Vector3(0.0f, 0.001f, 0.45f), chars);
            RememberPartySeats(seatSpots, tableCenter + new Vector3(0.0f, 0.001f, 0.45f));
            dealerShadow = DealerShadow.Create(transform);
            var readoutPoint = tableCenter + new Vector3(0f, 0f, -0.6f);

            sfx = gameObject.AddComponent<Sfx>();
            music = gameObject.AddComponent<AdaptiveMusic>();

            // UI.
            if (!FindAnyObjectByType<EventSystem>())
                new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            var canvasGo = new GameObject("UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var canvasRoot = (RectTransform)canvasGo.transform;
            DisplaySettings.Attach(canvasRoot);
            musicControl = canvasGo.AddComponent<MusicControl>();
            musicControl.Build(canvasRoot, music);

            hud = canvasGo.AddComponent<Hud>();
            hud.Build(canvasRoot, chars, gun, readoutPoint);
            castReactions.OnWinner = (seat, line) => hud.ShowBubble(seat, line);
            hud.OnLeave = Leave;
            hud.OnMute = m => { sfx.Muted = m; playerVoice?.SetMasterMuted(m); };
            controls = canvasGo.AddComponent<Controls>();
            controls.Build(canvasRoot);
            controls.Send = Send;
            controls.Tap = () => sfx.Tap();
            controls.SelectionChanged = count => { tableCards.SetSelectedCount(Seat, count); if (remote != null) remote.SendChoice(count); else session?.SetLocalChoice(count); };
            overlay = canvasGo.AddComponent<Overlay>();
            overlay.Build(canvasRoot);
            overlay.OnAgain = () => { if (session == null || !session.PhoneControlsEnabled) PlayAgain(); };
            overlay.OnLeave = Leave;
            menu = canvasGo.AddComponent<MenuScreen>();
            menu.Build(canvasRoot, mode);
            menu.OnPlay = StartGame;
            menu.OnHost = HostGame;
            lobby = canvasGo.AddComponent<LobbyScreen>();
            lobby.Build(canvasRoot);
            lobby.OnModeChanged = m => { if (CanEditDesktopLobby) session.Mode = m; };
            lobby.OnFillEmptySeatsChanged = fill => { if (CanEditDesktopLobby) session.FillEmptySeats = fill; };
            lobby.OnDeckRuleChanged = rule => { if (CanEditDesktopLobby) session.DeckRule = rule; };
            lobby.OnMaxPlayCardsChanged = value => { if (CanEditDesktopLobby) session.MaxPlayCards = value; };
            lobby.OnPunishmentChanged = value =>
            {
                if (!CanEditDesktopLobby) return;
                session.Punishment = value;
                PunishmentSettings.SetWireName(session.Punishment);
                UpdatePunishmentProps();
            };
            lobby.OnStart = () => { if (CanEditDesktopLobby) StartHostedGame(); };
            lobby.OnBack = Leave;
            characterPreview = canvasGo.AddComponent<CharacterPreview>();
            characterPreview.Build(canvasRoot);
            characterPreview.OnClose = () => menu.SetVisible(true);
            characterPreview.OnChoose = emoji => {localAvatar=emoji;menu.SetAvatar(DirectionalCharacterArt.ForEmoji(emoji).Name);};
            menu.OnPreview = () => {menu.SetVisible(false);characterPreview.Open();};
            BuildOnlineUi(canvasGo, canvasRoot, cam);
            BuildTutorial(canvasGo, canvasRoot); // last, so the Devil's panel draws on top
            BuildShotGlasses(tableCenter);       // moonshine spike-and-shuffle trays (TableController.ShotGlasses.cs)
            BuildRoomInvites(canvasRoot);
            tableReveal = TableReveal.Create(canvasRoot, cam, tableCenter + new Vector3(0, 0, -.6f));
            tableReveal.PilePoint = partyPile;
            overlay.DeckRevealReady = tableReveal.IsReadyFor;
            castReactions.DeckRevealReady = tableReveal.IsReadyFor;

            ShowMenu();
            if (autoStart) StartGame(mode);
        }

        void ShowMenu()
        {
            PlayerDiagnostics.ObserveMenu();
            CancelRevealCues();
            tableReveal?.Clear();
            roomInvite?.Close();
            roomInvite?.SetRoom(null, null);
            director.Interactive = false;
            StopHosting();
            game = null;
            music.Apply(null);
            atmosphere.Apply(null);
            foreach (var c in chars) c.gameObject.SetActive(false);
            tableCards.Clear();
            dealerShadow.Clear();
            gun.Shaking = false;
            gun.GoHome();
            moonshine.GoHome();
            UpdatePunishmentProps();
            director.Release();
            hud.SetVisible(false);
            controls.SetVisible(false);
            overlay.Hide();
            lobby.SetVisible(false);
            characterPreview.Hide();
            menu.SetVisible(true);
        }

        public void StartGame(GameMode m)
        {
            StopHosting();
            mode = m;
            var rng = seed != 0 ? new System.Random(seed) : new System.Random();
            game = GameEngine.Create(m, new[] { new HumanSeat("You", localAvatar, "local") }, NowMs(), rng);
            BeginTable();
        }

        /// <summary>Open a shared-screen LAN room. The first phone owns settings and starts play.</summary>
        public void HostGame(GameMode m)
        {
            ShowMenu();
            menu.ShowError("");
            try
            {
                string webRoot = Path.Combine(Application.streamingAssetsPath, "phone");
                if (!File.Exists(Path.Combine(webRoot, "index.html")))
                    throw new IOException("The phone controller page is missing from StreamingAssets/phone.");
                server = new PhoneServer(webRoot);
                server.Start();
                session = new HostSession(server) { Mode = m, Punishment = PunishmentSettings.WireName, HostPlays = false, PhoneControlsEnabled = true };
                session.SocialReceived += ReceiveSocial;
                session.PhoneCommandRequested += HandlePhoneRoomCommand;
                phoneUrl = "http://" + LanAddress.Best() + ":" + server.Port;
                mode = m;
                lastLobbyVersion = -1;
                ShowLobby();
            }
            catch (System.Exception ex)
            {
                StopHosting();
                ShowMenu();
                menu.ShowError("Couldn't host a game. " + ex.Message);
                Debug.LogWarning("The Racket could not start the phone server: " + ex.Message);
            }
        }

        public bool StartHostedGame()
        {
            // A LAN host is the shared table. Private hands belong on phones, including the host's.
            if (session != null && !onlineMode && !session.InGame) session.HostPlays = false;
            if (session == null || !session.Start(NowMs(), seed != 0 ? new System.Random(seed) : null)) return false;
            game = session.Game;
            mode = session.Mode;
            PunishmentSettings.SetWireName(session.Punishment);
            BeginTable();
            return true;
        }

        void ShowLobby()
        {
            PlayerDiagnostics.ObserveMenu();
            CancelRevealCues();
            tableReveal?.Clear();
            roomInvite?.Close();
            quickRules?.Hide();
            if (onlineMode) { ShowOnlineWaiting(); return; }
            director.Interactive = false;
            game = null;
            music.Apply(null);
            atmosphere.Apply(null);
            foreach (var c in chars) { c.Shaking = false; c.gameObject.SetActive(false); }
            tableCards.Clear();
            dealerShadow.Clear();
            gun.Shaking = false;
            gun.GoHome();
            moonshine.GoHome();
            UpdatePunishmentProps();
            director.Release();
            hud.SetVisible(false);
            controls.SetVisible(false);
            overlay.Hide();
            menu.SetVisible(false);
            lobby.SetVisible(true);
            emotePicker.SetVisible(false);
            tableEmotes.Clear();
            RenderPhoneLobby();
            lastLobbyVersion = session.LobbyVersion;
        }

        void PlayAgain()
        {
            if (remote != null) { hud.Toast("The host will start the next round."); return; }
            if (session == null) StartGame(mode);
            else
            {
                session.BackToLobby(NowMs());
                ShowLobby();
            }
        }

        void StopHosting()
        {
            CancelRevealCues();
            // Scene teardown may destroy the UI before its controller.
            if (tableReveal) tableReveal.Clear();
            if (overlay) overlay.SetRoomScore(null, 0);
            if (roomInvite) roomInvite.Close();
            if (quickRules) quickRules.Hide();
            if (session != null) session.PhoneCommandRequested -= HandlePhoneRoomCommand;
            StopOnline();
            server?.Dispose();
            server = null;
            session = null;
            phoneUrl = null;
            lastLobbyVersion = -1;
        }

        void OnDestroy() => StopHosting();
        void OnApplicationQuit() => StopHosting();

        void BeginTable(GameView incoming = null)
        {
            CancelRevealCues();
            tableReveal?.Clear();
            roomInvite?.Close();
            quickRules?.Hide();
            moonshineGame = PunishmentSettings.Style == PunishmentStyle.Moonshine;
            UpdatePunishmentProps();
            moonshine.GoHome();
            castReactions.Reset();
            director.Interactive = true;
            characterPreview.Hide();
            for (int i = 0; i < 4; i++) chars[i].Setup(incoming != null ? incoming.Players[i].Emoji : game.Players[i].Emoji);
            tableCards.Clear();
            ArrangePartySeats(incoming ?? GameEngine.View(game, Seat));
            dealerShadow.Clear();
            gun.GoHome();
            director.Release();
            overlay.Hide();
            menu.SetVisible(false);
            lobby.SetVisible(false);
            onlineLobby.SetVisible(false);
            tableEmotes.Clear();
            emotePicker.SetVisible(Seat >= 0);
            emotePicker.SetAvailable(Seat >= 0);
            hud.SetVisible(true);
            hud.SetRoom(remote != null ? remote.Code : session != null ? session.Code : null, phoneUrl, Seat < 0);
            controls.SetVisible(Seat >= 0);
            lastVersion = -1;
            lastFx = -1;
            for (int i = 0; i < 4; i++) lastBubble[i] = 0;
            lastSceneKey = "";
            capturedOver = false;
            myTurnSince = -1f;
            dirty = true;
        }

        void Leave() => ShowMenu();

        void Send(GameAction a) => Act(a);

        /// <summary>Act for the local player. TV-only hosts have no seat and cannot act.</summary>
        public string Act(GameAction a)
        {
            if (remote != null)
            {
                if (remote.SendAction(a)) return null;
                const string reason = "Wait for your turn or the host's reply.";
                hud.Toast(reason);
                return reason;
            }
            if (game == null) return "No game running.";
            var err = session != null ? session.ActLocal(a, NowMs()) : GameEngine.Act(game, Seat, a, NowMs());
            if (err != null) hud.Toast(err);
            dirty = true;
            return err;
        }

        /// <summary>Testing aid: let a simple policy play seat 0 so whole games can be watched or recorded.</summary>
        public bool AutoPlay
        {
            get => autoPlay;
            set => autoPlay = value;
        }

        [Tooltip("Testing aid: a simple policy plays your seat so you can watch or record whole games.")]
        [SerializeField] bool autoPlay;
        float myTurnSince = -1f;
        readonly System.Random autoRng = new System.Random();

        void Update()
        {
            PlayerDiagnostics.Mark(PlayerWorkStage.NetworkEvents);
            try
            {
                bool lessonVisible = tutorial && tutorial.Active;
                DisplaySettings.AvoidTutorial(lessonVisible);
                musicControl.AvoidTutorial(lessonVisible);
                hud.SetHouseLineVisible(!lessonVisible && !RevealCuesPending);
                bool changed = false;
                long now = NowMs();
                UpdateComms();
                if (remote != null) return;
                if (session != null)
                {
                    // Socket threads never touch Unity or the engine. Apply their events on this thread.
                    session.ProcessPhoneEvents(server, now);
                    PlayerDiagnostics.Mark(PlayerWorkStage.CoreTick);
                    changed = session.Tick(now);
                    game = session.Game;
                    if (game == null && lastLobbyVersion != session.LobbyVersion)
                    {
                        if (onlineMode) RenderOnlineWaiting(); else RenderPhoneLobby();
                        lastLobbyVersion = session.LobbyVersion;
                    }
                }
                else if (game != null) { PlayerDiagnostics.Mark(PlayerWorkStage.CoreTick); changed = GameEngine.Tick(game, now); }
                if (game == null) { PlayerDiagnostics.ObserveMenu(); return; }
                if (changed || dirty || game.Version != lastVersion) Refresh();
                if (autoPlay && Seat >= 0) AutoPlayStep();

            }
            finally { PlayerDiagnostics.Mark(PlayerWorkStage.Idle); }
        }

        void AutoPlayStep()
        {
            bool myTurn = game.Phase == Phase.Turn && game.Turn == Seat && game.Players[Seat].Alive && game.Players[Seat].Human && !game.Over;
            if (!myTurn) { myTurnSince = -1f; return; }
            if (myTurnSince < 0f) myTurnSince = Time.time;
            if (Time.time - myTurnSince < 1.3f) return; // look like we're thinking
            myTurnSince = -1f;
            var me = game.Players[Seat];
            GameAction a;
            if (game.Mode == GameMode.Deck)
            {
                bool canCall = game.Deck.Last != null && game.Deck.Last.Pid != Seat;
                if (me.Hand.Count == 0 || (canCall && autoRng.NextDouble() < 0.35)) a = GameAction.Liar();
                else a = me.Hand.Count > 1 && autoRng.NextDouble() < 0.4 ? GameAction.Play(0, 1) : GameAction.Play(0);
            }
            else if (game.Poker.AllIn >= 0) a = autoRng.NextDouble() < 0.5 ? GameAction.Match() : GameAction.Fold();
            else
            {
                double r = autoRng.NextDouble();
                a = r < 0.62 ? GameAction.Call() : r < 0.9 ? GameAction.Fold() : GameAction.AllIn();
            }
            Act(a);
        }

        void Refresh()
        {
            dirty = false;
            RenderView(GameEngine.View(game, Seat));
        }

        void RenderView(GameView v)
        {
            PlayerDiagnostics.Mark(PlayerWorkStage.RenderView);
            int participating = 0;
            for (int i = 0; i < v.Players.Length; i++) if (v.Players[i].Participating) participating++;
            PlayerDiagnostics.Observe(v.Mode, v.Phase, v.Version, participating,
                v.Scene == null ? (SceneKind?)null : v.Scene.Kind,
                v.Scene == null ? (PullStage?)null : v.Scene.Stage);
            bool first = lastVersion < 0;
            TrackRevealCues(v);

            PlayerDiagnostics.Mark(PlayerWorkStage.WorldPresentation);
            music.Apply(v);
            atmosphere.Apply(v);
            castReactions.Apply(v);
            dealerShadow.Apply(v);
            if (moonshineGame) moonshine.Apply(v, chars);
            PlayerDiagnostics.Mark(PlayerWorkStage.UiPresentation);
            hud.Render(v);
            if (Seat >= 0) controls.Render(v);
            ShowPartyScores();
            overlay.Render(v);
            PlayerDiagnostics.Mark(PlayerWorkStage.WorldPresentation);
            tableCards.Render(v);
            tableReveal.Apply(v);
            if (session != null)
            {
                for (int i = 0; i < chars.Length; i++)
                    if (i != Seat) tableCards.SetSelectedCount(i, session.SelectedCardCount(i));
            }
            else if (remote != null)
            {
                for (int i = 0; i < chars.Length; i++)
                    if (i != Seat) tableCards.SetSelectedCount(i, remote.SelectedCardCounts[i]);
            }

            PlayerDiagnostics.Mark(PlayerWorkStage.SceneEvents);
            if (v.Fx != null)
            {
                if (first) lastFx = v.Fx.N;
                else if (v.Fx.N != lastFx)
                {
                    lastFx = v.Fx.N;
                    if (!QueueRevealFx(v)) OnFx(v);
                }
            }
            for (int i = 0; i < 4; i++)
            {
                var b = v.Bubbles[i];
                if (b == null) continue;
                if (first) lastBubble[i] = b.N;
                else if (b.N != lastBubble[i])
                {
                    lastBubble[i] = b.N;
                    if (!QueueRevealBubble(i, b.Text)) hud.ShowBubble(i, b.Text);
                }
            }
            string key = v.Scene == null ? "" : v.Scene.Id + ":" + v.Scene.Stage;
            if (key != lastSceneKey)
            {
                lastSceneKey = key;
                OnScene(v);
                if (captureMoments && v.Scene != null)
                    Capture(v.Scene.Kind == SceneKind.Pull ? $"Pull-{v.Scene.Stage}" : v.Scene.Kind.ToString());
            }
            if (captureMoments && v.Over && !capturedOver)
            {
                capturedOver = true;
                Capture("GameOver");
            }
            lastVersion = v.Version;
            PlayerDiagnostics.Mark(PlayerWorkStage.Idle);
        }

        [Tooltip("Testing aid: save a screenshot to <project>/Captures shortly after every reveal, showdown, revolver stage and game over.")]
        [SerializeField] bool captureMoments;
        int captureCount;
        bool capturedOver;

        /// <summary>Testing aid (see the captureMoments field).</summary>
        public bool CaptureMoments
        {
            get => captureMoments;
            set => captureMoments = value;
        }

        void Capture(string what)
        {
            string file = $"Captures/{System.DateTime.Now:HHmmss}-{++captureCount:000}-{mode}-{what}.png";
            StartCoroutine(CaptureAfter(0.6f, file));
        }

        System.Collections.IEnumerator CaptureAfter(float delay, string file)
        {
            yield return new WaitForSeconds(delay); // let overlays fade in
            System.IO.Directory.CreateDirectory("Captures");
            ScreenCapture.CaptureScreenshot(file);
        }

        void OnFx(GameView v)
        {
            // The shared Deck tray owns its short sip cue at the actual mouth arrival.
            bool traySip = moonshineGame && v.Mode == GameMode.Deck && shotTrays && v.Fx.Kind == FxKind.Spin;
            if (!traySip) sfx.Play(v.Fx.Kind, moonshineGame);
            if (v.Fx.Kind == FxKind.Call || v.Fx.Kind == FxKind.Truth || v.Fx.Kind == FxKind.Lie || v.Fx.Kind == FxKind.End)
                sfx.CharacterGag(v.Fx.Kind, v.Scene != null ? Mathf.Clamp(v.Scene.Pid, 0, 3) : Mathf.Clamp(v.Turn, 0, 3));
            switch (v.Fx.Kind)
            {
                case FxKind.Click:
                    if (!moonshineGame) gun.FinishPull();
                    break;
                case FxKind.Bang:
                    director.Shake(moonshineGame ? .28f : .65f);
                    if (!moonshineGame)
                    {
                        hud.Flash();
                        hud.Bang();
                        gun.Kick();
                    }
                    break;
            }
        }

        void OnScene(GameView v)
        {
            var s = v.Scene;
            foreach (var c in chars) c.Shaking = false;
            hud.SetFocus(s != null && s.Kind == SceneKind.Pull);
            controls.SetFocus(s != null && s.Kind == SceneKind.Pull);
            if (s != null && s.Kind == SceneKind.Pull)
            {
                var victim = chars[s.Pid];
                bool spinning = s.Stage == PullStage.Spin;
                victim.Shaking = spinning;
                gun.Shaking = spinning && !moonshineGame;
                if (!spinning && !moonshineGame)
                {
                    // A client joining on the public result still sees the held gun, without replaying a spin/shot.
                    if (!gun.Presented)
                    {
                        gun.Present(victim.Head);
                        director.Focus(gun.FramingPoint(victim.Head), RevolverView.FocusPush, RevolverView.FocusZoom);
                    }
                    gun.FinishPull();
                }
                if (spinning)
                {
                    if (!moonshineGame)
                    {
                        gun.Present(victim.Head);
                        director.Focus(gun.FramingPoint(victim.Head), RevolverView.FocusPush, RevolverView.FocusZoom);
                    }
                    else if (v.Mode == GameMode.Deck && shotTrays)
                        // Keep the serving hand, tray and face together in the Moonshine shot.
                        director.Focus(Vector3.Lerp(victim.Head, victim.TableSpot, .38f), .18f, 1f);
                    else director.Focus(victim.Head);
                }
            }
            else
            {
                gun.GoHome();
                director.Release();
            }
        }

        void UpdatePunishmentProps()
        {
            bool useMoonshine = PunishmentSettings.Style == PunishmentStyle.Moonshine;
            gun.gameObject.SetActive(!useMoonshine);
            moonshine.SetVisible(useMoonshine);
        }
    }
}
