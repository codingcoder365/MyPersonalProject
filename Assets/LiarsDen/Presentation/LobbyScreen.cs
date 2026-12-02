using System;
using LiarsDen.Core;
using LiarsDen.Net;
using UnityEngine;
using UnityEngine.UI;

namespace LiarsDen.Presentation
{
    /// <summary>Player-first waiting room with persistent joining and an explicitly phone-owned TV state.</summary>
    public sealed class LobbyScreen : MonoBehaviour
    {
        RectTransform root, body, standingsPanel;
        readonly LobbySeatTile[] seats = new LobbySeatTile[4];
        Text title, readiness, watching, startHint, modeDescription, reconnectHint;
        Text roomCode, address, joinHint, phoneHost, phoneSettings, phonePrompt;
        QrCodeImage qr;
        Button deckButton, pokerButton, startButton, punishmentButton, fillButton, inviteButton, standingsButton, deckRuleButton, maxPlayButton;
        RoomLeaderboard leaderboard;
        bool shownFill = true, standingsOpen, layoutInitialized, phoneControlled;
        string shownPunishment = "moonshine";
        string shownDeckRule = "standard";
        int shownMaxPlayCards = 3;
        HostSession roomIdentity;
        int seenMatches;

        public Action<GameMode> OnModeChanged;
        public Action<string> OnPunishmentChanged;
        public Action<bool> OnFillEmptySeatsChanged;
        public Action<string> OnDeckRuleChanged;
        public Action<int> OnMaxPlayCardsChanged;
        public Action OnStart, OnBack, OnInvite;
        public bool StandingsOpen => standingsOpen && standingsPanel.gameObject.activeSelf;
        public string EncodedUrl => qr.Text;
        bool CanEdit => !phoneControlled && roomIdentity != null && !roomIdentity.InGame && !roomIdentity.BriefingActive;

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
            Place(inviteButton, 305, 410, 210, 58);
            standingsButton = Ui.Button(body, "Standings", "Standings", new Color(.08f,.075f,.09f,.8f), PlaceholderArt.Bone,
                () => { standingsOpen = !standingsOpen; Layout(); }, 24);
            Place(standingsButton, 305, 340, 210, 50);

            var joinPanel = Ui.Rect("JoinPanel",body).Fill();
            qr = QrCodeImage.Create(joinPanel,"PhoneQr",280);
            ((RectTransform)qr.transform).Place(Vector2.one*.5f,Vector2.one*.5f,new Vector2(650,330),new Vector2(280,280));
            roomCode = Label(joinPanel,"RoomCode","",31,PlaceholderArt.Bone,650,165,440,42);
            address = Label(joinPanel,"PhoneAddress","",20,PlaceholderArt.Bone,650,121,440,36);
            joinHint = Label(joinPanel,"JoinHint","Same Wi-Fi · no app needed",18,new Color(.78f,.76f,.72f),650,88,440,28);
            roomCode.supportRichText = address.supportRichText = false;
            address.resizeTextForBestFit = true; address.resizeTextMinSize = 16; address.resizeTextMaxSize = 20;

            for (int i = 0; i < seats.Length; i++) seats[i] = LobbySeatTile.Create(body, i, () => OnInvite?.Invoke());
            var standBg = Ui.Panel(body, "StandingsPanel", new Color(.065f,.06f,.075f,.92f));
            standingsPanel = standBg.rectTransform;
            standingsPanel.Place(Vector2.one * .5f, new Vector2(.5f,1), new Vector2(650,60), new Vector2(460,320));
            leaderboard = RoomLeaderboard.Create(standingsPanel, "Leaderboard", 420, 4);
            leaderboard.Rect.anchorMin = leaderboard.Rect.anchorMax = new Vector2(.5f,1);
            leaderboard.Rect.pivot = new Vector2(.5f,1);
            leaderboard.Rect.anchoredPosition = new Vector2(0,-20);

