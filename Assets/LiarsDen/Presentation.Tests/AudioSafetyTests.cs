using System.Collections;
using System.Collections.Generic;
using System.Linq;
using LiarsDen.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LiarsDen.Presentation.Tests
{
    public sealed class AudioSafetyTests
    {
        GameObject host;
        Sfx sound;
        AudioSource[] channels;
        AudioClip[] ownedClips;

        [UnitySetUp]
        public IEnumerator CreateSound()
        {
            var existing = new HashSet<AudioClip>(Resources.FindObjectsOfTypeAll<AudioClip>());
            host = new GameObject("Audio safety test");
            sound = host.AddComponent<Sfx>();
            channels = host.GetComponents<AudioSource>();
            ownedClips = Resources.FindObjectsOfTypeAll<AudioClip>().Where(clip => !existing.Contains(clip)).ToArray();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator RemoveSound()
        {
            if (host) Object.Destroy(host);
            yield return null;
        }

        [UnityTest]
        public IEnumerator ThunderHasLowGain_CannotStackOrRestartDuringCooldown_AndMuteStopsIt()
        {
            var weather = channels.Single(channel => channel.clip && channel.clip.name == "ambience_distant_thunder");
            sound.DistantThunder(float.NaN);
            sound.DistantThunder(float.PositiveInfinity);
            Assert.That(weather.isPlaying, Is.False);
            sound.DistantThunder(100);
            yield return null;
            Assert.That(weather.isPlaying, Is.True);
            Assert.That(weather.volume, Is.LessThanOrEqualTo(.14f), "storm is more than 12 dB below the old .62 gain");
            for (int i = 0; i < 100; i++) sound.DistantThunder(100);
            Assert.That(host.GetComponents<AudioSource>().Length, Is.EqualTo(channels.Length));
            weather.Stop(); // Even if a roll is interrupted, repeated callers cannot restart it immediately.
            sound.DistantThunder();
            Assert.That(weather.isPlaying, Is.False, "the cooldown applies after playback is stopped too");
            sound.Play(FxKind.Spin);
            sound.CharacterGag(FxKind.Call);
            sound.Muted = true;
            Assert.That(channels.All(channel => channel.mute && !channel.isPlaying), Is.True);
            sound.Muted = false;
            yield return null;
            Assert.That(channels.All(channel => !channel.isPlaying), Is.True, "unmute must not resurrect old sounds");
        }

        [UnityTest]
        public IEnumerator EffectBurstsStayBounded_AndMoonshineUsesItsOwnQuietCues()
        {
            int clipsBefore = Resources.FindObjectsOfTypeAll<AudioClip>().Length;
            sound.Play(FxKind.Spin, true);
            sound.Play(FxKind.Click, true);
            for (int i = 0; i < 100; i++)
            {
                sound.Play(FxKind.Bang, true);
                sound.Play(FxKind.Call);
                sound.Bell();
                sound.Tap();
            }
            yield return null;
            var playing = channels.Where(channel => channel.isPlaying).ToArray();
            Assert.That(playing.Length, Is.LessThanOrEqualTo(3), "Two gameplay voices and one independent toy voice bound bursts.");
            Assert.That(playing.Count(channel => channel.clip.name.StartsWith("sfx_moonshine_")), Is.EqualTo(2));
            Assert.That(playing.Count(channel => channel.clip.name == "sfx_service_bell"), Is.LessThanOrEqualTo(1));
            Assert.That(playing.All(channel => channel.volume <= .55f), Is.True);
            Assert.That(Resources.FindObjectsOfTypeAll<AudioClip>().Length, Is.EqualTo(clipsBefore), "playing cues allocates no new clips");
            sound.enabled = false;
            sound.Play(FxKind.Bang);
            sound.DistantThunder();
            sound.CharacterGag(FxKind.End);
            Assert.That(channels.All(channel => !channel.isPlaying), Is.True);
            sound.enabled = true;
            yield return null;
            Assert.That(channels.All(channel => !channel.isPlaying), Is.True);
        }

        [UnityTest]
        public IEnumerator RoomToysCannotUseGameplayVoicesOrCardCooldown_AndCanYieldIndependently()
        {
            sound.Bell();
            var toy = channels.Single(channel => channel.clip && channel.clip.name == "sfx_service_bell");
            for (int i = 0; i < 100; i++) { sound.Bell(); sound.Tap(); }
            sound.Play(FxKind.Card);
            sound.Play(FxKind.Truth);
            var card = channels.Single(channel => channel.clip && channel.clip.name == "sfx_card");
            var truth = channels.Single(channel => channel.clip && channel.clip.name == "sfx_truth");
            Assert.That(card, Is.Not.SameAs(toy)); Assert.That(truth, Is.Not.SameAs(toy));
            Assert.That(card.isPlaying && truth.isPlaying, Is.True, "Bell bursts cannot occupy either gameplay slot.");
            Assert.That(toy.volume, Is.LessThanOrEqualTo(.36f));
            sound.StopToySounds();
            Assert.That(toy.isPlaying, Is.False);
            Assert.That(card.isPlaying && truth.isPlaying, Is.True, "A public scene cancels toy tails only.");
            sound.Muted = true; sound.Muted = false;
            yield return new WaitForSecondsRealtime(.14f);
            sound.Tap();
            sound.Play(FxKind.Card);
            Assert.That(channels.Count(channel => channel.isPlaying && channel.clip && channel.clip.name == "sfx_card"), Is.EqualTo(2),
                "A cosmetic tap does not consume the real card-play cooldown.");
            Assert.That(host.GetComponents<AudioSource>().Length, Is.EqualTo(channels.Length));
        }

        [UnityTest]
        public IEnumerator GeneratedEffectsHaveHeadroomAndFiniteSamples_AndAllOwnedAudioIsReleased()
        {
            Assert.That(ownedClips.Length, Is.GreaterThan(15));
            foreach (var clip in ownedClips)
            {
                var data = new float[clip.samples * clip.channels];
                Assert.That(clip.GetData(data, 0), Is.True, clip.name);
                float peak = 0;
                bool finite = true;
                foreach (float sample in data)
                {
                    finite &= !float.IsNaN(sample) && !float.IsInfinity(sample);
                    peak = Mathf.Max(peak, Mathf.Abs(sample));
                }
                Assert.That(finite, Is.True, clip.name);
                Assert.That(peak, Is.LessThanOrEqualTo(.6001f), clip.name + " retains mixer headroom");
                if (clip.name.StartsWith("sfx_"))
                {
                    Assert.That(Mathf.Abs(data[0]), Is.LessThan(.0001f), clip.name + " starts without a discontinuity");
                    Assert.That(Mathf.Abs(data[data.Length - 1]), Is.LessThan(.0001f), clip.name + " ends without a discontinuity");
                }
            }
            Object.Destroy(sound);
            yield return null;
            yield return null;
            Assert.That(channels.All(channel => !channel), Is.True);
            Assert.That(ownedClips.All(clip => !clip), Is.True);
        }
    }
}
