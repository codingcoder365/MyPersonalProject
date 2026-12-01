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
    /// <summary>Online-room-only chat and explicit voice opt-in. It owns no transport and never captures audio.</summary>
    public sealed class OnlineCommsPanel : MonoBehaviour
    {
        public const int MaximumMessageLength = 160;
        public const int MaximumHistory = 20;
        readonly Queue<GameObject> history = new Queue<GameObject>();
        RectTransform root, expandedPanel, content;
        Button chatButton, voiceButton, sendButton;
        Text voiceHint;
        InputField input;
        ScrollRect scroll;
        Coroutine refocus;
        bool visible, expanded, inputEnabled = true, voiceEnabled, talking, closing, refocusPending;
        string voiceStatus = "Voice: off";
        int unread, lastSubmissionFrame = -1;

        public Action<string> OnSendChat;
        public Action<bool> OnVoiceEnabled;
        public bool Focused => visible && expanded && input && input.interactable && (input.isFocused || refocusPending);
        public int MessageCount => history.Count;

        public void Build(RectTransform canvasRoot)
        {
            if (root) return;
            root = Ui.Rect("Online Chat and Voice", canvasRoot);
            root.Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(-24, 240), new Vector2(430, 42));
            chatButton = Ui.Button(root, "Chat toggle", "Chat", PlaceholderArt.Hex("263a34"), PlaceholderArt.Bone, ToggleChat, 20);
            ((RectTransform)chatButton.transform).Place(Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(134, 42));
            voiceButton = Ui.Button(root, "Voice opt-in", "Voice off · Hold V", PlaceholderArt.Hex("302f2c"), PlaceholderArt.Bone,
                () => OnVoiceEnabled?.Invoke(!voiceEnabled), 18);
            ((RectTransform)voiceButton.transform).Place(Vector2.zero, Vector2.zero, new Vector2(144, 0), new Vector2(286, 42));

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
            root.gameObject.SetActive(false);
        }

        public void SetVisible(bool value)
        {
            if (!root || visible == value) return;
            visible = value;
            if (!value)
            {
                SetExpanded(false);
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
            if (!voiceButton) return;
            Ui.SetButton(voiceButton, isTalking ? "Talking · release V" : enabled ? "Voice on · Hold V" : "Voice off · Hold V", true);
            voiceButton.targetGraphic.color = isTalking ? PlaceholderArt.Hex("466e42") : enabled ? PlaceholderArt.Hex("315747") : PlaceholderArt.Hex("302f2c");
            voiceHint.text = clean;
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
            if (visible && expanded && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) SetExpanded(false);
        }

        void OnDisable()
        {
            CancelRefocus();
            if (root) SetVisible(false);
        }
    }
}
