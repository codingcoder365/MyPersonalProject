using System;
using System.Net;
using LiarsDen.Core;
using LiarsDen.Net;
using UnityEngine;
using UnityEngine.UI;

namespace LiarsDen.Presentation
{
    /// <summary>The host's LAN waiting room. All game and connection state belongs to HostSession.</summary>
    public sealed class LobbyScreen : MonoBehaviour
    {
        RectTransform root;
        Text code, address, networkHint, screenHint, watching, startHint;
        readonly Text[] seats = new Text[4];
        Button deckButton, pokerButton, startButton, punishmentButton;
        string shownPunishment = "moonshine";
        Text modeDescription;
        Toggle hostPlays;
        InputField hostName;
        Text hostNameLabel;
        Text joinTitle, codeTitle, qrCaption;
        QrCodeImage phoneQr;

        public Action<GameMode> OnModeChanged;
        public Action<bool> OnHostPlaysChanged;
        public Action<string> OnHostNameChanged;
        public Action<string> OnPunishmentChanged;
        public Action OnStart, OnBack;

        public void Build(RectTransform canvasRoot)
        {
            var shade = Ui.Panel(canvasRoot, "Lobby", new Color(0.05f, 0.01f, 0.02f, 0.88f), false);
            shade.raycastTarget = true;
            root = shade.rectTransform.Fill();

            var panel = Ui.Panel(root, "LobbyPanel", new Color(0.16f, 0.055f, 0.07f, 0.97f));
            panel.rectTransform.Place(Vector2.one * 0.5f, Vector2.one * 0.5f, Vector2.zero, new Vector2(1540, 930));
            var body = panel.rectTransform;

            Label(body, "Title", "GET THE TABLE TOGETHER", 58, PlaceholderArt.Brass, 0, 395, 1420, 78, FontStyle.Bold);
            Label(body, "Subtitle", "Four seats. Friends on phones. Bots fill the empty chairs.", 26, PlaceholderArt.Bone, 0, 335, 1420, 42);

            joinTitle = Label(body, "JoinTitle", "1. SCAN OR OPEN THIS ADDRESS", 22, PlaceholderArt.Brass, -225, 264, 490, 36, FontStyle.Bold);
            address = Label(body, "PhoneAddress", "", 32, Color.white, -225, 204, 490, 78, FontStyle.Bold);
            address.supportRichText = false;
            address.resizeTextForBestFit = true;
            address.resizeTextMinSize = 20;
            address.resizeTextMaxSize = 32;
            networkHint = Label(body, "NetworkHint", "Use the same Wi-Fi as this computer. No app needed.", 22, PlaceholderArt.Bone, -225, 143, 490, 42);
            codeTitle = Label(body, "CodeTitle", "2. ENTER THIS CODE IF ASKED", 22, PlaceholderArt.Brass, -225, 82, 490, 36, FontStyle.Bold);
            code = Label(body, "RoomCode", "", 112, Color.white, -225, 3, 490, 135, FontStyle.Bold);
            phoneQr = QrCodeImage.Create(body, "PhoneQr", 230);
            ((RectTransform)phoneQr.transform).Place(Vector2.one * .5f, Vector2.one * .5f,
                new Vector2(-620, 140), new Vector2(230, 230));
            qrCaption = Label(body, "QrCaption", "SCAN TO JOIN", 20, PlaceholderArt.Brass, -620, 8, 230, 30, FontStyle.Bold);

            Label(body, "PlayersTitle", "AT THE TABLE", 25, PlaceholderArt.Brass, -355, -96, 750, 38, FontStyle.Bold);
            for (int i = 0; i < seats.Length; i++)
            {
                var row = Ui.Panel(body, "Seat" + i, new Color(1, 1, 1, 0.055f));
                row.rectTransform.Place(Vector2.one * 0.5f, Vector2.one * 0.5f, new Vector2(-355, -150 - i * 53), new Vector2(750, 46));
                seats[i] = Ui.Label(row.transform, "Name", "", 26, PlaceholderArt.Bone, TextAnchor.MiddleLeft);
                seats[i].rectTransform.Fill(12);
            }

            Label(body, "ModeTitle", "GAME MODE", 24, PlaceholderArt.Brass, 440, 264, 560, 36, FontStyle.Bold);
            deckButton = Ui.Button(body, "Deck", "Liar's Deck", PlaceholderArt.Brass, PlaceholderArt.Ink, () => OnModeChanged?.Invoke(GameMode.Deck), 28);
            Place(deckButton, 296, 206, 270, 68);
            pokerButton = Ui.Button(body, "Poker", "Liar's Poker", PlaceholderArt.Brass, PlaceholderArt.Ink, () => OnModeChanged?.Invoke(GameMode.Poker), 28);
            Place(pokerButton, 584, 206, 270, 68);
            modeDescription = Label(body, "ModeDescription", "", 21, PlaceholderArt.Bone, 440, 150, 560, 42);
            punishmentButton = Ui.Button(body, "Punishment", "", new Color(1, 1, 1, .1f), PlaceholderArt.Bone,
                () => OnPunishmentChanged?.Invoke(shownPunishment == "moonshine" ? "revolver" : "moonshine"), 21);
            Place(punishmentButton, 440, 103, 560, 37);

            var togglePanel = Ui.Panel(body, "HostPlays", new Color(1, 1, 1, 0.10f));
            togglePanel.raycastTarget = true;
            togglePanel.rectTransform.Place(Vector2.one * 0.5f, Vector2.one * 0.5f, new Vector2(440, 52), new Vector2(560, 76));
            hostPlays = togglePanel.gameObject.AddComponent<Toggle>();
            hostPlays.targetGraphic = togglePanel;
            var box = Ui.Panel(togglePanel.transform, "Checkbox", new Color(0.04f, 0.02f, 0.025f, 1));
            box.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(44, 44));
            var check = Ui.Label(box.transform, "Check", "✓", 34, PlaceholderArt.Brass, TextAnchor.MiddleCenter, FontStyle.Bold);
            check.rectTransform.Fill();
            hostPlays.graphic = check;
            var toggleLabel = Ui.Label(togglePanel.transform, "Label", "I'm playing on this screen too", 27, PlaceholderArt.Bone, TextAnchor.MiddleLeft);
            toggleLabel.rectTransform.Fill();
            toggleLabel.rectTransform.offsetMin = new Vector2(74, 0);
            toggleLabel.rectTransform.offsetMax = new Vector2(-10, 0);
            hostPlays.onValueChanged.AddListener(value => OnHostPlaysChanged?.Invoke(value));

