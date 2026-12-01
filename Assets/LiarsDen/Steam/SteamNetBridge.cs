using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using LiarsDen.Core;
using LiarsDen.Net;
using UnityEngine;
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
using Steamworks;
using Steamworks.Data;
#endif

namespace LiarsDen.Steam
{
    public sealed class LobbySummary
    {
        public LobbySummary() { }
        public LobbySummary(ulong id, string name, string code, GameMode mode, string punishment, int members, bool development)
        { Id=id; Name=name; Code=code; Mode=mode; Punishment=punishment; Members=members; IsDevelopment=development; }
        public ulong Id { get; internal set; }
        public string Name { get; internal set; }
        public string Code { get; internal set; }
        public string Punishment { get; internal set; }
        public GameMode Mode { get; internal set; }
        public int Members { get; internal set; }
        public bool IsDevelopment { get; internal set; }
    }

    public readonly struct VoiceParticipant
    {
        public readonly ulong Id;
        public readonly string Name;
        public VoiceParticipant(ulong id, string name) { Id=id; Name=name; }
    }

    /// <summary>
    /// Steam-authenticated, host-authoritative transport. All callbacks and HostSession access stay on
    /// Unity's main thread. The controller owns Host.Tick and creates a ClientSession for MessageReceived.
    /// Attaching this component does not initialize Steam, list rooms, or publish a lobby.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SteamNetBridge : MonoBehaviour, IPeerTransport
    {
        const int VirtualPort = 23872, OperationTimeoutMs = 15000;
        public HostSession Host { get; private set; }
        public SteamBootstrap Bootstrap { get; private set; }
        public string RoomCode { get; private set; } = "";
        public bool IsHost { get; private set; }
        public bool IsConnected { get; private set; }
        public string LastError { get; private set; }
        public bool IsBusy { get; private set; }
        public ulong LobbyId { get; private set; }
        public ulong LocalSteamId { get; private set; }
        public int LobbyMemberCount { get; private set; }
        public int LobbyMembershipVersion { get; private set; }
        public event Action<string> MessageReceived;
        public event Action<ulong, byte[]> VoiceReceived;
        public event Action<string> ErrorReceived;
        public event Action Disconnected;

#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        Lobby? lobby;
        SocketManager socket;
        ConnectionManager client;
        TaskCompletionSource<bool> connecting;
        readonly Dictionary<int, Peer> peers = new Dictionary<int, Peer>();
        readonly Dictionary<uint, Peer> nativePeers = new Dictionary<uint, Peer>();
        readonly Dictionary<ulong, Lobby> listed = new Dictionary<ulong, Lobby>();
        readonly HashSet<ulong> members = new HashSet<ulong>();
        readonly ulong[] previousMembers = new ulong[4];
        readonly HashSet<ulong> seated = new HashSet<ulong>();
        readonly Dictionary<ulong, SteamPacketPolicy.RateBudget> remoteVoice = new Dictionary<ulong, SteamPacketPolicy.RateBudget>();
        SteamPacketPolicy.RateBudget outgoingVoice = new SteamPacketPolicy.RateBudget(50, 65536);
        SteamPacketPolicy.RateBudget hostMessages = new SteamPacketPolicy.RateBudget(100, 1024 * 1024);
        ulong hostId, desiredLobbyId;
        int epoch, nextPeer = 1, publishedLobbyVersion = -1;
        bool subscribed, publishingGame, leaving;
        double nextMetadataPoll;

        sealed class Peer
        {
            public int Id;
            public ulong SteamId;
            public Connection Connection;
            public readonly SteamPacketPolicy.RateBudget Json = new SteamPacketPolicy.RateBudget(40, 131072);
            public readonly SteamPacketPolicy.RateBudget Voice = new SteamPacketPolicy.RateBudget(50, 65536);
            public readonly SteamPacketPolicy.RateBudget Outgoing = new SteamPacketPolicy.RateBudget(100, 1024 * 1024);
        }
#endif

        public bool Initialize(out string error)
        {
            if (Bootstrap == null)
            {
                Bootstrap = GetComponent<SteamBootstrap>();
                if (Bootstrap == null) Bootstrap = gameObject.AddComponent<SteamBootstrap>();
                Bootstrap.BeforeShutdown += OnSteamShutdown;
            }
            if (!Bootstrap.TryInitialize(out error)) { Report(error); return false; }
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            LocalSteamId = SteamClient.SteamId;
            if (!subscribed)
            {
                SteamMatchmaking.OnLobbyDataChanged += OnLobbyData;
                SteamMatchmaking.OnLobbyMemberJoined += OnMemberChanged;
                SteamMatchmaking.OnLobbyMemberLeave += OnMemberChanged;
                SteamMatchmaking.OnLobbyMemberDisconnected += OnMemberChanged;
                SteamMatchmaking.OnLobbyMemberKicked += OnMemberRemoved;
                SteamMatchmaking.OnLobbyMemberBanned += OnMemberRemoved;
                subscribed = true;
            }
#endif
            LastError = null;
            return true;
        }

        public async Task<LobbySummary[]> ListLobbiesAsync()
        {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            if (!Ready() || IsBusy) return Array.Empty<LobbySummary>();
            IsBusy = true; int ticket = epoch;
            try
            {
                var request = SteamMatchmaking.LobbyList
                    .WithKeyValue("racket_project", SteamPacketPolicy.ProjectId)
                    .WithKeyValue("racket_protocol", SteamPacketPolicy.ProtocolVersion)
                    .WithKeyValue("racket_scope", SteamPacketPolicy.Scope(Bootstrap.AppId))
                    .WithKeyValue("racket_state", "lobby").WithMaxResults(30).FilterDistanceWorldwide().RequestAsync();
                if (await Task.WhenAny(request, Task.Delay(OperationTimeoutMs)) != request)
                { if (ticket == epoch) Report("Steam room search timed out. Try again."); return Array.Empty<LobbySummary>(); }
                var result = await request;
                if (ticket != epoch || !Ready(false)) return Array.Empty<LobbySummary>();
                listed.Clear(); var summaries = new List<LobbySummary>();
                if (result != null) foreach (var room in result)
                {
                    if (!ValidRoom(room) || room.MemberCount >= 4 || room.GetData("racket_state") != "lobby") continue;
                    ulong id = room.Id; listed[id] = room;
                    summaries.Add(new LobbySummary { Id = id, Name = Protocol.CleanName(room.GetData("racket_name")),
                        Code = room.GetData("racket_code"), Members = room.MemberCount,
                        Mode = room.GetData("racket_mode") == "poker" ? GameMode.Poker : GameMode.Deck,
                        Punishment = room.GetData("racket_punishment") == "moonshine" ? "moonshine" : "revolver",
                        IsDevelopment = Bootstrap.IsDevelopmentApp });
                }
                LastError = null; return summaries.ToArray();
            }
            catch (Exception ex) { if (ticket == epoch) Report("Steam room search failed: " + ex.Message); return Array.Empty<LobbySummary>(); }
            finally { if (ticket == epoch) IsBusy = false; }
#else
            await Task.CompletedTask; Report("Steam online requires Windows 64-bit."); return Array.Empty<LobbySummary>();
#endif
        }

        public async Task<bool> CreateLobbyAsync(string hostName, string emoji, GameMode mode, string punishment)
        {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            if (!Ready() || IsBusy) return false;
            ResetRoom(false); IsBusy = true; int ticket = epoch;
            try
            {
                var request = SteamMatchmaking.CreateLobbyAsync(4);
                if (await Task.WhenAny(request, Task.Delay(OperationTimeoutMs)) != request)
                { _ = LeaveLateCreatedLobby(request); if (ticket == epoch) Report("Steam room creation timed out. Try again."); return false; }
                var created = await request;
                if (ticket != epoch || !Ready(false)) { if (SteamClient.IsValid && created.HasValue) created.Value.Leave(); return false; }
                if (!created.HasValue) { Report("Steam could not create a room."); return false; }
                lobby = created; LobbyId = created.Value.Id; hostId = LocalSteamId; IsHost = true;
                Host = new HostSession(this) { HostPlays = true, HostName = hostName, HostEmoji = emoji, Mode = mode, Punishment = punishment };
                RoomCode = Host.Code;
                var room = created.Value;
                room.SetJoinable(false);
                if (!room.SetData("racket_project", SteamPacketPolicy.ProjectId)
                    || !room.SetData("racket_protocol", SteamPacketPolicy.ProtocolVersion)
                    || !room.SetData("racket_scope", SteamPacketPolicy.Scope(Bootstrap.AppId))
                    || !room.SetData("racket_code", RoomCode)) throw new InvalidOperationException("Room metadata could not be published.");
                socket = SteamNetworkingSockets.CreateRelaySocket(VirtualPort, new HostCallbacks(this, ticket));
                if ((uint)socket.Socket == 0) throw new InvalidOperationException("Steam relay listener could not be created.");
                RefreshMembers(); PublishRoom(true);
                if (!room.SetPublic() || !room.SetJoinable(true)) throw new InvalidOperationException("Room could not be made joinable.");
                IsConnected = true; LastError = null; return true;
            }
            catch (Exception ex) { if (ticket == epoch) { Report("Steam hosting failed: " + ex.Message); ResetRoom(false); } return false; }
            finally { if (ticket == epoch) IsBusy = false; }
#else
            await Task.CompletedTask; Report("Steam online requires Windows 64-bit."); return false;
#endif
        }

        public async Task<bool> JoinLobbyAsync(ulong lobbyId)
        {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            if (!Ready() || IsBusy) return false;
            // Only join rooms returned by our namespace-filtered browser. Never join arbitrary Spacewar IDs.
            if (!listed.TryGetValue(lobbyId, out var candidate) || !ValidRoom(candidate))
            { Report("Refresh the room list, then choose a compatible The Racket room."); return false; }
            ResetRoom(false); IsBusy = true; int ticket = epoch; desiredLobbyId = lobbyId;
            try
            {
                var request = candidate.Join();
                if (await Task.WhenAny(request, Task.Delay(OperationTimeoutMs)) != request)
                {
                    _ = LeaveLateJoinedLobby(request, candidate);
                    if (ticket == epoch) { Report("Steam room join timed out. Try again."); ResetRoom(false); }
                    return false;
                }
                var result = await request;
                if (ticket != epoch || !Ready(false))
                {
                    if (ticket == epoch) ResetRoom(false);
                    if (SteamClient.IsValid && result == RoomEnter.Success && MayLeaveCompletedJoin(candidate.Id)) candidate.Leave();
                    return false;
                }
                if (result != RoomEnter.Success) { desiredLobbyId = 0; Report("Steam could not join this room (" + result + "). Refresh the room list."); return false; }
                lobby = candidate; LobbyId = candidate.Id;
                if (!ValidRoom(candidate) || candidate.Owner.Id == LocalSteamId || candidate.GetData("racket_state") != "lobby")
                    throw new InvalidOperationException("The table started or changed while you were joining. Find another open table.");
                hostId = candidate.Owner.Id; RoomCode = candidate.GetData("racket_code");
                RefreshMembers(); RefreshSeated();
                connecting = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                var connectionReady = connecting.Task;
                client = SteamNetworkingSockets.ConnectRelay((SteamId)hostId, VirtualPort, new ClientCallbacks(this, ticket));
                if (await Task.WhenAny(connectionReady, Task.Delay(OperationTimeoutMs)) != connectionReady)
                    throw new InvalidOperationException("The host did not answer the Steam relay connection.");
                bool connected = await connectionReady;
                if (ticket != epoch) return false;
                if (!connected) throw new InvalidOperationException("The host rejected or closed the connection.");
                LastError = null; return true;
            }
            catch (Exception ex) { if (ticket == epoch) { Report("Steam join failed: " + ex.Message); ResetRoom(false); } return false; }
            finally { if (ticket == epoch) IsBusy = false; }
#else
            await Task.CompletedTask; Report("Steam online requires Windows 64-bit."); return false;
#endif
        }

        public void SendToHost(string text)
        {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            if (!IsConnected || IsHost || client == null) return;
            var packet = SteamPacketPolicy.EncodeJson(text);
            if (packet != null) client.Connection.SendMessage(packet, SendType.Reliable | SendType.NoNagle);
#endif
        }

        public void Send(int connection, string text)
        {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            if (!IsHost || !peers.TryGetValue(connection, out var peer)) return;
            var packet = SteamPacketPolicy.EncodeJson(text);
            if (packet != null && peer.Outgoing.Accept(packet.Length, Time.realtimeSinceStartupAsDouble))
                peer.Connection.SendMessage(packet, SendType.Reliable | SendType.NoNagle);
#endif
        }

        public void Close(int connection)
        {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            if (peers.TryGetValue(connection, out var peer)) DropPeer(peer, "Game session closed");
#endif
        }

        public void SendVoice(byte[] compressed)
        {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            if (!IsConnected || !IsSeatedPlayer(LocalSteamId) || compressed == null
                || compressed.Length > SteamPacketPolicy.MaxVoiceBytes
                || !outgoingVoice.Accept(compressed.Length, Time.realtimeSinceStartupAsDouble)) return;
            var packet = SteamPacketPolicy.EncodeVoice(compressed, IsHost ? LocalSteamId : 0);
            if (packet == null) return;
            if (IsHost) BroadcastVoice(packet, LocalSteamId);
            else client?.Connection.SendMessage(packet, SendType.Unreliable | SendType.NoDelay);
#endif
        }

        public bool IsSeatedPlayer(ulong steamId)
        {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            if (steamId == 0 || !members.Contains(steamId)) return false;
            if (!IsHost) return seated.Contains(steamId);
            if (Host == null) return false;
            if (steamId == LocalSteamId) return Host.HostPlays;
            var candidates = Host.InGame ? Host.Peers : Host.SeatedInLobby();
            foreach (var p in candidates)
                if (p.Connected && (!Host.InGame || p.Seat >= 0)
                    && p.ClientId == steamId.ToString(CultureInfo.InvariantCulture)) return true;
#endif
            return false;
        }

        /// <summary>Only Steam-authenticated, currently seated remote participants may appear in voice controls.</summary>
        public List<VoiceParticipant> VoiceParticipants()
        {
            var result = new List<VoiceParticipant>(4);
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            if (!IsConnected || lobby == null || !Ready(false)) return result;
            foreach (var member in lobby.Value.Members)
            {
                ulong id = member.Id;
                if (id != LocalSteamId && IsSeatedPlayer(id))
                    result.Add(new VoiceParticipant(id, Protocol.CleanName(member.Name)));
                if (result.Count == 4) break;
            }
            result.Sort((a,b)=>a.Id.CompareTo(b.Id));
#endif
            return result;
        }

        void Update()
        {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            if (!Ready(false))
            {
                if (lobby.HasValue) { Report("Steam signed out or stopped. Return to the room browser after reconnecting Steam."); ResetRoom(true); }
                return;
            }
            if (lobby == null) return;
            try
            {
                // Never recursively drain a remote queue: a flood cannot monopolize the frame.
                socket?.Receive(32, false); client?.Receive(32, false);
                double now = Time.realtimeSinceStartupAsDouble;
                if (now >= nextMetadataPoll)
                {
                    nextMetadataPoll = now + .5;
                    RefreshMembers();
                    if (lobby == null) return;
                    if ((ulong)lobby.Value.Owner.Id != hostId) { Report("The host left. Steam host migration is not supported; return to the room browser."); ResetRoom(true); return; }
                    if (IsHost) PublishRoom(false); else RefreshSeated();
                }
            }
            catch (Exception ex) { Report("Steam transport stopped: " + ex.Message); ResetRoom(true); }
#endif
        }

        public void LeaveLobby()
        {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            ResetRoom(true);
#else
            Host = null; IsConnected = IsHost = IsBusy = false; RoomCode = ""; LobbyId = 0;
#endif
        }

#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        bool Ready(bool report = true)
        {
            bool ok = Bootstrap != null && Bootstrap.IsInitialized && SteamClient.IsValid && SteamClient.IsLoggedOn;
            if (!ok && report) Report("Open Steam and choose Online before searching for rooms.");
            return ok;
        }
        bool ValidRoom(Lobby room) => room.Owner.Id != 0 && SteamPacketPolicy.MatchesLobby(
            room.GetData("racket_project"), room.GetData("racket_protocol"), room.GetData("racket_scope"),
            Bootstrap.AppId, room.MaxMembers, room.MemberCount, room.GetData("racket_code"));

        async Task LeaveLateCreatedLobby(Task<Lobby?> request)
        {
            try { var late = await request; if (SteamClient.IsValid && late.HasValue) late.Value.Leave(); } catch (Exception) { }
        }
        async Task LeaveLateJoinedLobby(Task<RoomEnter> request, Lobby room)
        {
            try { if (await request == RoomEnter.Success && SteamClient.IsValid && MayLeaveCompletedJoin(room.Id)) room.Leave(); } catch (Exception) { }
        }
        // Steam membership belongs to a lobby, not an async request. A stale completion must never
        // leave that room if a newer attempt is joining it or has already successfully joined it.
        bool MayLeaveCompletedJoin(ulong completedLobbyId) => completedLobbyId != desiredLobbyId && completedLobbyId != LobbyId;

        void PublishRoom(bool force)
        {
            if (lobby == null || Host == null || !IsHost) return;
            if (!force && publishedLobbyVersion == Host.LobbyVersion && publishingGame == Host.InGame) return;
            publishedLobbyVersion = Host.LobbyVersion; publishingGame = Host.InGame;
            var room = lobby.Value;
            room.SetData("racket_name", Host.HostName);
            room.SetData("racket_mode", Host.Mode == GameMode.Poker ? "poker" : "deck");
            room.SetData("racket_punishment", Host.Punishment);
            room.SetData("racket_state", Host.InGame ? "playing" : "lobby");
            room.SetJoinable(!Host.InGame);
            var ids = new List<string>(4);
            foreach (ulong member in members) if (IsSeatedPlayer(member)) ids.Add(member.ToString(CultureInfo.InvariantCulture));
            room.SetData("racket_seats", string.Join(",", ids));
        }

        void RefreshMembers()
        {
            int previousCount = 0;
            foreach (ulong id in members) if (previousCount < previousMembers.Length) previousMembers[previousCount++] = id;
            members.Clear();
            if (lobby != null) foreach (var member in lobby.Value.Members) if (members.Count < 4) members.Add(member.Id);
            bool changed = previousCount != members.Count;
            for (int i = 0; i < previousCount && !changed; i++) changed = !members.Contains(previousMembers[i]);
            LobbyMemberCount = members.Count;
            if (changed) LobbyMembershipVersion++;
            if (lobby == null) return;
            if (IsHost)
            {
                var removed = new List<Peer>();
                foreach (var peer in peers.Values) if (!members.Contains(peer.SteamId)) removed.Add(peer);
                foreach (var peer in removed) DropPeer(peer, "Left the lobby");
            }
        }
        void RefreshSeated()
        {
            seated.Clear();
            if (lobby == null || (ulong)lobby.Value.Owner.Id != hostId) return;
            string raw = lobby.Value.GetData("racket_seats");
            if (raw == null || raw.Length > 84) return;
            foreach (string id in raw.Split(','))
                if (ulong.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out ulong parsed)
                    && members.Contains(parsed) && seated.Count < 4) seated.Add(parsed);
        }
        void OnLobbyData(Lobby changed)
        {
            if (lobby.HasValue && changed.Id == lobby.Value.Id) { nextMetadataPoll = 0; }
        }
        void OnMemberChanged(Lobby changed, Friend member)
        {
            if (!lobby.HasValue || changed.Id != lobby.Value.Id) return;
            RefreshMembers();
            if (!IsHost) RefreshSeated();
            nextMetadataPoll = 0; publishedLobbyVersion = -1;
        }
        void OnMemberRemoved(Lobby changed, Friend member, Friend actor)
        {
            if (!lobby.HasValue || changed.Id != lobby.Value.Id) return;
            if (member.Id == LocalSteamId) { Report("You were removed from the Steam room."); ResetRoom(true); }
            else OnMemberChanged(changed, member);
        }

