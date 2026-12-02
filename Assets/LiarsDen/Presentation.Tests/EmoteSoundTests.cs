using System.Collections;
using System.Linq;
using LiarsDen.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LiarsDen.Presentation.Tests
{
    public sealed class EmoteSoundTests
    {
        [UnityTest]
        public IEnumerator EmoteSoundsUseTwoOwnVoices_NeverGameplayVoices_AndRespectMute()
        {
            var host = new GameObject("Emote sound test");
            try
            {
                var sound = host.AddComponent<Sfx>();
                yield return null;
                var sources = host.GetComponents<AudioSource>();
                Assert.That(sound.Emote(null, 0), Is.False);
                Assert.That(sound.Emote("unknown", 0), Is.False);
                Assert.That(sound.Emote("<b>laugh</b>", 0), Is.False);
                sound.Play(FxKind.Card);
                sound.Play(FxKind.Truth); // Both gameplay voices are busy.
                Assert.That(sound.Emote("laugh", 0), Is.True);
                Assert.That(sound.Emote("cheers", 1), Is.True);
                Assert.That(sound.Emote("panic", 2), Is.False, "A third reaction waits until an older one has been heard.");
                var playing = sources.Where(s => s.isPlaying).Select(s => s.clip.name).ToList();
                Assert.That(playing, Does.Contain("sfx_card").And.Contain("sfx_truth"), "Reactions never steal a gameplay cue.");
                Assert.That(playing, Does.Contain("sfx_emote_laugh").And.Contain("sfx_emote_cheers"));
                Assert.That(sources.Where(s => s.isPlaying && s.clip.name.StartsWith("sfx_emote_")).All(s => s.volume <= .42f), Is.True);
                Assert.That(sources.Length, Is.EqualTo(host.GetComponents<AudioSource>().Length), "Playing allocates no channels.");
                yield return new WaitForSecondsRealtime(.4f);
                Assert.That(sound.Emote("gg", 3), Is.True, "After a beat a new reaction may take the older voice.");
                sound.Muted = true;
                Assert.That(sources.All(s => !s.isPlaying && s.mute), Is.True);
                Assert.That(sound.Emote("taunt", 0), Is.False);
                sound.Muted = false;
                yield return null;
                Assert.That(sources.All(s => !s.isPlaying), Is.True, "Unmuting never replays an old reaction.");
                foreach (string id in new[] { "laugh", "suspect", "panic", "gg", "taunt", "cheers" })
                {
                    sound.Muted = true; sound.Muted = false;
                    Assert.That(sound.Emote(id, 0), Is.True, id + " has its own sound.");
                }
            }
            finally { Object.Destroy(host); }
        }

        [UnityTest]
        public IEnumerator MutingEmotesOrRebindingStopsOnlyTheEmoteVoices()
        {
            var host = new GameObject("Emote clear sound");
            var ui = new GameObject("Emote clear UI", typeof(RectTransform), typeof(Canvas));
            var actor = new GameObject("Emote clear actor", typeof(CharacterView));
            try
            {
                var sound = host.AddComponent<Sfx>();
                var display = ui.AddComponent<TableEmotes>();
                display.Build((RectTransform)ui.transform);
                display.Bind(new[] { actor.GetComponent<CharacterView>() }, null);
                yield return null;
                var sources = host.GetComponents<AudioSource>();
                sound.Play(FxKind.Spin);
                display.Show(0, "laugh");
                Assert.That(sound.EmotePlaying, Is.True);
                display.SetMuted(true);
                Assert.That(sound.EmotePlaying, Is.False, "Mute emotes also stops a reaction sound that just started.");
                Assert.That(sources.Any(s => s.isPlaying && s.clip && s.clip.name == "sfx_spin"), Is.True, "Gameplay cues keep playing.");
                Assert.That(sound.Muted, Is.False, "Only the emote voices are touched, never the master sound.");
                display.SetMuted(false);
                display.Show(0, "cheers");
                Assert.That(sound.EmotePlaying, Is.True);
                display.Bind(null, null); // New room, rematch reset or leaving the table.
                Assert.That(sound.EmotePlaying, Is.False, "A reaction never trails into the next room or the lobby.");
                Assert.That(sources.Any(s => s.isPlaying && s.clip && s.clip.name == "sfx_spin"), Is.True);
            }
            finally { Object.Destroy(host); Object.Destroy(ui); Object.Destroy(actor); }
        }
    }
}