            screenHint = Label(body, "ScreenMode", "", 24, PlaceholderArt.Bone, 440, -32, 560, 75);
            hostNameLabel = Label(body, "HostNameLabel", "YOUR NAME ON THIS SCREEN", 21, PlaceholderArt.Brass, 440, -103, 560, 32, FontStyle.Bold);
            var namePanel = Ui.Panel(body, "HostName", new Color(1, 1, 1, 0.12f));
            namePanel.raycastTarget = true;
            namePanel.rectTransform.Place(Vector2.one * 0.5f, Vector2.one * 0.5f, new Vector2(440, -155), new Vector2(560, 64));
            hostName = namePanel.gameObject.AddComponent<InputField>();
            hostName.targetGraphic = namePanel;
            hostName.characterLimit = 12;
            hostName.lineType = InputField.LineType.SingleLine;
            var nameText = Ui.Label(namePanel.transform, "Text", "Host", 29, Color.white, TextAnchor.MiddleLeft);
            nameText.supportRichText = false;
            nameText.rectTransform.Fill(14);
            hostName.textComponent = nameText;
            var placeholder = Ui.Label(namePanel.transform, "Placeholder", "Host", 29, new Color(1, 1, 1, 0.4f), TextAnchor.MiddleLeft, FontStyle.Italic);
            placeholder.rectTransform.Fill(14);
            hostName.placeholder = placeholder;
            hostName.onEndEdit.AddListener(value => OnHostNameChanged?.Invoke(value));

            watching = Label(body, "Spectators", "", 22, PlaceholderArt.Bone, 440, -227, 560, 55);
            startHint = Label(body, "StartHint", "", 22, PlaceholderArt.Bone, 440, -281, 560, 46);
            startButton = Ui.Button(body, "Start", "Start game", PlaceholderArt.HellRed, Color.white, () =>
            {
                if (hostPlays.isOn) OnHostNameChanged?.Invoke(hostName.text);
                OnStart?.Invoke();
            }, 34);
            Place(startButton, 440, -343, 560, 76);

            var back = Ui.Button(body, "Back", "Back", new Color(1, 1, 1, 0.10f), PlaceholderArt.Bone, () => OnBack?.Invoke(), 25);
            Place(back, -650, -405, 160, 52);
            Label(body, "ReconnectHint", "Dropped connection? Reopen the phone tab within 10 seconds to keep your seat.", 20,
                new Color(1, 1, 1, 0.65f), 90, -415, 1160, 36);
            SetVisible(false);
        }