        void AcceptPeer(Connection connection, ConnectionInfo info, int ticket)
        {
            RefreshMembers();
            if (ticket != epoch || !IsHost || !info.Identity.IsSteamId || lobby == null)
            { connection.Close(false, 0, "Invalid room"); return; }
            ulong id = info.Identity.SteamId;
            if (id == LocalSteamId || !members.Contains(id)) { connection.Close(false, 0, "Not a lobby member"); return; }
            Peer previous = null;
            foreach (var peer in peers.Values) if (peer.SteamId == id) { previous = peer; break; }
            if (previous != null) DropPeer(previous, "Reconnected");
            if (peers.Count >= 3) { connection.Close(false, 0, "Room is full"); return; }
            var added = new Peer { Id = nextPeer++, SteamId = id, Connection = connection };
            peers.Add(added.Id, added); nativePeers[connection.Id] = added;
            if (connection.Accept() != Result.OK) DropPeer(added, "Steam authentication failed");
        }

        void DropPeer(Peer peer, string reason)
        {
            if (!peers.Remove(peer.Id)) return;
            nativePeers.Remove(peer.Connection.Id);
            peer.Connection.Close(false, 0, reason);
            Host?.OnDisconnected(peer.Id, NowMs());
            publishedLobbyVersion = -1;
        }

