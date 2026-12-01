using System;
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
        bool onlineMode, leavingOnline, remoteTable;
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
            menu.OnOnline = OpenOnline;
            onlineLobby.OnRefresh = RefreshOnlineRooms;
            onlineLobby.OnCreate = CreateOnlineRoom;
            onlineLobby.OnJoin = JoinOnlineRoom;
            onlineLobby.OnStart = () => StartHostedGame();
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

        async void CreateOnlineRoom()
        {
            if (!onlineMode || !steam || steam.IsBusy) return;
            int ticket = onlineEpoch;
            onlineLobby.SetBusy(true);
            try
            {
                bool created = await steam.CreateLobbyAsync(onlineLobby.PlayerName, localAvatar, mode, PunishmentSettings.WireName);
                if (!this || !onlineMode || ticket != onlineEpoch) return;
                if (!created) { onlineLobby.SetError(steam.LastError); return; }
                session = steam.Host;
                session.SocialReceived += ReceiveSocial;
                lastLobbyVersion = -1;
                ShowOnlineWaiting();
            }
            catch (Exception ex) { if (this && onlineMode && ticket == onlineEpoch) onlineLobby.SetError(ex.Message); }
            finally { if (this && onlineMode && ticket == onlineEpoch) onlineLobby.SetBusy(false); }
        }

        async void JoinOnlineRoom(ulong id)
        {
            if (!onlineMode || !steam || steam.IsBusy) return;
            int ticket = onlineEpoch;
            onlineLobby.SetBusy(true);
            try
            {
                bool joined = await steam.JoinLobbyAsync(id);
                if (!this || !onlineMode || ticket != onlineEpoch) return;
                if (!joined) { onlineLobby.SetError(steam.LastError); return; }
                remote = new ClientSession(steam.SendToHost);
                remote.StateReceived += ReceiveRemoteView;
                remote.LobbyReceived += ShowOnlineWaiting;
                remote.SocialReceived += ReceiveSocial;
                remote.ErrorReceived += message => { hud.Toast(message); onlineLobby.SetError(message); };
                remote.Disconnected += OnlineDisconnected;
                if (!remote.SendHello(onlineLobby.PlayerName, localAvatar, steam.LocalSteamId.ToString(), steam.RoomCode))
                    OnlineDisconnected();
            }
            catch (Exception ex) { if (this && onlineMode && ticket == onlineEpoch) onlineLobby.SetError(ex.Message); }
            finally { if (this && onlineMode && ticket == onlineEpoch) onlineLobby.SetBusy(false); }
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
                    session.Mode == GameMode.Deck ? "Liar's Deck" : "Liar's Poker", session.Punishment, session.CanStart);
                lastLobbyVersion = session.LobbyVersion;
            }
            else if (remote != null)
                onlineLobby.ShowWaiting(remote.Code, remote.LobbyNames, false,
                    remote.LobbyMode == GameMode.Deck ? "Liar's Deck" : "Liar's Poker", remote.Punishment, false);
        }

        void OnlineDisconnected()
        {
            if (leavingOnline || !onlineMode) return;
            ShowMenu();
            menu.ShowError("The online table closed. Open online play to find another table.");
        }

        void StopOnline()
        {
            if (leavingOnline) return;
            leavingOnline = true;
            onlineEpoch++;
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
            if (!comms || !playerVoice) return;
            bool connected = onlineMode && steam && steam.IsConnected && (session != null || remote != null && remote.Connected);
            bool participant = connected && (session != null ? session.HostPlays : remote.LatestView != null ? remote.LatestView.Me >= 0 : remote.Seated);
            comms.SetVisible(connected);
            comms.SetInputEnabled(participant);
            playerVoice.SetOnline(participant);
            playerVoice.SetTyping(comms.Focused);
            comms.SetVoiceStatus(playerVoice.VoiceEnabled, playerVoice.IsRecording, playerVoice.Status);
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