        public void Render(HostSession session, string url)
        {
            code.text = session.Code;
            address.text = url ?? "";
            string joinUrl = PhoneJoinUrl(url, session.Code);
            bool localOnly = joinUrl == null;
            phoneQr.SetText(joinUrl);
            qrCaption.gameObject.SetActive(!localOnly);
            JoinLayout(!localOnly);
            networkHint.text = localOnly
                ? "No LAN address found. Connect this computer to Wi-Fi or Ethernet."
                : "Use the same Wi-Fi as this computer. No app needed.";
            Highlight(deckButton, session.Mode == GameMode.Deck);
            Highlight(pokerButton, session.Mode == GameMode.Poker);
            shownPunishment = session.Punishment;
            bool moonshine = shownPunishment == "moonshine";
            Ui.SetButton(punishmentButton, "House rules: " + (moonshine ? "Moonshine" : "Revolver") + "  ›", !session.InGame);
            modeDescription.text = session.Mode == GameMode.Deck ? "Play face down. Call bluffs. Survive the house." :
                moonshine ? "Hold'em where every bet spikes another of 8 shots." : "Hold'em with bullets as your bet.";
            hostPlays.SetIsOnWithoutNotify(session.HostPlays);
            hostName.interactable = session.HostPlays;
            hostNameLabel.color = session.HostPlays ? PlaceholderArt.Brass : new Color(1, 1, 1, 0.35f);
            if (!hostName.isFocused) hostName.SetTextWithoutNotify(session.HostName);
            screenHint.text = session.HostPlays
                ? "HOST PLAYS: your hand appears here.\nOthers play on their phones."
                : "TV MODE: this screen shows the table.\nEveryone keeps their hand on their phone.";

            var seated = session.SeatedInLobby();
            int seat = 0;
            if (session.HostPlays) SetSeat(seat++, session.HostName, "this screen", PlaceholderArt.Brass);
            foreach (var peer in seated)
                SetSeat(seat++, peer.Name, peer.Connected ? "phone ready" : "reconnecting…", peer.Connected ? PlaceholderArt.Bone : PlaceholderArt.Brass);
            while (seat < seats.Length)
            {
                SetSeat(seat, "Bot", "joins when you start", new Color(1, 1, 1, 0.55f));
                seat++;
            }
            int watchers = Math.Max(0, session.Peers.Count - seated.Count);
            watching.text = watchers > 0
                ? watchers + (watchers == 1 ? " extra guest is watching." : " extra guests are watching.") + "\nThe table has four seats."
                : "Friends take seats in the order they join.\nExtra guests can watch.";
            startButton.interactable = session.CanStart;
            startHint.text = session.CanStart ? "Ready when you are." : "Join with a phone or turn on host play to start.";
        }

        void SetSeat(int index, string name, string status, Color color)
        {
            if (index >= seats.Length) return;
            seats[index].text = (index + 1) + "   " + Ui.Esc(name) + "   ·   " + status;
            seats[index].color = color;
        }

        static string PhoneJoinUrl(string url, string roomCode)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) || uri.IsLoopback ||
                string.IsNullOrEmpty(uri.Host) || !string.IsNullOrEmpty(uri.UserInfo) ||
                uri.Host.TrimEnd('.').Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
                uri.Host.TrimEnd('.').EndsWith(".localhost", StringComparison.OrdinalIgnoreCase)) return null;
            if (IPAddress.TryParse(uri.Host, out var ip) &&
                (IPAddress.IsLoopback(ip) || ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.IPv6Any))) return null;
            return new UriBuilder(uri) { Path = "/", Query = "code=" + Uri.EscapeDataString(roomCode), Fragment = "" }.Uri.AbsoluteUri;
        }

        void JoinLayout(bool withQr)
        {
            // No empty QR placeholder when this PC has no usable LAN address.
            float x = withQr ? -225 : -355, width = withQr ? 490 : 750;
            foreach (var label in new[] { joinTitle, address, networkHint, codeTitle, code })
            {
                var position = label.rectTransform.anchoredPosition; position.x = x; label.rectTransform.anchoredPosition = position;
                var size = label.rectTransform.sizeDelta; size.x = width; label.rectTransform.sizeDelta = size;
            }
            joinTitle.text = withQr ? "1. SCAN OR OPEN THIS ADDRESS" : "1. OPEN THIS ADDRESS ON YOUR PHONE";
        }

        static Text Label(Transform parent, string name, string text, int size, Color color,
            float x, float y, float width, float height, FontStyle style = FontStyle.Normal)
        {
            var label = Ui.Label(parent, name, text, size, color, TextAnchor.MiddleCenter, style);
            label.rectTransform.Place(Vector2.one * 0.5f, Vector2.one * 0.5f, new Vector2(x, y), new Vector2(width, height));
            return label;
        }

        static void Place(Button button, float x, float y, float width, float height) =>
            ((RectTransform)button.transform).Place(Vector2.one * 0.5f, Vector2.one * 0.5f, new Vector2(x, y), new Vector2(width, height));

        static void Highlight(Button button, bool selected)
        {
            button.targetGraphic.color = selected ? PlaceholderArt.Brass : new Color(1, 1, 1, 0.12f);
            button.GetComponentInChildren<Text>().color = selected ? PlaceholderArt.Ink : PlaceholderArt.Bone;
        }

        public void SetVisible(bool visible)
        {
            if (!visible && phoneQr) phoneQr.SetText(null);
            root.gameObject.SetActive(visible);
        }
    }
}
