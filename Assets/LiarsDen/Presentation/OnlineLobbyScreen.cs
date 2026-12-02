using System;
using System.Collections.Generic;
using LiarsDen.Core;
using LiarsDen.Net;
using LiarsDen.Steam;
using UnityEngine;
using UnityEngine.UI;

namespace LiarsDen.Presentation
{
    /// <summary>Steam room browser and waiting room. Rendering only; every network action belongs to the controller.</summary>
    public sealed class OnlineLobbyScreen : MonoBehaviour
    {
        const string NamePreference = "liarsden.steam.playername";
        static readonly Color PanelColor = new Color(.075f, .085f, .082f, .98f);
        static readonly Color Quiet = new Color(.64f, .72f, .66f, 1);
        static readonly Color RowColor = new Color(.13f, .18f, .16f, .98f);
        RectTransform root, browser, waiting, listContent;
        InputField playerName;
        Text status, error, emptyTitle, emptyHint, roomCode, roomRules, waitingHint;
        Text eyebrow;
        Button refresh, create, quickMatch, start, bots, leave, deckRuleButton, maxPlayButton;
        readonly Text[] seatNames = new Text[4], seatRoles = new Text[4];
        readonly Image[] seatStripes = new Image[4];
        readonly List<Button> joinButtons = new List<Button>();
        ScrollRect scroll;
        bool busy, waitingRoom, owner, startAllowed, matching;
        bool deckMode;
        string shownDeckRule = "standard";
        int shownMaxPlayCards = 3;

        public Action OnRefresh, OnCreate, OnQuickMatch, OnStart, OnBots, OnLeave;
        public Action<ulong> OnJoin;
        public Action<string> OnDeckRuleChanged;
        public Action<int> OnMaxPlayCardsChanged;
        public string PlayerName => CleanPlayerName(playerName != null ? playerName.text : "Player");

