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
            // Both values are between exit (.30) and enter (.42). Observe beyond the
            // minimum tense phrase: a passing test cannot rely on a hold alone to hide thrashing.
            yield return Observe(6f, () =>
            {
                int bet = frame++ % 2 == 0 ? 3 : 4;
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
        public IEnumerator PullSelectsAndDucksTheTenseMix_WithoutRepeatingItsResult()
        {
            var view = View();
            // Measure the duck against a settled menu bed, not the midpoint of its startup fade.
            yield return Until(() => decks.Sum(source => source.volume) > .285f, "the menu score reaches at least 95% of its normal level before measuring ducking");
            music.Apply(view);
            yield return Until(() => music.IsTransitioning && decks.All(source => source.isPlaying),
                "menu and gameplay songs briefly overlap during the whole-mix crossfade");
            CollectionAssert.AreEquivalent(new[] { "Racket_CheapSuits", "Racket_AfterHours" },
                decks.Select(source => source.clip.name));
            Assert.That(decks.Sum(source => source.volume), Is.LessThanOrEqualTo(.38f),
                "crossfading two complete mixes must not double their combined gain");
            view.Scene = Pull(1, PullStage.Spin);
            music.Apply(view);
            float spinBed = Mathf.Lerp(.38f, .32f, music.Tension) * .50f;
            yield return Until(() => Mathf.Abs(decks.Sum(source => source.volume) - spinBed) < .008f,
                "spin settles at half the public-stakes bed rather than comparing against an unfinished menu fade");
            yield return Settled("Racket_HeldBreath");
            yield return Observe(.3f, () =>
            {
                music.Apply(view);
                Assert.That(music.Suspense, Is.True);
                Assert.That(music.CurrentTheme, Is.EqualTo("Racket_HeldBreath"));
                Assert.That(music.IsTransitioning, Is.False);
                Assert.That(answer.isPlaying, Is.False);
                Assert.That(decks.Sum(source => source.volume), Is.EqualTo(spinBed).Within(.006f),
                    "The shared 50% spin envelope remains audible without doubling gain during a crossfade.");
            });

            view.Scene.Stage = PullStage.Result;
            music.Apply(view);
            yield return Until(() => answer.isPlaying, "one public survival result produces its delayed cue");
            Assert.That(music.Suspense, Is.False);
            Assert.That(music.CurrentTheme, Is.EqualTo("Racket_HeldBreath"));
            float resultBed = Mathf.Lerp(.38f, .32f, music.Tension) * .62f;
            yield return Until(() => Mathf.Abs(decks.Sum(source => source.volume) - resultBed) < .010f,
                "the result envelope recovers toward 62% while leaving room for the public cue", 1.25f);
            Assert.That(decks.Sum(source => source.volume), Is.LessThan(resultBed + .006f));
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

        [UnityTest]
        public IEnumerator UnexpectedStoppedLoopRecoversItsPhrase_ButMuteAndJukeboxStaySilent()
        {
            music.Apply(View()); yield return Settled("Racket_AfterHours");
            var active = decks.Single(source => source.isPlaying);
            yield return Until(() => active.timeSamples > active.clip.frequency * 2, "the phrase progresses before interruption");
            int position = active.timeSamples, recoveries = music.PlaybackRecoveries;
            var clip = active.clip;
            active.Stop();
            yield return Until(() => music.PlaybackRecoveries > recoveries && active.isPlaying && active.timeSamples > position - clip.frequency / 5,
                "an unexpectedly stopped loop recovers instead of remaining silent", 1);
            Assert.That(active.clip, Is.SameAs(clip));
            Assert.That(active.timeSamples, Is.GreaterThan(position - clip.frequency / 5), "Recovery resumes the phrase near its last observed position.");
            Assert.That(decks.Count(source => source.isPlaying), Is.EqualTo(1), "An unused deck must stay stopped.");
            Assert.That(host.GetComponents<AudioSource>().Length, Is.EqualTo(3));

            music.SetMuted(true); active.Stop(); recoveries = music.PlaybackRecoveries;
            yield return Observe(.4f, () => Assert.That(music.PlaybackRecoveries, Is.EqualTo(recoveries), "Master mute is deliberate silence."));
            Assert.That(active.isPlaying, Is.False);
            music.SetMuted(false);
            yield return Until(() => active.isPlaying && music.PlaybackRecoveries > recoveries, "Restoring sound repairs its loop", 1);
            music.SetJukeboxEnabled(false); active.Stop(); recoveries = music.PlaybackRecoveries;
            yield return Observe(.4f, () => Assert.That(music.PlaybackRecoveries, Is.EqualTo(recoveries), "The physical jukebox stays off."));
            music.SetJukeboxEnabled(true);
            yield return Until(() => active.isPlaying, "Re-enabling the jukebox repairs its loop", 1);
            Assert.That(answer.isPlaying, Is.False);
        }

        [UnityTest]
        public IEnumerator AudioDeviceResetDuringFadeReusesDecks_AndDiscardsPendingResultStings()
        {
            var view = View(); music.Apply(view); yield return Settled("Racket_AfterHours");
            view.Scene = Pull(31, PullStage.Spin); music.Apply(view);
            yield return Until(() => music.IsTransitioning && decks.All(source => source.isPlaying), "Both full mixes are active before a simulated device loss");
            view.Scene.Stage = PullStage.Result; view.Scene.Dead = true; music.Apply(view);
            foreach (var source in decks) source.Stop();
            music.SendMessage("OnAudioConfigurationChanged", true);
            yield return Until(() => music.PlaybackRecoveries >= 2 && decks.Any(source => source.isPlaying), "Both expected voices are rescheduled after device loss", 1);
            yield return Settled("Racket_HeldBreath");
            yield return Observe(1.1f, () =>
            {
                Assert.That(answer.isPlaying, Is.False, "A device reset cannot replay a queued historical result.");
                Assert.That(decks.Sum(source => source.volume), Is.LessThanOrEqualTo(.3801f));
                Assert.That(host.GetComponents<AudioSource>().Length, Is.EqualTo(3));
            });
        }

        [UnityTest]
        public IEnumerator ListenerPauseDefersRecovery_AndResumeRestoresOnlyMusic()
        {
            bool priorPause = AudioListener.pause;
            try
            {
                music.Apply(View()); yield return Settled("Racket_AfterHours");
                var active = decks.Single(source => source.isPlaying);
                AudioListener.pause = true; active.Stop();
                int recoveries = music.PlaybackRecoveries;
                music.SendMessage("OnAudioConfigurationChanged", false);
                yield return Observe(.4f, () => Assert.That(music.PlaybackRecoveries, Is.EqualTo(recoveries), "Listener pause is not a playback failure."));
                AudioListener.pause = false;
                yield return Until(() => active.isPlaying && music.PlaybackRecoveries > recoveries, "The paused music can resume after device recovery", 1);
                Assert.That(answer.isPlaying, Is.False);
            }
            finally { AudioListener.pause = priorPause; }
        }

        [UnityTest]
        public IEnumerator ResultScreenUsesOptionalResolution_OrFinaleFallback_UntilMenu()
        {
            var field = typeof(AdaptiveMusic).GetField("themes", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var themes = (AudioClip[])field.GetValue(music);
            var shipped = themes[(int)MusicTheme.Resolution];
            AudioClip synthetic = null;
            try
            {
                themes[(int)MusicTheme.Resolution] = null;
                var view = View(); music.Apply(view); yield return Settled("Racket_AfterHours");
                view.Over = true; music.Apply(view);
                yield return Settled("Racket_LastCall");
                Assert.That(music.RequestedTheme, Is.EqualTo(MusicTheme.Resolution), "Missing optional art never turns game-over into the menu.");
                synthetic = AudioClip.Create("Synthetic resolution test", 48000, 1, 48000, false);
                themes[(int)MusicTheme.Resolution] = synthetic;
                music.Apply(view); yield return Settled(synthetic.name);
                yield return Observe(.25f, () =>
                {
                    music.Apply(view);
                    Assert.That(music.IsTransitioning, Is.False, "Repeated result snapshots must not restart the ending.");
                    Assert.That(music.CurrentTheme, Is.EqualTo(synthetic.name));
                });
                music.Apply(null); yield return Settled("Racket_CheapSuits");
            }
            finally
            {
                themes[(int)MusicTheme.Resolution] = shipped;
                if (synthetic) UnityEngine.Object.Destroy(synthetic);
            }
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
