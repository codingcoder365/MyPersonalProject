using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using Steamworks;
#endif

namespace LiarsDen.Presentation
{
    /// <summary>Codec boundary permits synthetic tests without touching any microphone.</summary>
    public interface IPlayerVoiceCodec
    {
        bool Available { get; }
        int SampleRate { get; }
        void SetRecording(bool recording);
        int ReadCompressed(Stream destination);
        int Decode(byte[] packet, Stream destination);
    }

    /// <summary>Opt-in Steam voice. A connection or Voice:on never starts capture: a fresh V press is required.</summary>
    [DisallowMultipleComponent]
    public sealed class PlayerVoiceChat : MonoBehaviour
    {
        public const int MaximumPacketBytes = 16 * 1024;
        const int MaximumPeers = 4, PacketsPerSecond = 50, BytesPerSecond = 64 * 1024;
        const int MaximumDecodedBytes = 64 * 1024;
        const float PlaybackGain = .42f;
        sealed class Peer
        {
            public VoicePcmBuffer Buffer;
            public AudioSource Source;
            public AudioClip Clip;
            public float WindowAt, SpeakingUntil;
            public int Packets, Bytes;
        }
        readonly Dictionary<ulong, Peer> peers = new Dictionary<ulong, Peer>();
        readonly HashSet<ulong> playerMuted = new HashSet<ulong>();
        readonly ulong[] removedPeers = new ulong[MaximumPeers];
        readonly byte[] captured = new byte[128 * 1024], decoded = new byte[MaximumDecodedBytes];
        MemoryStream captureStream, decodeStream;
        IPlayerVoiceCodec codec;
        Action<byte[]> send;
        Func<ulong, bool> isSeated;
        int mainThread, sampleRate = 48000;
        bool online, enabledByPlayer, masterMuted, recording, focused = true, externalHold, typingSuppressed;
        float captureStarted, lastCaptureData, outgoingWindow;
        float playbackVolume = 1f;
        int outgoingPackets, outgoingBytes;
        string problem;

        public bool VoiceEnabled => enabledByPlayer;
        public bool IsRecording => recording;
        public bool IsOnline => online;
        public bool MasterMuted => masterMuted;
        public int StreamCount => peers.Count;
        /// <summary>Local received-voice level. One preserves the existing conservative playback gain.</summary>
        public float PlaybackVolume
        {
            get => playbackVolume;
            set
            {
                if (float.IsNaN(value) || float.IsInfinity(value)) return;
                playbackVolume = Mathf.Clamp01(value);
                foreach (var peer in peers.Values)
                    if (peer.Source) peer.Source.volume = PlaybackGain * playbackVolume;
            }
        }
        public string Status => !online ? "Voice available at an online table" : !enabledByPlayer ? "Voice: off"
            : masterMuted ? "Voice muted" : !string.IsNullOrEmpty(problem) ? problem : recording ? "Talking · release V to stop" : "Voice: on · hold V to talk";

        void Awake()
        {
            mainThread = Thread.CurrentThread.ManagedThreadId;
            focused = Application.isFocused;
            captureStream = new MemoryStream(captured, 0, captured.Length, true, true);
            decodeStream = new MemoryStream(decoded, 0, decoded.Length, true, true);
            codec = new SteamVoiceCodec();
            // Do not query microphone hardware, start recording, or persist consent here.
        }

        public void Configure(Action<byte[]> sendPacket, Func<ulong, bool> seatedPlayer, IPlayerVoiceCodec testCodec = null)
        {
            SetOnline(false);
            send = sendPacket;
            isSeated = seatedPlayer;
            if (testCodec != null) codec = testCodec;
        }

        public void SetOnline(bool value)
        {
            if (online == value && value) return;
            online = value;
            StopCapture();
            ClearPeers();
            problem = null;
            if (!value) { enabledByPlayer = false; playerMuted.Clear(); }
        }

        public void SetVoiceEnabled(bool value)
        {
            enabledByPlayer = value;
            problem = null;
            StopCapture();
            ClearPeers();
            if (value && !CodecReady()) problem = "Voice unavailable · open Steam and check its microphone settings";
        }

        public void SetMasterMuted(bool value)
        {
            masterMuted = value;
            if (value) { StopCapture(); ClearPeers(); }
        }

        public void SetPlayerMuted(ulong id, bool value)
        {
            if (value) playerMuted.Add(id); else playerMuted.Remove(id);
            RemovePeer(id);
        }

