using UnityEngine;
using UnityEngine.UI;

namespace LiarsDen.Presentation
{
    /// <summary>Public cosmetic reactions pinned to four seats. No gameplay state or input interception.</summary>
    public sealed class TableEmotes : MonoBehaviour
    {
        public const float Duration = 2.5f;
        sealed class Bubble
        {
            public RectTransform Root;
            public CanvasGroup Group;
            public Image Face, Accent;
            public Text Caption;
            public float Until;
        }
        readonly Bubble[] bubbles = new Bubble[4];
        readonly CharacterView[] cast = new CharacterView[4];
        RectTransform root;
        Canvas canvas;
        Camera worldCamera;
        bool muted;
        static readonly Color Paper = PlaceholderArt.Hex("f4e7cc"), Ink = PlaceholderArt.Hex("28584f");

        public void Build(RectTransform canvasRoot)
        {
            if (root) return;
            root = Ui.Rect("Table Emotes", canvasRoot);
            root.Fill();
            canvas = canvasRoot.GetComponentInParent<Canvas>();
            var layer = root.gameObject.AddComponent<CanvasGroup>();
            layer.interactable = false; layer.blocksRaycasts = false;
            for (int i = 0; i < bubbles.Length; i++)
            {
                var anchor = Ui.Rect("Seat emote " + i, root);
                anchor.Place(Vector2.one * .5f, Vector2.one * .5f, Vector2.zero, new Vector2(118, 105));
                var bubble = new Bubble { Root = anchor };
                bubble.Group = anchor.gameObject.AddComponent<CanvasGroup>();
                bubble.Group.interactable = false; bubble.Group.blocksRaycasts = false;
                var tail = Ui.Panel(anchor, "Speech tail", Paper, false);
                tail.rectTransform.Place(new Vector2(.5f, 0), Vector2.one * .5f, new Vector2(-20, 2), new Vector2(13, 13));
                tail.rectTransform.localRotation = Quaternion.Euler(0, 0, 40);
                var paper = Ui.Panel(anchor, "Paper", Paper);
                paper.rectTransform.Fill();
                var shadow = paper.gameObject.AddComponent<Shadow>();
                shadow.effectColor = new Color(.05f, .06f, .045f, .28f); shadow.effectDistance = new Vector2(1.5f, -2);
                bubble.Accent = Ui.Panel(anchor, "Emote accent", Ink, false);
                bubble.Accent.rectTransform.Place(new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -4), new Vector2(46, 2));
                bubble.Face = Ui.Panel(anchor, "Cast face", Color.white, false);
                bubble.Face.preserveAspect = true;
                bubble.Face.rectTransform.Place(new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -9), new Vector2(76, 70));
                bubble.Caption = Ui.Label(anchor, "Caption", "", 16, Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
                bubble.Caption.supportRichText = false;
                bubble.Caption.rectTransform.Place(new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 6), new Vector2(108, 24));
                bubble.Group.alpha = 0;
                anchor.gameObject.SetActive(false);
                bubbles[i] = bubble;
            }
        }

        public void Bind(CharacterView[] characters, Camera camera)
        {
            Clear();
            for (int i = 0; i < cast.Length; i++) cast[i] = characters != null && i < characters.Length ? characters[i] : null;
            worldCamera = camera;
        }

        public void Show(int pid, string id)
        {
            if (muted || !isActiveAndEnabled || !root || !root.gameObject.activeInHierarchy || pid < 0 || pid >= bubbles.Length ||
                !cast[pid] || !cast[pid].gameObject.activeInHierarchy) return;
            string label = EmotePicker.Label(id);
            if (string.IsNullOrEmpty(label)) return;
            var bubble = bubbles[pid];
            bubble.Face.sprite = EmotePicker.Face(id);
            bubble.Face.enabled = bubble.Face.sprite != null;
            bubble.Caption.text = label;
            bubble.Accent.color = id == "panic" || id == "taunt" ? PlaceholderArt.Hex("9f4d65") : Ink;
            bubble.Until = Time.unscaledTime + Duration;
            bubble.Group.alpha = 0;
            bubble.Root.localScale = Vector3.one * .82f;
            bubble.Root.gameObject.SetActive(true);
            PositionBubble(pid, bubble, 0);
        }

        public void SetMuted(bool value)
        {
            muted = value;
            if (value) Clear();
        }

        public void Clear()
        {
            foreach (var bubble in bubbles)
            {
                if (bubble == null || !bubble.Root) continue;
                bubble.Until = 0; bubble.Group.alpha = 0;
                bubble.Caption.text = ""; bubble.Face.sprite = null;
                bubble.Root.gameObject.SetActive(false);
            }
        }

        void LateUpdate()
        {
            if (!root || muted) return;
            if (!worldCamera) worldCamera = Camera.main;
            for (int i = 0; i < bubbles.Length; i++)
            {
                var bubble = bubbles[i];
                if (bubble == null || !bubble.Root.gameObject.activeSelf) continue;
                float remaining = bubble.Until - Time.unscaledTime;
                if (remaining <= 0 || !cast[i] || !cast[i].gameObject.activeInHierarchy)
                {
                    bubble.Group.alpha = 0; bubble.Root.gameObject.SetActive(false); continue;
                }
                float age = Duration - remaining;
                float pop = 1 - .18f * Mathf.Exp(-age * 15) * Mathf.Cos(age * 22);
                bubble.Root.localScale = Vector3.one * pop;
                bubble.Root.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(age * 4.2f) * .7f);
                bool onScreen = PositionBubble(i, bubble, age);
                bubble.Group.alpha = onScreen ? Mathf.Clamp01(age / .10f) * Mathf.Clamp01(remaining / .32f) : 0;
            }
        }

        bool PositionBubble(int pid, Bubble bubble, float age)
        {
            if (!worldCamera) worldCamera = Camera.main;
            if (!worldCamera || !cast[pid]) return false;
            Vector3 screen = worldCamera.WorldToScreenPoint(cast[pid].Head);
            if (screen.z <= 0 || screen.x < 0 || screen.x > Screen.width || screen.y < 0 || screen.y > Screen.height) return false;
            var uiCamera = canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen, uiCamera, out var point)) return false;
            // Sit beside the face, below the existing spoken-line bubble (which starts96px above Head).
            float side = pid == 0 || pid == 2 ? 1 : -1;
            point += new Vector2(side * 87, 30 + Mathf.Sin(age * 3.5f) * 3 + Mathf.Min(age, 1) * 4);
            var bounds = root.rect;
            point.x = Mathf.Clamp(point.x, bounds.xMin + 72, bounds.xMax - 72);
            point.y = Mathf.Clamp(point.y, bounds.yMin + 68, bounds.yMax - 80);
            bubble.Root.anchoredPosition = point;
            return true;
        }

        void OnDisable() => Clear();
        void OnDestroy() { if (root && root.gameObject != gameObject) Destroy(root.gameObject); }
    }
}