        public void Build(RectTransform canvasRoot)
        {
            if (root != null) { root.gameObject.SetActive(false); Destroy(root.gameObject); }
            joinButtons.Clear();
            var shade = Ui.Panel(canvasRoot, "OnlineLobby", new Color(.02f, .025f, .025f, .56f), false);
            shade.raycastTarget = true;
            root = shade.rectTransform.Fill();
            var paper = Ui.Panel(root, "OnlineInvitation", PanelColor);
            paper.rectTransform.Place(Vector2.one * .5f, Vector2.one * .5f, new Vector2(-230, 100), new Vector2(1400, 770));
            var outline = paper.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(PlaceholderArt.Brass.r, PlaceholderArt.Brass.g, PlaceholderArt.Brass.b, .45f);
            outline.effectDistance = new Vector2(2, -2);
            var dropShadow = paper.gameObject.AddComponent<Shadow>();
            dropShadow.effectColor = new Color(0, 0, 0, .5f); dropShadow.effectDistance = new Vector2(10, -12);
            var body = paper.rectTransform;

            eyebrow = Label(body, "Eyebrow", "THE RACKET / ONLINE", 21, PlaceholderArt.Brass, -350, 333, 620, 32, TextAnchor.MiddleLeft);
            var title = Label(body, "Title", "BAD COMPANY", 55, PlaceholderArt.Bone, -255, 277, 810, 80, TextAnchor.MiddleLeft);
            title.font = Ui.DisplayFont;
            Label(body, "Tagline", "Good friends. Questionable decisions.", 25, Quiet, 415, 295, 490, 55, TextAnchor.MiddleRight);
            Rule(body, "HeaderRule", 0, 230, 1320, 2, new Color(.58f, .44f, .24f, .7f));
            Rule(body, "ColumnRule", -270, -31, 1, 454, new Color(1, 1, 1, .1f));

            Label(body, "NameLabel", "YOUR NAME AT THE TABLE", 20, PlaceholderArt.Brass, -465, 193, 330, 28, TextAnchor.MiddleLeft);
            var namePanel = Ui.Panel(body, "PlayerName", new Color(.20f, .25f, .21f, 1));
            namePanel.raycastTarget = true;
            namePanel.rectTransform.Place(Vector2.one * .5f, Vector2.one * .5f, new Vector2(-465, 143), new Vector2(330, 62));
            playerName = namePanel.gameObject.AddComponent<InputField>();
            playerName.targetGraphic = namePanel;
            playerName.characterLimit = 12;
            playerName.lineType = InputField.LineType.SingleLine;
            var nameText = Ui.Label(namePanel.transform, "Text", "", 29, PlaceholderArt.Bone, TextAnchor.MiddleLeft);
            nameText.supportRichText = false; nameText.rectTransform.Fill(14);
            playerName.textComponent = nameText;
            var placeholder = Ui.Label(namePanel.transform, "Placeholder", "Player", 29, Quiet, TextAnchor.MiddleLeft);
            placeholder.rectTransform.Fill(14); playerName.placeholder = placeholder;
            playerName.SetTextWithoutNotify(CleanPlayerName(PlayerPrefs.GetString(NamePreference, "Player")));
            playerName.onEndEdit.AddListener(_ => CommitPlayerName());

            quickMatch = Ui.Button(body, "QuickMatch", "Find me a table", PlaceholderArt.Brass, PlaceholderArt.Ink,
                () => { CommitPlayerName(); OnQuickMatch?.Invoke(); }, 28);
            Place(quickMatch, -465, 60, 330, 62);
            create = Ui.Button(body, "HostOnline", "Host a table", PlaceholderArt.Hex("254c40"), PlaceholderArt.Bone,
                () => { CommitPlayerName(); OnCreate?.Invoke(); }, 31);
            Place(create, -465, -15, 330, 56);
            bots = Ui.Button(body, "PlayWithBots", "Play with bots", PlaceholderArt.Hex("254c40"), PlaceholderArt.Bone,
                () => { CommitPlayerName(); OnBots?.Invoke(); }, 26);
            Place(bots, -465, -84, 330, 54);
            start = Ui.Button(body, "StartOnline", "Start game", PlaceholderArt.Brass, PlaceholderArt.Ink,
                () => OnStart?.Invoke(), 31);
            Place(start, -465, 38, 330, 74);
            waitingHint = Label(body, "WaitingHint", "", 24, Quiet, -465, -90, 330, 150);
            deckRuleButton = Ui.Button(body,"DeckRule","Standard · 20 cards",new Color(1,1,1,.09f),PlaceholderArt.Bone,
                () => { if (root.gameObject.activeInHierarchy && waitingRoom && owner && deckMode && !busy && !matching)
                    OnDeckRuleChanged?.Invoke(shownDeckRule == "shifty" ? "standard" : "shifty"); },18);
            Place(deckRuleButton,-465,-134,330,38);
            maxPlayButton = Ui.Button(body,"MaxPlayCards","Classic (1–3)",new Color(1,1,1,.09f),PlaceholderArt.Bone,
                () => { if (root.gameObject.activeInHierarchy && waitingRoom && owner && deckMode && !busy && !matching)
                    OnMaxPlayCardsChanged?.Invoke(shownMaxPlayCards == 5 ? 3 : 5); },19);
            Place(maxPlayButton,-465,-179,330,38);
            status = Label(body, "ConnectionStatus", "", 21, Quiet, -465, -228, 330, 70);
            status.supportRichText = false; // Search status contains authenticated players' arbitrary display names.
            leave = Ui.Button(body, "LeaveOnline", "Back", new Color(1, 1, 1, .09f), PlaceholderArt.Bone,
                () => OnLeave?.Invoke(), 24);
            Place(leave, -465, -295, 330, 52);

            browser = Ui.Rect("RoomBrowser", body).Fill();
            Label(browser, "OpenTables", "OPEN TABLES", 22, PlaceholderArt.Brass, 5, 193, 480, 30, TextAnchor.MiddleLeft);
            refresh = Ui.Button(browser, "RefreshRooms", "Refresh", new Color(1, 1, 1, .09f), PlaceholderArt.Bone,
                () => OnRefresh?.Invoke(), 23);
            Place(refresh, 580, 193, 156, 44);
            emptyTitle = Label(browser, "EmptyTitle", "Find a table", 35, PlaceholderArt.Bone, 195, 30, 820, 65);
            emptyTitle.font = Ui.DisplayFont;
            emptyHint = Label(browser, "EmptyHint", "Refresh to look for other players,\nor host a table and let them come to you.", 26, Quiet, 195, -59, 790, 98);

            var viewport = Ui.Panel(browser, "RoomViewport", new Color(0, 0, 0, .01f), false);
            viewport.raycastTarget = true;
            viewport.rectTransform.Place(Vector2.one * .5f, Vector2.one * .5f, new Vector2(195, -61), new Vector2(900, 430));
            viewport.gameObject.AddComponent<RectMask2D>();
            listContent = Ui.Rect("RoomRows", viewport.transform);
            listContent.anchorMin = new Vector2(0, 1); listContent.anchorMax = Vector2.one;
            listContent.pivot = new Vector2(.5f, 1); listContent.anchoredPosition = Vector2.zero;
            listContent.sizeDelta = Vector2.zero;
            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = listContent; scroll.viewport = viewport.rectTransform;
            scroll.horizontal = false; scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 36;
            Label(browser, "BrowserFootnote", "Four real seats. Empty chairs become bots when the host starts.", 20, Quiet, 195, -300, 900, 42);

            waiting = Ui.Rect("WaitingRoom", body).Fill();
            roomCode = Label(waiting, "RoomCode", "TABLE —", 38, PlaceholderArt.Bone, 15, 183, 510, 62, TextAnchor.MiddleLeft);
            roomCode.font = Ui.DisplayFont;
            roomRules = Label(waiting, "RoomRules", "", 23, Quiet, 435, 184, 440, 62, TextAnchor.MiddleRight);
            for (int i = 0; i < 4; ++i)
            {
                var row = Ui.Panel(waiting, "Seat" + i, RowColor);
                row.rectTransform.Place(Vector2.one * .5f, Vector2.one * .5f, new Vector2(195, 88 - i * 93), new Vector2(900, 78));
                seatStripes[i] = Ui.Panel(row.transform, "SeatStripe", PlaceholderArt.Brass, false);
                seatStripes[i].rectTransform.Place(new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(0, 0), new Vector2(4, 54));
                var number = Ui.Label(row.transform, "SeatNumber", (i + 1).ToString("00"), 23, Quiet, TextAnchor.MiddleCenter);
                number.rectTransform.Place(new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(15, 0), new Vector2(58, 60));
                seatNames[i] = Ui.Label(row.transform, "Player", "", 30, PlaceholderArt.Bone, TextAnchor.MiddleLeft);
                seatNames[i].supportRichText = false;
                seatNames[i].rectTransform.Place(new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(94, 0), new Vector2(525, 60));
                seatRoles[i] = Ui.Label(row.transform, "Role", "", 21, Quiet, TextAnchor.MiddleRight);
                seatRoles[i].rectTransform.Place(new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(-26, 0), new Vector2(200, 60));
            }
            Label(waiting, "WaitingFootnote", "No need to fill every chair. The house knows a few people.", 21, Quiet, 195, -302, 900, 42);
            error = Label(body, "OnlineError", "", 21, new Color(1, .69f, .43f), 0, -352, 1310, 47);
            error.supportRichText = false;
            error.resizeTextForBestFit = true; error.resizeTextMinSize = 17; error.resizeTextMaxSize = 21;
            ShowBrowser("Choose a table or open your own.");
            SetVisible(false);
        }