        public bool IsPlayerMuted(ulong id) => playerMuted.Contains(id);
        public bool Speaking(ulong id) => online && enabledByPlayer && !masterMuted && !playerMuted.Contains(id)
            && peers.TryGetValue(id, out var peer) && Time.unscaledTime < peer.SpeakingUntil;

        public void SetTyping(bool value)
        {
            typingSuppressed = value;
            if (value && recording) StopCapture();
        }

        /// <summary>Optional hold-to-talk UI. The caller must forward an explicit pointer/key press, never an automatic state.</summary>
        public void SetPushToTalk(bool held)
        {
            if (!held) { externalHold = false; StopCapture(); return; }
            externalHold = true;
            if (!recording) StartCapture();
        }

        bool CodecReady()
        {
            try { return codec != null && codec.Available; }
            catch (Exception) { return false; }
        }

        bool Allowed(ulong id)
        {
            if (id == 0 || isSeated == null) return false;
            try { return isSeated(id); }
            catch (Exception) { return false; }
        }

        void Update()
        {
            if (!online || !enabledByPlayer || masterMuted || !focused || !CodecReady())
            {
                if (recording || externalHold) StopCapture();
                if ((!online || !CodecReady()) && peers.Count > 0) ClearPeers();
                return;
            }
            int remove = 0;
            foreach (var pair in peers) if (!Allowed(pair.Key)) removedPeers[remove++] = pair.Key;
            for (int i = 0; i < remove; i++) RemovePeer(removedPeers[i]);
            var keyboard = Keyboard.current;
            bool held = keyboard != null && keyboard.vKey.isPressed;
            bool typing = typingSuppressed || (EventSystem.current && EventSystem.current.currentSelectedGameObject &&
                EventSystem.current.currentSelectedGameObject.GetComponent<InputField>());
            if (recording && ((!held && !externalHold) || typing)) StopCapture();
            if (!recording && !typing && keyboard != null && keyboard.vKey.wasPressedThisFrame) StartCapture();
            if (!recording) return;
            try
            {
                captureStream.Position = 0; captureStream.SetLength(0);
                int count = codec.ReadCompressed(captureStream);
                if (count <= 0)
                {
                    if (Time.unscaledTime - Math.Max(captureStarted, lastCaptureData) > 2.5f)
                        problem = "No microphone audio · check Steam input settings";
                    return;
                }
                lastCaptureData = Time.unscaledTime;
                problem = null;
                if (count > MaximumPacketBytes || count != captureStream.Length) return;
                if (Time.unscaledTime - outgoingWindow >= 1) { outgoingWindow = Time.unscaledTime; outgoingPackets = outgoingBytes = 0; }
                if (++outgoingPackets > PacketsPerSecond || (outgoingBytes += count) > BytesPerSecond) return;
                var packet = new byte[count];
                Buffer.BlockCopy(captured, 0, packet, 0, count);
                send?.Invoke(packet); // Main thread; immutable exact-length buffer owned by this send.
            }
            catch (Exception)
            {
                problem = "Voice unavailable · check Steam input settings";
                StopCapture();
            }
        }

        void StartCapture()
        {
            if (recording || !online || !enabledByPlayer || masterMuted || !focused || typingSuppressed || !isActiveAndEnabled || send == null || !CodecReady()) return;
            try
            {
                DiscardPendingCapture();
                recording = true;
                codec.SetRecording(true); // The only start call: reached only from an explicit fresh PTT press.
                captureStarted = lastCaptureData = Time.unscaledTime;
                problem = null;
            }
            catch (Exception) { problem = "Microphone unavailable · check Steam input settings"; StopCapture(); }
        }

        void StopCapture()
        {
            externalHold = false;
            if (recording)
            {
                try { codec.SetRecording(false); }
                catch (Exception) { /* Steam may already be shutting down. Never retry a start. */ }
                recording = false;
                DiscardPendingCapture();
            }
            if (captureStream != null) { captureStream.Position = 0; captureStream.SetLength(0); }
            Array.Clear(captured, 0, captured.Length);
        }

        void DiscardPendingCapture()
        {
            if (captureStream == null || !CodecReady()) return;
            try
            {
                for (int i = 0; i < 4; i++)
                {
                    captureStream.Position = 0; captureStream.SetLength(0);
                    if (codec.ReadCompressed(captureStream) <= 0) break;
                }
            }
            catch (Exception) { }
            captureStream.Position = 0; captureStream.SetLength(0);
        }

