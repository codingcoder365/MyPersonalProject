using LiarsDen.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LiarsDen.Presentation
{
    /// <summary>Public Deck reveal only: up to five pooled backs open on the felt before the verdict.</summary>
    public sealed class TableReveal : MonoBehaviour
    {
        public const float FlipStartsAt = .35f, FlipStagger = .10f;
        public const int MaximumCards = 5;
        const float FanDuration = .30f;
        readonly CardWidget[] widgets = new CardWidget[MaximumCards];
        readonly RectTransform[] cardRects = new RectTransform[MaximumCards], bodies = new RectTransform[MaximumCards];
        readonly Image[] backs = new Image[MaximumCards];
        readonly Card[] faces = new Card[MaximumCards];
        readonly bool[] truth = new bool[MaximumCards], requested = new bool[MaximumCards], fanned = new bool[MaximumCards];
        RectTransform root, canvasRoot;
        Canvas canvas;
        CanvasGroup group;
        Camera worldCamera;
        Vector3 tablePoint;
        int lastVersion = -1;
        bool verdictApplied;

        public Vector2 ScreenOffset = new Vector2(0, -34);
        public Vector3 PilePoint;
        public bool Showing { get; private set; }
        public int SceneId { get; private set; } = -1;
        public int CardCount { get; private set; }
        public int RevealStarts { get; private set; }
        public float Age { get; private set; }
        public bool VerdictReady
        {
            get
            {
                if (!Showing || Age < VerdictDelay(CardCount)) return false;
                for (int i = 0; i < CardCount; i++)
                    if (!requested[i] || backs[i].enabled || bodies[i].localScale.x < .985f) return false;
                return true;
            }
        }
        public static float VerdictDelay(int count) => .85f + Mathf.Clamp(count - 1, 0, MaximumCards - 1) * FlipStagger;
        // Missing/unsupported values keep the original rule, including old standalone previews.
        public static int PlayLimit(GameView view) => view?.Deck?.MaxPlayCards == MaximumCards ? MaximumCards : 3;
        public bool IsReadyFor(int sceneId) => Showing && SceneId == sceneId && VerdictReady;

        public static TableReveal Create(RectTransform canvasRoot, Camera camera, Vector3 tablePoint)
        {
            var root = Ui.Rect("Table Reveal", canvasRoot);
            root.Place(new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(380, 170));
            var reveal = root.gameObject.AddComponent<TableReveal>();
            reveal.root = root; reveal.canvasRoot = canvasRoot; reveal.canvas = canvasRoot.GetComponentInParent<Canvas>();
            reveal.worldCamera = camera; reveal.tablePoint = tablePoint;
            reveal.PilePoint = tablePoint;
            reveal.group = root.gameObject.AddComponent<CanvasGroup>();
            reveal.group.blocksRaycasts = false; reveal.group.interactable = false;
            for (int i = 0; i < MaximumCards; i++)
            {
                var card = CardWidget.Create(root, 108);
                card.name = "Card " + i;
                card.SetReadableIndex(true);
                reveal.widgets[i] = card;
                reveal.cardRects[i] = (RectTransform)card.transform;
                reveal.bodies[i] = (RectTransform)card.transform.Find("Body");
                reveal.backs[i] = reveal.bodies[i].Find("Back").GetComponent<Image>();
            }
            reveal.Clear();
            return reveal;
        }

        public void Apply(GameView view)
        {
            var scene = view?.Scene;
            if (view == null || view.Over || view.Mode != GameMode.Deck || scene == null || scene.Kind != SceneKind.DeckReveal ||
                scene.Cards == null || scene.Cards.Count < 1 || scene.Cards.Count > PlayLimit(view) || scene.Truth == null || scene.Truth.Count != scene.Cards.Count)
            { Clear(); return; }
            for (int i = 0; i < scene.Cards.Count; i++) if (!scene.Cards[i].IsDeckCard) { Clear(); return; }
            bool same = Showing && scene.Id == SceneId && CardCount == scene.Cards.Count && view.Version >= lastVersion;
            if (same)
                for (int i = 0; i < CardCount; i++)
                    if (faces[i] != scene.Cards[i] || truth[i] != scene.Truth[i]) { same = false; break; }
            lastVersion = view.Version;
            if (same) return;
            Clear();
            lastVersion = view.Version; SceneId = scene.Id; CardCount = scene.Cards.Count;
            root.sizeDelta = new Vector2(Mathf.Max(380, CardCount * 118 - 10), 170);
            Showing = true; RevealStarts++;
            for (int i = 0; i < CardCount; i++)
            {
                faces[i] = scene.Cards[i]; truth[i] = scene.Truth[i];
                widgets[i].gameObject.SetActive(true);
                cardRects[i].anchoredPosition = new Vector2(i * 2, i * 2);
                cardRects[i].localScale = Vector3.one * .68f;
                cardRects[i].localRotation = Quaternion.Euler(0, 0, i * 3 - 3);
            }
            Project();
        }

        public void Clear()
        {
            Showing = verdictApplied = false; SceneId = -1; CardCount = 0; Age = 0; lastVersion = -1;
            if (group) group.alpha = 0;
            for (int i = 0; i < widgets.Length; i++)
            {
                requested[i] = fanned[i] = false; faces[i] = default; truth[i] = false;
                if (!widgets[i]) continue;
                widgets[i].ShowBack(); widgets[i].SetRing(Color.clear);
                widgets[i].gameObject.SetActive(false);
            }
        }

        void Update()
        {
            if (!Showing) return;
            Age += Mathf.Min(Time.unscaledDeltaTime, .05f); // Same clock bound as CardWidget's midpoint-safe flip.
            for (int i = 0; i < CardCount; i++)
            {
                if (!fanned[i])
                {
                    float t = Mathf.Clamp01((Age - i * .025f) / FanDuration);
                    float ease = 1 - Mathf.Pow(1 - t, 3), center = i - (CardCount - 1) * .5f;
                    var destination = new Vector2(center * 118, -Mathf.Abs(center) * 5);
                    cardRects[i].anchoredPosition = Vector2.Lerp(new Vector2(i * 2, i * 2), destination, ease) + Vector2.up * (Mathf.Sin(t * Mathf.PI) * 13);
                    cardRects[i].localScale = Vector3.one * Mathf.Lerp(.68f, 1, ease);
                    cardRects[i].localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(i * 3 - 3, -center * 4, ease));
                    fanned[i] = t >= 1;
                }
                if (!requested[i] && Age >= FlipStartsAt + i * FlipStagger)
                { requested[i] = true; widgets[i].ShowFace(faces[i]); }
            }
            if (!verdictApplied && VerdictReady)
            {
                verdictApplied = true;
                for (int i = 0; i < CardCount; i++) widgets[i].SetRing(truth[i] ? PlaceholderArt.Good : PlaceholderArt.HellRed);
            }
        }

        void LateUpdate() { if (Showing) Project(); }
        void Project()
        {
            if (!worldCamera) worldCamera = Camera.main;
            if (!worldCamera || !root || !canvasRoot) { if (group) group.alpha = 0; return; }
            var point = worldCamera.WorldToScreenPoint(Vector3.Lerp(PilePoint, tablePoint,
                Mathf.SmoothStep(0, 1, Mathf.Clamp01(Age / FanDuration))));
            bool visible = point.z > 0 && point.x >= 0 && point.x <= Screen.width && point.y >= 0 && point.y <= Screen.height;
            float alpha = visible ? 1 : 0;
            if (group.alpha != alpha) group.alpha = alpha;
            if (!visible) return;
            var uiCamera = canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRoot, point, uiCamera, out var local))
            {
                var position = local + ScreenOffset;
                if ((root.anchoredPosition - position).sqrMagnitude > .001f) root.anchoredPosition = position;
            }
        }
        void OnDisable() => Clear();
    }
}
