using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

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
            public int Decode(byte[] packet, Stream destination)
            { destination.Write(new byte[] { 0, 32, 0, 32, 0, 32, 0, 32 }, 0, 8); return 8; }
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

        [UnityTest]
        public IEnumerator VoiceDrawerUsesCurrentRoster_ClosesChat_AndDropsRemovedPlayers()
        {
            var go = new GameObject("Voice options test", typeof(RectTransform), typeof(Canvas));
            var previousKeyboard = Keyboard.current;
            var settings = InputSystem.settings;
            var previousUpdateMode = settings.updateMode;
            var previousBackground = settings.backgroundBehavior;
            var previousEditorInput = settings.editorInputBehaviorInPlayMode;
            Keyboard keyboard = null;
            try
            {
                // The test runner need not focus Game view. Configure routing before adding the
                // device, otherwise the Input System may disable it or send its events to editor buffers.
                settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                settings.updateMode = InputSettings.UpdateMode.ProcessEventsInDynamicUpdate;
                keyboard = InputSystem.AddDevice<Keyboard>();
                // Prime edge tracking on a released synthetic device. Its first query after a fast
                // injected press can otherwise miss that edge in the Input System's fallback path.
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                InputSystem.Update();
                Assert.That(InputState.currentUpdateType, Is.EqualTo(InputUpdateType.Dynamic), "Synthetic input must use the player state buffers.");
                Assert.That(keyboard.enabled, Is.True, "The fixture keyboard must remain enabled without Game view focus.");
                _ = keyboard.escapeKey.wasPressedThisFrame;
                var panel = go.AddComponent<OnlineCommsPanel>();
                panel.Build((RectTransform)go.transform); panel.SetVisible(true);
                var root = go.transform.Find("Online Chat and Voice");
                var drawer = root.Find("Voice settings");
                var row = drawer.Find("Voice peer 0");
                var mute = row.Find("Mute player").GetComponent<Button>();
                int requests = 0, optIns = 0, volumeChanges = 0; ulong requestedId = 0; bool requestedMute = false;
                panel.OnPeerMute = (id, muted) => { requests++; requestedId = id; requestedMute = muted; };
                panel.OnVoiceEnabled = _ => optIns++;
                panel.OnVoiceVolume = _ => volumeChanges++;
                panel.SetVoicePeers(new[] {
                    new VoicePeerStatus(0, "Invalid", true, false),
                    new VoicePeerStatus(7, "<b>Guest</b>", true, false),
                    new VoicePeerStatus(7, "Duplicate", false, false),
                    new VoicePeerStatus(9, "Quiet player", false, true) });
                Assert.That(row.Find("Name").GetComponent<Text>().supportRichText, Is.False);
                Assert.That(row.Find("Name").GetComponent<Text>().text, Is.EqualTo("‹b›Guest‹/b›"));
                Assert.That(row.Find("Status").GetComponent<Text>().text, Is.EqualTo("Talking"));
                Assert.That(drawer.Find("Voice peer 1/Status").GetComponent<Text>().text, Is.EqualTo("Muted"));
                Assert.That(drawer.Find("Voice peer 2").gameObject.activeSelf, Is.False);
                root.Find("Chat toggle").GetComponent<Button>().onClick.Invoke();
                Assert.That(panel.Focused, Is.True, "Pending chat refocus also suppresses push-to-talk.");
                root.Find("Voice options").GetComponent<Button>().onClick.Invoke();
                Assert.That(panel.VoiceOptionsOpen, Is.True);
                Assert.That(panel.Focused, Is.False);
                Assert.That(root.Find("Expanded table chat").gameObject.activeSelf, Is.False);
                mute.onClick.Invoke();
                Assert.That(requests, Is.EqualTo(1)); Assert.That(requestedId, Is.EqualTo(7UL)); Assert.That(requestedMute, Is.True);
                panel.SetVoicePeers(new[] { new VoicePeerStatus(7, "<b>Guest</b>", true, true) });
                Assert.That(drawer.Find("Voice peer 0"), Is.SameAs(row), "Speaking/mute updates reuse the same UI row.");
                Assert.That(row.Find("Status").GetComponent<Text>().text, Is.EqualTo("Muted"));
                mute.onClick.Invoke();
                Assert.That(requests, Is.EqualTo(2)); Assert.That(requestedMute, Is.False);
                var slider = drawer.Find("Received voice volume").GetComponent<Slider>();
                panel.SetVoiceVolume(.5f);
                Assert.That(volumeChanges, Is.Zero, "Controller sync must not echo a slider callback.");
                slider.value = .25f; Assert.That(volumeChanges, Is.EqualTo(1));
                Assert.That(drawer.Find("Received volume value").GetComponent<Text>().text, Is.EqualTo("25%"));
                Assert.That(optIns, Is.Zero, "Opening settings and changing playback controls never enables a microphone.");
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
                InputSystem.Update();
                keyboard.MakeCurrent(); // Native editor input must not select a different keyboard for this assertion.
                Assert.That(keyboard.escapeKey.wasPressedThisFrame, Is.True, "The synthetic keyboard must deliver a fresh Escape edge.");
                panel.SendMessage("Update");
                Assert.That(panel.VoiceOptionsOpen, Is.False);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState()); InputSystem.Update();
                root.Find("Voice options").GetComponent<Button>().onClick.Invoke();
                panel.SetVoicePeers(new VoicePeerStatus[0]); mute.onClick.Invoke();
                Assert.That(requests, Is.EqualTo(2), "A removed row cannot mute a stale identity.");
                panel.SetVisible(false);
                panel.SetVoicePeers(new[] { new VoicePeerStatus(11, "Late packet", true, false) });
                panel.SetVisible(true);
                Assert.That(panel.VoiceOptionsOpen, Is.False);
                Assert.That(row.gameObject.activeSelf, Is.False, "A new room cannot inherit the previous roster.");
                root.Find("Voice options").GetComponent<Button>().onClick.Invoke();
                root.Find("Chat toggle").GetComponent<Button>().onClick.Invoke();
                Assert.That(panel.VoiceOptionsOpen, Is.False, "Opening chat closes voice settings too.");
            }
            finally
            {
                if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
                settings.updateMode = previousUpdateMode;
                settings.editorInputBehaviorInPlayMode = previousEditorInput;
                settings.backgroundBehavior = previousBackground;
                if (previousKeyboard != null && previousKeyboard.added) previousKeyboard.MakeCurrent();
                Object.Destroy(go);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator SpectatorVoiceExplainsUnavailableControls_AndSeatReturnNeedsFreshOptIn()
        {
            var go = new GameObject("Spectator voice options test", typeof(RectTransform), typeof(Canvas));
            try
            {
                var panel = go.AddComponent<OnlineCommsPanel>();
                panel.Build((RectTransform)go.transform); panel.SetVisible(true);
                var codec = new FakeCodec();
                var voice = go.AddComponent<PlayerVoiceChat>();
                voice.Configure(_ => { }, id => id == 7, codec);
                voice.SendMessage("OnApplicationFocus", true);
                int optIns = 0, peerMutes = 0;
                panel.OnVoiceEnabled = value => { optIns++; voice.SetVoiceEnabled(value); };
                panel.OnPeerMute = (_, __) => peerMutes++;
                panel.SetVoiceAvailable(false);
                panel.SetVoiceStatus(voice.VoiceEnabled, voice.IsRecording, voice.Status);
                panel.SetVoicePeers(new[] { new VoicePeerStatus(7, "Seated guest", false, false) });
                var root = go.transform.Find("Online Chat and Voice");
                var optIn = root.Find("Voice opt-in").GetComponent<Button>();
                var drawer = root.Find("Voice settings");
                var peerMute = drawer.Find("Voice peer 0/Mute player").GetComponent<Button>();
                Assert.That(optIn.interactable, Is.False);
                Assert.That(optIn.GetComponentInChildren<Text>().text, Does.Contain("players only"));
                root.Find("Voice options").GetComponent<Button>().onClick.Invoke();
                Assert.That(panel.VoiceOptionsOpen, Is.True, "Playback settings remain discoverable while watching.");
                Assert.That(drawer.Find("Voice status").GetComponent<Text>().text, Is.EqualTo("Voice is for seated players."));
                Assert.That(peerMute.interactable, Is.False);
                optIn.onClick.Invoke(); peerMute.onClick.Invoke();
                Assert.That(optIns, Is.Zero, "A stale click cannot opt a spectator into voice.");
                Assert.That(peerMutes, Is.Zero, "Unavailable receive controls cannot pretend to change mute state.");
                Assert.That(codec.Starts, Is.Zero);

                voice.SetOnline(true);
                panel.SetVoiceAvailable(true);
                panel.SetVoiceStatus(voice.VoiceEnabled, voice.IsRecording, voice.Status);
                Assert.That(optIn.interactable, Is.True);
                Assert.That(peerMute.interactable, Is.True);
                Assert.That(voice.VoiceEnabled, Is.False, "Obtaining a seat is not microphone consent.");
                optIn.onClick.Invoke();
                Assert.That(optIns, Is.EqualTo(1));
                Assert.That(voice.VoiceEnabled, Is.True);
                Assert.That(codec.Starts, Is.Zero, "Explicit opt-in still requires a fresh push-to-talk press.");

                voice.SetOnline(false); panel.SetVoiceAvailable(false);
                panel.SetVoiceStatus(voice.VoiceEnabled, voice.IsRecording, voice.Status);
                panel.SetVoicePeers(new[] { new VoicePeerStatus(7, "Seated guest", true, false) });
                Assert.That(peerMute.interactable, Is.False, "Roster refresh cannot re-enable unavailable controls.");
                panel.SetVisible(false);
                panel.SetVoiceAvailable(true); optIn.onClick.Invoke();
                Assert.That(optIns, Is.EqualTo(1), "A hidden previous-room button cannot enable voice.");
                Assert.That(voice.VoiceEnabled, Is.False);
                Assert.That(codec.Starts, Is.Zero);
            }
            finally { Object.Destroy(go); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator ReceiveVolumeAppliesToExistingAndNewStreams_WithoutStartingCapture()
        {
            var go = new GameObject("Synthetic receive volume test");
            try
            {
                var codec = new FakeCodec();
                var voice = go.AddComponent<PlayerVoiceChat>();
                voice.Configure(_ => { }, id => id == 7 || id == 9, codec);
                voice.SendMessage("OnApplicationFocus", true);
                voice.SetOnline(true); voice.SetVoiceEnabled(true);
                Assert.That(voice.PlaybackVolume, Is.EqualTo(1));
                Assert.That(voice.Receive(7, new byte[] { 1 }), Is.True);
                var first = go.GetComponents<AudioSource>().Single(s => s.clip);
                Assert.That(first.volume, Is.EqualTo(.42f).Within(.0001f));
                Assert.That(voice.Speaking(7), Is.True);
                voice.PlaybackVolume = .25f;
                Assert.That(first.volume, Is.EqualTo(.105f).Within(.0001f));
                Assert.That(voice.Receive(9, new byte[] { 1 }), Is.True);
                foreach (var source in go.GetComponents<AudioSource>().Where(s => s.clip))
                    Assert.That(source.volume, Is.EqualTo(.105f).Within(.0001f));
                voice.PlaybackVolume = float.NaN; voice.PlaybackVolume = float.PositiveInfinity;
                Assert.That(voice.PlaybackVolume, Is.EqualTo(.25f), "Invalid levels cannot poison AudioSource volume.");
                voice.PlaybackVolume = -1;
                foreach (var source in go.GetComponents<AudioSource>().Where(s => s.clip)) Assert.That(source.volume, Is.Zero);
                voice.PlaybackVolume = 2;
                Assert.That(voice.PlaybackVolume, Is.EqualTo(1));
                voice.SetPlayerMuted(7, true);
                Assert.That(first.clip, Is.Null, "Muting stops the already-buffered stream immediately.");
                Assert.That(voice.Speaking(7), Is.False);
                Assert.That(voice.Receive(7, new byte[] { 1 }), Is.False);
                Assert.That(voice.Receive(123, new byte[] { 1 }), Is.False);
                Assert.That(codec.Starts, Is.Zero, "Receive, volume and per-player mute never start capture.");
                voice.SetOnline(false);
                Assert.That(voice.StreamCount, Is.Zero);
                Assert.That(voice.VoiceEnabled, Is.False);
            }
            finally { Object.Destroy(go); }
            yield return null;
        }
    }
}
