using System;
using System.Threading.Tasks;
using System.Collections.Generic;
using LiarsDen.Core;
using LiarsDen.Net;
using LiarsDen.Steam;
using UnityEngine;

namespace LiarsDen.Presentation
{
    public sealed partial class TableController
    {
        SteamNetBridge steam;
        ClientSession remote;
        OnlineLobbyScreen onlineLobby;
        OnlineCommsPanel comms;
        PlayerVoiceChat playerVoice;
        EmotePicker emotePicker;
        TableEmotes tableEmotes;
        bool onlineMode, leavingOnline, remoteTable, joiningOnlineRoom;
        int onlineEpoch;

        void BuildOnlineUi(GameObject canvasGo, RectTransform root, Camera cam)
        {
            onlineLobby = canvasGo.AddComponent<OnlineLobbyScreen>();
            onlineLobby.Build(root);
            comms = canvasGo.AddComponent<OnlineCommsPanel>();
            comms.Build(root);
            playerVoice = gameObject.AddComponent<PlayerVoiceChat>();
            tableEmotes = canvasGo.AddComponent<TableEmotes>();
            tableEmotes.Build(root);
            tableEmotes.Bind(chars, cam);
            emotePicker = canvasGo.AddComponent<EmotePicker>();
            emotePicker.Build(root);
            // Chat stays on the right; emotes stay above the left end of the hand bar.
            var pickerRoot = root.Find("Emotes") as RectTransform;
            if (pickerRoot) pickerRoot.Place(Vector2.zero, Vector2.right, new Vector2(372, 240), new Vector2(352, 40));
            tableEmotes.SetMuted(emotePicker.Muted);
            emotePicker.OnMuteChanged = tableEmotes.SetMuted;
            emotePicker.OnEmote = SendEmote;
            comms.OnSendChat = SendChat;
            comms.OnVoiceEnabled = playerVoice.SetVoiceEnabled;
            comms.OnPeerMute = (id, muted) => { if (steam && steam.IsSeatedPlayer(id)) playerVoice.SetPlayerMuted(id, muted); };
            comms.OnVoiceVolume = value => playerVoice.PlaybackVolume = value;
            menu.OnOnline = OpenOnline;
            onlineLobby.OnRefresh = RefreshOnlineRooms;
            onlineLobby.OnCreate = CreateOnlineRoom;
            onlineLobby.OnQuickMatch = FindOnlineTable;
            onlineLobby.OnJoin = JoinOnlineRoom;
            onlineLobby.OnStart = () => { CancelQuickMatch(); StartHostedGame(); };
            onlineLobby.OnDeckRuleChanged = rule => {
                if (!onlineMode || session == null || session.InGame || session.BriefingActive || quickSearching || quickMatchWait.Active) return;
                session.DeckRule = rule;
                RenderOnlineWaiting();
            };
            onlineLobby.OnMaxPlayCardsChanged = value => {
                if (!onlineMode || session == null || session.InGame || session.BriefingActive || quickSearching || quickMatchWait.Active) return;
                session.MaxPlayCards = value;
                RenderOnlineWaiting();
            };
            onlineLobby.OnBots = () => StartGame(mode);
            onlineLobby.OnLeave = Leave;
            onlineLobby.SetVisible(false);
            emotePicker.SetVisible(false);
        }

        public void OpenOnline(GameMode selectedMode)
        {
            ShowMenu();
            mode = selectedMode;
            onlineMode = true;
            menu.SetVisible(false);
            onlineLobby.SetVisible(true);
            onlineLobby.ShowBrowser("Connecting to Steam…");
            if (!steam)
            {
                steam = gameObject.AddComponent<SteamNetBridge>();
                steam.MessageReceived += text => { if (onlineMode) remote?.Receive(text); };
                steam.VoiceReceived += (id, packet) => playerVoice.Receive(id, packet);
                steam.ErrorReceived += message => { if (onlineMode) onlineLobby.SetError(message); };
                steam.Disconnected += OnlineDisconnected;
            }
            if (!steam.Initialize(out var error))
            {
                onlineLobby.ShowBrowser("Steam is unavailable. You can still play with bots.");
                onlineLobby.SetError(error);
                return;
            }
            playerVoice.Configure(steam.SendVoice, steam.IsSeatedPlayer);
            onlineLobby.SetDevelopment(steam.Bootstrap.IsDevelopmentApp);
            steam.Bootstrap.BeforeShutdown -= BeforeSteamShutdown;
            steam.Bootstrap.BeforeShutdown += BeforeSteamShutdown;
            RefreshOnlineRooms();
        }

