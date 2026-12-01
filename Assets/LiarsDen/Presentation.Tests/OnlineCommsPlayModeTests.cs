using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LiarsDen.Presentation.Tests
{
    public sealed class OnlineCommsPlayModeTests
    {
        sealed class FakeCodec : IPlayerVoiceCodec
        {
            public bool Available => true;
            public int SampleRate => 48000;
            public int Starts, Stops;
            public void SetRecording(bool on) { if (on) Starts++; else Stops++; }
            public int ReadCompressed(Stream destination) => 0;
            public int Decode(byte[] packet, Stream destination) { destination.Write(new byte[8], 0, 8); return 8; }
        }

        [UnityTest]
        public IEnumerator VoiceRequiresOptInAndFreshPush_TypingAndDisconnectStopIt()
        {
            var go = new GameObject("Synthetic voice test");
            try
            {
                var codec = new FakeCodec();
                var voice = go.AddComponent<PlayerVoiceChat>();
                voice.Configure(_ => { }, id => id == 7, codec);
                voice.SendMessage("OnApplicationFocus", true);
                voice.SetOnline(true);
                voice.SetPushToTalk(true);
                Assert.That(codec.Starts, Is.Zero, "Joining a room cannot start voice.");
                voice.SetVoiceEnabled(true);
                Assert.That(codec.Starts, Is.Zero, "Opting in alone cannot start voice.");
                voice.SetPushToTalk(true);
                Assert.That(voice.IsRecording, Is.True);
                voice.SetTyping(true);
                Assert.That(voice.IsRecording, Is.False);
                voice.SetPushToTalk(true);
                Assert.That(codec.Starts, Is.EqualTo(1), "Typing blocks another capture start.");
                voice.SetTyping(false);
                Assert.That(voice.IsRecording, Is.False, "Leaving text input cannot resume capture.");
                voice.SetPushToTalk(true);
                Assert.That(codec.Starts, Is.EqualTo(2));
                voice.SetMasterMuted(true);
                Assert.That(voice.IsRecording, Is.False);
                voice.SetMasterMuted(false);
                Assert.That(voice.Receive(999, new byte[] { 1 }), Is.False, "An unauthenticated speaker cannot play audio.");
                Assert.That(voice.Receive(7, new byte[] { 1 }), Is.True);
                Assert.That(voice.StreamCount, Is.EqualTo(1));
                voice.SetOnline(false);
                Assert.That(voice.VoiceEnabled, Is.False);
                Assert.That(voice.StreamCount, Is.Zero);
                voice.SetOnline(true);
                voice.SetPushToTalk(true);
                Assert.That(codec.Starts, Is.EqualTo(2), "A new room requires a new opt-in.");
            }
            finally { Object.Destroy(go); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator ChatKeepsBoundedLiteralHistory_AndDropsLateRoomMessages()
        {
            var go = new GameObject("Chat test", typeof(RectTransform), typeof(Canvas));
            try
            {
                var panel = go.AddComponent<OnlineCommsPanel>();
                panel.Build((RectTransform)go.transform);
                panel.SetVisible(true);
                for (int i = 0; i < 25; i++) panel.AddMessage("<color=red>Guest</color>", "<size=500>hello</size> " + i);
                Assert.That(panel.MessageCount, Is.EqualTo(20));
                foreach (var text in go.GetComponentsInChildren<Text>(true).Where(t => t.name == "Chat message"))
                    Assert.That(text.supportRichText, Is.False);
                panel.SetVisible(false);
                panel.AddMessage("Late peer", "Previous room message");
                Assert.That(panel.MessageCount, Is.Zero);
                panel.SetVisible(true);
                Assert.That(panel.MessageCount, Is.Zero);
            }
            finally { Object.Destroy(go); }
            yield return null;
        }
    }
}
