using UnityEngine;
using UnityEngine.UI;

namespace LiarsDen.Presentation
{
    /// <summary>
    /// Public drawn reactions pinned to four seats, without captions, cards or input interception. Each one has
    /// presence: the sticker springs out from beside the speaker's face over a brief comic burst and a few sparks,
    /// plays its own short sound, and the speaker's actor makes a matching gesture when it is not already busy
    /// with a public game reaction. All of it is cosmetic and keyed only by the public emote id and seat.
    /// </summary>
    public sealed class TableEmotes : MonoBehaviour
    {
        public const float Duration = EmoteMotion.Duration;
        const float StickerSize = 116, BurstSize = 158, SparkSize = 20;
        const float RestX = 100, RestY = 48, LaunchX = 72, LaunchY = 36;
        sealed class Bubble
        {
            public RectTransform Root, Fx;
            public CanvasGroup Group, FxGroup;
            public Image Sticker;
            public VectorGlyph Burst;
            public readonly VectorGlyph[] Sparks = new VectorGlyph[EmoteMotion.ParticleCount];
            public string Id;
            public float Until;
        }
        readonly Bubble[] bubbles = new Bubble[4];
        readonly CharacterView[] cast = new CharacterView[4];
        RectTransform root;
        Canvas canvas;
        Camera worldCamera;
        Sfx sfx;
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
                // The burst and sparks sit in their own layer behind the sticker, so they neither roll with it
                // nor add a box to the sticker itself.
                var fx = Ui.Rect("Seat emote fx " + i, root);
                fx.Place(Vector2.one * .5f, Vector2.one * .5f, Vector2.zero, new Vector2(BurstSize, BurstSize));
                var anchor = Ui.Rect("Seat emote " + i, root);
                anchor.Place(Vector2.one * .5f, Vector2.one * .5f, Vector2.zero, new Vector2(StickerSize, StickerSize));
                var bubble = new Bubble { Root = anchor, Fx = fx };
                bubble.FxGroup = fx.gameObject.AddComponent<CanvasGroup>();
                bubble.FxGroup.interactable = false; bubble.FxGroup.blocksRaycasts = false;
                bubble.Burst = VectorGlyph.Create(fx, "Burst", GlyphShape.Burst, Color.white);
                bubble.Burst.rectTransform.Place(Vector2.one * .5f, Vector2.one * .5f, Vector2.zero, new Vector2(BurstSize, BurstSize));
                for (int k = 0; k < bubble.Sparks.Length; k++)
                {
                    bubble.Sparks[k] = VectorGlyph.Create(fx, "Spark " + k, GlyphShape.Dot, Color.white);
                    bubble.Sparks[k].rectTransform.Place(Vector2.one * .5f, Vector2.one * .5f, Vector2.zero, Vector2.one * SparkSize);
                }
                bubble.Group = anchor.gameObject.AddComponent<CanvasGroup>();
                bubble.Group.interactable = false; bubble.Group.blocksRaycasts = false;
                bubble.Sticker = Ui.Panel(anchor, "Sticker", Color.white, false);
                bubble.Sticker.preserveAspect = true;
                bubble.Sticker.rectTransform.Fill();
                bubble.Group.alpha = 0;
                bubble.FxGroup.alpha = 0;
                anchor.gameObject.SetActive(false);
                fx.gameObject.SetActive(false);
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
            bubble.FxGroup.alpha = 0;
            bubble.Root.localScale = Vector3.one * .55f;
            bubble.Root.localRotation = Quaternion.identity;
            Style(bubble, id);
            bubble.Root.gameObject.SetActive(true);
            bubble.Fx.gameObject.SetActive(true);
            PositionBubble(pid, bubble, default);
            Gesture(cast[pid], id);
            if (!sfx) sfx = FindAnyObjectByType<Sfx>();
            if (sfx) sfx.Emote(id, pid);
        }

        /// <summary>The speaker's actor joins in, but never interrupts a public reveal/shot reaction (playing or still
        /// waiting on its staggered delay), a held breath during a pull, or a ghost.</summary>
        static void Gesture(CharacterView actor, string id)
        {
            if (!actor || !actor.enabled || actor.Ghost || actor.HoldingBreath) return;
            if (actor.Reaction != CharacterReaction.Idle || actor.ReactionProgress < 1) return;
            CharacterReaction reaction;
            switch (id)
            {
                case "laugh": case "taunt": reaction = CharacterReaction.Gloat; break;
                case "suspect": reaction = CharacterReaction.Accuse; break;
                case "panic": reaction = CharacterReaction.Nervous; break;
                case "gg": reaction = CharacterReaction.Relief; break;
                case "cheers": reaction = CharacterReaction.Win; break;
                default: return;
            }
            actor.React(reaction, 1.1f, 0, .7f);
        }

        static readonly Color[] Confetti =
        {
            PlaceholderArt.Brass, PlaceholderArt.HellRed, PlaceholderArt.Hex("4fc2b0"),
            PlaceholderArt.Bone, PlaceholderArt.Hex("f07aa8"), PlaceholderArt.Good,
        };