        static byte[] CopyPacket(IntPtr data, int size)
        {
            if (data == IntPtr.Zero || size <= SteamPacketPolicy.HeaderSize
                || size > SteamPacketPolicy.HeaderSize + SteamPacketPolicy.MaxJsonBytes) return null;
            var packet = new byte[size]; Marshal.Copy(data, packet, 0, size); return packet;
        }

        void ReceiveFromPeer(Connection connection, NetIdentity identity, IntPtr data, int size, int ticket)
        {
            if (ticket != epoch || !IsHost || !identity.IsSteamId || !nativePeers.TryGetValue(connection.Id, out var peer)
                || (ulong)identity.SteamId != peer.SteamId || !members.Contains(peer.SteamId)) return;
            var packet = CopyPacket(data, size);
            if (!SteamPacketPolicy.TryDecode(packet, out byte kind, out var payload)) { DropPeer(peer, "Invalid packet"); return; }
            double now = Time.realtimeSinceStartupAsDouble;
            if (kind == SteamPacketPolicy.JsonKind)
            {
                if (!peer.Json.Accept(payload.Length, now)) { DropPeer(peer, "Message rate exceeded"); return; }
                string text = SteamPacketPolicy.DecodeJson(payload);
                if (!SteamPacketPolicy.TryBindClientJson(text, peer.SteamId, out string bound)) { DropPeer(peer, "Invalid client message"); return; }
                Host?.OnMessage(peer.Id, bound, NowMs());
            }
            else if (kind == SteamPacketPolicy.VoiceToHostKind && IsSeatedPlayer(peer.SteamId))
            {
                if (!peer.Voice.Accept(payload.Length, now)) return;
                EmitVoice(peer.SteamId, payload);
                BroadcastVoice(SteamPacketPolicy.EncodeVoice(payload, peer.SteamId), peer.SteamId);
            }
            else if (kind != SteamPacketPolicy.VoiceToHostKind) DropPeer(peer, "Invalid client packet type");
        }

