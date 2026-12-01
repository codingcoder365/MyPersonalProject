using System;
using LiarsDen.Core;
using LiarsDen.Net;
using UnityEngine;
using UnityEngine.UI;

namespace LiarsDen.Presentation
{
    /// <summary>Player-first phone waiting room. Invites use the shared room panel; rules remain host-owned.</summary>
    public sealed class LobbyScreen : MonoBehaviour
    {
        RectTransform root, body, standingsPanel;
        readonly LobbySeatTile[] seats = new LobbySeatTile[4];
        Text title, readiness, watching, startHint, modeDescription, reconnectHint;
        Button deckButton, pokerButton, startButton, punishmentButton, fillButton, inviteButton, standingsButton;
        RoomLeaderboard leaderboard;
        bool shownFill = true, standingsOpen, layoutInitialized;
        string shownPunishment = "moonshine";
        HostSession roomIdentity;
        int seenMatches;

        public Action<GameMode> OnModeChanged;
        public Action<string> OnPunishmentChanged;
        public Action<bool> OnFillEmptySeatsChanged;
        public Action OnStart, OnBack, OnInvite;
        public bool StandingsOpen => standingsOpen && standingsPanel.gameObject.activeSelf;

        public void Build(RectTransform canvasRoot)
        {
            var shade = Ui.Panel(canvasRoot, "Lobby", new Color(.025f, .02f, .03f, .5f), false);
            shade.raycastTarget = true;
            root = shade.rectTransform.Fill();
            body = Ui.Rect("LobbyPanel", root); body.Fill();
            title = Label(body, "Title", "Pull up a chair.", 50, PlaceholderArt.Bone, -550, 405, 700, 70, TextAnchor.MiddleLeft);
            title.font = Ui.DisplayFont;
            readiness = Label(body, "Subtitle", "", 26, PlaceholderArt.Bone, -550, 347, 700, 38, TextAnchor.MiddleLeft);
            watching = Label(body, "Spectators", "", 20, new Color(.82f, .8f, .75f), -550, 310, 700, 30, TextAnchor.MiddleLeft);
            inviteButton = Ui.Button(body, "Invite", "Invite friends", PlaceholderArt.Brass, PlaceholderArt.Ink, () => OnInvite?.Invoke(), 26);
            Place(inviteButton, 710, 410, 330, 58);
            standingsButton = Ui.Button(body, "Standings", "Standings", new Color(.08f,.075f,.09f,.8f), PlaceholderArt.Bone,
                () => { standingsOpen = !standingsOpen; Layout(); }, 24);
            Place(standingsButton, 435, 410, 180, 58);

            for (int i = 0; i < seats.Length; i++) seats[i] = LobbySeatTile.Create(body, i, () => OnInvite?.Invoke());
            var standBg = Ui.Panel(body, "StandingsPanel", new Color(.065f,.06f,.075f,.92f));
            standingsPanel = standBg.rectTransform;
            standingsPanel.Place(Vector2.one * .5f, new Vector2(.5f,1), new Vector2(650,300), new Vector2(460,320));
            leaderboard = RoomLeaderboard.Create(standingsPanel, "Leaderboard", 420, 8);
            leaderboard.Rect.anchorMin = leaderboard.Rect.anchorMax = new Vector2(.5f,1);
            leaderboard.Rect.pivot = new Vector2(.5f,1);
            leaderboard.Rect.anchoredPosition = new Vector2(0,-20);

            var strip = Ui.Panel(body, "Control strip", new Color(.065f,.06f,.075f,.9f));
            strip.rectTransform.Place(Vector2.one * .5f, Vector2.one * .5f, new Vector2(0,-350), new Vector2(1760,130));
            deckButton = Ui.Button(body, "Deck", "Liar's Deck", PlaceholderArt.Brass, PlaceholderArt.Ink, () => OnModeChanged?.Invoke(GameMode.Deck), 23);
            pokerButton = Ui.Button(body, "Poker", "Liar's Poker", PlaceholderArt.Brass, PlaceholderArt.Ink, () => OnModeChanged?.Invoke(GameMode.Poker), 23);
            Place(deckButton,-745,-335,180,56); Place(pokerButton,-545,-335,180,56);
            modeDescription = Label(body,"ModeDescription","",19,PlaceholderArt.Bone,-645,-389,390,28);
            punishmentButton = Ui.Button(body,"Punishment","",new Color(1,1,1,.09f),PlaceholderArt.Bone,
                () => OnPunishmentChanged?.Invoke(shownPunishment == "moonshine" ? "revolver" : "moonshine"),23);
            Place(punishmentButton,-265,-347,280,62);
            fillButton = Ui.Button(body,"FillEmptySeats","",new Color(1,1,1,.09f),PlaceholderArt.Bone,
                () => OnFillEmptySeatsChanged?.Invoke(!shownFill),23);
            Place(fillButton,70,-347,330,62);
            startButton = Ui.Button(body,"Start","Start game",PlaceholderArt.HellRed,Color.white,() => OnStart?.Invoke(),31);
            Place(startButton,570,-337,380,76);
            startHint = Label(body,"StartHint","",20,PlaceholderArt.Bone,570,-394,470,28);
            var back = Ui.Button(body,"Back","Back",new Color(.07f,.065f,.08f,.8f),PlaceholderArt.Bone,() => OnBack?.Invoke(),23);
            Place(back,-805,-470,150,50);
            Label(body,"ScreenMode","This screen is the table. Everyone, including the host, joins on a phone.",
                20,PlaceholderArt.Bone,70,-463,1360,32);
            reconnectHint = Label(body,"ReconnectHint","",17,new Color(.76f,.74f,.7f),70,-494,1360,28);
            Layout(true);
            SetVisible(false);
        }