        static void Style(Bubble bubble, string id)
        {
            GlyphShape shape;
            Color tint;
            switch (id)
            {
                case "laugh": shape = GlyphShape.Dot; tint = PlaceholderArt.Hex("ffd44f"); break;
                case "suspect": shape = GlyphShape.Dot; tint = PlaceholderArt.Hex("6fd6c6"); break;
                case "panic": shape = GlyphShape.Drop; tint = PlaceholderArt.Hex("8fd0ff"); break;
                case "gg": shape = GlyphShape.Star; tint = PlaceholderArt.Hex("ffd75a"); break;
                case "taunt": shape = GlyphShape.Star; tint = PlaceholderArt.Hex("ff8a3d"); break;
                default: shape = GlyphShape.Square; tint = PlaceholderArt.Brass; break;
            }
            bubble.Burst.color = new Color(tint.r, tint.g, tint.b, .55f);
            for (int k = 0; k < bubble.Sparks.Length; k++)
            {
                bubble.Sparks[k].Shape = shape;
                bubble.Sparks[k].color = id == "cheers" ? Confetti[k % Confetti.Length] : tint;
            }
        }

        public void SetMuted(bool value)
        {
            muted = value;
            if (value) Clear();
        }

        public void Clear()
        {
            foreach (var bubble in bubbles) Hide(bubble);
            // A just-started emote sound must not trail into Mute emotes, a new room or the lobby.
            if (!sfx) sfx = FindAnyObjectByType<Sfx>();
            if (sfx) sfx.StopEmotes();
        }

        static void Hide(Bubble bubble)
        {
            if (bubble == null || !bubble.Root) return;
            bubble.Until = 0; bubble.Group.alpha = 0; bubble.Id = null;
            bubble.Sticker.sprite = null;
            bubble.Root.localScale = Vector3.one;
            bubble.Root.localRotation = Quaternion.identity;
            bubble.Root.gameObject.SetActive(false);
            if (bubble.Fx) { bubble.FxGroup.alpha = 0; bubble.Fx.gameObject.SetActive(false); }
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
                float age = Duration - remaining;
                var pose = EmoteMotion.Evaluate(bubble.Id, age);
                bubble.Root.localScale = new Vector3(pose.ScaleX, pose.ScaleY, 1);
                bubble.Root.localRotation = Quaternion.Euler(0, 0, pose.RollDegrees);
                bool onScreen = PositionBubble(i, bubble, pose);
                bubble.Group.alpha = onScreen ? pose.Opacity : 0;
                AnimateFx(i, bubble, age, onScreen);
            }
        }

        void AnimateFx(int pid, Bubble bubble, float age, bool onScreen)
        {
            if (!bubble.Fx.gameObject.activeSelf) return;
            if (age >= EmoteMotion.ParticleStart + EmoteMotion.ParticleLife && age >= EmoteMotion.BurstLife)
            { bubble.FxGroup.alpha = 0; bubble.Fx.gameObject.SetActive(false); return; }
            bubble.FxGroup.alpha = onScreen ? 1 : 0;
            float side = Side(pid);
            var burst = EmoteMotion.Burst(bubble.Id, age);
            bubble.Burst.rectTransform.localScale = Vector3.one * burst.Scale;
            bubble.Burst.rectTransform.localRotation = Quaternion.Euler(0, 0, burst.RollDegrees * side);
            bubble.Burst.canvasRenderer.SetAlpha(burst.Opacity);
            for (int k = 0; k < bubble.Sparks.Length; k++)
            {
                var spark = EmoteMotion.Particle(bubble.Id, k, age);
                var rt = bubble.Sparks[k].rectTransform;
                rt.anchoredPosition = new Vector2(spark.X * side, spark.Y);
                rt.localScale = Vector3.one * spark.Scale;
                rt.localRotation = Quaternion.Euler(0, 0, spark.RollDegrees);
                bubble.Sparks[k].canvasRenderer.SetAlpha(spark.Opacity);
            }
        }

        // Stickers sit on the outer side of the face: seats 0 and 2 to the right, 1 and 3 to the left.
        static float Side(int pid) => pid == 0 || pid == 2 ? 1 : -1;

        bool PositionBubble(int pid, Bubble bubble, EmotePose pose)
        {
            if (!worldCamera) worldCamera = Camera.main;
            if (!worldCamera || !cast[pid]) return false;
            Vector3 screen = worldCamera.WorldToScreenPoint(cast[pid].Head);
            if (screen.z <= 0 || screen.x < 0 || screen.x > Screen.width || screen.y < 0 || screen.y > Screen.height) return false;
            var uiCamera = canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen, uiCamera, out var point)) return false;
            // Beside the face and beneath the spoken-line bubble; it springs out from the face, then holds still.
            float side = Side(pid);
            point += new Vector2(side * (RestX - LaunchX * pose.Launch) + pose.OffsetX, RestY - LaunchY * pose.Launch + pose.OffsetY);
            var bounds = root.rect;
            point.x = Mathf.Clamp(point.x, bounds.xMin + 66, bounds.xMax - 66);
            point.y = Mathf.Clamp(point.y, bounds.yMin + 66, bounds.yMax - 72);
            bubble.Root.anchoredPosition = point;
            bubble.Fx.anchoredPosition = point;
            return true;
        }

        void OnDisable() => Clear();
        void OnDestroy() { if (root && root.gameObject != gameObject) Destroy(root.gameObject); }
    }
}
