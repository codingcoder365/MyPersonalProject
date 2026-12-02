using System;
using System.Collections.Generic;
using LiarsDen.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LiarsDen.Presentation
{
    /// <summary>
    /// "Learn from the Devil": an optional guided round of Liar's Deck, hosted by a shadowy House. It starts only
    /// from the menu, and Skip is always on screen. Core is untouched. The three opponents sit as engine "humans"
    /// that this script plays. Only their hands, the starter and survival during the lesson are arranged, through
    /// public <see cref="Game"/> fields. On release every opponent goes back to its real bot profile, and each
    /// live chamber is redrawn from its true odds. Pauses push the engine's scheduled wait back, so nothing
    /// happens while the Devil is talking.
    /// </summary>
    [DefaultExecutionOrder(-20)] // before TableController.Update, so a rigged deal is rendered on its first frame
    public sealed class DevilTutorial : MonoBehaviour
    {
        public enum Pointer { None, TableCard, Hand, Claim, Liar }

        sealed class Beat
        {
            public string Id, Text, Face = "smug", Next = "Next  ›", Alt;
            public bool Gate, Final;
            public Pointer Point;
            public Action OnNext, OnAlt;
        }

        static readonly Card K = Card.King, Q = Card.Queen, A = Card.Ace, J = Card.Joker;

        // Both rounds deal the whole 20-card deck: 6 Kings, 6 Queens, 6 Aces, 2 Jokers.
        static readonly Card[][] RoundOne =
        {
            new[] { K, Q, J, A, K }, // you: two Kings and a Joker are true, the Queen and the Ace are lies
            new[] { Q, Q, A, A, K },
            new[] { Q, A, Q, K, A },
            new[] { J, K, A, K, Q },
        };
        static readonly Card[][] RoundTwo =
        {
            new[] { Q, K, Q, J, Q }, // you: four of the eight cards that pass as Queens
            new[] { K, Q, A, K, A },
            new[] { A, K, Q, A, K },
            new[] { K, A, J, A, Q }, // Tony bluffs with the King and both Aces
        };
        static readonly string[] ShortNames = { "You", "Lou", "Vex", "Tony" };

        /// <summary>The game the tutorial belongs to (the controller's live game).</summary>
        public Func<Game> CurrentGame;
        /// <summary>World point of the table-card read-out, for the pointer.</summary>
        public Func<Vector3> TableCardPoint;
        public Action Click, BackToMenu;

        public bool Active => game != null;
        /// <summary>True while the three opponents are still played by the script.</summary>
        public bool Scripted => game != null && scripted;
        /// <summary>True while a beat waits for Next (the engine is paused).</summary>
        public bool Gated => game != null && beat != null && beat.Gate;
        public bool Typing => beat != null && typed < beat.Text.Length;
        public string BeatId => game != null ? beat?.Id : null;
        public string BeatText => beat?.Text;
        public int Round => round;
        public Pointer PointingAt => game != null && beat != null ? point : Pointer.None;

        Game game;
        Beat beat;
        Pointer point;
        bool scripted, tonyPlayed, countShown, revealTwoSeen, finaleShown, moonshine;
        int round, seenSceneId = -1;
        PullStage seenStage;
        LastPlay seenPlay;
        DeckState roundTwoDeck;
        long lastNow, puppetDue;
        float typed, shown, lightPulse, nextBlink, blinkUntil;
        string face = "smug";
        readonly List<KeyValuePair<float, Action>> later = new List<KeyValuePair<float, Action>>();
        readonly List<string> claims = new List<string>();
        readonly System.Random flavor = new System.Random(666);

        const float PanelTop = -8f;
        RectTransform root, panel, pointer, blocker;
        CanvasGroup group;
        Image devil, eyeL, eyeR, backGlow, arrow;
        Text body;
        Button nextButton, altButton, skipButton;

        static long NowMs() => (long)(Time.realtimeSinceStartupAsDouble * 1000.0);

        // ---------- UI ----------

        public void Build(RectTransform canvasRoot)
        {
            root = Ui.Rect("Devil Tutorial", canvasRoot).Fill();
            group = root.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = group.interactable = false;

            // Gated beats dim and block the hand/button bar only; the HUD's Leave button stays clickable.
            var block = Ui.Panel(root, "Input Blocker", new Color(0.02f, 0.005f, 0.01f, 0.22f), false);
            block.raycastTarget = true;
            blocker = block.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(4000, 200));
            blocker.gameObject.SetActive(false);

            arrow = Ui.Panel(root, "Pointer", PlaceholderArt.Brass, false);
            arrow.sprite = Triangle();
            pointer = arrow.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(46, 36));
            var arrowEdge = arrow.gameObject.AddComponent<Shadow>();
            arrowEdge.effectColor = new Color(0, 0, 0, 0.7f);
            arrowEdge.effectDistance = new Vector2(2, -3);
            pointer.gameObject.SetActive(false);

            var bg = Ui.Panel(root, "Panel", new Color(0.04f, 0.014f, 0.022f, 0.95f));
            bg.raycastTarget = true;
            // Top 8, height 178: the panel ends above the seat tags that float over the back-row heads.
            panel = bg.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, PanelTop), new Vector2(1140, 178));
            var edge = bg.gameObject.AddComponent<Outline>();
            edge.effectColor = new Color(PlaceholderArt.HellRed.r, PlaceholderArt.HellRed.g, PlaceholderArt.HellRed.b, 0.55f);
            edge.effectDistance = new Vector2(2, -2);
            var drop = bg.gameObject.AddComponent<Shadow>();
            drop.effectColor = new Color(0, 0, 0, 0.6f);
            drop.effectDistance = new Vector2(10, -12);

            // The House, half in shadow, in a porthole on the left.
            var port = Ui.Rect("Porthole", panel).Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(10, 0), new Vector2(210, 176));
            port.gameObject.AddComponent<RectMask2D>();
            backGlow = Ui.Panel(port, "Glow", PlaceholderArt.HellRed, false);
            backGlow.sprite = Glow();
            backGlow.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 26), new Vector2(250, 230));
            devil = Ui.Panel(port, "House", Color.white, false);
            devil.preserveAspect = true;
            devil.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, 6), new Vector2(290, 290));
            eyeL = Eye("EyeL", new Vector2(-17.6f, -85f));
            eyeR = Eye("EyeR", new Vector2(19.3f, -85f));
            var smoke = Ui.Panel(port, "Smoke", new Color(0.04f, 0.014f, 0.022f, 1f), false);
            smoke.sprite = Fade();
            smoke.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(220, 74));

            var title = Ui.Label(panel, "Name", "THE HOUSE", 24, PlaceholderArt.Brass, TextAnchor.UpperLeft);
            title.font = Ui.DisplayFont;
            title.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(238, -16), new Vector2(640, 34));
            body = Ui.Label(panel, "Text", "", 24, PlaceholderArt.Bone, TextAnchor.UpperLeft);
            body.lineSpacing = 0.98f;
            body.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(238, -54), new Vector2(650, 124));

            nextButton = Ui.Button(panel, "Next", "Next  ›", PlaceholderArt.Brass, PlaceholderArt.Ink, Next, 23);
            ((RectTransform)nextButton.transform).Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-22, 26), new Vector2(200, 56));
            altButton = Ui.Button(panel, "Alt", "", new Color(1, 1, 1, 0.09f), PlaceholderArt.Bone, Alt, 19);
            ((RectTransform)altButton.transform).Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-22, -40), new Vector2(200, 40));
            skipButton = Ui.Button(panel, "Skip", "Skip lesson", new Color(1, 1, 1, 0.07f), new Color(1f, 0.95f, 0.86f, 0.8f), Skip, 17);
            ((RectTransform)skipButton.transform).Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-22, -40), new Vector2(200, 36));
            SetFace("smug");
        }

        Image Eye(string name, Vector2 at)
        {
            var eye = Ui.Panel(devil.transform, name, new Color(1f, 0.62f, 0.25f, 0.5f), false);
            eye.sprite = Glow();
            eye.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), at, new Vector2(26, 22));
            return eye;
        }

        static Sprite glow, fade, triangle;

        static Sprite Glow()
        {
            if (glow) return glow;
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float r = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(s / 2f, s / 2f)) / (s / 2f);
                    float a = Mathf.Clamp01(1f - r);
                    tex.SetPixel(x, y, new Color(1, 1, 1, a * a));
                }
            tex.Apply();
            glow = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
            return glow;
        }

        static Sprite Fade()
        {
            if (fade) return fade;
            var tex = new Texture2D(2, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 32; y++)
            {
                float a = Mathf.SmoothStep(1f, 0f, y / 31f);
                tex.SetPixel(0, y, new Color(1, 1, 1, a));
                tex.SetPixel(1, y, new Color(1, 1, 1, a));
            }
            tex.Apply();
            fade = Sprite.Create(tex, new Rect(0, 0, 2, 32), new Vector2(0.5f, 0.5f), 100f);
            return fade;
        }

        /// <summary>A downward triangle; the tip is the bottom edge, matching the pointer's pivot.</summary>
        static Sprite Triangle()
        {
            if (triangle) return triangle;
            const int w = 48, h = 36;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float half = (y + 0.5f) / h * (w / 2f);
                    float d = half - Mathf.Abs(x + 0.5f - w / 2f);
                    tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(d + 0.5f)));
                }
            tex.Apply();
            triangle = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0f), 100f);
            return triangle;
        }

        // ---------- lifecycle ----------

        /// <summary>Take over a freshly created four-human Deck game (You + Lou, Vex, Tony as puppets).</summary>
        public void Begin(Game g)
        {
            if (g == null || g.Mode != GameMode.Deck || g.Players.Length < 4) { Finish(); return; }
            game = g;
            scripted = true;
            round = 0;
            tonyPlayed = countShown = revealTwoSeen = finaleShown = false;
            seenSceneId = -1;
            seenPlay = null;
            roundTwoDeck = null;
            puppetDue = 0;
            later.Clear();
            claims.Clear();
            lastNow = NowMs();
            moonshine = PunishmentSettings.Style == PunishmentStyle.Moonshine;
            if (g.Wait != null) g.Wait.Starter = 0;
            for (int seat = 1; seat < 4; seat++)
            {
                var bot = Content.Bots[(seat - 1) % Content.Bots.Length];
                var p = g.Players[seat];
                p.Lines = bot.Lines;
                p.Bluff = bot.Bluff;
                p.Suspicion = bot.Suspicion;
            }
            ShowIntro();
        }

        /// <summary>The player's card selection changed (wired from Controls).</summary>
        public void OnSelection(int count)
        {
            if (beat == null || game == null) return;
            if (point == Pointer.Hand && count > 0 && (beat.Id == "move" || beat.Id == "lead")) point = Pointer.Claim;
            else if (point == Pointer.Claim && count == 0) point = Pointer.Hand;
        }

        public void Next()
        {
            if (beat == null || game == null) return;
            Click?.Invoke();
            if (Typing) { typed = beat.Text.Length; return; }
            if (!beat.Gate) return;
            beat.Gate = false;
            var then = beat.OnNext;
            RefreshButtons();
            then?.Invoke();
        }

        void Alt()
        {
            if (beat == null || game == null) return;
            Click?.Invoke();
            beat.OnAlt?.Invoke();
        }

        /// <summary>Hand the table to the real bots and keep playing.</summary>
        public void Skip()
        {
            if (game == null) return;
            Click?.Invoke();
            ReleasePuppets();
            Finish();
        }

        void Finish()
        {
            game = null;
            beat = null;
            scripted = false;
            point = Pointer.None;
            later.Clear();
            if (blocker) blocker.gameObject.SetActive(false);
        }

        void ReleasePuppets()
        {
            if (game == null || !scripted) return;
            scripted = false;
            long now = NowMs();
            for (int seat = 1; seat < game.Players.Length; seat++)
            {
                var p = game.Players[seat];
                if (!p.Human) continue;
                GameEngine.Botify(game, seat, now);
                // Botify renames to "Name 🤖" and borrows Bots[pid % 3]; these seats were always those bots.
                var bot = Content.Bots[(seat - 1) % Content.Bots.Length];
                p.Name = bot.Name;
                p.Lines = bot.Lines;
                p.Bluff = bot.Bluff;
                p.Suspicion = bot.Suspicion;
            }
            // Lesson-time survival moved some loaded chambers. Redraw every live one from its true odds:
            // after surviving Shots pulls, the bullet is equally likely to be in any chamber still to come.
            foreach (var p in game.Players)
                if (p.Alive && p.Gun.Shots < 6) p.Gun.Bullet = p.Gun.Shots + game.Rng.Next(6 - p.Gun.Shots);
            game.Version++;
        }

        // ---------- every frame ----------

        void Update()
        {
            if (game != null && (CurrentGame == null || CurrentGame() != game)) Finish();
            if (game != null)
            {
                long now = NowMs();
                long dt = Math.Max(0L, now - lastNow);
                lastNow = now;
                if (Gated)
                {
                    if (game.Wait != null) game.Wait.At += dt;
                    if (puppetDue > 0) puppetDue += dt;
                }
                RunLater();
                if (game != null && scripted && !game.Over)
                {
                    KeepLessonAlive();
                    DealIfDue(now);
                    Observe();
                    PlayPuppet(now);
                }
            }
            Animate(game != null);
        }

        void RunLater()
        {
            if (later.Count == 0) return;
            float t = Time.unscaledTime;
            var due = later.FindAll(x => x.Key <= t);
            if (due.Count == 0) return;
            later.RemoveAll(x => x.Key <= t);
            foreach (var d in due) if (game != null && scripted) d.Value();
        }

        void After(float seconds, Action a) => later.Add(new KeyValuePair<float, Action>(Time.unscaledTime + seconds, a));

        void KeepLessonAlive()
        {
            foreach (var pull in game.Pulls)
            {
                var gun = game.Players[pull.Pid].Gun;
                if (gun.Shots < 5) gun.Bullet = 5; // PullDead is Shots == Bullet
            }
        }

        static bool IsRoundStart(Game g) =>
            g.Wait != null && (g.Wait.Kind == WaitKind.Round || (g.Wait.Kind == WaitKind.Pulls && g.Pulls.Count == 0));

        void DealIfDue(long now)
        {
            if (Gated || round >= 2 || !IsRoundStart(game)) return;
            // A 50 ms lead guarantees this tick happens before TableController's in the same frame.
            if (now + 50 < game.Wait.At) return;
            var before = game.Deck;
            GameEngine.Tick(game, Math.Max(now, game.Wait.At));
            if (game.Over || game.Deck == null || ReferenceEquals(game.Deck, before)) return;
            round++;
            var hands = round == 1 ? RoundOne : RoundTwo;
            for (int i = 0; i < 4; i++) game.Players[i].Hand = new List<Card>(hands[i]);
            game.Deck.Table = round == 1 ? Card.King : Card.Queen;
            game.Message = $"New round. Everything played is supposedly {Names.DeckPlural(game.Deck.Table)}.";
            game.Version++;
            seenPlay = null;
            claims.Clear();
            puppetDue = 0;
            if (round == 1) ShowRoundOne();
            else { roundTwoDeck = game.Deck; ShowRoundTwo(); }
        }

        void Observe()
        {
            var last = game.Deck?.Last;
            if (last != null && !ReferenceEquals(last, seenPlay))
            {
                seenPlay = last;
                OnPlay(last);
            }
            var s = game.Scene;
            if (s != null && (s.Id != seenSceneId || s.Stage != seenStage))
            {
                seenSceneId = s.Id;
                seenStage = s.Stage;
                if (s.Kind == SceneKind.DeckReveal) OnReveal(s);
                else if (s.Kind == SceneKind.Pull) OnPull(s);
            }
            if (round == 2 && tonyPlayed && !countShown && game.Phase == Phase.Turn && game.Turn == 0)
            {
                countShown = true;
                ShowCount();
            }
            if (round == 2 && revealTwoSeen && !finaleShown && game.Scene == null &&
                (IsRoundStart(game) || !ReferenceEquals(game.Deck, roundTwoDeck)))
                ShowFinale();
        }

        void PlayPuppet(long now)
        {
            bool puppetTurn = game.Phase == Phase.Turn && game.Turn > 0 && game.Players[game.Turn].Human && game.Players[game.Turn].Alive;
            if (!puppetTurn) { puppetDue = 0; return; }
            if (Gated) return;
            if (puppetDue == 0) { puppetDue = now + (round <= 1 ? 1700 : 1300); return; }
            if (now < puppetDue) return;
            puppetDue = 0;
            int seat = game.Turn;
            var a = PuppetMove(seat);
            string err = GameEngine.Act(game, seat, a, now);
            if (err != null)
            {
                a = game.Deck.Last != null && game.Deck.Last.Pid != seat ? GameAction.Liar() : GameAction.Play(0);
                err = GameEngine.Act(game, seat, a, now);
            }
            if (err != null) return;
            if (round == 2 && seat == 3 && a.Type == ActionType.Play) tonyPlayed = true;
            var bot = Content.Bots[(seat - 1) % Content.Bots.Length];
            var bubble = game.Bubbles[seat];
            if (bubble != null)
                game.Bubbles[seat] = new Bubble
                {
                    Text = a.Type == ActionType.Liar ? Pick(bot.Lines.Call) : bubble.Text + " " + Pick(bot.Lines.Play),
                    N = bubble.N,
                };
        }

        GameAction PuppetMove(int seat)
        {
            var d = game.Deck;
            var hand = game.Players[seat].Hand;
            bool canCall = d.Last != null && d.Last.Pid != seat;
            if (hand.Count == 0) return GameAction.Liar();
            if (round <= 1) return canCall ? GameAction.Liar() : Pick(seat, true, 1);
            if (seat == 3 && !tonyPlayed) return Pick(seat, false, 3);
            if (tonyPlayed && canCall) return GameAction.Liar(); // you answered Tony with cards; Lou isn't buying it
            return Pick(seat, true, 1);
        }

        GameAction Pick(int seat, bool truth, int n)
        {
            var hand = game.Players[seat].Hand;
            var idx = new List<int>();
            for (int i = 0; i < hand.Count && idx.Count < n; i++)
                if (IsTruth(hand[i]) == truth) idx.Add(i);
            for (int i = 0; i < hand.Count && idx.Count < n; i++)
                if (!idx.Contains(i)) idx.Add(i);
            return GameAction.Play(idx.ToArray());
        }

        bool IsTruth(Card c) => c == game.Deck.Table || c.IsJoker;

        string Pick(string[] lines) => lines == null || lines.Length == 0 ? "" : lines[flavor.Next(lines.Length)];

        // ---------- the script ----------

        string PayPhrase => moonshine ? "drink one of the six shots on your tray. I spiked one of them" : "take a turn with my revolver";
        string Pays(int seat) => seat == 0
            ? (moonshine ? "You drink." : "You pull the trigger.")
            : ShortNames[seat] + (moonshine ? " drinks." : " pulls the trigger.");

        void Show(Beat b)
        {
            // A beat that only extends the previous text keeps its typewriter position.
            typed = beat != null && b.Text.StartsWith(beat.Text, StringComparison.Ordinal) ? beat.Text.Length : 0f;
            beat = b;
            point = b.Point;
            lightPulse = 1f;
            SetFace(b.Face);
            RefreshButtons();
        }

        void ShowIntro()
        {
            Show(new Beat
            {
                Id = "intro", Face = "smug", Gate = true,
                Text = "Well, well. Fresh meat. I'm the House, and this is my Racket. Sit down. I'll teach you the only game in town: lying.",
                OnNext = () => Show(new Beat
                {
                    Id = "stakes", Face = "angle", Gate = true, Next = "Deal me in  ›",
                    Text = $"Four seats. Last one standing wins. Lose a bluff and you {PayPhrase}. Nobody dies during the lesson. House rule.",
                }),
            });
        }

        void ShowRoundOne()
        {
            Show(new Beat
            {
                Id = "table", Face = "smug", Gate = true, Point = Pointer.TableCard,
                Text = "Every round I name a table card. Tonight it's KINGS. Every card anyone plays is supposedly a King. Supposedly.",
                OnNext = () => Show(new Beat
                {
                    Id = "hand", Face = "angle", Gate = true, Point = Pointer.Hand,
                    Text = "Your hand. Two Kings and a Joker. Jokers are wild, so they always count. That Queen and that Ace? Lies, if you play them.",
                    OnNext = () => Show(new Beat
                    {
                        Id = "move", Face = "smug", Point = Pointer.Hand,
                        Text = "Your turn. Tap 1 to 3 cards, then hit Claim. Play the two Kings for an honest start... or lie. I won't tell.",
                    }),
                }),
            });
        }

        void ShowRoundTwo()
        {
            Show(new Beat
            {
                Id = "round2", Face = "smug", Gate = true, Point = Pointer.TableCard,
                Text = "New round, fresh hands, new table card: QUEENS. Watch what my friends claim, and keep count.",
                OnNext = () =>
                {
                    if (game.Turn == 0)
                        Show(new Beat
                        {
                            Id = "lead", Face = "angle", Point = Pointer.Hand,
                            Text = "You lead this round. Play 1 to 3 cards. Nobody can call LIAR until somebody has played.",
                        });
                    else ShowWatch();
                },
            });
        }

        void ShowWatch()
        {
            string said = string.Join(" ", claims.ToArray());
            Show(new Beat { Id = "watch", Face = "angle", Text = claims.Count == 0 ? "Watch closely." : said + " Keep count." });
        }

        void OnPlay(LastPlay last)
        {
            int n = last.Cards.Count;
            string what = n == 1 ? Names.DeckSingular(game.Deck.Table) : Names.DeckPlural(game.Deck.Table);
            if (round == 1)
            {
                if (last.Pid != 0) return;
                bool honest = last.Cards.TrueForAll(IsTruth);
                Show(new Beat
                {
                    Id = "played", Face = honest ? "angle" : "shocked",
                    Text = honest
                        ? "Honest. How dull. Now the table decides whether to believe you. Lou looks unconvinced..."
                        : "A lie on your very first hand. I'm touched. Now the table decides whether to believe you.",
                });
                return;
            }
            if (last.Pid == 0 && tonyPlayed)
            {
                Show(new Beat
                {
                    Id = "answered", Face = "shocked",
                    Text = "Bold. You answered Tony with cards instead of calling him. Lou isn't buying it...",
                });
                return;
            }
            claims.Add(last.Pid == 0 ? $"You claim {n} {what}." : $"{ShortNames[last.Pid]} claims {(last.Pid == 3 ? NumberWord(n) : n.ToString())} {what}.");
            ShowWatch();
        }

        static string NumberWord(int n) => n == 3 ? "THREE" : n == 2 ? "TWO" : n.ToString();

        void ShowCount()
        {
            const int mine = 4; // dealt three Queens and a Joker
            int others = game.Deck.Claims[1] + game.Deck.Claims[2];
            int tony = game.Deck.Claims[3];
            int total = mine + others + tony;
            Show(new Beat
            {
                Id = "count", Face = "smug", Gate = true,
                Text = $"Count with me. Eight cards pass as Queens: six Queens, two Jokers. You were dealt {mine}. Lou and Vex claimed {others}. " +
                       $"Tony claims {tony}. That's {total}. {(total > 8 ? "Impossible." : "Possible. Barely.")}",
                OnNext = () => Show(new Beat
                {
                    Id = "call", Face = "smug", Point = Pointer.Liar,
                    Text = "So don't let the pig walk. Hit LIAR!",
                }),
            });
        }

        void OnReveal(Scene s)
        {
            if (round == 2) revealTwoSeen = true;
            if (s.Lied && s.Accused > 0 && s.Accused < 4 && game.Players[s.Accused].Human)
            {
                var bot = Content.Bots[(s.Accused - 1) % Content.Bots.Length];
                game.Bubbles[s.Accused] = new Bubble { Text = Pick(bot.Lines.Caught), N = ++game.BubbleCounter };
                game.Version++;
            }
            string text, f;
            if (round == 1 && s.Accused == 0)
            {
                f = s.Lied ? "smug" : "shocked";
                text = s.Lied
                    ? "Lou called LIAR, so your cards flip. One card that isn't a King or a Joker makes the whole claim a lie. Caught. " + Pays(0)
                    : "Lou called LIAR, so your cards flip. All Kings or Jokers: you told the truth. Lou called it wrong. " + Pays(1);
            }
            else if (round == 2 && s.Accused == 3 && s.Caller == 0)
            {
                f = "smug";
                text = "Three cards, zero Queens. The count never lies, even when everybody else does. " + Pays(3);
            }
            else if (round == 2 && s.Accused == 0)
            {
                f = s.Lied ? "smug" : "worried";
                text = s.Lied
                    ? "You let Tony walk, then got caught yourself. Count first, lie second. " + Pays(0)
                    : "You let Tony walk, and Lou called you instead. Honest again, so Lou called it wrong. " + Pays(1) + " Next time, count.";
            }
            else
            {
                f = "angle";
                string accused = ShortNames[Mathf.Clamp(s.Accused, 0, 3)], caller = ShortNames[Mathf.Clamp(s.Caller, 0, 3)];
                text = s.Lied
                    ? $"{caller} called LIAR and {accused} was lying. " + Pays(s.Accused)
                    : $"{caller} called LIAR, but {accused} told the truth. " + Pays(s.Caller);
            }
            After(1.1f, () => Show(new Beat { Id = "reveal", Face = f, Gate = true, Text = text }));
        }

        void OnPull(Scene s)
        {
            if (s.Stage == PullStage.Spin)
            {
                if (round == 1)
                    After(0.6f, () => Show(new Beat
                    {
                        Id = "pull", Face = "angle", Gate = true,
                        Text = moonshine
                            ? "The loser drinks a shot from their tray. I spiked one of the six and shuffled them, so nobody knows which. Survive, and that glass is gone: 1 in 5, then 1 in 4."
                            : "The loser pulls. One chamber in six is loaded, and every empty click brings the bullet closer: 1 in 5, then 1 in 4. Hover or tap a name to check its risk; higher risks stay visible.",
                    }));
                else
                    Show(new Beat { Id = "sweat", Face = "smug", Text = s.Pid == 0 ? "Your turn to sweat." : ShortNames[Mathf.Clamp(s.Pid, 0, 3)] + "'s turn to sweat." });
            }
            else
            {
                Show(new Beat
                {
                    Id = "survived", Face = round == 1 ? "smug" : "angle",
                    Text = round == 1 ? "Still breathing. For now." : "Lucky. The House can wait.",
                });
            }
        }

        void ShowFinale()
        {
            finaleShown = true;
            Show(new Beat
            {
                Id = "finale", Face = "smug", Gate = true, Final = true, Next = "One more thing  ›",
                Text = "That's the whole racket: bluff, count, call. Out of cards? Then you must call LIAR on whoever played last. " +
                       "From here on the odds are real, and my friends play for keeps.",
                OnNext = () => Show(new Beat
                {
                    Id = "poker", Face = "angle", Gate = true, Final = true, Next = "Keep playing  ›", Alt = "Back to menu",
                    Text = moonshine
                        ? "Liar's Poker: Texas Hold'em over eight shots. Every call, I spike one more. Fold or lose the showdown and you drink one. Win and you drink nothing."
                        : "Liar's Poker: Texas Hold'em with bullets for chips. Each call loads another round. Fold or lose the showdown and you pull with all of them. Win and you pull nothing.",
                    OnNext = () => { ReleasePuppets(); Finish(); },
                    OnAlt = () => { Finish(); BackToMenu?.Invoke(); },
                }),
            });
        }

        // ---------- presentation ----------

        void SetFace(string expression)
        {
            face = expression;
            if (devil) devil.sprite = DirectionalCharacterArt.Frame("Devil", 0, expression);
        }

        void RefreshButtons()
        {
            if (!nextButton) return;
            bool gate = beat != null && beat.Gate;
            Ui.SetButton(nextButton, beat?.Next, gate, gate);
            bool alt = gate && beat.Alt != null;
            Ui.SetButton(altButton, beat?.Alt, alt, alt);
            skipButton.gameObject.SetActive(beat != null && !beat.Final);
            ((RectTransform)skipButton.transform).anchoredPosition = new Vector2(-22, gate ? -40 : 0);
        }

        void Animate(bool on)
        {
            if (!root) return;
            float dt = Time.unscaledDeltaTime;
            shown = Mathf.MoveTowards(shown, on ? 1f : 0f, dt / 0.35f);
            group.alpha = shown;
            group.blocksRaycasts = group.interactable = on && shown > 0.5f;
            float ease = 1f - (1f - shown) * (1f - shown);
            panel.anchoredPosition = new Vector2(0, PanelTop + (1f - ease) * 140f);
            blocker.gameObject.SetActive(on && Gated);
            if (!on || beat == null)
            {
                pointer.gameObject.SetActive(false);
                return;
            }

            // Typewriter. The unrevealed rest stays in place (transparent) so lines never re-wrap.
            string full = beat.Text;
            if (typed < full.Length) typed = Mathf.Min(full.Length, typed + dt * 85f);
            int n = Mathf.Clamp((int)typed, 0, full.Length);
            body.text = n >= full.Length ? full : full.Substring(0, n) + "<color=#00000000>" + full.Substring(n) + "</color>";

            // Half in shadow: a flickering, low warm light that flares on each new beat.
            float t = Time.unscaledTime;
            lightPulse = Mathf.MoveTowards(lightPulse, 0f, dt * 1.4f);
            float flicker = (Mathf.PerlinNoise(t * 2.3f, 0.37f) - 0.5f) * 0.12f;
            float light = 0.45f + flicker + 0.28f * lightPulse;
            devil.color = new Color(light, light * 0.8f, light * 0.86f, 1f);
            backGlow.color = new Color(PlaceholderArt.HellRed.r, PlaceholderArt.HellRed.g, PlaceholderArt.HellRed.b, 0.26f + 0.07f * Mathf.Sin(t * 1.7f) + 0.15f * lightPulse);
            devil.rectTransform.localScale = Vector3.one * (1f + 0.035f * lightPulse);
            bool canBlink = face == "smug" || face == "angle";
            if (t >= nextBlink)
            {
                nextBlink = t + UnityEngine.Random.Range(2.5f, 4.5f);
                if (canBlink) blinkUntil = t + 0.13f;
            }
            bool blinking = canBlink && t < blinkUntil;
            var frame = DirectionalCharacterArt.Frame("Devil", 0, blinking ? "blink" : face);
            if (frame && devil.sprite != frame) devil.sprite = frame;
            float eye = blinking ? 0f : 0.42f + 0.18f * (1f - lightPulse) + flicker;
            eyeL.color = eyeR.color = new Color(1f, 0.62f, 0.25f, Mathf.Clamp01(eye));

            // Pointer.
            Vector2 target = Vector2.zero;
            bool up = false, visible = true;
            float bottom = -root.rect.height / 2f;
            switch (point)
            {
                case Pointer.TableCard:
                    var cam = Camera.main;
                    visible = false;
                    if (cam && TableCardPoint != null)
                    {
                        var sp = cam.WorldToScreenPoint(TableCardPoint());
                        if (sp.z > 0f && RectTransformUtility.ScreenPointToLocalPointInRectangle(root, sp, null, out var local))
                        {
                            target = local + new Vector2(0, 80); // just above the "TABLE CARD" title
                            visible = true;
                        }
                    }
                    break;
                case Pointer.Hand: target = new Vector2(-480, bottom + 180); break;
                case Pointer.Claim: target = new Vector2(155, bottom + 56); up = true; break;
                case Pointer.Liar: target = new Vector2(395, bottom + 56); up = true; break;
                default: visible = false; break;
            }
            pointer.gameObject.SetActive(visible);
            if (!visible) return;
            float bob = 5f + 6f * Mathf.Sin(t * 6f);
            pointer.anchoredPosition = target + new Vector2(0, up ? -bob : bob);
            pointer.localEulerAngles = new Vector3(0, 0, up ? 180f : 0f);
        }
    }
}
