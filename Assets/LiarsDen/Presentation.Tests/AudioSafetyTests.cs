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
            Assert.That(playing.Length, Is.EqualTo(2), "effect bursts cannot create unlimited overlapping voices");
            Assert.That(playing.All(channel => channel.clip.name.StartsWith("sfx_moonshine_")), Is.True);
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