        public void ShowBrowser(string message)
        {
            if (root == null) return;
            waitingRoom = false; owner = startAllowed = false;
            browser.gameObject.SetActive(true); waiting.gameObject.SetActive(false);
            status.text = message ?? "Choose a table or open your own.";
            waitingHint.text = "Find players first.\nHouse bots fill any empty seats.";
            emptyTitle.text = "Find a table";
            emptyHint.text = "Refresh to look for other players,\nor host a table and let them come to you.";
            ClearRows(); SetError(null); RefreshControls();
        }

        public void ShowLobbies(LobbySummary[] lobbies)
        {
            if (root == null) return;
            waitingRoom = false;
            browser.gameObject.SetActive(true); waiting.gameObject.SetActive(false);
            ClearRows(); SetError(null);
            int count = 0;
            if (lobbies != null) foreach (var room in lobbies)
            {
                if (room == null || count >= 30) continue;
                AddRoom(room, count++);
            }
            listContent.sizeDelta = new Vector2(0, count * 91);
            scroll.verticalNormalizedPosition = 1;
            emptyTitle.gameObject.SetActive(count == 0); emptyHint.gameObject.SetActive(count == 0);
            emptyTitle.text = "No open tables yet";
            emptyHint.text = "Host one for other players to find,\nor take a seat with the bots.";
            status.text = count == 0 ? "The room is quiet.\nYour table could be the first." : count + (count == 1 ? " open table." : " open tables.") + "\nPick your company carefully.";
            RefreshControls();
        }