        void ReceiveFromHost(IntPtr data, int size, int ticket)
        {
            if (ticket != epoch || IsHost || !IsConnected || client == null || lobby == null
                || (ulong)lobby.Value.Owner.Id != hostId) return;
            var packet = CopyPacket(data, size);
            if (!SteamPacketPolicy.TryDecode(packet, out byte kind, out var payload)) { Report("The host sent an invalid packet."); ResetRoom(true); return; }
            if (kind == SteamPacketPolicy.JsonKind)
            {
                if (!hostMessages.Accept(payload.Length, Time.realtimeSinceStartupAsDouble))
                { Report("The host exceeded the message limit."); ResetRoom(true); return; }
                var text = SteamPacketPolicy.DecodeJson(payload);
                if (text != null) MessageReceived?.Invoke(text);
            }
            else if (kind == SteamPacketPolicy.VoiceFromHostKind
                && SteamPacketPolicy.TryReadRelayedVoice(payload, out ulong sender, out var compressed)
                && sender != LocalSteamId && IsSeatedPlayer(sender))
            {
                if (!remoteVoice.TryGetValue(sender, out var budget))
                {
                    if (remoteVoice.Count >= 4) return;
                    remoteVoice.Add(sender, budget = new SteamPacketPolicy.RateBudget(50, 65536));
                }
                if (budget.Accept(compressed.Length, Time.realtimeSinceStartupAsDouble)) EmitVoice(sender, compressed);
            }
        }

