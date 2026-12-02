using System;
using System.Collections;
using System.Linq;
using LiarsDen.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LiarsDen.Presentation.Tests
{
    public sealed class MusicReactionPlayModeTests
    {
        GameObject host;
        AdaptiveMusic music;
        AudioSource[] decks;
        int priorJukebox;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            priorJukebox = PlayerPrefs.GetInt("racket.jukebox", 1);
            PlayerPrefs.SetInt("racket.jukebox", 1);
            host = new GameObject("Public music reaction test");
            music = host.AddComponent<AdaptiveMusic>();
            yield return Until(() => music.IsReady, 12, "Generated music assets load");
            Assert.That(music.UsesGeneratedScore, Is.True);
            var table = Resources.Load<AudioClip>("Audio/Music/Suno/Racket_AfterHours");
            var tense = Resources.Load<AudioClip>("Audio/Music/Suno/Racket_HeldBreath");
            yield return Until(() => table && tense && table.loadState == AudioDataLoadState.Loaded
                && tense.loadState == AudioDataLoadState.Loaded, 12, "Both arrangements are decoded before transition-timing assertions");
            decks = host.GetComponents<AudioSource>().Where(source => source.loop).ToArray();
            Assert.That(decks.Length, Is.EqualTo(2));
            yield return Settled("Racket_CheapSuits", 6);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (host) UnityEngine.Object.Destroy(host);
            PlayerPrefs.SetInt("racket.jukebox", priorJukebox);
            yield return null;
        }

        [UnityTest]
        public IEnumerator AccusationStartsTheTenseRecordingPromptly_AndRepeatedScenesKeepItsPhrase()
        {
            var view = View(); music.Apply(view);
            yield return Settled("Racket_AfterHours", 6);
            view.Phase = Phase.Busy; view.Fx = new FxEvent { Kind = FxKind.Call, N = 1 };
            music.Apply(view);
            Assert.That(music.RequestedTheme, Is.EqualTo(MusicTheme.HeldBreath));
            yield return Settled("Racket_HeldBreath", 1.5f);
            var tense = decks.Single(source => source.isPlaying);
            Assert.That(tense.clip, Is.SameAs(Resources.Load<AudioClip>("Audio/Music/Suno/Racket_HeldBreath")));
            Assert.That(tense.volume, Is.GreaterThan(.12f), "The new arrangement should be audible before the held breath.");
            int phraseAt = tense.timeSamples;
            view.Scene = new LiarsDen.Core.Scene { Id = 1, Kind = SceneKind.DeckReveal };
            double until = Time.realtimeSinceStartupAsDouble + .3;
            do { music.Apply(view); yield return null; } while (Time.realtimeSinceStartupAsDouble < until);
            Assert.That(tense.timeSamples, Is.GreaterThan(phraseAt), "Repeated reveal snapshots must not restart the first note.");
            Assert.That(music.IsTransitioning, Is.False);
            view.Scene = new LiarsDen.Core.Scene { Id = 2, Kind = SceneKind.Pull, Stage = PullStage.Spin };
            music.Apply(view);
            float spinBed = Mathf.Lerp(.38f, .32f, music.Tension) * .50f;
            yield return Until(() => Mathf.Abs(decks.Sum(source => source.volume) - spinBed) < .006f, 1,
                "The public spin reaches its bounded 50% bed");
            Assert.That(decks.Sum(source => source.volume), Is.EqualTo(spinBed).Within(.006f),
                "The sparse recording remains present under suspense.");
            Assert.That(music.CurrentTheme, Is.EqualTo("Racket_HeldBreath"));
            Assert.That(tense.isPlaying, Is.True);
            Assert.That(tense.timeSamples, Is.GreaterThan(phraseAt));
        }

        [UnityTest]
        public IEnumerator RevealDuringMenuFadeRetargetsPromptlyWithoutAddingOrDoublingSources()
        {
            var view = View(); music.Apply(view);
            yield return Until(() => music.IsTransitioning, 2, "The menu-to-table fade begins");
            view.Scene = new LiarsDen.Core.Scene { Id = 1, Kind = SceneKind.DeckReveal };
            music.Apply(view);
            double deadline = Time.realtimeSinceStartupAsDouble + 1.6;
            do
            {
                Assert.That(decks.Sum(source => source.volume), Is.LessThanOrEqualTo(.3801f));
                Assert.That(host.GetComponents<AudioSource>().Count(source => source.loop), Is.EqualTo(2));
                yield return null;
            }
            while ((music.CurrentTheme != "Racket_HeldBreath" || music.IsTransitioning)
                && Time.realtimeSinceStartupAsDouble < deadline);
            Assert.That(music.CurrentTheme, Is.EqualTo("Racket_HeldBreath"));
            Assert.That(music.IsTransitioning, Is.False);
            Assert.That(decks.Count(source => source.isPlaying), Is.EqualTo(1));
            music.Apply(null);
            yield return Settled("Racket_CheapSuits", 1.5f);
        }

        [UnityTest]
        public IEnumerator SustainedRiskLetsThePreviousOverlapFinish_ThenRisesGraduallyThroughRepeatedSnapshots()
        {
            var view = PokerView(8); music.Apply(view);
            yield return Until(() => music.IsTransitioning && music.CurrentTheme == "Racket_AfterHours", 2,
                "The first normal entrance begins before the sustained-risk confirmation");
            double observeUntil = Time.realtimeSinceStartupAsDouble + .90;
            while (Time.realtimeSinceStartupAsDouble < observeUntil)
            {
                music.Apply(view); AssertMixBudget(); yield return null;
            }
            Assert.That(music.RequestedTheme, Is.EqualTo(MusicTheme.HeldBreath));
            Assert.That(music.CurrentTheme, Is.EqualTo("Racket_AfterHours"),
                "Ordinary rising stakes must not compress the existing 1.15-second entrance to a forced short handoff.");
            Assert.That(music.IsTransitioning, Is.True);

            yield return Until(() => music.IsTransitioning && music.CurrentTheme == "Racket_HeldBreath", 2,
                "The tense recording follows the completed ordinary overlap");
            var tense = decks.Single(source => source.clip && source.clip.name == "Racket_HeldBreath");
            observeUntil = Time.realtimeSinceStartupAsDouble + .65;
            while (Time.realtimeSinceStartupAsDouble < observeUntil)
            {
                music.Apply(view); AssertMixBudget();
                Assert.That(music.IsTransitioning, Is.True); yield return null;
            }
            Assert.That(MixWeight(tense), Is.InRange(.04f, .20f),
                "A sustained-risk rise is still near the start of its 3.2-second fade; duplicate snapshots neither rush nor reset it.");
            Assert.That(tense.timeSamples, Is.GreaterThan(tense.clip.frequency * .40f));
            yield return Settled("Racket_HeldBreath", 3.5f);
            Assert.That(decks.Single(source => source.isPlaying), Is.SameAs(tense));
        }

        [UnityTest]
        public IEnumerator PublicSpinAcceleratesTheSameSlowPhrase_WithoutJumpingOrRestartingOnRepeatedSnapshots()
        {
            var view = PokerView(1); music.Apply(view); yield return Settled("Racket_AfterHours", 3);
            foreach (var player in view.Players) player.Bet = 8;
            music.Apply(view);
            yield return Until(() => music.IsTransitioning && music.CurrentTheme == "Racket_HeldBreath", 2,
                "Confirmed public risk starts a slow tense entrance");
            var tense = decks.Single(source => source.clip && source.clip.name == "Racket_HeldBreath");
            yield return new WaitForSecondsRealtime(.35f);
            Assert.That(music.IsTransitioning, Is.True);
            int sample = tense.timeSamples; float weight = MixWeight(tense);
            Assert.That(sample, Is.GreaterThan(tense.clip.frequency * .15f));
            var clip = tense.clip;
            view.Scene = new LiarsDen.Core.Scene { Id = 17, Kind = SceneKind.Pull, Stage = PullStage.Spin };
            music.Apply(view);
            double deadline = Time.realtimeSinceStartupAsDouble + 1.45;
            do
            {
                music.Apply(view); yield return null;
                AssertMixBudget();
                Assert.That(tense.clip, Is.SameAs(clip));
                Assert.That(tense.isPlaying, Is.True);
                Assert.That(tense.timeSamples, Is.GreaterThanOrEqualTo(sample), "Urgency preserves the already-playing phrase.");
                float nextWeight = MixWeight(tense);
                Assert.That(nextWeight, Is.GreaterThanOrEqualTo(weight - .002f));
                Assert.That(nextWeight - weight, Is.LessThanOrEqualTo(.08f + 1.5f * Time.unscaledDeltaTime),
                    "The urgent handoff begins at the existing blend weight, rather than jumping to full volume.");
                sample = tense.timeSamples; weight = nextWeight;
            }
            while (music.IsTransitioning && Time.realtimeSinceStartupAsDouble < deadline);
            Assert.That(music.IsTransitioning, Is.False, "Repeated spin snapshots cannot restart or extend the 1.05-second urgent remainder.");
            Assert.That(decks.Single(source => source.isPlaying), Is.SameAs(tense));
            Assert.That(decks.Sum(source => source.volume),
                Is.EqualTo(Mathf.Lerp(.38f, .32f, music.Tension) * .50f).Within(.006f));
        }

        void AssertMixBudget()
        {
            Assert.That(decks.Sum(source => source.volume), Is.LessThanOrEqualTo(.3801f));
            Assert.That(host.GetComponents<AudioSource>().Count(source => source.loop), Is.EqualTo(2));
        }
        float MixWeight(AudioSource source) => source.volume / Mathf.Max(.0001f, decks.Sum(deck => deck.volume));
        static GameView PokerView(int bet) => new GameView
        {
            Mode = GameMode.Poker, Phase = Phase.Turn, Me = -1, Poker = new LiarsDen.Core.PokerView { AllIn = -1 },
            Players = Enumerable.Range(0, 4).Select(pid => new PlayerView { Pid = pid, Alive = true, Bet = bet }).ToArray()
        };

        IEnumerator Settled(string theme, float timeout) => Until(() => music.CurrentTheme == theme && !music.IsTransitioning
            && decks.Count(source => source.isPlaying) == 1, timeout, "Settled musical arrangement: " + theme);
        static IEnumerator Until(Func<bool> ready, float timeout, string message)
        {
            double deadline = Time.realtimeSinceStartupAsDouble + timeout;
            while (!ready() && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            Assert.That(ready(), Is.True, message);
        }
        static GameView View() => new GameView
        {
            Mode = GameMode.Deck, Phase = Phase.Turn, Me = -1,
            Players = Enumerable.Range(0, 4).Select(pid => new PlayerView { Pid = pid, Alive = true }).ToArray()
        };
    }
}
