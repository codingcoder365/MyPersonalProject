using System;
using System.Collections;
using System.Linq;
using LiarsDen.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LiarsDen.Presentation.Tests
{
    public sealed class LastCallMusicPlayModeTests
    {
        GameObject host;
        AdaptiveMusic music;
        AudioSource[] decks;
        int previousJukebox;
        [UnitySetUp]
        public IEnumerator Create()
        {
            previousJukebox = PlayerPrefs.GetInt("racket.jukebox", 1); PlayerPrefs.SetInt("racket.jukebox", 1);
            host = new GameObject("Last call music test"); music = host.AddComponent<AdaptiveMusic>();
            decks = host.GetComponents<AudioSource>().Where(s => s.loop).ToArray();
            Assert.That(decks.Length, Is.EqualTo(2), "A fourth arrangement still uses only two crossfading voices.");
            foreach (string role in new[] { "CheapSuits", "AfterHours", "HeldBreath", "LastCall" })
            {
                var clip = Resources.Load<AudioClip>("Audio/Music/Suno/Racket_" + role);
                Assert.That(clip, Is.Not.Null, "Required original score role: " + role);
                if (clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
                yield return Until(() => clip.loadState == AudioDataLoadState.Loaded, 15, "Music asset decoded before timing checks");
            }
            yield return Settled("Racket_CheapSuits", 6);
        }
        [UnityTearDown]
        public IEnumerator Remove()
        {
            if (host) UnityEngine.Object.Destroy(host);
            PlayerPrefs.SetInt("racket.jukebox", previousJukebox); yield return null;
        }

        [UnityTest]
        public IEnumerator HalfTheStartingFieldSelectsActualHypeRecording_ThenPublicSpinDucksAndReturns()
        {
            var view = LastCallMusicTests.View(4); music.Apply(view);
            yield return Settled("Racket_AfterHours", 3);
            view.Players[2].Alive = view.Players[3].Alive = false; music.Apply(view);
            Assert.That(music.RequestedTheme, Is.EqualTo(MusicTheme.LastCall));
            yield return Settled("Racket_LastCall", 2.2f);
            var active = decks.Single(s => s.isPlaying);
            Assert.That(active.clip, Is.SameAs(Resources.Load<AudioClip>("Audio/Music/Suno/Racket_LastCall")));
            Assert.That(decks.Sum(s => s.volume), Is.LessThanOrEqualTo(.3801f));
            int position = active.timeSamples;
            yield return new WaitForSecondsRealtime(.15f); music.Apply(view);
            Assert.That(active.timeSamples, Is.GreaterThan(position), "Repeated state snapshots preserve the musical phrase.");
            view.Scene = new LiarsDen.Core.Scene { Id = 3, Kind = SceneKind.Pull, Stage = PullStage.Spin, Dead = true, Jam = true };
            music.Apply(view);
            Assert.That(music.RequestedTheme, Is.EqualTo(MusicTheme.HeldBreath));
            yield return Settled("Racket_HeldBreath", 1.5f);
            Assert.That(decks.Sum(s => s.volume), Is.EqualTo(Mathf.Lerp(.38f, .32f, music.Tension) * .50f).Within(.006f),
                "Public suspense retains the same audible half-level bed after the finale.");
            view.Scene = null; music.Apply(view);
            yield return Settled("Racket_LastCall", 4);
            music.SetMuted(true);
            Assert.That(decks.All(s => s.mute), Is.True);
            music.Apply(null); yield return Settled("Racket_CheapSuits", 1.5f);
            Assert.That(decks.All(s => s.mute), Is.True);
        }

        [UnityTest]
        public IEnumerator TwoFriendsNeedThreeSurvivedShots_EmptySeatsDoNotTriggerHype()
        {
            var view = LastCallMusicTests.View(2); view.Players[0].Shots = 2;
            view.Players[2].Shots = view.Players[3].Shots = 5;
            music.Apply(view); yield return Settled("Racket_AfterHours", 3);
            Assert.That(music.RequestedTheme, Is.EqualTo(MusicTheme.AfterHours));
            view.Players[0].Shots = 3; music.Apply(view);
            yield return Settled("Racket_LastCall", 2.2f);
            music.Apply(null); yield return Settled("Racket_CheapSuits", 1.5f);
            music.Apply(LastCallMusicTests.View(2)); yield return Settled("Racket_AfterHours", 1.8f);
        }
        IEnumerator Settled(string name, float timeout) => Until(() => music.CurrentTheme == name && !music.IsTransitioning
            && decks.Count(s => s.isPlaying) == 1, timeout, "The actual recorded arrangement switches within a bounded fade: " + name);
        static IEnumerator Until(Func<bool> ready, float timeout, string message)
        {
            double deadline = Time.realtimeSinceStartupAsDouble + timeout;
            while (!ready() && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            Assert.That(ready(), Is.True, message);
        }
    }
}