        public void ShowWaiting(string code, IReadOnlyList<string> names, bool isHost, string mode, string punishment, bool canStart,string deckRule = "standard",int maxPlayCards = 3)
        {
            deckMode = mode == null || mode.IndexOf("poker",StringComparison.OrdinalIgnoreCase) < 0;
            shownDeckRule = deckRule == "shifty" ? "shifty" : "standard"; shownMaxPlayCards = maxPlayCards == 5 ? 5 : 3;
            if (root == null) return;
            waitingRoom = true; owner = isHost; startAllowed = canStart;
            browser.gameObject.SetActive(false); waiting.gameObject.SetActive(true);
            roomCode.text = "TABLE " + Protocol.CleanCode(code);
            roomRules.text = ModeName(mode) + "\n" + (string.Equals(punishment, "moonshine", StringComparison.OrdinalIgnoreCase) ? "Moonshine" : "Revolver");
            for (int i = 0; i < 4; ++i)
            {
                bool human = names != null && i < names.Count && !string.IsNullOrWhiteSpace(names[i]);
                seatNames[i].text = human ? Protocol.CleanName(names[i]) : "House regular";
                seatNames[i].color = human ? PlaceholderArt.Bone : Quiet;
                seatRoles[i].text = human ? (i == 0 ? "HOST" : "PLAYER") : "BOT · JOINS AT START";
                seatStripes[i].color = human ? PlaceholderArt.Brass : new Color(.31f, .40f, .35f, 1);
            }
            waitingHint.text = isHost ? "Your table. Your timing.\nStart when you're ready." : "Take a seat.\nThe host will start the game.";
            status.text = isHost ? "Empty seats will be filled by bots." : "Connected to the host.";
            RefreshControls();
        }

        public void SetBusy(bool value) { busy = value; RefreshControls(); }
        public void SetSearchStatus(string value) { if (status) status.text = value ?? ""; }
        public void SetMatching(bool value, int remaining, int humans)
        {
            bool wasMatching = matching;
            matching = value;
            if (value && remaining >= 0 && waitingRoom)
            {
                humans = Mathf.Clamp(humans, 1, 4);
                waitingHint.text = "Finding players · " + remaining + "s\n" + humans + (humans == 1 ? " person" : " people") +
                    " · " + (4-humans) + " House bots";
                status.text = humans < 4 ? "Empty seats become clearly named bots when the countdown ends." : "Full table. Getting ready…";
            }
            else if (value && !waitingRoom) waitingHint.text = "Searching your selected game and house rules.\nYou can cancel at any time.";
            else if (!value && wasMatching)
                waitingHint.text = waitingRoom ? (owner ? "Your table. Your timing.\nStart when you're ready." : "Take a seat.\nThe host will start the game.")
                    : "Find players first.\nHouse bots fill any empty seats.";
            RefreshControls();
        }
        public void SetDevelopment(bool value) { if (eyebrow) eyebrow.text = value ? "THE RACKET / STEAM PLAYTEST" : "THE RACKET / ONLINE"; }
        public void SetError(string message) { if (error != null) error.text = message ?? ""; }
        public void SetVisible(bool value) { if (root != null) root.gameObject.SetActive(value); }

        void AddRoom(LobbySummary room, int index)
        {
            var row = Ui.Panel(listContent, "Room" + room.Id, RowColor);
            row.rectTransform.Place(new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -index * 91), new Vector2(900, 80));
            var name = Ui.Label(row.transform, "HostName", Protocol.CleanName(room.Name) + "'s table", 29, PlaceholderArt.Bone, TextAnchor.MiddleLeft);
            name.supportRichText = false;
            name.rectTransform.Place(new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(21, 13), new Vector2(400, 40));
            var details = Ui.Label(row.transform, "Rules", (room.Mode == GameMode.Poker ? "Liar's Poker" : "Liar's Deck") + "  /  "
                + (room.Punishment == "moonshine" ? "Moonshine" : "Revolver"), 20, Quiet, TextAnchor.MiddleLeft);
            details.rectTransform.Place(new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(22, -20), new Vector2(510, 30));
            var players = Ui.Label(row.transform, "Players", Mathf.Clamp(room.Members, 0, 4) + " / 4", 29, PlaceholderArt.Brass, TextAnchor.MiddleCenter);
            players.rectTransform.Place(new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(-180, 0), new Vector2(100, 60));
            ulong id = room.Id;
            var join = Ui.Button(row.transform, "Join", "Join", PlaceholderArt.Hex("286652"), PlaceholderArt.Bone,
                () => { CommitPlayerName(); OnJoin?.Invoke(id); }, 26);
            ((RectTransform)join.transform).Place(new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(-15, 0), new Vector2(147, 55));
            joinButtons.Add(join);
        }