            var strip = Ui.Panel(body, "Control strip", new Color(.065f,.06f,.075f,.9f));
            strip.rectTransform.Place(Vector2.one * .5f, Vector2.one * .5f, new Vector2(0,-350), new Vector2(1760,130));
            deckButton = Ui.Button(body, "Deck", "Liar's Deck", PlaceholderArt.Brass, PlaceholderArt.Ink, () => { if (CanEdit) OnModeChanged?.Invoke(GameMode.Deck); }, 23);
            pokerButton = Ui.Button(body, "Poker", "Liar's Poker", PlaceholderArt.Brass, PlaceholderArt.Ink, () => { if (CanEdit) OnModeChanged?.Invoke(GameMode.Poker); }, 23);
            Place(deckButton,-745,-335,180,56); Place(pokerButton,-545,-335,180,56);
            modeDescription = Label(body,"ModeDescription","",19,PlaceholderArt.Bone,-645,-389,390,28);
            deckRuleButton = Ui.Button(body,"DeckRule","Standard deck  ›",Color.clear,PlaceholderArt.Bone,
                () => { if (CanEdit && roomIdentity.Mode == GameMode.Deck) OnDeckRuleChanged?.Invoke(shownDeckRule == "shifty" ? "standard" : "shifty"); },19);
            Place(deckRuleButton,-645,-389,390,32);
            maxPlayButton = Ui.Button(body,"MaxPlayCards","Classic (1–3)  ›",Color.clear,PlaceholderArt.Bone,
                () => { if (CanEdit && roomIdentity.Mode == GameMode.Deck) OnMaxPlayCardsChanged?.Invoke(shownMaxPlayCards == 5 ? 3 : 5); },19);
            Place(maxPlayButton,-265,-395,300,32);
            punishmentButton = Ui.Button(body,"Punishment","",new Color(1,1,1,.09f),PlaceholderArt.Bone,
                () => { if (CanEdit) OnPunishmentChanged?.Invoke(shownPunishment == "moonshine" ? "revolver" : "moonshine"); },23);
            Place(punishmentButton,-265,-347,280,62);
            fillButton = Ui.Button(body,"FillEmptySeats","",new Color(1,1,1,.09f),PlaceholderArt.Bone,
                () => { if (CanEdit) OnFillEmptySeatsChanged?.Invoke(!shownFill); },23);
            Place(fillButton,70,-347,330,62);
            startButton = Ui.Button(body,"Start","Start game",PlaceholderArt.HellRed,Color.white,() => { if (CanEdit && roomIdentity.CanStart) OnStart?.Invoke(); },31);
            Place(startButton,570,-337,380,76);
            startHint = Label(body,"StartHint","",20,PlaceholderArt.Bone,570,-394,470,28);
            phoneHost = Label(body,"PhoneHost","",27,PlaceholderArt.Bone,-550,-326,760,48);
            phoneHost.supportRichText = false; phoneHost.resizeTextForBestFit = true;
            phoneHost.resizeTextMinSize = 20; phoneHost.resizeTextMaxSize = 27;
            phoneSettings = Label(body,"PhoneSettings","",23,PlaceholderArt.Bone,155,-347,570,90);
            phonePrompt = Label(body,"PhoneStartPrompt","",28,PlaceholderArt.Bone,680,-347,390,90);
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
            phoneControlled = session.PhoneControlsEnabled;
            shownFill = session.FillEmptySeats; shownPunishment = session.Punishment;
            shownDeckRule = session.DeckRule; shownMaxPlayCards = session.MaxPlayCards;
            string join = RoomInvitePanel.JoinUrl(url,session.Code);
            qr.SetText(join); roomCode.text = "ROOM " + session.Code;
            address.text = join != null ? new Uri(url).GetLeftPart(UriPartial.Authority) : "Connect this computer to Wi-Fi or Ethernet.";
            joinHint.text = join != null ? "Same Wi-Fi · no app needed" : "A network address is needed to join.";
            Highlight(deckButton, session.Mode == GameMode.Deck); Highlight(pokerButton, session.Mode == GameMode.Poker);
            deckButton.interactable = pokerButton.interactable = CanEdit;
            Ui.SetButton(inviteButton,"Invite / details",true);
            Ui.SetButton(punishmentButton,shownPunishment == "moonshine" ? "Moonshine  ›" : "Revolver  ›",CanEdit);
            Ui.SetButton(fillButton,shownFill ? "Bots fill empty seats  ›" : "Friends only  ›",CanEdit);
            modeDescription.text = session.Mode == GameMode.Deck ? "Bluff. Call. Survive." : "Hold'em. Higher stakes.";
            Ui.SetButton(deckRuleButton,shownDeckRule == "shifty" ? "Shifty Deck · 20 cards  ›" : "Standard deck · 20 cards  ›",CanEdit);
            Ui.SetButton(maxPlayButton,shownMaxPlayCards == 5 ? "First Out (up to 5)  ›" : "Classic (1–3)  ›",CanEdit);
            var players = session.SeatedInLobby();
            int humanCount = session.HumansInLobby;
            title.text = humanCount == 0 ? "Pull up a chair." : session.CanStart ? "Your table is ready." : "Waiting for one more…";
            int previewBots = shownFill ? 4 - Mathf.Max(1, players.Count) : 0;
            readiness.text = humanCount == 0 ? "Scan the QR. Your cards stay on your phone."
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
            startButton.interactable = CanEdit && session.CanStart;
            foreach (var control in new[]{deckButton,pokerButton,punishmentButton,fillButton,startButton})
                control.gameObject.SetActive(!phoneControlled);
            modeDescription.gameObject.SetActive(!phoneControlled && session.Mode != GameMode.Deck);
            deckRuleButton.gameObject.SetActive(!phoneControlled && session.Mode == GameMode.Deck);
            maxPlayButton.gameObject.SetActive(!phoneControlled && session.Mode == GameMode.Deck);
            startHint.gameObject.SetActive(!phoneControlled);
            phoneHost.gameObject.SetActive(phoneControlled);
            phoneSettings.gameObject.SetActive(phoneControlled);
            phonePrompt.gameObject.SetActive(phoneControlled);
            phoneHost.text = session.HasPhoneHost ? session.PhoneHostName + " is hosting from their phone" : "The first phone to join hosts this table";
            phoneSettings.text = (session.Mode == GameMode.Deck ? "Liar’s Deck" : "Liar’s Poker") + "  ·  "
                + (shownPunishment == "moonshine" ? "Moonshine" : "Revolver") + "\n"
                + (session.Mode == GameMode.Deck ? (shownDeckRule == "shifty" ? "Shifty Deck · public counts each round" : "20 cards · 6K / 6Q / 6A + 2 Jokers") + "\n" : "")
                + (session.Mode == GameMode.Deck ? (shownMaxPlayCards == 5 ? "First Out (up to 5)" : "Classic (1–3)") + " · " : "")
                + (shownFill ? "Empty seats: bots" : "Friends only") + "  ·  " + (session.ShowQuickRules ? "Quick rules on" : "Quick rules off");
            phonePrompt.text = session.BriefingActive ? "Look at the TV" : !session.HasPhoneHost ? "Scan to get started"
                : session.CanStart ? "Host taps Start\non their phone" : "Waiting for\nanother phone…";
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
                seats[i].SetLayout(new Vector2(-690 + i * 290,30),.82f,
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
            button.GetComponentInChildren<Text>(true).color = selected ? PlaceholderArt.Ink : PlaceholderArt.Bone;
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