        void BeforeSteamShutdown() { if (playerVoice) playerVoice.SetOnline(false); }

        async void RefreshOnlineRooms()
        {
            if (!onlineMode || !steam || steam.IsBusy) return;
            int ticket = onlineEpoch;
            onlineLobby.ShowBrowser("Looking for open tables…");
            onlineLobby.SetBusy(true);
            try
            {
                var rooms = await steam.ListLobbiesAsync();
                if (!this || !onlineMode || ticket != onlineEpoch) return;
                onlineLobby.ShowLobbies(rooms);
                if (!string.IsNullOrEmpty(steam.LastError)) onlineLobby.SetError(steam.LastError);
            }
            catch (Exception ex) { if (this && onlineMode && ticket == onlineEpoch) onlineLobby.SetError(ex.Message); }
            finally { if (this && onlineMode && ticket == onlineEpoch) onlineLobby.SetBusy(false); }
        }

        async void CreateOnlineRoom() => await CreateOnlineRoomAsync();

        async Task<bool> CreateOnlineRoomAsync()
        {
            if (!onlineMode || !steam || steam.IsBusy) return false;
            int ticket = onlineEpoch;
            onlineLobby.SetBusy(true);
            try
            {
                bool created = await steam.CreateLobbyAsync(onlineLobby.PlayerName, localAvatar, mode, PunishmentSettings.WireName);
                if (!this || !onlineMode || ticket != onlineEpoch) return false;
                if (!created) { onlineLobby.SetError(steam.LastError); return false; }
                session = steam.Host;
                session.SocialReceived += ReceiveSocial;
                lastLobbyVersion = -1;
                ShowOnlineWaiting();
                return true;
            }
            catch (Exception ex) { if (this && onlineMode && ticket == onlineEpoch) onlineLobby.SetError(ex.Message); return false; }
            finally { if (this && onlineMode && ticket == onlineEpoch) onlineLobby.SetBusy(false); }
        }

        async void JoinOnlineRoom(ulong id) => await JoinOnlineRoomAsync(id);

        async Task<bool> JoinOnlineRoomAsync(ulong id, bool requireSeat = false)
        {
            if (!onlineMode || !steam || steam.IsBusy) return false;
            int ticket = onlineEpoch;
            joiningOnlineRoom = true;
            onlineLobby.SetBusy(true);
            try
            {
                bool joined = await steam.JoinLobbyAsync(id);
                if (!this || !onlineMode || ticket != onlineEpoch) return false;
                if (!joined) { onlineLobby.SetError(steam.LastError); return false; }
                remote = new ClientSession(steam.SendToHost);
                var candidate = remote;
                if (!requireSeat) BindRemoteSession(candidate);
                if (!remote.SendHello(onlineLobby.PlayerName, localAvatar, steam.LocalSteamId.ToString(), steam.RoomCode))
                { AbandonOnlineJoin(candidate); return false; }
                if (requireSeat)
                {
                    onlineLobby.SetSearchStatus("Waiting for your seat at the table…");
                    bool seated = await WaitForOnlineSeatAsync(candidate, ticket, 8000);
                    if (!this || !onlineMode || ticket != onlineEpoch) return false;
                    if (!seated)
                    {
                        AbandonOnlineJoin(candidate);
                        onlineLobby.ShowBrowser("That table changed before your seat was confirmed. Trying another…");
                        return false;
                    }
                    BindRemoteSession(candidate);
                    if (candidate.LatestView != null) ReceiveRemoteView(candidate.LatestView);
                    else ShowOnlineWaiting();
                }
                onlineLobby.SetError(null);
                return true;
            }
            catch (Exception ex) { if (this && onlineMode && ticket == onlineEpoch) onlineLobby.SetError(ex.Message); return false; }
            finally
            {
                if (this && ticket == onlineEpoch)
                { joiningOnlineRoom = false; if (onlineMode) onlineLobby.SetBusy(false); }
            }
        }

