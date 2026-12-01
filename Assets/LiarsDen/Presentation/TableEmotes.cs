using UnityEngine;
using UnityEngine.UI;

namespace LiarsDen.Presentation
{
    /// <summary>Public drawn reactions pinned to four seats, without captions, cards or input interception.</summary>
    public sealed class TableEmotes : MonoBehaviour
    {
        public const float Duration = EmoteMotion.Duration;
        sealed class Bubble
        {
            public RectTransform Root;
            public CanvasGroup Group;
            public Image Sticker;
            public string Id;
            public float Until;
        }
        readonly Bubble[] bubbles = new Bubble[4];
        readonly CharacterView[] cast = new CharacterView[4];
        RectTransform root;
        Canvas canvas;
        Camera worldCamera;
        bool muted;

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
                anchor.Place(Vector2.one * .5f, Vector2.one * .5f, Vector2.zero, new Vector2(104, 104));
                var bubble = new Bubble { Root = anchor };
                bubble.Group = anchor.gameObject.AddComponent<CanvasGroup>();
                bubble.Group.interactable = false; bubble.Group.blocksRaycasts = false;
                bubble.Sticker = Ui.Panel(anchor, "Sticker", Color.white, false);
                bubble.Sticker.preserveAspect = true;
                bubble.Sticker.rectTransform.Fill();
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
                !cast[pid] || !cast[pid].gameObject.activeInHierarchy || string.IsNullOrEmpty(EmotePicker.Label(id))) return;
            var sprite = EmotePicker.Face(id);
            if (!sprite) return;
            var bubble = bubbles[pid];
            bubble.Id = id;
            bubble.Sticker.sprite = sprite;
            bubble.Until = Time.unscaledTime + Duration;
            bubble.Group.alpha = 0;
            bubble.Root.localScale = Vector3.one * .78f;
            bubble.Root.localRotation = Quaternion.identity;
            bubble.Root.gameObject.SetActive(true);
            PositionBubble(pid, bubble, default);
        }

        public void SetMuted(bool value)
        {
            muted = value;
            if (value) Clear();
        }

        public void Clear()
        {
            foreach (var bubble in bubbles) Hide(bubble);
        }

        static void Hide(Bubble bubble)
        {
            if (bubble == null || !bubble.Root) return;
            bubble.Until = 0; bubble.Group.alpha = 0; bubble.Id = null;
            bubble.Sticker.sprite = null;
            bubble.Root.localScale = Vector3.one;
            bubble.Root.localRotation = Quaternion.identity;
            bubble.Root.gameObject.SetActive(false);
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
                if (remaining <= 0 || !cast[i] || !cast[i].gameObject.activeInHierarchy) { Hide(bubble); continue; }
                var pose = EmoteMotion.Evaluate(bubble.Id, Duration - remaining);
                bubble.Root.localScale = new Vector3(pose.ScaleX, pose.ScaleY, 1);
                bubble.Root.localRotation = Quaternion.Euler(0, 0, pose.RollDegrees);
                bubble.Group.alpha = PositionBubble(i, bubble, pose) ? pose.Opacity : 0;
            }
        }

        bool PositionBubble(int pid, Bubble bubble, EmotePose pose)
        {
            if (!worldCamera) worldCamera = Camera.main;
            if (!worldCamera || !cast[pid]) return false;
            Vector3 screen = worldCamera.WorldToScreenPoint(cast[pid].Head);
            if (screen.z <= 0 || screen.x < 0 || screen.x > Screen.width || screen.y < 0 || screen.y > Screen.height) return false;
            var uiCamera = canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen, uiCamera, out var point)) return false;
            // Beside the face and beneath the spoken-line bubble; no perpetual floating after the gesture.
            float side = pid == 0 || pid == 2 ? 1 : -1;
            point += new Vector2(side * 92 + pose.OffsetX, 52 + pose.OffsetY);
            var bounds = root.rect;
            point.x = Mathf.Clamp(point.x, bounds.xMin + 62, bounds.xMax - 62);
            point.y = Mathf.Clamp(point.y, bounds.yMin + 62, bounds.yMax - 68);
            bubble.Root.anchoredPosition = point;
            return true;
        }

        void OnDisable() => Clear();
        void OnDestroy() { if (root && root.gameObject != gameObject) Destroy(root.gameObject); }
    }
}