        public void Render(HostSession session, string url)
        {
            if (!ReferenceEquals(roomIdentity, session))
            {
                roomIdentity = session; seenMatches = 0; standingsOpen = false;
                leaderboard.Clear();
            }
            bool newMatch = session.Matches > seenMatches;
            seenMatches = session.Matches;
            if (newMatch) standingsOpen = true;
            leaderboard.SetScores(session.Scores, session.Matches);
            shownFill = session.FillEmptySeats; shownPunishment = session.Punishment;
            Highlight(deckButton, session.Mode == GameMode.Deck); Highlight(pokerButton, session.Mode == GameMode.Poker);
            deckButton.interactable = pokerButton.interactable = !session.InGame;
            Ui.SetButton(inviteButton,"Invite · " + session.Code,true);
            Ui.SetButton(punishmentButton,shownPunishment == "moonshine" ? "Moonshine  ›" : "Revolver  ›",!session.InGame);
            Ui.SetButton(fillButton,shownFill ? "Bots fill empty seats  ›" : "Friends only  ›",!session.InGame);
            modeDescription.text = session.Mode == GameMode.Deck ? "Bluff. Call. Survive." : "Hold'em. Higher stakes.";
            var players = session.SeatedInLobby();
            int humanCount = session.HumansInLobby;
            title.text = humanCount == 0 ? "Pull up a chair." : session.CanStart ? "Your table is ready." : "Waiting for one more…";
            int previewBots = shownFill ? 4 - Mathf.Max(1, players.Count) : 0;
            readiness.text = humanCount == 0 ? "Invite your friends. Their hands stay on their phones."
                : humanCount + (humanCount == 1 ? " phone connected" : " phones connected")
                    + (previewBots > 0 ? "  ·  " + previewBots + (previewBots == 1 ? " House bot" : " House bots") : "");
            for (int i = 0; i < seats.Length; i++)
            {
                if (i < players.Count)
                {
                    var peer = players[i];
                    seats[i].Set("phone:" + peer.ClientId + ":" + peer.Emoji,peer.Name,peer.Emoji,false,peer.Connected,false);
                }
                else if (shownFill && i >= Mathf.Max(1,players.Count))
                {
                    int botIndex = i - Mathf.Max(1,players.Count);
                    var bot = Content.Bots[Mathf.Min(botIndex,Content.Bots.Length - 1)];
                    seats[i].Set("bot:" + bot.Emoji,bot.Name,bot.Emoji,true,true,false);
                }
                else seats[i].Set("empty","Empty seat",null,false,false,true);
            }
            int connected = 0;
            foreach (var peer in session.Peers) if (peer.Connected) connected++;
            int watchers = Math.Max(0,connected - players.Count);
            watching.text = watchers > 0 ? watchers + (watchers == 1 ? " guest watching" : " guests watching") : "";
            watching.gameObject.SetActive(watchers > 0);
            startButton.interactable = session.CanStart;
            startHint.text = session.CanStart ? "" : shownFill ? "Join with a phone to start." : "At least 2 connected phones are needed.";
            reconnectHint.text = shownFill ? "Reconnect within 10 seconds to keep your seat; after that, a bot takes over."
                : "Reconnect within 10 seconds to keep your seat; otherwise you forfeit this match.";
            Layout();
        }

        void Layout(bool snap = false)
        {
            bool show = standingsOpen && seenMatches > 0;
            standingsPanel.gameObject.SetActive(show);
            standingsPanel.sizeDelta = new Vector2(460,leaderboard.Rect.sizeDelta.y + 40);
            Ui.SetButton(standingsButton,"Standings",true,seenMatches > 0);
            Highlight(standingsButton,show);
            for (int i = 0; i < seats.Length; i++)
                seats[i].SetLayout(new Vector2(show ? -690 + i * 290 : -570 + i * 380,30),show ? .82f : 1,
                    snap || !layoutInitialized);
            layoutInitialized = true;
        }

        static Text Label(Transform parent,string name,string text,int size,Color color,float x,float y,float width,float height,
            TextAnchor align = TextAnchor.MiddleCenter)
        {
            var label = Ui.Label(parent,name,text,size,color,align);
            label.rectTransform.Place(Vector2.one * .5f,Vector2.one * .5f,new Vector2(x,y),new Vector2(width,height));
            return label;
        }
        static void Place(Button button,float x,float y,float width,float height)
            => ((RectTransform)button.transform).Place(Vector2.one * .5f,Vector2.one * .5f,new Vector2(x,y),new Vector2(width,height));
        static void Highlight(Button button,bool selected)
        {
            button.targetGraphic.color = selected ? PlaceholderArt.Brass : new Color(1,1,1,.09f);
            button.GetComponentInChildren<Text>().color = selected ? PlaceholderArt.Ink : PlaceholderArt.Bone;
        }
        public void SetVisible(bool visible)
        {
            // BeginTable hides the lobby immediately after the host creates its score identities.
            // Preserve that zero-win baseline so even the first result can visibly change ranks.
            if (!visible && roomIdentity != null && roomIdentity.InGame)
                leaderboard.SetScores(roomIdentity.Scores,roomIdentity.Matches,false);
            root.gameObject.SetActive(visible);
        }
    }
}
