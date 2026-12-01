using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LiarsDen.Presentation
{
    /// <summary>Display-only roster supplied by the authenticated room bridge, never by chat payloads.</summary>
    public readonly struct VoicePeerStatus
    {
        public readonly ulong Id;
        public readonly string Name;
        public readonly bool Speaking, Muted;
        public VoicePeerStatus(ulong id, string name, bool speaking, bool muted)
        { Id = id; Name = name; Speaking = speaking; Muted = muted; }
    }

    /// <summary>Online-room-only chat and explicit voice opt-in. It owns no transport and never captures audio.</summary>
    public sealed class OnlineCommsPanel : MonoBehaviour
    {
        public const int MaximumMessageLength = 160;
        public const int MaximumHistory = 20;
        readonly Queue<GameObject> history = new Queue<GameObject>();
        RectTransform root, expandedPanel, content, voicePanel;
        Button chatButton, voiceButton, sendButton, voiceOptionsButton;
        Text voiceHint, drawerVoiceHint, volumeValue, emptyVoiceRoster;
        Slider volumeSlider;
        bool voiceExpanded, voiceAvailable = true;
        float voiceVolume = 1f;
        sealed class VoiceRow
        {
            public RectTransform Root;
            public Text Name, Status;
            public Image Indicator;
            public Button Mute;
            public ulong Id;
            public string RawName;
            public bool Speaking, Muted;
        }
        readonly VoiceRow[] voiceRows = new VoiceRow[4];
        InputField input;
        ScrollRect scroll;
        Coroutine refocus;
        bool visible, expanded, inputEnabled = true, voiceEnabled, talking, closing, refocusPending;
        string voiceStatus = "Voice: off";
        int unread, lastSubmissionFrame = -1;

        public Action<string> OnSendChat;
        public Action<bool> OnVoiceEnabled;
        public Action<ulong, bool> OnPeerMute;
        public Action<float> OnVoiceVolume;
        public bool Focused => visible && expanded && input && input.interactable && (input.isFocused || refocusPending);
        public int MessageCount => history.Count;
        public bool VoiceOptionsOpen => visible && voiceExpanded;

        public void Build(RectTransform canvasRoot)
        {
            if (root) return;
            root = Ui.Rect("Online Chat and Voice", canvasRoot);
            root.Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(-24, 240), new Vector2(430, 42));
            chatButton = Ui.Button(root, "Chat toggle", "Chat", PlaceholderArt.Hex("263a34"), PlaceholderArt.Bone, ToggleChat, 20);
            ((RectTransform)chatButton.transform).Place(Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(112, 42));
            voiceButton = Ui.Button(root, "Voice opt-in", "Voice off · Hold V", PlaceholderArt.Hex("302f2c"), PlaceholderArt.Bone,
                () => { if (visible && voiceAvailable) OnVoiceEnabled?.Invoke(!voiceEnabled); }, 18);
            ((RectTransform)voiceButton.transform).Place(Vector2.zero, Vector2.zero, new Vector2(120, 0), new Vector2(206, 42));
            voiceOptionsButton = Ui.Button(root, "Voice options", "Settings", PlaceholderArt.Hex("302f2c"), PlaceholderArt.Bone,
                () => SetVoiceExpanded(!voiceExpanded), 18);
            ((RectTransform)voiceOptionsButton.transform).Place(Vector2.zero, Vector2.zero, new Vector2(334, 0), new Vector2(96, 42));

            var panel = Ui.Panel(root, "Expanded table chat", new Color(.075f, .10f, .09f, .98f));
            panel.raycastTarget = true;
            expandedPanel = panel.rectTransform;
            expandedPanel.Place(Vector2.zero, Vector2.zero, new Vector2(0, 52), new Vector2(430, 300));
            var edge = panel.gameObject.AddComponent<Outline>(); edge.effectColor = PlaceholderArt.Hex("5d6250"); edge.effectDistance = new Vector2(1, -1);
            var title = Ui.Label(expandedPanel, "Heading", "TABLE CHAT", 19, PlaceholderArt.Bone, TextAnchor.MiddleLeft, FontStyle.Bold);
            title.supportRichText = false;
            title.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(14, -8), new Vector2(350, 25));
            var close = Ui.Button(expandedPanel, "Close chat", "×", Color.clear, PlaceholderArt.Bone, () => SetExpanded(false), 24);
            ((RectTransform)close.transform).Place(Vector2.one, Vector2.one, new Vector2(-8, -6), new Vector2(32, 30));

            var scrollRoot = Ui.Rect("Chat history", expandedPanel);
            scrollRoot.anchorMin = Vector2.zero; scrollRoot.anchorMax = Vector2.one;
            scrollRoot.offsetMin = new Vector2(12, 78); scrollRoot.offsetMax = new Vector2(-12, -40);
            scroll = scrollRoot.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false; scroll.vertical = true; scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 24;
            var viewport = Ui.Panel(scrollRoot, "Viewport", new Color(0, 0, 0, .13f), false);
            viewport.raycastTarget = true; viewport.rectTransform.Fill();
            viewport.gameObject.AddComponent<RectMask2D>(); scroll.viewport = viewport.rectTransform;
            content = Ui.Rect("Messages", viewport.transform);
            content.anchorMin = new Vector2(0, 1); content.anchorMax = Vector2.one;
            content.pivot = new Vector2(.5f, 1); content.anchoredPosition = Vector2.zero; content.sizeDelta = Vector2.zero;
            var layout = Ui.Column(content, 8, TextAnchor.UpperLeft);
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true; layout.childForceExpandHeight = false;
            layout.padding = new RectOffset(8, 8, 7, 7);
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = content;

            var inputPanel = Ui.Panel(expandedPanel, "Message input", PlaceholderArt.Hex("e3dcc9"));
            inputPanel.raycastTarget = true;
            inputPanel.rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(12, 33), new Vector2(333, 37));
            input = inputPanel.gameObject.AddComponent<InputField>();
            input.targetGraphic = inputPanel; input.lineType = InputField.LineType.SingleLine;
            input.contentType = InputField.ContentType.Standard; input.characterLimit = MaximumMessageLength;
            input.selectionColor = new Color(.25f, .52f, .42f, .45f);
            var entry = Ui.Label(inputPanel.transform, "Text", "", 18, PlaceholderArt.Hex("222c27"), TextAnchor.MiddleLeft);
            entry.supportRichText = false; entry.rectTransform.Fill(8); input.textComponent = entry;
            var placeholder = Ui.Label(inputPanel.transform, "Placeholder", "Message the table…", 17, PlaceholderArt.Hex("6e756b"), TextAnchor.MiddleLeft);
            placeholder.supportRichText = false; placeholder.rectTransform.Fill(8); input.placeholder = placeholder;
            input.onEndEdit.AddListener(_ =>
            {
                var key = Keyboard.current;
                if (!closing && key != null && (key.enterKey.wasPressedThisFrame || key.numpadEnterKey.wasPressedThisFrame)) Submit();
            });
            sendButton = Ui.Button(expandedPanel, "Send message", "Send", PlaceholderArt.Hex("356452"), PlaceholderArt.Bone, Submit, 17);
            ((RectTransform)sendButton.transform).Place(Vector2.zero, Vector2.zero, new Vector2(353, 33), new Vector2(65, 37));
            voiceHint = Ui.Label(expandedPanel, "Voice status", voiceStatus, 13, PlaceholderArt.Hex("aeb9a6"), TextAnchor.MiddleLeft);
            voiceHint.supportRichText = false;
            voiceHint.rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(14, 4), new Vector2(404, 23));
            expandedPanel.gameObject.SetActive(false);
            BuildVoiceOptions();
            root.gameObject.SetActive(false);
        }

        void BuildVoiceOptions()
        {
            var panel = Ui.Panel(root, "Voice settings", new Color(.075f, .10f, .09f, .98f));
            panel.raycastTarget = true; voicePanel = panel.rectTransform;
            voicePanel.Place(Vector2.zero, Vector2.zero, new Vector2(0, 52), new Vector2(430, 366));
            var edge = panel.gameObject.AddComponent<Outline>();
            edge.effectColor = PlaceholderArt.Hex("5d6250"); edge.effectDistance = new Vector2(1, -1);
            var heading = Ui.Label(voicePanel, "Heading", "VOICE OPTIONS", 20, PlaceholderArt.Bone, TextAnchor.MiddleLeft, FontStyle.Bold);
            heading.rectTransform.Place(Vector2.up, Vector2.up, new Vector2(16, -10), new Vector2(350, 28));
            var close = Ui.Button(voicePanel, "Close voice settings", "×", Color.clear, PlaceholderArt.Bone, () => SetVoiceExpanded(false), 24);
            ((RectTransform)close.transform).Place(Vector2.one, Vector2.one, new Vector2(-8, -6), new Vector2(32, 30));
            drawerVoiceHint = Ui.Label(voicePanel, "Voice status", voiceStatus, 18, PlaceholderArt.Hex("aeb9a6"), TextAnchor.UpperLeft);
            drawerVoiceHint.supportRichText = false;
            drawerVoiceHint.rectTransform.Place(Vector2.up, Vector2.up, new Vector2(16, -43), new Vector2(398, 41));
            var label = Ui.Label(voicePanel, "Received volume label", "Received voices", 19, PlaceholderArt.Bone, TextAnchor.MiddleLeft);
            label.rectTransform.Place(Vector2.up, Vector2.up, new Vector2(16, -86), new Vector2(295, 26));
            volumeValue = Ui.Label(voicePanel, "Received volume value", Mathf.RoundToInt(voiceVolume * 100) + "%", 19, PlaceholderArt.Bone, TextAnchor.MiddleRight);
            volumeValue.rectTransform.Place(Vector2.up, Vector2.up, new Vector2(330, -86), new Vector2(84, 26));
            var track = Ui.Panel(voicePanel, "Received voice volume", Color.clear, false);
            track.raycastTarget = true;
            track.rectTransform.Place(Vector2.up, Vector2.up, new Vector2(16, -118), new Vector2(398, 24));
            var rail = Ui.Panel(track.transform, "Rail", PlaceholderArt.Hex("45534a"));
            rail.rectTransform.anchorMin = new Vector2(0, .5f); rail.rectTransform.anchorMax = new Vector2(1, .5f);
            rail.rectTransform.offsetMin = new Vector2(10, -3); rail.rectTransform.offsetMax = new Vector2(-10, 3);
            var slideArea = Ui.Rect("Slide area", track.transform); slideArea.Fill();
            slideArea.offsetMin = new Vector2(10, 0); slideArea.offsetMax = new Vector2(-10, 0);
            var handle = Ui.Panel(slideArea, "Handle", PlaceholderArt.Bone);
            handle.sprite = PlaceholderArt.Circle; handle.type = Image.Type.Simple; handle.raycastTarget = true;
            handle.rectTransform.sizeDelta = new Vector2(20, 20);
            volumeSlider = track.gameObject.AddComponent<Slider>();
            volumeSlider.minValue = 0; volumeSlider.maxValue = 1; volumeSlider.wholeNumbers = false;
            volumeSlider.targetGraphic = handle; volumeSlider.handleRect = handle.rectTransform;
            volumeSlider.SetValueWithoutNotify(voiceVolume);
            volumeSlider.onValueChanged.AddListener(value =>
            {
                if (!visible || !voiceExpanded) return;
                SetVoiceVolume(value); OnVoiceVolume?.Invoke(voiceVolume);
            });
            var rosterHeading = Ui.Label(voicePanel, "Roster heading", "AT THIS TABLE", 16, PlaceholderArt.Hex("aeb9a6"), TextAnchor.MiddleLeft);
            rosterHeading.rectTransform.Place(Vector2.up, Vector2.up, new Vector2(16, -150), new Vector2(398, 22));
            emptyVoiceRoster = Ui.Label(voicePanel, "Empty roster", "Other players appear here when they join.", 18, PlaceholderArt.Hex("aeb9a6"), TextAnchor.UpperLeft);
            emptyVoiceRoster.rectTransform.Place(Vector2.up, Vector2.up, new Vector2(16, -184), new Vector2(398, 58));
            for (int i = 0; i < voiceRows.Length; i++)
            {
                var row = new VoiceRow { Root = Ui.Rect("Voice peer " + i, voicePanel) };
                row.Root.Place(Vector2.up, Vector2.up, new Vector2(16, -178 - i * 44), new Vector2(398, 38));
                row.Indicator = Ui.Panel(row.Root, "Speaking indicator", PlaceholderArt.Hex("68736b"));
                row.Indicator.sprite = PlaceholderArt.Circle; row.Indicator.type = Image.Type.Simple;
                row.Indicator.rectTransform.Place(new Vector2(0, .5f), new Vector2(0, .5f), Vector2.zero, new Vector2(9, 9));
                row.Name = Ui.Label(row.Root, "Name", "", 19, PlaceholderArt.Bone, TextAnchor.MiddleLeft);
                row.Name.supportRichText = false; row.Name.verticalOverflow = VerticalWrapMode.Truncate;
                row.Name.rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(19, 0), new Vector2(176, 38));
                row.Status = Ui.Label(row.Root, "Status", "", 16, PlaceholderArt.Hex("aeb9a6"), TextAnchor.MiddleRight);
                row.Status.rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(198, 0), new Vector2(84, 38));
                row.Mute = Ui.Button(row.Root, "Mute player", "Mute", PlaceholderArt.Hex("303e35"), PlaceholderArt.Bone, () => TogglePeerMute(row), 18);
                ((RectTransform)row.Mute.transform).Place(Vector2.zero, Vector2.zero, new Vector2(292, 1), new Vector2(106, 36));
                row.Root.gameObject.SetActive(false); voiceRows[i] = row;
            }
            voicePanel.gameObject.SetActive(false);
        }

        /// <summary>Silent authoritative refresh. No row, consent or mute state is inferred from incoming audio.</summary>
        public void SetVoicePeers(IReadOnlyList<VoicePeerStatus> peers)
        {
            if (!root || !visible) return;
            int count = 0;
            if (peers != null)
                for (int i = 0; i < peers.Count && count < voiceRows.Length; i++)
                {
                    var peer = peers[i]; if (peer.Id == 0) continue;
                    bool duplicate = false;
                    for (int n = 0; n < count; n++) if (voiceRows[n].Id == peer.Id) { duplicate = true; break; }
                    if (duplicate) continue;
                    var row = voiceRows[count++]; bool changed = row.Id != peer.Id || row.RawName != peer.Name;
                    row.Id = peer.Id;
                    if (changed)
                    {
                        row.RawName = peer.Name; string name = Plain(peer.Name, 32);
                        row.Name.text = name.Length == 0 ? "Player" : name;
                    }
                    if (!row.Root.gameObject.activeSelf || row.Muted != peer.Muted || row.Speaking != peer.Speaking)
                    {
                        row.Muted = peer.Muted; row.Speaking = peer.Speaking;
                        row.Status.text = peer.Muted ? "Muted" : peer.Speaking ? "Talking" : "Quiet";
                        row.Indicator.color = peer.Muted ? PlaceholderArt.Hex("967868") : peer.Speaking ? PlaceholderArt.Hex("8fcf9b") : PlaceholderArt.Hex("68736b");
                        Ui.SetButton(row.Mute, peer.Muted ? "Unmute" : "Mute", voiceAvailable);
                    }
                    row.Root.gameObject.SetActive(true);
                }
            for (int i = count; i < voiceRows.Length; i++) ClearVoiceRow(voiceRows[i]);
            emptyVoiceRoster.gameObject.SetActive(count == 0);
        }

        public void SetVoiceVolume(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) return;
            float clamped = Mathf.Clamp01(value);
            bool changed = voiceVolume != clamped;
            voiceVolume = clamped;
            if (volumeSlider && volumeSlider.value != voiceVolume) volumeSlider.SetValueWithoutNotify(voiceVolume);
            if (changed && volumeValue) volumeValue.text = Mathf.RoundToInt(voiceVolume * 100) + "%";
        }

        void TogglePeerMute(VoiceRow row)
        {
            if (visible && voiceAvailable && voiceExpanded && row.Id != 0 && row.Root.gameObject.activeInHierarchy)
                OnPeerMute?.Invoke(row.Id, !row.Muted);
        }

        static void ClearVoiceRow(VoiceRow row)
        {
            if (row == null) return;
            row.Id = 0; row.RawName = null; row.Speaking = row.Muted = false;
            row.Name.text = row.Status.text = ""; row.Root.gameObject.SetActive(false);
        }

        void SetVoiceExpanded(bool value)
        {
            if (!voicePanel) return;
            voiceExpanded = value && visible;
            if (voiceExpanded) SetExpanded(false);
            voicePanel.gameObject.SetActive(voiceExpanded);
            Ui.SetButton(voiceOptionsButton, voiceExpanded ? "Close" : "Settings", true);
        }

        public void SetVisible(bool value)
        {
            if (!root || visible == value) return;
            visible = value;
            if (!value)
            {
                SetExpanded(false);
                SetVoiceExpanded(false);
                foreach (var row in voiceRows) ClearVoiceRow(row);
                if (emptyVoiceRoster) emptyVoiceRoster.gameObject.SetActive(true);
                ClearHistory();
                SetVoiceStatus(false, false, "Voice: off");
            }
            root.gameObject.SetActive(value);
        }

        public void SetInputEnabled(bool value)
        {
            inputEnabled = value;
            if (!input) return;
            closing = true;
            if (!value) { CancelRefocus(); input.DeactivateInputField(); }
            input.interactable = value; sendButton.interactable = value;
            closing = false;
        }

        public void SetVoiceStatus(bool enabled, bool isTalking, string status)
        {
            string clean = Plain(status, 110);
            if (voiceEnabled == enabled && talking == isTalking && voiceStatus == clean) return;
            voiceEnabled = enabled; talking = isTalking; voiceStatus = clean;
            RefreshVoiceStatus();
        }

        /// <summary>Seat eligibility comes from the controller, never from a local opt-in click.</summary>
        public void SetVoiceAvailable(bool value)
        {
            if (voiceAvailable == value) return;
            voiceAvailable = value;
            foreach (var row in voiceRows) if (row != null) row.Mute.interactable = value;
            RefreshVoiceStatus();
        }

        void RefreshVoiceStatus()
        {
            if (!voiceButton) return;
            Ui.SetButton(voiceButton, !voiceAvailable ? "Voice · players only" : talking ? "Talking · release V" : voiceEnabled ? "Voice on · Hold V" : "Voice off · Hold V", voiceAvailable);
            voiceButton.targetGraphic.color = voiceAvailable && talking ? PlaceholderArt.Hex("466e42") : voiceAvailable && voiceEnabled ? PlaceholderArt.Hex("315747") : PlaceholderArt.Hex("302f2c");
            string hint = voiceAvailable ? voiceStatus : "Voice is for seated players.";
            voiceHint.text = hint;
            if (drawerVoiceHint) drawerVoiceHint.text = hint;
        }

        public void AddMessage(string sender, string text)
        {
            if (!visible || !content) return; // Late packets from a room being closed cannot repopulate history.
            string message = Plain(text, MaximumMessageLength);
            if (message.Length == 0) return;
            string name = Plain(sender, 32);
            var row = Ui.Label(content, "Chat message", (name.Length == 0 ? "Player" : name) + ": " + message, 18, PlaceholderArt.Bone, TextAnchor.UpperLeft);
            row.supportRichText = false;
            row.horizontalOverflow = HorizontalWrapMode.Wrap; row.verticalOverflow = VerticalWrapMode.Overflow;
            history.Enqueue(row.gameObject);
            while (history.Count > MaximumHistory)
            {
                var old = history.Dequeue(); old.SetActive(false); Destroy(old);
            }
            if (!expanded) unread = Mathf.Min(MaximumHistory, unread + 1);
            RefreshChatLabel();
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            scroll.verticalNormalizedPosition = 0;
        }

        public void ClearHistory()
        {
            while (history.Count > 0)
            {
                var row = history.Dequeue(); if (row) { row.SetActive(false); Destroy(row); }
            }
            unread = 0; lastSubmissionFrame = -1;
            if (input) input.SetTextWithoutNotify("");
            RefreshChatLabel();
        }

        void ToggleChat() => SetExpanded(!expanded);

        void SetExpanded(bool value)
        {
            if (!expandedPanel) return;
            expanded = value && visible;
            if (expanded) SetVoiceExpanded(false);
            closing = true;
            if (!expanded)
            {
                CancelRefocus(); input.DeactivateInputField();
                if (EventSystem.current && EventSystem.current.currentSelectedGameObject == input.gameObject)
                    EventSystem.current.SetSelectedGameObject(null);
            }
            expandedPanel.gameObject.SetActive(expanded);
            closing = false;
            if (expanded)
            {
                unread = 0;
                LayoutRebuilder.ForceRebuildLayoutImmediate(content);
                scroll.verticalNormalizedPosition = 0;
                QueueRefocus();
            }
            RefreshChatLabel();
        }

        void Submit()
        {
            if (!visible || !expanded || !inputEnabled || closing || lastSubmissionFrame == Time.frameCount) return;
            string message = Plain(input.text, MaximumMessageLength);
            if (message.Length == 0 || OnSendChat == null) return;
            lastSubmissionFrame = Time.frameCount;
            input.SetTextWithoutNotify("");
            OnSendChat(message); // The server echoes authenticated sender identity; no optimistic duplicate row.
            QueueRefocus();
        }

        void QueueRefocus()
        {
            CancelRefocus();
            if (!visible || !expanded || !inputEnabled) return;
            refocusPending = true;
            refocus = StartCoroutine(RefocusInput());
        }

        IEnumerator RefocusInput()
        {
            yield return null;
            if (visible && expanded && inputEnabled) { input.Select(); input.ActivateInputField(); }
            yield return null;
            refocusPending = false; refocus = null;
        }

        void CancelRefocus()
        {
            if (refocus != null) StopCoroutine(refocus);
            refocus = null; refocusPending = false;
        }

        void RefreshChatLabel()
        {
            if (chatButton) Ui.SetButton(chatButton, expanded ? "Close chat" : unread > 0 ? "Chat (" + unread + ")" : "Chat", true);
        }

        static string Plain(string value, int maximum)
        {
            if (string.IsNullOrEmpty(value)) return "";
            var result = new StringBuilder(Math.Min(value.Length, maximum));
            foreach (char c in value)
            {
                if (result.Length >= maximum) break;
                if (c == '\r' || c == '\n' || c == '\t') result.Append(' ');
                else if (!char.IsControl(c)) result.Append(c == '<' ? '‹' : c == '>' ? '›' : c);
            }
            if (result.Length > 0 && char.IsHighSurrogate(result[result.Length - 1])) result.Length--;
            return result.ToString().Trim();
        }

        void Update()
        {
            if (visible && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            { SetExpanded(false); SetVoiceExpanded(false); }
        }

        void OnDisable()
        {
            CancelRefocus();
            if (root) SetVisible(false);
        }
    }
}