        void BindRemoteSession(ClientSession candidate)
        {
            candidate.StateReceived += ReceiveRemoteView;
            candidate.LobbyReceived += ShowOnlineWaiting;
            candidate.SocialReceived += ReceiveSocial;
            candidate.ErrorReceived += message => { if (hud) hud.Toast(message); if (onlineLobby) onlineLobby.SetError(message); };
            candidate.Disconnected += OnlineDisconnected;
        }

        async Task<bool> WaitForOnlineSeatAsync(ClientSession candidate, int ticket, int timeoutMs)
        {
            var admission = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            void Lobby() => admission.TrySetResult(candidate.Connected && candidate.Seated);
            void State(GameView snapshot) => admission.TrySetResult(candidate.Connected && candidate.Role == "player" && snapshot.Me >= 0);
            void Disconnected() => admission.TrySetResult(false);
            candidate.LobbyReceived += Lobby; candidate.StateReceived += State; candidate.Disconnected += Disconnected;
            try
            {
                if (candidate.LatestView != null) State(candidate.LatestView);
                else if (candidate.Seated || candidate.LobbyNames.Count > 0) Lobby();
                var completed = await Task.WhenAny(admission.Task, Task.Delay(Math.Max(1, timeoutMs)));
                return this && onlineMode && ticket == onlineEpoch && ReferenceEquals(remote, candidate) &&
                    steam && steam.IsConnected && candidate.Connected && completed == admission.Task && await admission.Task &&
                    (candidate.LatestView != null ? candidate.Role == "player" && candidate.LatestView.Me >= 0 : candidate.Seated);
            }
            finally
            { candidate.LobbyReceived -= Lobby; candidate.StateReceived -= State; candidate.Disconnected -= Disconnected; }
        }

        void AbandonOnlineJoin(ClientSession candidate)
        {
            if (!ReferenceEquals(remote, candidate)) return;
            remote = null;
            candidate.Disconnected -= OnlineDisconnected;
            candidate.Disconnect();
            if (steam) steam.LeaveLobby();
        }

        void ReceiveRemoteView(GameView view)
        {
            if (!onlineMode || remote == null) return;
            PunishmentSettings.SetWireName(remote.Punishment);
            mode = view.Mode;
            if (!remoteTable) { remoteTable = true; BeginTable(view); }
            RenderView(view);
        }

        void ShowOnlineWaiting()
        {
            if (!onlineMode) return;
            CancelRevealCues();
            onlineLobby.SetVisible(true);
            remoteTable = false;
            game = null;
            music.Apply(null); atmosphere.Apply(null);
            director.Interactive = false; director.Release();
            foreach (var c in chars) { c.Shaking = false; c.gameObject.SetActive(false); }
            tableCards.Clear(); tableReveal?.Clear(); tableEmotes.Clear(); emotePicker.SetVisible(false);
            gun.Shaking = false; gun.GoHome(); moonshine.GoHome(); UpdatePunishmentProps();
            hud.SetVisible(false); controls.SetVisible(false); overlay.Hide();
            menu.SetVisible(false); lobby.SetVisible(false); characterPreview.Hide();
            RenderOnlineWaiting();
            UpdateComms();
        }