        void ClearRows()
        {
            Ui.Clear(listContent); joinButtons.Clear(); listContent.sizeDelta = Vector2.zero;
            emptyTitle.gameObject.SetActive(true); emptyHint.gameObject.SetActive(true);
            scroll.StopMovement();
        }
        void RefreshControls()
        {
            if (root == null) return;
            Ui.SetButton(deckRuleButton,shownDeckRule == "shifty" ? "Shifty Deck · 4 / 6 / 8 + 2 Jokers" : "Standard · 6K / 6Q / 6A + 2 Jokers",waitingRoom && owner && deckMode && !busy && !matching,waitingRoom && deckMode);
            Ui.SetButton(maxPlayButton,shownMaxPlayCards == 5 ? "First Out (up to 5)" : "Classic (1–3)",waitingRoom && owner && deckMode && !busy && !matching,waitingRoom && deckMode);
            create.gameObject.SetActive(!waitingRoom); quickMatch.gameObject.SetActive(!waitingRoom); bots.gameObject.SetActive(!waitingRoom);
            start.gameObject.SetActive(waitingRoom && owner);
            create.interactable = quickMatch.interactable = bots.interactable = refresh.interactable = !busy && !matching;
            start.interactable = !busy && startAllowed;
            playerName.interactable = !busy && !waitingRoom && !matching;
            waitingHint.rectTransform.anchoredPosition = new Vector2(-465, waitingRoom ? deckMode ? -57 : -90 : -157);
            waitingHint.rectTransform.sizeDelta = new Vector2(330, waitingRoom ? deckMode ? 95 : 145 : 80);
            status.rectTransform.anchoredPosition = new Vector2(-465,waitingRoom && deckMode ? -237 : -228);
            status.rectTransform.sizeDelta = new Vector2(330,waitingRoom && deckMode ? 58 : 70);
            foreach (var button in joinButtons) if (button != null) button.interactable = !busy && !matching;
            Ui.SetButton(leave, matching ? "Cancel search" : waitingRoom ? "Leave table" : "Back", true);
            Ui.SetButton(refresh, busy ? "Working…" : "Refresh", !busy && !matching);
        }
        void CommitPlayerName()
        {
            string clean = PlayerName;
            playerName.SetTextWithoutNotify(clean);
            PlayerPrefs.SetString(NamePreference, clean);
        }
        static string CleanPlayerName(string value) => string.IsNullOrWhiteSpace(value) ? "Player" : Protocol.CleanName(value);
        static string ModeName(string value) => value != null && value.IndexOf("poker", StringComparison.OrdinalIgnoreCase) >= 0 ? "Liar's Poker" : "Liar's Deck";
        static Text Label(Transform parent, string name, string value, int size, Color color, float x, float y,
            float width, float height, TextAnchor alignment = TextAnchor.MiddleCenter)
        {
            var label = Ui.Label(parent, name, value, size, color, alignment);
            label.rectTransform.Place(Vector2.one * .5f, Vector2.one * .5f, new Vector2(x, y), new Vector2(width, height));
            return label;
        }
        static void Place(Button button, float x, float y, float width, float height) =>
            ((RectTransform)button.transform).Place(Vector2.one * .5f, Vector2.one * .5f, new Vector2(x, y), new Vector2(width, height));
        static void Rule(Transform parent, string name, float x, float y, float width, float height, Color color) =>
            Ui.Panel(parent, name, color, false).rectTransform.Place(Vector2.one * .5f, Vector2.one * .5f, new Vector2(x, y), new Vector2(width, height));
        void OnDestroy() { if (root != null) Destroy(root.gameObject); }
    }
}