        void BroadcastVoice(byte[] packet, ulong except)
        {
            if (packet == null) return;
            foreach (var peer in peers.Values)
                if (peer.SteamId != except && IsSeatedPlayer(peer.SteamId))
                    peer.Connection.SendMessage(packet, SendType.Unreliable | SendType.NoDelay);
        }
        void EmitVoice(ulong sender, byte[] bytes)
        {
            try { VoiceReceived?.Invoke(sender, bytes); }
            catch (Exception ex) { Debug.LogWarning("Voice packet discarded: " + ex.Message); }
        }
        static long NowMs() => (long)(Time.realtimeSinceStartupAsDouble * 1000.0);

        void ResetRoom(bool notify)
        {
            if (leaving) return;
            leaving = true;
            bool wasConnected = IsConnected || lobby.HasValue;
            ++epoch; IsBusy = false; IsConnected = false;
            connecting?.TrySetResult(false); connecting = null;
            // Clear references before callbacks can run. Do not call Steam after its owner has shut down.
            if (client != null) client.Interface = null;
            if (socket != null) socket.Interface = null;
            try
            {
                if (SteamClient.IsValid)
                {
                    if (lobby.HasValue && IsHost) lobby.Value.SetJoinable(false);
                    foreach (var peer in new List<Peer>(peers.Values)) peer.Connection.Close(false, 0, "Leaving room");
                    client?.Close(); socket?.Close(); lobby?.Leave();
                }
            }
            catch (Exception ex) { Debug.LogWarning("Steam room cleanup: " + ex.Message); }
            peers.Clear(); nativePeers.Clear(); members.Clear(); seated.Clear(); remoteVoice.Clear();
            LobbyMemberCount = 0; LobbyMembershipVersion++;
            socket = null; client = null; lobby = null; Host = null; hostId = desiredLobbyId = 0;
            IsHost = false; LobbyId = 0; RoomCode = ""; publishedLobbyVersion = -1; nextMetadataPoll = 0;
            outgoingVoice = new SteamPacketPolicy.RateBudget(50, 65536);
            hostMessages = new SteamPacketPolicy.RateBudget(100, 1024 * 1024);
            leaving = false;
            if (notify && wasConnected) Disconnected?.Invoke();
        }

