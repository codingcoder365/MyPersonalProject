using System;
using System.Collections.Generic;
using LiarsDen.Core;

namespace LiarsDen.Net
{
    public sealed partial class HostSession
    {
        bool phoneControlsEnabled, showQuickRules = true, briefingActive, dispatchingPhoneCommand;
        Peer phoneHost;

        /// <summary>LAN-only opt-in. Steam and legacy rooms have no phone-owned room authority.</summary>
        public bool PhoneControlsEnabled
        {
            get => phoneControlsEnabled;
            set
            {
                if (phoneControlsEnabled == value) return;
                phoneControlsEnabled = value;
                if (!value) briefingActive = false;
                RefreshPhoneHost();
                PhoneRoomChanged();
            }
        }
        public bool ShowQuickRules
        {
            get => showQuickRules;
            set { if (!InGame && !briefingActive && showQuickRules != value) { showQuickRules = value; PhoneRoomChanged(); } }
        }
        public bool BriefingActive => briefingActive;
        /// <summary>Includes a disconnected owner's reserved reconnect grace; only its current socket may command.</summary>
        public bool HasPhoneHost => phoneControlsEnabled && phoneHost != null;
        public string PhoneHostName => HasPhoneHost ? phoneHost.Name : "";
        public bool IsPhoneHost(Peer peer) => HasPhoneHost && ReferenceEquals(peer, phoneHost);
        public event Action<string> PhoneCommandRequested;

        public bool SetBriefing(bool value)
        {
            if (value && (!phoneControlsEnabled || InGame || !CanStart)) return false;
            if (briefingActive != value) { briefingActive = value; PhoneRoomChanged(); }
            return true;
        }

        bool EligiblePhoneHost(Peer peer)
        {
            if (peer == null || !peers.Contains(peer)) return false;
            if (!InGame) return peer.Connected && SeatedInLobby().Contains(peer);
            if (SeatedPhoneHost(peer)) return true;
            // Recover an abandoned result screen without granting any live-game authority.
            // Disconnected seated peers remain in this list until their reconnect grace expires.
            return Game.Over && !peers.Exists(SeatedPhoneHost);
        }

        bool SeatedPhoneHost(Peer peer)
        {
            return peer.Seat >= 0 && peer.Seat < Game.Players.Length &&
                Game.Players[peer.Seat].Participating && Game.Players[peer.Seat].Human;
        }

        void RefreshPhoneHost()
        {
            var previous = phoneHost;
            if (!phoneControlsEnabled) phoneHost = null;
            else
            {
                // A lobby owner may be temporarily absent from the connected seating preview.
                // A waiting phone may recover a finished table only after every seated human leaves.
                if (phoneHost != null && (!peers.Contains(phoneHost) ||
                    (InGame || phoneHost.Connected) && !EligiblePhoneHost(phoneHost))) phoneHost = null;
                if (phoneHost == null)
                    foreach (var peer in peers)
                        if (peer.Connected && EligiblePhoneHost(peer)) { phoneHost = peer; break; }
            }
            bool cancelled = briefingActive && !InGame && peers.Count == 0;
            if (cancelled) briefingActive = false;
            if (!ReferenceEquals(previous, phoneHost) || cancelled) PhoneRoomChanged();
        }

        void PhoneRoomChanged() { dirty = true; LobbyChanged(); }

        void WritePhoneControls(JsonWriter writer, Peer recipient)
        {
            writer.Prop("roomControls", phoneControlsEnabled).Prop("phoneHost", IsPhoneHost(recipient))
                .Prop("phoneHostName", PhoneHostName).Prop("showRules", showQuickRules).Prop("briefing", briefingActive);
        }

        void ClientRoomCommand(int connection, Dictionary<string, object> message, long now)
        {
            ExpireDisconnected(now); // Network events can arrive before this frame's Tick.
            if (!byConnection.TryGetValue(connection, out var peer) || !peer.Connected || peer.Connection != connection) return;
            if (!phoneControlsEnabled || !IsPhoneHost(peer) || !EligiblePhoneHost(peer))
            { SendError(peer, "Only the room's phone host can change the table."); return; }
            if (!message.TryGetValue("action", out var raw) || !(raw is string action))
            { SendError(peer, "Invalid room command."); return; }
            if (action == "configure") { ConfigurePhoneRoom(peer, message); return; }
            if (message.Count != 2 || (action != "start" && action != "continue" && action != "rematch" && action != "invite" && action != "cancel"))
            { SendError(peer, "Invalid room command."); return; }
            bool allowed = action == "invite" && !briefingActive || action == "cancel" && briefingActive || action == "start" && CanStart && !briefingActive ||
                action == "continue" && CanStart && briefingActive || action == "rematch" && InGame && Game.Over;
            if (!allowed) { SendError(peer, "That room action is not available yet."); return; }
            if (dispatchingPhoneCommand) return;
            dispatchingPhoneCommand = true;
            try { PhoneCommandRequested?.Invoke(action); }
            finally { dispatchingPhoneCommand = false; }
        }

        void ConfigurePhoneRoom(Peer peer, Dictionary<string, object> message)
        {
            if (InGame || briefingActive) { SendError(peer, "Table settings are locked until the lobby."); return; }
            GameMode nextMode = mode;
            string nextPunishment = punishment, nextDeckRule = deckRule;
            bool nextFill = fillEmptySeats, nextRules = showQuickRules;
            int nextMaxPlayCards = maxPlayCards;
            foreach (var field in message)
            {
                switch (field.Key)
                {
                    case "op": case "action": break;
                    case "mode":
                        if (!(field.Value is string m) || m != "deck" && m != "poker") { InvalidConfiguration(peer); return; }
                        nextMode = m == "deck" ? GameMode.Deck : GameMode.Poker; break;
                    case "punishment":
                        if (!(field.Value is string p) || p != "moonshine" && p != "revolver") { InvalidConfiguration(peer); return; }
                        nextPunishment = p; break;
                    case "deckRule":
                        if (!(field.Value is string rule) || rule != "standard" && rule != "shifty") { InvalidConfiguration(peer); return; }
                        nextDeckRule = rule; break;
                    case "maxPlayCards":
                        if (!(field.Value is double limit) || limit != 3 && limit != 5) { InvalidConfiguration(peer); return; }
                        nextMaxPlayCards = (int)limit; break;
                    case "fillEmptySeats":
                        if (!(field.Value is bool fill)) { InvalidConfiguration(peer); return; }
                        nextFill = fill; break;
                    case "showRules":
                        if (!(field.Value is bool rules)) { InvalidConfiguration(peer); return; }
                        nextRules = rules; break;
                    default: InvalidConfiguration(peer); return;
                }
            }
            if (mode == nextMode && punishment == nextPunishment && fillEmptySeats == nextFill && showQuickRules == nextRules && deckRule == nextDeckRule && maxPlayCards == nextMaxPlayCards) return;
            // Validate every field before mutating anything, then publish one coherent lobby revision.
            mode = nextMode; punishment = nextPunishment; fillEmptySeats = nextFill; showQuickRules = nextRules; deckRule = nextDeckRule; maxPlayCards = nextMaxPlayCards;
            PhoneRoomChanged();
        }
        void InvalidConfiguration(Peer peer) => SendError(peer, "Invalid table settings.");
    }
}
