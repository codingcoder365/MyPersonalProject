using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using LiarsDen.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LiarsDen.Presentation.Tests
{
    public sealed class MusicPhraseContinuityPlayModeTests
    {
        GameObject owner;
        AdaptiveMusic music;
        AudioSource[] decks;
        int previousJukebox;
        AudioClip[] Themes => (AudioClip[])typeof(AdaptiveMusic).GetField("themes", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(music);
        AudioSource Active => decks.Single(s => s.isPlaying);

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            previousJukebox = PlayerPrefs.GetInt("racket.jukebox", 1); PlayerPrefs.SetInt("racket.jukebox", 1);
            owner = new GameObject("Music phrase continuity test"); music = owner.AddComponent<AdaptiveMusic>();
            decks = owner.GetComponents<AudioSource>().Where(s => s.loop).ToArray();
            foreach (var clip in Themes)
                if (clip) yield return Until(() => clip.loadState == AudioDataLoadState.Loaded, 15, "Track decoded before transition checks");
            yield return Settled("Racket_CheapSuits");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (owner) UnityEngine.Object.Destroy(owner);
            PlayerPrefs.SetInt("racket.jukebox", previousJukebox); yield return null;
        }

        [UnityTest]
        public IEnumerator CalmAndFinaleReturnBeyondTheirOldPlayhead_TenseStillStartsAtItsOpening()
        {
            var view = View(); music.Apply(view);
            yield return TransitionSettled("Racket_AfterHours", 1.15f);
            foreach (bool finale in new[] { false, true })
            {
                if (finale)
                {
                    view.Players[2].Alive = view.Players[3].Alive = false; music.Apply(view);
                    yield return TransitionSettled("Racket_LastCall", 1.8f);
                }
                string expected = finale ? "Racket_LastCall" : "Racket_AfterHours";
                yield return Settled(expected);
                yield return Until(() => Active.timeSamples > Active.clip.frequency * 3, 5, "Let the old phrase establish a measurable position");
                int before = Active.timeSamples;
                view.Scene = new Scene { Id = finale ? 21 : 20, Kind = SceneKind.Pull, Stage = PullStage.Spin };
                music.Apply(view); yield return TransitionSettled("Racket_HeldBreath", 1.05f);
                Assert.That(Active.timeSamples, Is.LessThan(Active.clip.frequency * 2), "A fresh tense event starts its intentional opening.");
                view.Scene = null; music.Apply(view); yield return TransitionSettled(expected, finale ? 1.15f : .65f, 7);
                Assert.That(Active.timeSamples, Is.GreaterThan(before), "Returning music resumes after its outgoing fade, rather than restarting at sample zero.");
                Assert.That(decks.Sum(s => s.volume), Is.LessThanOrEqualTo(.3801f));
                Assert.That(owner.GetComponents<AudioSource>().Count(s => s.loop), Is.EqualTo(2));
            }
            view.Over = true; music.Apply(view); yield return TransitionSettled("Racket_HouseWins", .65f);
            music.Apply(null); yield return TransitionSettled("Racket_CheapSuits", 1.1f);
        }

        [UnityTest]
        public IEnumerator NewMatchDuringOutgoingFadeCannotRestoreOrResaveTheOldPhrase()
        {
            var view = View(); view.Version = 100; music.Apply(view); yield return Settled("Racket_AfterHours");
            yield return Until(() => Active.timeSamples > Active.clip.frequency * 4, 6, "Old match phrase progresses");
            view.Scene = new Scene { Id = 30, Kind = SceneKind.Pull, Stage = PullStage.Spin };
            music.Apply(view); yield return Until(() => music.IsTransitioning, 2, "Tense fade begins before reset");
            music.Apply(null); music.Apply(View());
            yield return Settled("Racket_AfterHours");
            Assert.That(Active.timeSamples, Is.LessThan(Active.clip.frequency * 2), "A new match starts fresh even if the old fade finishes later.");
            var bookmarks = (System.Collections.IDictionary)typeof(AdaptiveMusic).GetField("phraseBookmarks", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(music);
            Assert.That(bookmarks.Count, Is.Zero, "No old-generation outgoing deck repopulates the new session.");
            Assert.That(music.ObservedHands, Is.EqualTo(1));
            Assert.That(decks.Count(s => s.isPlaying), Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator ImportedNormalRecordingRotatesAfterTwoHands_DuplicatesKeepPlaying_AndMissingFallsBack()
        {
            var themes = Themes; var original = themes[(int)MusicTheme.CrookedSmile];
            var alternate = Resources.Load<AudioClip>("Audio/Music/Suno/Racket_CrookedSmile");
            Assert.That(alternate, Is.Not.Null, "Verify the actual shipped recording, not a silent synthetic stand-in.");
            Assert.That(original, Is.SameAs(alternate));
            try
            {
                var view = View(); music.Apply(view); yield return Settled("Racket_AfterHours");
                view.Version++; view.Fx.N++; music.Apply(view);
                Assert.That(music.ObservedHands, Is.EqualTo(2)); Assert.That(music.RequestedTheme, Is.EqualTo(MusicTheme.AfterHours));
                view.Version++; view.Fx.N++; music.Apply(view); yield return TransitionSettled(alternate.name, 1.15f);
                Assert.That(Active.clip, Is.SameAs(alternate));
                Assert.That(Active.clip.loadState, Is.EqualTo(AudioDataLoadState.Loaded));
                Assert.That(decks.Sum(s => s.volume), Is.InRange(.30f, .3801f));
                int sample = Active.timeSamples;
                double until = Time.realtimeSinceStartupAsDouble + .25;
                while (Time.realtimeSinceStartupAsDouble < until)
                {
                    music.Apply(view); Assert.That(music.ObservedHands, Is.EqualTo(3));
                    Assert.That(music.IsTransitioning, Is.False); yield return null;
                }
                Assert.That(Active.timeSamples, Is.GreaterThan(sample));
                themes[(int)MusicTheme.CrookedSmile] = null;
                music.Apply(view); yield return TransitionSettled("Racket_AfterHours", .65f);
                Assert.That(music.RequestedTheme, Is.EqualTo(MusicTheme.AfterHours), "No optional clip means the original normal-table behavior.");
                music.Apply(null);
                view.Version = 300; view.Fx = new FxEvent { N = 300, Kind = FxKind.Card }; music.Apply(view);
                Assert.That(music.ObservedHands, Is.EqualTo(1)); Assert.That(music.RequestedTheme, Is.EqualTo(MusicTheme.AfterHours));
            }
            finally
            {
                music.enabled = false; themes[(int)MusicTheme.CrookedSmile] = original;
            }
        }

        IEnumerator TransitionSettled(string name, float seconds, double timeout = 5)
        {
            yield return Until(() => music.CurrentTheme == name && music.IsTransitioning, timeout, "Transition begins: " + name);
            float configured = (float)typeof(AdaptiveMusic).GetField("transitionDuration", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(music);
            float began = (float)typeof(AdaptiveMusic).GetField("transitionStartedAt", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(music);
            Assert.That(configured, Is.EqualTo(seconds).Within(.0001f), "Public context and saved phrase choose the approved fade.");
            double deadline = Time.realtimeSinceStartupAsDouble + seconds + 1;
            while (music.IsTransitioning && Time.realtimeSinceStartupAsDouble < deadline)
            {
                Assert.That(decks.Sum(s => s.volume), Is.LessThanOrEqualTo(.3801f), "Two full mixes retain one convex gain budget.");
                Assert.That(decks.Count(s => s.isPlaying), Is.InRange(1, 2));
                yield return null;
            }
            Assert.That(music.IsTransitioning, Is.False);
            Assert.That(Time.unscaledTime - began, Is.GreaterThanOrEqualTo(seconds - .001f), "A stable public target is not cut short.");
            Assert.That(music.CurrentTheme, Is.EqualTo(name)); Assert.That(decks.Count(s => s.isPlaying), Is.EqualTo(1));
        }

        IEnumerator Settled(string name, double timeout = 5) => Until(() => music.CurrentTheme == name && !music.IsTransitioning
            && decks.Count(s => s.isPlaying) == 1, timeout, "Settled arrangement: " + name);
        static IEnumerator Until(Func<bool> ready, double timeout, string reason)
        {
            double end = Time.realtimeSinceStartupAsDouble + timeout;
            while (!ready() && Time.realtimeSinceStartupAsDouble < end) yield return null;
            Assert.That(ready(), Is.True, reason);
        }
        static GameView View() => new GameView
        {
            Mode = GameMode.Deck, Version = 1, Phase = Phase.Turn, Me = -1,
            Fx = new FxEvent { Kind = FxKind.Deal, N = 1 },
            Players = Enumerable.Range(0, 4).Select(pid => new PlayerView { Pid = pid, Alive = true }).ToArray(),
            Deck = new DeckView()
        };
    }
}
