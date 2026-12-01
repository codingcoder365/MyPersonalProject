using System;
using UnityEngine;
using UnityEngine.UI;

namespace LiarsDen.Presentation
{
    /// <summary>Original cast portrait, one clear player name, and a small connection/House status.</summary>
    public sealed class LobbySeatTile : MonoBehaviour
    {
        RectTransform rect, portraitRoot;
        Image portrait, dot;
        CanvasGroup portraitGroup;
        GameObject emptyChair;
        Text nameText, status;
        Button invite;
        string identity;
        Vector2 targetPosition;
        float targetScale = 1, entry = 1;
        int slot;
        bool hasPortrait, wasReady;
        public RectTransform Rect => rect;
        public bool IsEmpty { get; private set; }
        public bool IsBot { get; private set; }
        public string CharacterId { get; private set; }
        public string PlayerName => nameText.text;
        public float EntryProgress => entry;

        public static LobbySeatTile Create(RectTransform parent, int seat, Action onInvite)
        {
            var tile = Ui.Rect("Seat" + seat, parent).gameObject.AddComponent<LobbySeatTile>();
            tile.rect = (RectTransform)tile.transform;
            tile.rect.sizeDelta = new Vector2(330, 450);
            tile.slot = seat;
            var hit = tile.gameObject.AddComponent<Image>(); hit.color = Color.clear;
            tile.invite = tile.gameObject.AddComponent<Button>(); tile.invite.targetGraphic = hit;
            tile.invite.transition = Selectable.Transition.None;
            tile.invite.onClick.AddListener(() => onInvite?.Invoke());

            var halo = Ui.Panel(tile.rect, "Warm spotlight", new Color(.84f, .64f, .4f, .055f));
            halo.sprite = PlaceholderArt.Circle;
            halo.rectTransform.Place(Vector2.one * .5f, Vector2.one * .5f, new Vector2(0, 30), new Vector2(320, 320));
            var shadow = Ui.Panel(tile.rect, "Ground shadow", new Color(0, 0, 0, .35f));
            shadow.sprite = PlaceholderArt.Circle;
            shadow.rectTransform.Place(Vector2.one * .5f, Vector2.one * .5f, new Vector2(0, -148), new Vector2(250, 28));
            tile.portraitRoot = Ui.Rect("Portrait", tile.rect);
            tile.portraitRoot.Place(Vector2.one * .5f, Vector2.one * .5f, new Vector2(0, 20), new Vector2(340, 340));
            tile.portrait = tile.portraitRoot.gameObject.AddComponent<Image>();
            tile.portrait.preserveAspect = true; tile.portrait.raycastTarget = false;
            tile.portraitGroup = tile.portraitRoot.gameObject.AddComponent<CanvasGroup>();
            tile.portraitGroup.blocksRaycasts = false;
            tile.emptyChair = new GameObject("Empty chair", typeof(RectTransform));
            var chair = (RectTransform)tile.emptyChair.transform; chair.SetParent(tile.rect, false);
            chair.Place(Vector2.one * .5f, Vector2.one * .5f, new Vector2(0, 0), new Vector2(180, 250));
            var wood = new Color(.73f, .65f, .53f, .3f);
            Part(chair, "Back", new Vector2(0, 35), new Vector2(105, 112), wood);
            Part(chair, "Seat", new Vector2(0, -36), new Vector2(138, 16), wood);
            Part(chair, "Left leg", new Vector2(-47, -80), new Vector2(13, 80), wood);
            Part(chair, "Right leg", new Vector2(47, -80), new Vector2(13, 80), wood);
            var plus = Ui.Label(chair, "Invite mark", "+", 60, PlaceholderArt.Bone);
            plus.rectTransform.Place(Vector2.one * .5f, Vector2.one * .5f, new Vector2(0, 38), new Vector2(100, 100));

            var foot = Ui.Panel(tile.rect, "Nameplate", new Color(.08f, .075f, .09f, .76f));
            foot.rectTransform.Place(new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 0), new Vector2(316, 82));
            tile.nameText = Ui.Label(tile.rect, "Name", "", 29, PlaceholderArt.Bone, TextAnchor.MiddleCenter, FontStyle.Bold);
            tile.nameText.supportRichText = false;
            tile.nameText.rectTransform.Place(new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 37), new Vector2(292, 38));
            tile.status = Ui.Label(tile.rect, "Status", "", 22, PlaceholderArt.Bone);
            tile.status.supportRichText = false;
            tile.status.rectTransform.Place(new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(9, 9), new Vector2(270, 28));
            tile.dot = Ui.Panel(tile.rect, "Ready dot", PlaceholderArt.Good);
            tile.dot.sprite = PlaceholderArt.Circle;
            tile.dot.rectTransform.Place(new Vector2(.5f, 0), Vector2.one * .5f, new Vector2(-116, 23), new Vector2(9, 9));
            return tile;
        }

        static void Part(RectTransform parent, string name, Vector2 position, Vector2 size, Color color)
            => Ui.Panel(parent, name, color).rectTransform.Place(Vector2.one * .5f, Vector2.one * .5f, position, size);

        public void Set(string key, string playerName, string emoji, bool bot, bool ready, bool empty)
        {
            bool changed = identity != key || !wasReady && ready && !empty;
            wasReady = ready && !empty;
            identity = key; IsEmpty = empty; IsBot = bot;
            nameText.text = empty ? "Empty seat" : playerName;
            status.text = empty ? "Invite a friend" : bot ? "House bot" : ready ? "Phone ready" : "Reconnecting…";
            status.color = bot ? new Color(.79f, .73f, .63f) : ready ? PlaceholderArt.Good : PlaceholderArt.Bone;
            dot.color = bot ? PlaceholderArt.Brass : ready ? PlaceholderArt.Good : PlaceholderArt.Bone;
            dot.gameObject.SetActive(!empty);
            invite.interactable = empty;
            invite.targetGraphic.raycastTarget = empty;
            emptyChair.SetActive(empty);
            CharacterId = empty ? null : DirectionalCharacterArt.ForEmoji(emoji).Id;
            portrait.sprite = empty ? null : DirectionalCharacterArt.Frame(CharacterId, 0);
            hasPortrait = portrait.sprite;
            portrait.enabled = hasPortrait;
            if (changed) entry = empty ? 1 : 0;
            if (!ready && !bot) portrait.color = new Color(.72f, .72f, .76f, .8f); else portrait.color = Color.white;
        }

        public void SetLayout(Vector2 position, float scale, bool snap = false)
        {
            targetPosition = position; targetScale = scale;
            if (snap) { rect.anchoredPosition = position; rect.localScale = Vector3.one * scale; }
        }

        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            float follow = 1 - Mathf.Exp(-dt * 10);
            rect.anchoredPosition = Vector2.Lerp(rect.anchoredPosition, targetPosition, follow);
            rect.localScale = Vector3.Lerp(rect.localScale, Vector3.one * targetScale, follow);
            entry = Mathf.Min(1, entry + dt / .48f);
            float ease = 1 - Mathf.Pow(1 - entry, 3);
            float breath = hasPortrait ? Mathf.Sin(Time.unscaledTime * 1.35f + slot * .81f) : 0;
            portraitRoot.anchoredPosition = new Vector2(0, 20 - (1 - ease) * 22 + breath * 1.8f);
            portraitRoot.localScale = Vector3.one * (1 + Mathf.Sin(entry * Mathf.PI) * .035f + breath * .003f);
            portraitGroup.alpha = Mathf.Clamp01(entry * 4);
            dot.transform.localScale = Vector3.one * (1 + Mathf.Sin(entry * Mathf.PI) * .22f);
        }
    }
}