        void RenderOnlineWaiting()
        {
            if (session != null)
            {
                onlineLobby.ShowWaiting(session.Code, session.LobbyNames(), true,
                    session.Mode == GameMode.Deck ? "Liar's Deck" : "Liar's Poker", session.Punishment, session.CanStart, session.DeckRule, session.MaxPlayCards);
                lastLobbyVersion = session.LobbyVersion;
            }
            else if (remote != null)
                onlineLobby.ShowWaiting(remote.Code, remote.LobbyNames, false,
                    remote.LobbyMode == GameMode.Deck ? "Liar's Deck" : "Liar's Poker", remote.Punishment, false, remote.DeckRule, remote.MaxPlayCards);
        }

        void OnlineDisconnected()
        {
            if (leavingOnline || !onlineMode) return;
            // Quick Match retries an admission failure. It has not entered a table to leave yet.
            if (joiningOnlineRoom) { remote?.TransportDisconnected(); return; }
            ShowMenu();
            menu.ShowError("The online table closed. Open online play to find another table.");
        }

        void StopOnline()
        {
            if (leavingOnline) return;
            CancelQuickMatch();
            leavingOnline = true;
            onlineEpoch++;
            joiningOnlineRoom = false;
            onlineMode = false; remoteTable = false;
            if (playerVoice) playerVoice.SetOnline(false);
            var client = remote; remote = null;
            client?.Disconnect();
            if (session != null) session.SocialReceived -= ReceiveSocial;
            if (steam) steam.LeaveLobby();
            if (onlineLobby) { onlineLobby.SetBusy(false); onlineLobby.SetVisible(false); }
            if (comms) comms.SetVisible(false);
            if (emotePicker) emotePicker.SetVisible(false);
            if (tableEmotes) tableEmotes.Clear();
            leavingOnline = false;
        }

        void UpdateComms()
        {
            UpdateMatchmaking();
            if (!comms || !playerVoice) return;
            bool connected = onlineMode && steam && steam.IsConnected && (session != null || remote != null && remote.Connected);
            bool participant = connected && (session != null ? session.HostPlays : remote.LatestView != null ? remote.LatestView.Me >= 0 : remote.Seated);
            comms.SetVisible(connected);
            comms.SetInputEnabled(participant);
            comms.SetVoiceAvailable(participant);
            playerVoice.SetOnline(participant);
            playerVoice.SetTyping(comms.Focused);
            comms.SetVoiceStatus(playerVoice.VoiceEnabled, playerVoice.IsRecording, playerVoice.Status);
            UpdateVoiceRoster(connected);
        }

        float nextVoiceRoster;
        void UpdateVoiceRoster(bool connected)
        {
            if (!connected) { comms.SetVoicePeers(null); nextVoiceRoster = 0; return; }
            if (Time.unscaledTime < nextVoiceRoster) return;
            nextVoiceRoster = Time.unscaledTime + .15f;
            var status = new List<VoicePeerStatus>(4);
            foreach (var peer in steam.VoiceParticipants())
                status.Add(new VoicePeerStatus(peer.Id, peer.Name, playerVoice.Speaking(peer.Id), playerVoice.IsPlayerMuted(peer.Id)));
            comms.SetVoicePeers(status);
            comms.SetVoiceVolume(playerVoice.PlaybackVolume);
        }

        void SendChat(string text)
        {
            bool sent = remote != null ? remote.SendChat(text) : session != null && session.SendHostChat(text, NowMs());
            if (!sent && comms) comms.AddMessage("House", "Give the table a moment before sending another message.");
        }

        void SendEmote(string id)
        {
            if (remote != null) { remote.SendEmote(id); return; }
            if (session != null) { session.SendHostEmote(id, NowMs()); return; }
            if (game != null && Seat >= 0 && SocialMessage.IsEmote(id)) tableEmotes.Show(Seat, id);
        }

        void ReceiveSocial(SocialMessage message)
        {
            if (message.Kind == "emote") tableEmotes.Show(message.Pid, message.Text);
            else if (onlineMode) comms.AddMessage(message.Name, message.Text);
        }
    }
}
