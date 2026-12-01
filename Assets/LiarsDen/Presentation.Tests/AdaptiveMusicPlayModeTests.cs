using System;
using System.Collections;
using System.Linq;
using LiarsDen.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LiarsDen.Presentation.Tests
{
    /// <summary>Whole-song transitions and interruption safety without rules, room or network startup.</summary>
    public sealed class AdaptiveMusicPlayModeTests
    {
        GameObject host;
        AdaptiveMusic music;
        AudioSource[] decks;
        AudioSource answer;
        int originalJukebox;

        [UnitySetUp]
        public IEnumerator CreateScore()
        {
            originalJukebox = PlayerPrefs.GetInt("racket.jukebox", 1);
            PlayerPrefs.SetInt("racket.jukebox", 1);
            host = new GameObject("Isolated adaptive score test");
            music = host.AddComponent<AdaptiveMusic>();
            yield return Until(() => music.IsReady, "the initial licensed whole mix should load", 12);
            Assert.That(music.UsesGeneratedScore, Is.True, "the shipped WAV tracks should be selected rather than fallback stems");
            decks = host.GetComponents<AudioSource>().Where(source => source.loop).ToArray();
            Assert.That(decks.Length, Is.EqualTo(2));
            answer = host.GetComponents<AudioSource>().Single(source => !source.loop);
            yield return Settled("Racket_CheapSuits");
        }

        [UnityTearDown]
        public IEnumerator RemoveScore()
        {
            if (host) UnityEngine.Object.Destroy(host);
            PlayerPrefs.SetInt("racket.jukebox", originalJukebox);
            yield return null;
        }

        [UnityTest]
        public IEnumerator FullMixHysteresis_KeepsTheTenseSongThroughMidRiskSnapshots()
        {
            var view = View(8);
            music.Apply(view);
            yield return Settled("Racket_HeldBreath", 14);
            var held = decks.Single(source => source.isPlaying);
            Assert.That(held.clip, Is.SameAs(Resources.Load<AudioClip>("Audio/Music/Suno/Racket_HeldBreath")));
            int frame = 0;
            // Both values are between exit (.43) and enter (.66). Observe beyond the
            // eight-second dwell: a passing test cannot rely on dwell alone to hide thrashing.
            yield return Observe(8.5f, () =>
            {
                int bet = frame++ % 2 == 0 ? 6 : 7;
                foreach (var player in view.Players) player.Bet = bet;
                music.Apply(view);
                Assert.That(music.CurrentTheme, Is.EqualTo("Racket_HeldBreath"));
                Assert.That(music.IsTransitioning, Is.False);
                Assert.That(decks.Single(source => source.isPlaying), Is.SameAs(held));
            });

            foreach (var player in view.Players) player.Bet = 1;
            music.Apply(view);
            yield return Settled("Racket_AfterHours", 6);
            Assert.That(decks.Single(source => source.isPlaying).clip,
                Is.SameAs(Resources.Load<AudioClip>("Audio/Music/Suno/Racket_AfterHours")));
            music.Apply(null);
            yield return Settled("Racket_CheapSuits");
            Assert.That(music.Tension, Is.Zero);
        }

        [UnityTest]
        public IEnumerator PullDucksTheWholeMix_WithoutStartingAnotherSongOrRepeatingItsResult()
        {
            var view = View();
            yield return Until(() => decks.Sum(source => source.volume) > .15f, "the menu score settles above its initial fade-in");
            music.Apply(view);
            yield return Until(() => music.IsTransitioning && decks.All(source => source.isPlaying),
                "menu and gameplay songs briefly overlap during the whole-mix crossfade");
            CollectionAssert.AreEquivalent(new[] { "Racket_CheapSuits", "Racket_AfterHours" },
                decks.Select(source => source.clip.name));
            Assert.That(decks.Sum(source => source.volume), Is.LessThanOrEqualTo(.38f),
                "crossfading two complete mixes must not double their combined gain");
            float normal = decks.Sum(source => source.volume);
            view.Scene = Pull(1, PullStage.Spin);
            music.Apply(view);
            yield return Until(() => decks.Sum(source => source.volume) < normal * .25f, "spin ducks both complete mixes");
            Assert.That(decks.All(source => source.volume < normal * .25f), Is.True);
            yield return Settled("Racket_AfterHours");
            yield return Observe(.3f, () =>
            {
                music.Apply(view);
                Assert.That(music.Suspense, Is.True);
                Assert.That(music.CurrentTheme, Is.EqualTo("Racket_AfterHours"));
                Assert.That(music.IsTransitioning, Is.False);
                Assert.That(answer.isPlaying, Is.False);
            });

            view.Scene.Stage = PullStage.Result;
            music.Apply(view);
            yield return Until(() => answer.isPlaying, "one public survival result produces its delayed cue");
            Assert.That(music.Suspense, Is.False);
            Assert.That(music.CurrentTheme, Is.EqualTo("Racket_AfterHours"));
            yield return Until(() => !answer.isPlaying, "the result cue ends", 8);
            view.Scene = null; music.Apply(view);
            view.Scene = Pull(1, PullStage.Result); music.Apply(view);
            yield return Observe(1.1f, () => Assert.That(answer.isPlaying, Is.False,
                "a repeated result snapshot across a scene gap must not replay its cue"));
        }

        [UnityTest]
        public IEnumerator MutingJukeboxAndMenu_CancelPendingResults_AndLateJoinDoesNotReplayThem()
        {
            var view = View();
            music.Apply(view);
            yield return Settled("Racket_AfterHours");
            for (int interruption = 0; interruption < 3; interruption++)
            {
                view.Scene = Pull(10 + interruption, PullStage.Spin); music.Apply(view);
                view.Scene.Stage = PullStage.Result; music.Apply(view);
                if (interruption == 0)
                {
                    music.SetMuted(true);
                    Assert.That(host.GetComponents<AudioSource>().All(source => source.mute), Is.True);
                    music.SetMuted(false);
                }
                else if (interruption == 1)
                {
                    music.SetJukeboxEnabled(false);
                    Assert.That(host.GetComponents<AudioSource>().All(source => source.mute), Is.True);
                    Assert.That(music.Muted, Is.False, "jukebox preference must not change the master mute flag");
                    music.SetJukeboxEnabled(true);
                }
                else music.Apply(null);
                yield return Observe(1.1f, () => Assert.That(answer.isPlaying, Is.False,
                    "restoring sound must not resurrect a cancelled pending result"));
            }
            yield return Settled("Racket_CheapSuits");
            Assert.That(music.Suspense, Is.False);
            Assert.That(music.Tension, Is.Zero);
            view.Scene = Pull(99, PullStage.Result); music.Apply(view);
            yield return Observe(1.1f, () => Assert.That(answer.isPlaying, Is.False,
                "the first snapshot of a rejoined game must not replay an already public result"));
        }

        [UnityTest]
        public IEnumerator DisableAndDestroy_StopOwnedSources_AndReenableReusesTheTwoDecks()
        {
            var owned = host.GetComponents<AudioSource>();
            var view = View(); music.Apply(view);
            yield return Settled("Racket_AfterHours");
            view.Scene = Pull(3, PullStage.Spin); music.Apply(view);
            view.Scene.Stage = PullStage.Result; music.Apply(view);
            music.enabled = false;
            Assert.That(owned.All(source => !source.isPlaying && source.volume == 0), Is.True);
            music.enabled = true;
            yield return Until(() => decks.Any(source => source.isPlaying), "enabling resumes a single music session");
            CollectionAssert.AreEquivalent(owned, host.GetComponents<AudioSource>(), "re-enabling must not accumulate channels");
            yield return Observe(1.1f, () => Assert.That(answer.isPlaying, Is.False, "disable clears pending result cues"));
            UnityEngine.Object.Destroy(music);
            yield return null;
            yield return null;
            Assert.That(owned.All(source => !source), Is.True, "destroying just the score cleans up all of its owned sources");
            Assert.That(host, Is.Not.Null);
        }

        IEnumerator Settled(string theme, float timeout = 6)
        {
            yield return Until(() => music.CurrentTheme == theme && !music.IsTransitioning &&
                decks.Count(source => source.isPlaying) == 1, "settled whole mix: " + theme, timeout);
        }

        static GameView View(int bet = 1) => new GameView
        {
            Mode = GameMode.Poker, Phase = Phase.Turn, Me = -1,
            Players = Enumerable.Range(0, 4).Select(pid => new PlayerView { Pid = pid, Alive = true, Bet = bet }).ToArray(),
            Poker = new PokerView { AllIn = -1 }
        };

        static LiarsDen.Core.Scene Pull(int id, PullStage stage) =>
            new LiarsDen.Core.Scene { Id = id, Kind = SceneKind.Pull, Stage = stage, Pid = 0, Dead = false };

        static IEnumerator Until(Func<bool> ready, string expectation, float timeout = 6)
        {
            double deadline = Time.realtimeSinceStartupAsDouble + timeout;
            while (!ready() && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            Assert.That(ready(), Is.True, expectation);
        }

        static IEnumerator Observe(float seconds, Action assertion)
        {
            double deadline = Time.realtimeSinceStartupAsDouble + seconds;
            int frames = 0;
            do { assertion(); frames++; yield return null; }
            while (Time.realtimeSinceStartupAsDouble < deadline || frames < 8);
            assertion();
        }
    }
}
