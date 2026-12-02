using System;
using System.Collections.Generic;
using LiarsDen.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LiarsDen.Presentation
{
    /// <summary>
    /// One shared service tray. It visits the public drinker and displays that player's surviving-shot
    /// count, then returns to the House. Only public Shots/Alive/result views enter this presentation.
    /// The single introductory spike is theatrical; no glass stores or predicts the hidden poison.
    /// </summary>
    public sealed class ShotTrays : MonoBehaviour
    {
        public const int ShotsPerTray = 6;
        const float GlassHeight = .13f, Spacing = .088f, BoardHeight = .014f;
        const float PopTime = .35f, DevilDelay = .55f, SwapTime = .17f;
        const float PassTime = .62f, TickTime = .18f, FlyTime = .28f, ReturnTime = .4f;
        const float ServiceSwapTime = .10f;
        const int ServiceSwapCount = 3;
        public const float SipAtSeconds = ServiceSwapTime * ServiceSwapCount + PassTime + TickTime + FlyTime;
        const int Swaps = 5;

        public Func<GameView> ViewSource;
        public Func<bool> Wanted;
        public Func<object> TableToken;
        public MoonshineView Jug;

        sealed class Glass
        {
            public Transform T;
            public ShotGlassModel Model;
            public int Slot;
            public GlassState State = GlassState.Full;
            public float From, MoveT = 1, ArcUp, ArcOut, PopAt = -1, Flash, Lit;
        }

        CharacterView[] cast;
        Vector3 tableCenter;
        Camera cam;
        Transform tray;
        Text caption;
        readonly List<Glass> glasses = new List<Glass>();
        readonly List<Renderer> glassRenderers = new List<Renderer>();
        readonly List<ShotGlassModel> glassModels = new List<ShotGlassModel>();
        readonly int[] survived = new int[4];
        readonly bool[] alive = new bool[4];
        readonly string[] names = new string[4];
        DevilSpike devil;
        DealerTrayHand hand;
        PoisonRipple ripple;
        Material boardMaterial, glassMaterial, glassEdgeMaterial, liquidMaterial, liquidSurfaceMaterial;
        AudioSource voice;
        AudioClip clink, drip, sip;
        Sfx sfx;
        readonly System.Random shuffle = new System.Random();

        bool showing, introPending, devilSent;
        object token;
        int appliedVersion = int.MinValue, spikesLanded, swapsDone;
        GameView lastView;
        float introAt = -1, shuffleAt = -1;
        int displayedSeat = -1, handledScene = -1, drinkSeat = -1, cursor = -1;
        Glass drinkGlass;
        float choosingAt, drinkAt, resultAt = -1, nextTick, tickInterval;
        bool drinkSpiked;
        float serviceShuffleAt = -1;
        int serviceSwaps;
        bool sipPending, sipIssued;
        enum Travel { None, Serving, Returning }
        Travel travel;
        Vector3 passFrom, passTo;
        float passAt;
        DealerMotion.Plan passPlan;
        int passSerial;
        bool hasPassPlan;

        public static float TimeScale = 1;
        static float clock;
        static int clockFrame = -1;
        public static float Now
        {
            get
            {
                if (Time.frameCount != clockFrame)
                {
                    clockFrame = Time.frameCount;
                    clock += Mathf.Min(Time.unscaledDeltaTime, .1f) * TimeScale;
                }
                return clock;
            }
        }

        public bool Showing => showing;
        public bool IntroPlaying => introAt >= 0;
        public bool IntroShuffling => introAt >= 0 && shuffleAt >= 0;
        public int SpikesLanded => spikesLanded;
        public bool Drinking => drinkGlass != null;
        public bool Shuffling => serviceShuffleAt >= 0;
        public int ServiceSwaps => serviceSwaps;
        public bool AtMouth => drinkGlass != null && (resultAt >= 0 || Now >= drinkAt + FlyTime);
        public int SipsPlayed { get; private set; }
        public bool Serving => travel == Travel.Serving;
        public bool Returning => travel == Travel.Returning;
        public int ServedSeat => displayedSeat;
        public int VisibleTrays => showing && tray && tray.gameObject.activeInHierarchy ? 1 : 0;
        public Vector3 TrayPosition => tray ? tray.position : HomePosition;
        // Keep the shared tray clear of the jug and public-card readout at x0 / z-.55.
        public Vector3 HomePosition => tableCenter + new Vector3(-.65f, .003f, -.95f);
        public Vector3? DrinkPosition => drinkGlass != null ? drinkGlass.T.position : (Vector3?)null;
        public DevilSpike Devil => devil;
        public DealerTrayHand ServingHand => hand;
        public DealerPresence Presence => hand && hand.Presence.Active ? hand.Presence
            : devil ? devil.Presence : default;
        public PoisonRipple Ripple => ripple;
        public IReadOnlyList<Renderer> GlassRenderers => glassRenderers;
        public IReadOnlyList<ShotGlassModel> GlassModels => glassModels;
        public int DisplayedEmptyGlasses => Count(GlassState.Empty);
        public int DisplayedFullGlasses => Count(GlassState.Full);
        public bool ResultPoisonVisible => resultAt >= 0 && drinkSpiked && drinkGlass != null;
        // Compatibility accessors now describe public per-player counters, not extra rendered trays.
        public int EmptyGlasses(int seat) => seat >= 0 && seat < survived.Length ? survived[seat] : 0;
        public int FullGlasses(int seat) => seat >= 0 && seat < survived.Length ? ShotsPerTray - survived[seat] : 0;
        public float TrayAlpha(int seat) => VisibleTrays == 1 && seat == displayedSeat ? 1 : 0;
        public Vector3 TrayCenter(int seat) => TrayPosition;

        int Count(GlassState state)
        {
            int count = 0;
            foreach (var g in glasses) if (g.State == state && g != drinkGlass) count++;
            return count;
        }

        public static ShotTrays Create(CharacterView[] cast, Vector3 tableCenter)
        {
            var go = new GameObject("Moonshine Shot Trays");
            var t = go.AddComponent<ShotTrays>();
            t.cast = cast; t.tableCenter = tableCenter;
            t.devil = DevilSpike.Create();
            t.devil.TableCenter = tableCenter;
            t.devil.transform.SetParent(go.transform, true);
            t.hand = DealerTrayHand.Create(go.transform);
            t.ripple = PoisonRipple.Create(go.transform);
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            t.boardMaterial = new Material(shader) { name = "Shared shot tray / weathered plank", color = PlaceholderArt.Hex("6b3a22") };
            if (t.boardMaterial.HasProperty("_BaseColor")) t.boardMaterial.SetColor("_BaseColor", t.boardMaterial.color);
            if (t.boardMaterial.HasProperty("_Smoothness")) t.boardMaterial.SetFloat("_Smoothness", .15f);
            var glassShader = Resources.Load<Shader>("Shaders/HouseGlass");
            t.glassMaterial = new Material(glassShader) { name = "House glass / clear walls" };
            t.glassEdgeMaterial = new Material(glassShader) { name = "House glass / rolled rim and heavy base" };
            t.glassEdgeMaterial.SetColor("_BaseColor", new Color(.78f, .86f, .8f, 1));
            t.glassEdgeMaterial.SetFloat("_EdgeDensity", .12f);
            t.liquidMaterial = new Material(glassShader) { name = "House moonshine / amber body", renderQueue = 2990 };
            t.liquidMaterial.SetFloat("_Liquid", 1);
            t.liquidMaterial.SetColor("_BaseColor", new Color(.8f, .35f, .035f, .65f));
            t.liquidMaterial.SetFloat("_Smoothness", .84f);
            t.liquidSurfaceMaterial = new Material(t.liquidMaterial) { name = "House moonshine / golden meniscus" };
            t.liquidSurfaceMaterial.SetColor("_BaseColor", new Color(1f, .62f, .12f, .88f));
            t.liquidSurfaceMaterial.SetFloat("_Smoothness", .92f);
            t.BuildTray();
            t.BuildAudio();
            t.Hide();
            return t;
        }

        void BuildTray()
        {
            tray = new GameObject("Shared shot tray").transform;
            tray.SetParent(transform, false);
            var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            board.name = "Shared serving plank";
            Destroy(board.GetComponent<Collider>());
            board.transform.SetParent(tray, false);
            board.transform.localScale = new Vector3(ShotsPerTray * Spacing + .03f, BoardHeight, .1f);
            board.transform.localPosition = Vector3.up * BoardHeight * .5f;
            board.GetComponent<Renderer>().sharedMaterial = boardMaterial;
            for (int i = 0; i < ShotsPerTray; i++)
            {
                var model = ShotGlassModel.Create(tray, glassMaterial, glassEdgeMaterial,
                    liquidMaterial, liquidSurfaceMaterial, i);
                glasses.Add(new Glass { T = model.transform, Model = model, Slot = i, From = SlotX(i) });
                glassRenderers.Add(model.Shell);
                glassModels.Add(model);
            }
            var label = new GameObject("Who is being served", typeof(RectTransform), typeof(Canvas));
            label.transform.SetParent(tray, false);
            var rect = (RectTransform)label.transform;
            rect.localPosition = new Vector3(0, GlassHeight + .045f, 0);
            rect.localScale = Vector3.one * .0022f;
            rect.sizeDelta = new Vector2(320, 34);
            label.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            caption = Ui.Label(rect, "Public tray count", "HOUSE SHOTS", 23, PlaceholderArt.Bone, TextAnchor.MiddleCenter, FontStyle.Normal, true);
            caption.supportRichText = false;
            caption.rectTransform.Fill();
        }

        void Update()
        {
            if (!cam) cam = Camera.main;
            SyncMute();
            var view = ViewSource?.Invoke();
            bool wanted = Wanted != null && Wanted() && view != null && view.Mode == GameMode.Deck && view.Players != null;
            if (!wanted) { if (showing) Hide(); return; }
            var nextToken = TableToken?.Invoke();
            if (!showing || !ReferenceEquals(nextToken, token) || view.Version < appliedVersion)
            {
                token = nextToken;
                Begin();
            }
            if (view.Version != appliedVersion || !ReferenceEquals(view, lastView)) Apply(view);
            Animate();
        }

        public void Begin()
        {
            showing = true;
            handledScene = displayedSeat = -1;
            introPending = true;
            introAt = shuffleAt = -1;
            spikesLanded = 0; devilSent = false; swapsDone = Swaps;
            SipsPlayed = 0;
            ResetDrink(); travel = Travel.None;
            hasPassPlan = false;
            devil.Cancel(); hand.Hide(); ripple.Cancel();
            appliedVersion = int.MinValue; lastView = null;
            Array.Clear(survived, 0, survived.Length);
            for (int i = 0; i < alive.Length; i++) alive[i] = true;
            tray.gameObject.SetActive(true);
            tray.position = HomePosition;
            ConfigureGlasses(0);
            if (Jug) Jug.DrinkFromGlass = true;
        }

        public void Hide()
        {
            showing = false;
            ResetDrink(); travel = Travel.None;
            if (devil) devil.Cancel();
            if (hand) hand.Hide();
            if (ripple) ripple.Cancel();
            if (voice) voice.Stop();
            introAt = shuffleAt = -1;
            token = null;
            if (Jug) Jug.DrinkFromGlass = false;
            if (tray) tray.gameObject.SetActive(false);
        }

        public void Apply(GameView view)
        {
            if (view == null || view.Players == null) return;
            appliedVersion = view.Version; lastView = view;
            bool fresh = true;
            for (int i = 0; i < survived.Length; i++)
            {
                var player = i < view.Players.Length ? view.Players[i] : null;
                survived[i] = player != null ? Mathf.Clamp(player.Shots, 0, ShotsPerTray - 1) : 0;
                alive[i] = player != null && player.Alive;
                names[i] = player != null ? player.Name : "Player";
                if (player != null && player.Participating && (survived[i] > 0 || !alive[i])) fresh = false;
            }
            if (introPending)
            {
                introPending = false;
                if (fresh && view.Scene == null) StartIntro();
            }
            var scene = view.Scene;
            if (scene != null && scene.Kind == SceneKind.Pull && scene.Pid >= 0 && scene.Pid < survived.Length)
            {
                if (scene.Id != handledScene)
                {
                    handledScene = scene.Id;
                    bool result = scene.Stage == PullStage.Result;
                    // A late result already includes the newly survived shot. Reconstruct its pre-drink
                    // count only after the result is public; never inspect Dead/ Jam while spinning.
                    int before = survived[scene.Pid];
                    if (result && (!scene.Dead || scene.Jam)) before = Mathf.Max(0, before - 1);
                    BeginDrink(scene.Pid, before, result);
                }
                if (scene.Stage == PullStage.Result && drinkSeat >= 0 && resultAt < 0) Result(scene.Dead && !scene.Jam);
            }
            else if (drinkSeat >= 0) FinishDrink();
            else if (displayedSeat >= 0 && travel == Travel.None && !IntroPlaying) SyncEmpties(survived[displayedSeat]);
            UpdateCaption();
        }

        void UpdateCaption()
        {
            caption.text = displayedSeat < 0 ? "" :
                names[displayedSeat] + "  ·  " + (ShotsPerTray - survived[displayedSeat]) + " shots left";
        }

        void StartIntro()
        {
            introAt = Now; swapsDone = 0;
            foreach (var g in glasses) g.PopAt = introAt + g.Slot * .045f;
        }

        void UpdateIntro(float now)
        {
            if (introAt < 0) return;
            if (!devilSent && now >= introAt + DevilDelay)
            {
                devilSent = true;
                var target = glasses[shuffle.Next(glasses.Count)];
                devil.Visit(new[] { target.T.position + Vector3.up * GlassHeight * .82f }, _ =>
                {
                    if (!showing || introAt < 0) return;
                    spikesLanded++;
                    ripple.Play(target.T.position + Vector3.up * (GlassHeight * .82f + .002f), .068f);
                    Play(drip, .5f);
                });
            }
            // Real-time ripple must fully disappear before shuffling. It never leaves a permanent tint
            // that could identify the theatrically spiked glass when a player later drinks.
            if (devilSent && !devil.Busy && !ripple.Playing && shuffleAt < 0) shuffleAt = now;
            if (shuffleAt < 0) return;
            if (swapsDone < Swaps && now >= shuffleAt + swapsDone * SwapTime)
            {
                if (swapsDone == 0) { ripple.Cancel(); foreach (var g in glasses) g.Flash = 0; }
                Swap(); swapsDone++;
                Play(clink, .25f);
            }
            if (swapsDone == Swaps && now >= shuffleAt + Swaps * SwapTime) introAt = shuffleAt = -1;
        }

        void SettleIntro()
        {
            devil.Cancel(); ripple.Cancel();
            introAt = shuffleAt = -1; swapsDone = Swaps;
            foreach (var g in glasses) { g.MoveT = 1; g.PopAt = -1; g.Flash = 0; }
        }

        void Swap()
        {
            var full = glasses.FindAll(g => g.State == GlassState.Full && g != drinkGlass);
            if (full.Count < 2) return;
            int a = shuffle.Next(full.Count), b = shuffle.Next(full.Count - 1);
            if (b >= a) b++;
            int from = full[a].Slot;
            Move(full[a], full[b].Slot, .075f, -.06f);
            Move(full[b], from, .02f, .05f);
        }

        void BeginDrink(int seat, int before, bool lateJoin)
        {
            if (drinkSeat >= 0) FinishDrink();
            SettleIntro();
            displayedSeat = drinkSeat = seat;
            resultAt = -1; drinkSpiked = false; cursor = -1;
            ConfigureGlasses(before);
            choosingAt = Now + ServiceSwapTime * ServiceSwapCount + PassTime;
            nextTick = choosingAt; tickInterval = .07f;
            serviceSwaps = 0;
            sipPending = false; sipIssued = lateJoin;
            hasPassPlan = false;
            travel = Travel.None; hand.Hide();
            if (lateJoin)
            {
                serviceShuffleAt = -1;
                tray.position = ServicePosition(seat);
                passPlan = DealerMotion.Begin(tableCenter, tray.position, passSerial++);
                hasPassPlan = true;
                Pick(false, Now - FlyTime);
            }
            else serviceShuffleAt = Now;
        }

        void UpdateServiceShuffle(float now)
        {
            if (serviceShuffleAt < 0 || drinkSeat < 0) return;
            // Each serve gets a short shuffle first. Absolute deadlines avoid a frame of delay per phase.
            while (serviceSwaps < ServiceSwapCount && now >= serviceShuffleAt + serviceSwaps * ServiceSwapTime)
            {
                foreach (var g in glasses) g.MoveT = 1;
                Swap(); serviceSwaps++;
                Play(clink, .12f);
            }
            float doneAt = serviceShuffleAt + ServiceSwapTime * ServiceSwapCount;
            if (now < doneAt) return;
            foreach (var g in glasses) { g.MoveT = 1; g.Flash = 0; }
            serviceShuffleAt = -1;
            StartPass(ServicePosition(drinkSeat), Travel.Serving);
            passAt = doneAt;
        }

        Vector3 ServicePosition(int seat)
        {
            var spot = cast != null && seat < cast.Length && cast[seat] ? cast[seat].TableSpot : tableCenter;
            // Seat positions are world-space. The serving plank faces the current camera.
            Vector3 fwd = Vector3.forward;
            float dx = spot.x - tableCenter.x;
            bool inner = Mathf.Abs(dx) < 1;
            var center = inner ? spot + fwd * .24f : spot - fwd * .58f;
            center.x = tableCenter.x + dx * (inner ? 1 : .9f);
            center.y = tableCenter.y + .003f;
            return center;
        }

        void StartPass(Vector3 target, Travel direction)
        {
            if (direction == Travel.Serving || !hasPassPlan)
            {
                passPlan = DealerMotion.Begin(tableCenter, direction == Travel.Serving ? target : tray.position, passSerial++);
                hasPassPlan = true;
            }
            hand.Begin(passPlan);
            passFrom = tray.position; passTo = target; passAt = Now; travel = direction;
        }

        void Pick(bool maySip = true, float at = -1)
        {
            if (drinkGlass != null) return;
            foreach (var g in glasses)
                if (g.State == GlassState.Full && (cursor < 0 || cursor == g.Slot)) { drinkGlass = g; break; }
            if (drinkGlass == null) drinkGlass = glasses.Find(g => g.State == GlassState.Full);
            drinkAt = at >= 0 ? at : Now;
            sipPending = maySip && resultAt < 0;
            if (drinkGlass != null) drinkGlass.Lit = 1;
        }

        void Result(bool spiked)
        {
            float now = Now;
            // A late/fast Result is authoritative. Finish its pose immediately, without pretending the
            // client still has time for a shuffle, passing hand, selection or delayed gulp.
            bool unfinished = Shuffling || travel == Travel.Serving || drinkGlass == null || now < drinkAt + FlyTime;
            serviceShuffleAt = -1;
            if (unfinished)
            {
                travel = Travel.None; hand.Hide(); tray.position = ServicePosition(drinkSeat);
                if (!hasPassPlan)
                {
                    passPlan = DealerMotion.Begin(tableCenter, tray.position, passSerial++);
                    hasPassPlan = true;
                }
                foreach (var g in glasses) { g.MoveT = 1; g.Lit = 0; }
                if (drinkGlass == null) Pick(false, Mathf.Max(0, now - FlyTime));
                drinkAt = now - FlyTime;
            }
            sipPending = false; sipIssued = true;
            if (voice) voice.Stop();
            resultAt = Now; drinkSpiked = spiked;
            if (drinkGlass != null)
            {
                drinkGlass.Model.SetState(spiked ? GlassState.Poisoned : GlassState.Clean);
                drinkGlass.Flash = spiked ? 1 : 0;
            }
            Play(clink, spiked ? .15f : .3f);
        }

        void FinishDrink()
        {
            int seat = drinkSeat;
            var used = drinkGlass;
            bool clean = resultAt >= 0 && !drinkSpiked;
            ResetDrink();
            if (used != null && clean) SetState(used, GlassState.Empty);
            if (seat >= 0) SyncEmpties(survived[seat]);
            foreach (var g in glasses) { g.Lit = 0; g.Flash = 0; }
            StartPass(HomePosition, Travel.Returning);
            UpdateCaption();
        }

        void ResetDrink()
        {
            drinkGlass = null; drinkSeat = -1; resultAt = -1; cursor = -1; drinkSpiked = false;
            serviceShuffleAt = -1; serviceSwaps = 0; sipPending = sipIssued = false;
        }

        void ConfigureGlasses(int empties)
        {
            for (int i = 0; i < glasses.Count; i++)
            {
                var g = glasses[i];
                g.Slot = i; g.From = SlotX(i); g.MoveT = 1; g.PopAt = -1; g.Flash = g.Lit = 0;
                SetState(g, i >= ShotsPerTray - empties ? GlassState.Empty : GlassState.Full);
            }
        }

        void SyncEmpties(int empties)
        {
            int have = 0;
            foreach (var g in glasses) if (g.State == GlassState.Empty) have++;
            for (int i = glasses.Count - 1; i >= 0 && have < empties; i--)
                if (glasses[i].State != GlassState.Empty && glasses[i] != drinkGlass) { SetState(glasses[i], GlassState.Empty); have++; }
            for (int i = 0; i < glasses.Count && have > empties; i++)
                if (glasses[i].State == GlassState.Empty) { SetState(glasses[i], GlassState.Full); have--; }
            // A public poison result is transient: all unconsumed glasses return to the same ordinary art.
            foreach (var g in glasses) if (g != drinkGlass && g.State != GlassState.Empty) SetState(g, GlassState.Full);
            Relayout();
        }

        static void SetState(Glass g, GlassState state)
        {
            g.State = state; g.Model.SetState(state); g.T.gameObject.SetActive(true);
        }

        void Relayout()
        {
            var order = new List<Glass>(glasses);
            order.Sort((a, b) =>
            {
                int x = a.State == GlassState.Full ? 0 : 1, y = b.State == GlassState.Full ? 0 : 1;
                return x != y ? x - y : a.Slot - b.Slot;
            });
            for (int i = 0; i < order.Count; i++) if (order[i].Slot != i) Move(order[i], i, .02f, 0);
        }

        void Move(Glass g, int slot, float up, float outwards)
        {
            g.From = CurrentX(g); g.Slot = slot; g.MoveT = 0; g.ArcUp = up; g.ArcOut = outwards;
        }

        Vector3 FlatForward()
        {
            Vector3 fwd = cam ? cam.transform.forward : Vector3.forward;
            fwd.y = 0;
            return fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;
        }

        void Animate()
        {
            float now = Now, dt = Mathf.Min(Time.unscaledDeltaTime, .05f) * TimeScale;
            UpdateIntro(now);
            UpdateServiceShuffle(now);
            tray.rotation = Quaternion.LookRotation(FlatForward(), Vector3.up);
            if (travel != Travel.None)
            {
                float progress = Mathf.Clamp01((now - passAt) / PassTime);
                tray.position = DealerMotion.Path(passFrom, passTo, DealerMotion.TrayProgress(progress), passPlan);
                hand.SetPassPose(tray.position, passTo - passFrom, progress);
                if (progress >= 1) { travel = Travel.None; hand.Hide(); }
            }
            else hand.Hide();

            if (drinkSeat >= 0 && !Shuffling && travel != Travel.Serving && drinkGlass == null && now >= choosingAt)
            {
                if (now >= nextTick)
                {
                    var full = glasses.FindAll(g => g.State == GlassState.Full);
                    full.Sort((a, b) => a.Slot - b.Slot);
                    if (full.Count > 0)
                    {
                        int at = full.FindIndex(g => g.Slot == cursor);
                        cursor = full[(at + 1) % full.Count].Slot;
                    }
                    nextTick = now + tickInterval; tickInterval = Mathf.Min(.22f, tickInterval * 1.15f);
                    Play(clink, .08f);
                }
                if (now - choosingAt >= TickTime) Pick(true, choosingAt + TickTime);
            }
            if (drinkGlass != null && resultAt < 0 && sipPending && !sipIssued && now >= drinkAt + FlyTime)
            {
                sipIssued = true;
                if (Play(sip, .65f)) SipsPlayed++;
            }
            if (drinkGlass != null && resultAt >= 0 && now - resultAt > (drinkSpiked ? 1.55f : .7f + ReturnTime)) FinishDrink();
            foreach (var g in glasses) AnimateGlass(g, now, dt);
            caption.enabled = Serving || Returning || Drinking;
        }

        void AnimateGlass(Glass g, float now, float dt)
        {
            g.MoveT = Mathf.Min(1, g.MoveT + dt / (Shuffling ? ServiceSwapTime : SwapTime));
            float e = Mathf.SmoothStep(0, 1, g.MoveT), arc = Mathf.Sin(e * Mathf.PI);
            bool lit = drinkSeat >= 0 && drinkGlass == null && g.Slot == cursor;
            g.Lit = Mathf.MoveTowards(g.Lit, lit ? 1 : 0, dt * 12);
            float pop = g.PopAt < 0 ? 1 : EaseOutBack(Mathf.Clamp01((now - g.PopAt) / PopTime));
            var local = new Vector3(Mathf.Lerp(g.From, SlotX(g.Slot), e), BoardHeight + arc * g.ArcUp + g.Lit * .018f, -arc * g.ArcOut);
            Vector3 world = tray.TransformPoint(local);
            Quaternion rotation = tray.rotation;
            float scale = Mathf.Max(.001f, pop) * (1 + g.Lit * .12f);
            if (g == drinkGlass && cast != null && drinkSeat < cast.Length && cast[drinkSeat])
            {
                var victim = cast[drinkSeat];
                Vector3 toCamera = cam ? cam.transform.position - victim.Head : Vector3.back;
                toCamera.y = 0;
                toCamera = toCamera.sqrMagnitude > 1e-4f ? toCamera.normalized : Vector3.back;
                Vector3 mouth = victim.Head - Vector3.up * .2f + toCamera * .2f;
                float fly = Mathf.SmoothStep(0, 1, Mathf.Clamp01((now - drinkAt) / FlyTime));
                float tip = Mathf.SmoothStep(0, 1, Mathf.Clamp01((now - drinkAt - FlyTime * .65f) / .18f));
                if (resultAt >= 0 && !drinkSpiked)
                {
                    float back = Mathf.SmoothStep(0, 1, Mathf.Clamp01((now - resultAt - .7f) / ReturnTime));
                    fly *= 1 - back; tip *= 1 - back;
                }
                else if (resultAt >= 0)
                {
                    float slip = Mathf.Clamp01((now - resultAt - .9f) / .6f);
                    mouth += Vector3.down * slip * slip * .9f;
                    tip = Mathf.Lerp(tip, 2.2f, slip);
                }
                world = Vector3.Lerp(world, mouth, fly) + Vector3.up * Mathf.Sin(fly * Mathf.PI) * .12f;
                // A real glass tips toward the mouth, not sideways in the old sprite plane.
                rotation = Quaternion.AngleAxis(75 * tip, Vector3.Cross(Vector3.up, -toCamera)) * rotation;
                scale *= Mathf.Lerp(1, 1.15f, fly);
            }
            g.T.SetPositionAndRotation(world, rotation);
            g.T.localScale = Vector3.one * scale;
            g.Flash = Mathf.Max(0, g.Flash - dt * (g == drinkGlass ? .4f : 1.6f));
            var color = Color.Lerp(Color.white, new Color(.55f, 1, .35f, 1), g.Flash);
            if (g.State == GlassState.Empty && g != drinkGlass) color *= new Color(.8f, .8f, .8f, .75f);
            g.Model.SetTint(color);
        }

        float CurrentX(Glass g) => Mathf.Lerp(g.From, SlotX(g.Slot), Mathf.SmoothStep(0, 1, g.MoveT));
        static float SlotX(int slot) => (slot - (ShotsPerTray - 1) * .5f) * Spacing;
        static float EaseOutBack(float x)
        {
            const float c1 = 1.70158f, c3 = c1 + 1;
            float u = x - 1;
            return 1 + c3 * u * u * u + c1 * u * u;
        }

        void BuildAudio()
        {
            voice = gameObject.AddComponent<AudioSource>(); voice.playOnAwake = false; voice.spatialBlend = 0; voice.volume = .5f;
            const int rate = 44100;
            clink = Synth("shot_glass_clink", .16f, rate, (t, n) =>
                (Mathf.Sin(2 * Mathf.PI * 2480 * t) * .5f + Mathf.Sin(2 * Mathf.PI * 3720 * t) * .3f) * Mathf.Exp(-t * 38));
            var rng = new System.Random(66);
            drip = Synth("poison_drip", .3f, rate, (t, n) =>
            {
                float plink = Mathf.Sin(2 * Mathf.PI * Mathf.Lerp(1300, 420, t / .08f) * t) * (t < .08f ? Mathf.Exp(-t * 30) : 0);
                float hiss = ((float)rng.NextDouble() * 2 - 1) * .18f * Mathf.Clamp01((t - .05f) * 12) * Mathf.Exp(-(t - .05f) * 10);
                return plink * .7f + hiss;
            });
            var sipRandom = new System.Random(116);
            float air = 0;
            sip = Synth("shot_glass_sip", .18f, rate, (t, n) =>
            {
                air = Mathf.Lerp(air, (float)sipRandom.NextDouble() * 2 - 1, .08f);
                float envelope = Mathf.Sin(Mathf.Clamp01(t / .18f) * Mathf.PI);
                return (Mathf.Sin(2 * Mathf.PI * (180 * t - 125 * t * t)) * .16f + air * .035f)
                    * envelope * envelope;
            });
        }

        static AudioClip Synth(string name, float seconds, int rate, Func<float, int, float> f)
        {
            int n = (int)(seconds * rate); var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(f(i / (float)rate, i), -1, 1) * .8f;
            var clip = AudioClip.Create(name, n, 1, rate, false); clip.SetData(data, 0); return clip;
        }

        void SyncMute()
        {
            if (!voice) return;
            if (!sfx) sfx = FindAnyObjectByType<Sfx>();
            voice.mute = sfx && sfx.Muted;
            if (voice.mute && voice.isPlaying) voice.Stop();
        }

        bool Play(AudioClip clip, float volume)
        {
            if (!clip || !voice) return false;
            SyncMute();
            if (voice.mute) return false;
            voice.PlayOneShot(clip, Mathf.Clamp01(volume));
            return true;
        }

        void OnDisable() { if (showing) Hide(); }
        void OnDestroy()
        {
            if (boardMaterial) Destroy(boardMaterial);
            if (glassMaterial) Destroy(glassMaterial);
            if (glassEdgeMaterial) Destroy(glassEdgeMaterial);
            if (liquidMaterial) Destroy(liquidMaterial);
            if (liquidSurfaceMaterial) Destroy(liquidSurfaceMaterial);
            if (clink) Destroy(clink);
            if (drip) Destroy(drip);
            if (sip) Destroy(sip);
        }
    }
}