        /// <summary>Bridge supplies the authenticated Steam identity. Call on Unity's main thread only.</summary>
        public bool Receive(ulong authenticatedSenderId, byte[] packet)
        {
            if (Thread.CurrentThread.ManagedThreadId != mainThread || !online || !enabledByPlayer || masterMuted || !isActiveAndEnabled ||
                packet == null || packet.Length == 0 || packet.Length > MaximumPacketBytes ||
                playerMuted.Contains(authenticatedSenderId) || !Allowed(authenticatedSenderId) || !CodecReady()) return false;
            if (!peers.TryGetValue(authenticatedSenderId, out var peer))
            {
                if (peers.Count >= MaximumPeers) return false;
                peer = new Peer { WindowAt = Time.unscaledTime };
                peers.Add(authenticatedSenderId, peer);
            }
            float now = Time.unscaledTime;
            if (now - peer.WindowAt >= 1) { peer.WindowAt = now; peer.Packets = peer.Bytes = 0; }
            if (++peer.Packets > PacketsPerSecond || (peer.Bytes += packet.Length) > BytesPerSecond) return false;
            try
            {
                sampleRate = Mathf.Clamp(codec.SampleRate, 11025, 48000);
                decodeStream.Position = 0; decodeStream.SetLength(0);
                int bytes = codec.Decode(packet, decodeStream);
                if (bytes <= 0 || bytes > MaximumDecodedBytes || (bytes & 1) != 0 || bytes != decodeStream.Length) return false;
                if (peer.Buffer == null) CreatePlayback(peer, authenticatedSenderId);
                float peak = peer.Buffer.WritePcm16(decoded, 0, bytes);
                if (peak > .008f) peer.SpeakingUntil = now + Math.Min(.35f, bytes / (sampleRate * 2f)) + .08f;
                return true;
            }
            catch (Exception) { return false; } // Malformed/compressed input never escapes into the game loop.
        }

        void CreatePlayback(Peer peer, ulong id)
        {
            peer.Buffer = new VoicePcmBuffer(sampleRate * 35 / 100, sampleRate * 6 / 100);
            peer.Clip = AudioClip.Create("Player voice " + id, sampleRate, 1, sampleRate, true, peer.Buffer.Read);
            peer.Source = gameObject.AddComponent<AudioSource>();
            peer.Source.playOnAwake = false; peer.Source.loop = true; peer.Source.spatialBlend = 0;
            peer.Source.priority = 170; peer.Source.volume = PlaybackGain * playbackVolume; peer.Source.clip = peer.Clip;
            peer.Source.Play();
        }

        void RemovePeer(ulong id)
        {
            if (!peers.TryGetValue(id, out var peer)) return;
            peer.Buffer?.Clear();
            if (peer.Source) { peer.Source.mute = true; peer.Source.Stop(); peer.Source.clip = null; Destroy(peer.Source); }
            if (peer.Clip) Destroy(peer.Clip);
            peers.Remove(id);
        }

        void ClearPeers()
        {
            int count = 0; foreach (var id in peers.Keys) removedPeers[count++] = id;
            for (int i = 0; i < count; i++) RemovePeer(removedPeers[i]);
            if (decoded != null) Array.Clear(decoded, 0, decoded.Length);
        }

        void OnApplicationFocus(bool value) { focused = value; if (!value) { StopCapture(); ClearPeers(); } }
        void OnApplicationPause(bool value) { if (value) { StopCapture(); ClearPeers(); } }
        void OnDisable() { enabledByPlayer = false; StopCapture(); ClearPeers(); }
        void OnApplicationQuit() { StopCapture(); ClearPeers(); }
        void OnDestroy() { StopCapture(); ClearPeers(); captureStream?.Dispose(); decodeStream?.Dispose(); }

        sealed class SteamVoiceCodec : IPlayerVoiceCodec
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            public bool Available => SteamClient.IsValid && SteamClient.IsLoggedOn;
            public int SampleRate => 48000;
            public void SetRecording(bool value) => SteamUser.VoiceRecord = value;
            public int ReadCompressed(Stream destination) => SteamUser.ReadVoiceData(destination);
            public int Decode(byte[] packet, Stream destination)
            {
                SteamUser.SampleRate = 48000;
                return SteamUser.DecompressVoice(packet, destination);
            }
#else
            public bool Available => false;
            public int SampleRate => 48000;
            public void SetRecording(bool value) { }
            public int ReadCompressed(Stream destination) => 0;
            public int Decode(byte[] packet, Stream destination) => 0;
#endif
        }
    }
}
