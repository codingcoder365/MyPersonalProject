using LiarsDen.Core;
using LiarsDen.Net;
using UnityEngine;

namespace LiarsDen.Presentation
{
    public sealed partial class TableController
    {
        readonly Vector3[] partyHomes = new Vector3[4], partySpots = new Vector3[4];
        Vector3 partyPile;
        RoomInvitePanel roomInvite;
        PartyQuickRules quickRules;
        TableReveal tableReveal;
        bool CanEditDesktopLobby => session != null && !session.InGame && !session.PhoneControlsEnabled;

        void BuildRoomInvites(RectTransform canvasRoot)
        {
            roomInvite = RoomInvitePanel.Create(canvasRoot);
            quickRules = PartyQuickRules.Create(canvasRoot);
            lobby.OnInvite = OpenRoomInvite;
            hud.OnInvite = OpenRoomInvite;
        }
        void OpenRoomInvite()
        {
            if (session == null || string.IsNullOrEmpty(phoneUrl)) return;
            roomInvite.SetRoom(session.Code, phoneUrl);
            roomInvite.Open();
        }

        void HandlePhoneRoomCommand(string command)
        {
            if (session == null || onlineMode || !session.PhoneControlsEnabled) return;
            switch (command)
            {
                case "start":
                    if (!session.CanStart || session.BriefingActive) return;
                    if (session.ShowQuickRules && session.SetBriefing(true)) RenderPhoneLobby();
                    else StartHostedGame();
                    break;
                case "continue":
                    if (!session.BriefingActive || !session.CanStart) return;
                    session.SetBriefing(false);
                    session.ShowQuickRules = false; // First game by default; the host can opt in again.
                    StartHostedGame();
                    break;
                case "rematch":
                    if (session.Game != null && session.Game.Over) PlayAgain();
                    break;
                case "cancel":
                    if (!session.BriefingActive) return;
                    session.SetBriefing(false);
                    ShowLobby();
                    break;
                case "invite":
                    if (session.BriefingActive) return;
                    if (roomInvite.IsOpen) roomInvite.Close(); else OpenRoomInvite();
                    break;
            }
        }

        void RenderPhoneLobby()
        {
            if (session == null || session.InGame) return;
            PunishmentSettings.SetWireName(session.Punishment);
            UpdatePunishmentProps();
            lobby.Render(session, phoneUrl);
            if (session.BriefingActive)
            {
                roomInvite.Close();
                lobby.SetVisible(false);
                quickRules.Show(session.Mode, session.Punishment, session.PhoneHostName, session.DeckRule, session.MaxPlayCards);
            }
            else
            {
                quickRules.Hide();
                lobby.SetVisible(true);
            }
        }


        void RememberPartySeats(Vector3[] spots, Vector3 pile)
        {
            partyPile = pile;
            for (int i = 0; i < chars.Length; i++)
            {
                partyHomes[i] = chars[i].transform.position;
                partySpots[i] = spots[i];
            }
        }

        void ArrangePartySeats(GameView view)
        {
            int count = 0;
            foreach (var player in view.Players) if (player != null && player.Participating) count++;
            int[] positions = count == 2 ? new[] { 0, 3 } : count == 3 ? new[] { 0, 1, 3 } : new[] { 0, 1, 2, 3 };
            var spots = new Vector3[4];
            int seated = 0;
            for (int i = 0; i < chars.Length; i++)
            {
                bool present = i < view.Players.Length && view.Players[i] != null && view.Players[i].Participating;
                int physical = present ? positions[seated++] : i;
                spots[i] = partySpots[physical];
                chars[i].PlaceSeat(partyHomes[physical], spots[i]);
                chars[i].gameObject.SetActive(present);
            }
            tableCards.Init(spots, partyPile, chars);
        }

        void ShowPartyScores()
        {
            overlay.SetPhoneControl(session != null && session.PhoneControlsEnabled, session?.PhoneHostName);
            if (remote != null) overlay.SetRoomScore(remote.Scores, remote.Matches);
            else if (session != null) overlay.SetRoomScore(session.Scores, session.Matches);
            else overlay.SetRoomScore(null, 0);
        }
    }
}
