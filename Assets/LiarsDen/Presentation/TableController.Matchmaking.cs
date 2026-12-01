using System;
using LiarsDen.Steam;
using UnityEngine;

namespace LiarsDen.Presentation
{
    public sealed partial class TableController
    {
        readonly QuickMatchCountdown quickMatchWait = new QuickMatchCountdown();
        bool quickSearching;
        int quickMatchEpoch;

        async void FindOnlineTable()
        {
            if (!onlineMode || !steam || steam.IsBusy || quickSearching || quickMatchWait.Active) return;
            if (!steam.Bootstrap || !steam.Bootstrap.IsInitialized)
            { onlineLobby.SetError("Open Steam to find players. Play with bots is available offline."); return; }
            int ticket = onlineEpoch;
            quickSearching = true;
            onlineLobby.ShowBrowser("Looking for a compatible table…");
            onlineLobby.SetMatching(true, -1, 0);
            onlineLobby.SetBusy(true);
            try
            {
                var rooms = await steam.ListLobbiesAsync();
                if (!this || !onlineMode || ticket != onlineEpoch) return;
                if (!string.IsNullOrEmpty(steam.LastError))
                { onlineLobby.SetError(steam.LastError); return; }
                var candidates = QuickMatchPolicy.Candidates(rooms, mode, PunishmentSettings.WireName);
                for (int i = 0; i < Math.Min(2, candidates.Count); i++)
                {
                    onlineLobby.SetSearchStatus("Joining " + candidates[i].Name + "'s table…");
                    bool joined = await JoinOnlineRoomAsync(candidates[i].Id, true);
                    if (!this || !onlineMode || ticket != onlineEpoch) return;
                    if (joined) { onlineLobby.SetMatching(false, 0, 0); return; }
                    onlineLobby.SetBusy(true);
                }
                onlineLobby.SetSearchStatus("Opening a table for other players…");
                if (!await CreateOnlineRoomAsync()) return;
                if (!this || !onlineMode || ticket != onlineEpoch) return;
                quickMatchEpoch = ticket;
                quickMatchWait.Begin(Time.unscaledTimeAsDouble);
                onlineLobby.SetError(null);
                onlineLobby.SetMatching(true, quickMatchWait.Remaining(Time.unscaledTimeAsDouble), session.HumansInLobby);
            }
            catch (Exception ex)
            { if (this && onlineMode && ticket == onlineEpoch) onlineLobby.SetError("Could not find a table: " + ex.Message); }
            finally
            {
                if (this && onlineMode && ticket == onlineEpoch)
                {
                    quickSearching = false;
                    onlineLobby.SetBusy(false);
                    if (!quickMatchWait.Active) onlineLobby.SetMatching(false, 0, 0);
                }
            }
        }

        void UpdateMatchmaking()
        {
            if (!quickMatchWait.Active) return;
            if (!onlineMode || quickMatchEpoch != onlineEpoch || !steam || !steam.IsConnected ||
                !steam.IsHost || session == null || session.InGame)
            { CancelQuickMatch(); return; }
            double now = Time.unscaledTimeAsDouble;
            int humans = session.HumansInLobby;
            bool ready = quickMatchWait.Update(humans, steam.LobbyMemberCount, steam.LobbyMembershipVersion, now);
            onlineLobby.SetMatching(true, quickMatchWait.Remaining(now), humans);
            if (!ready) return;
            onlineLobby.SetMatching(false, 0, 0);
            if (!StartHostedGame()) onlineLobby.SetError("The table changed. Start when everyone is ready.");
        }

        void CancelQuickMatch()
        {
            quickSearching = false;
            quickMatchWait.Cancel();
            if (onlineLobby) onlineLobby.SetMatching(false, 0, 0);
        }
    }
}
