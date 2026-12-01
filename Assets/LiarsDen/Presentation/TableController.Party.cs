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

        void BuildRoomInvites(RectTransform canvasRoot)
        {
            roomInvite = RoomInvitePanel.Create(canvasRoot);
            lobby.OnInvite = OpenRoomInvite;
            hud.OnInvite = OpenRoomInvite;
        }
        void OpenRoomInvite()
        {
            if (session == null || string.IsNullOrEmpty(phoneUrl)) return;
            roomInvite.SetRoom(session.Code, phoneUrl);
            roomInvite.Open();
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
            if (remote != null) overlay.SetRoomScore(remote.Scores, remote.Matches);
            else if (session != null) overlay.SetRoomScore(session.Scores, session.Matches);
            else overlay.SetRoomScore(null, 0);
        }
    }
}
