using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LiarsDen.Presentation.Tests
{
    public sealed class EmotePickerPlayModeTests
    {
        GameObject canvas;
        EmotePicker picker;
        bool savedMute;
        readonly List<string> sent = new List<string>();

        [UnitySetUp]
        public IEnumerator CreatePicker()
        {
            savedMute = PlayerPrefs.GetInt("racket.emotesMuted", 0) == 1;
            canvas = new GameObject("Emote picker test", typeof(RectTransform), typeof(Canvas));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            picker = canvas.AddComponent<EmotePicker>();
            picker.Build((RectTransform)canvas.transform);
            picker.SetMuted(false);
            picker.OnEmote = sent.Add;
            sent.Clear();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator RemovePicker()
        {
            if (picker) picker.SetMuted(savedMute);
            if (canvas) Object.Destroy(canvas);
            yield return null;
        }

        [UnityTest]
        public IEnumerator SeatedReactionsUseOriginalCast_AndCooldownDoesNotDependOnGameTurn()
        {
            picker.SetAvailable(true);
            foreach (var id in new[] { "laugh", "suspect", "panic", "gg", "taunt", "cheers" })
            {
                Assert.That(EmotePicker.Label(id), Is.Not.Empty);
                Assert.That(EmotePicker.Face(id), Is.Not.Null, "The local original cast sprite should be installed.");
                Assert.That(canvas.transform.Find("Emotes/Picker/" + id).GetComponent<Button>(), Is.Not.Null);
            }
            Assert.That(picker.TrySend("suspect"), Is.True);
            Assert.That(picker.TrySend("laugh"), Is.False);
            Assert.That(sent, Is.EqualTo(new[] { "suspect" }));
            Assert.That(canvas.transform.Find("Emotes/Picker").gameObject.activeSelf, Is.False);
            // Cooldown uses wall-clock game time, so pausing or low frame rate cannot allow a burst.
            yield return new WaitForSecondsRealtime(EmotePicker.CooldownSeconds + .05f);
            yield return null;
            Assert.That(picker.TrySend("gg"), Is.True);
            Assert.That(sent, Is.EqualTo(new[] { "suspect", "gg" }));
        }

        [UnityTest]
        public IEnumerator SpectatorsInvalidIdsAndHiddenMenusCannotSend_AndMuteStaysLocal()
        {
            var changes = new List<bool>();
            picker.OnMuteChanged = changes.Add;
            picker.SetAvailable(false);
            Assert.That(picker.TrySend("laugh"), Is.False);
            picker.SetMuted(true); picker.SetMuted(true);
            Assert.That(changes, Is.EqualTo(new[] { true }));
            Assert.That(sent, Is.Empty);
            picker.SetAvailable(true);
            Assert.That(picker.TrySend("<b>laugh</b>"), Is.False);
            Assert.That(picker.TrySend(null), Is.False);
            picker.SetVisible(false);
            Assert.That(picker.TrySend("gg"), Is.False);
            picker.SetVisible(true);
            picker.enabled = false;
            Assert.That(picker.TrySend("gg"), Is.False);
            picker.enabled = true;
            // Mute is a receiving preference, independent of sending a seated reaction.
            Assert.That(picker.TrySend("cheers"), Is.True);
            Assert.That(picker.Muted, Is.True);
            Assert.That(sent, Is.EqualTo(new[] { "cheers" }));
            yield return null;
        }
    }
}