        sealed class HostCallbacks : ISocketManager
        {
            readonly SteamNetBridge bridge; readonly int ticket;
            public HostCallbacks(SteamNetBridge bridge, int ticket) { this.bridge = bridge; this.ticket = ticket; }
            public void OnConnecting(Connection c, ConnectionInfo i) => bridge.AcceptPeer(c, i, ticket);
            public void OnConnected(Connection c, ConnectionInfo i) { }
            public void OnDisconnected(Connection c, ConnectionInfo i)
            {
                if (ticket == bridge.epoch && bridge.nativePeers.TryGetValue(c.Id, out var peer)) bridge.DropPeer(peer, "Disconnected");
                else c.Close();
            }
            public void OnMessage(Connection c, NetIdentity id, IntPtr data, int size, long number, long time, int channel)
                => bridge.ReceiveFromPeer(c, id, data, size, ticket);
        }
        sealed class ClientCallbacks : IConnectionManager
        {
            readonly SteamNetBridge bridge; readonly int ticket;
            public ClientCallbacks(SteamNetBridge bridge, int ticket) { this.bridge = bridge; this.ticket = ticket; }
            public void OnConnecting(ConnectionInfo i) { }
            public void OnConnected(ConnectionInfo i)
            {
                if (ticket != bridge.epoch) return;
                bool valid = i.Identity.IsSteamId && (ulong)i.Identity.SteamId == bridge.hostId && bridge.members.Contains(bridge.hostId);
                bridge.IsConnected = valid; bridge.connecting?.TrySetResult(valid);
                if (!valid) bridge.client?.Close(false, 0, "Host identity mismatch");
            }
            public void OnDisconnected(ConnectionInfo i)
            {
                if (ticket != bridge.epoch) return;
                bool established = bridge.IsConnected;
                bridge.connecting?.TrySetResult(false);
                bridge.Report("The Steam connection to the host closed. Return to the room browser.");
                bridge.ResetRoom(established); // A rejected relay attempt is a join failure, not an entered table closing.
            }
            public void OnMessage(IntPtr data, int size, long number, long time, int channel) => bridge.ReceiveFromHost(data, size, ticket);
        }
#endif

        void Report(string message) { LastError = message; ErrorReceived?.Invoke(message); }
        void OnSteamShutdown()
        {
            LeaveLobby(); Unsubscribe(); LocalSteamId = 0;
        }
        void OnDisable() => LeaveLobby();
        void OnDestroy()
        {
            LeaveLobby();
            if (Bootstrap != null) Bootstrap.BeforeShutdown -= OnSteamShutdown;
            Unsubscribe();
        }
        void Unsubscribe()
        {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            if (subscribed)
            {
                SteamMatchmaking.OnLobbyDataChanged -= OnLobbyData;
                SteamMatchmaking.OnLobbyMemberJoined -= OnMemberChanged;
                SteamMatchmaking.OnLobbyMemberLeave -= OnMemberChanged;
                SteamMatchmaking.OnLobbyMemberDisconnected -= OnMemberChanged;
                SteamMatchmaking.OnLobbyMemberKicked -= OnMemberRemoved;
                SteamMatchmaking.OnLobbyMemberBanned -= OnMemberRemoved;
                subscribed = false;
            }
#endif
        }
    }
}
