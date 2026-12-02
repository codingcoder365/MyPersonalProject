using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LiarsDen.Presentation
{
    /// <summary>A small public-info disclosure. Only the nameplate catches input; its detail never does.</summary>
    public sealed class PlayerPlateDetails : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        ISelectHandler, IDeselectHandler, ICancelHandler, ICanvasRaycastFilter
    {
        static PlayerPlateDetails openPlate;
        Button button;
        RectTransform panel;
        Text label;
        Image detailMark;
        CanvasGroup anchorGroup;
        bool available = true, hovered, selected, pinned, pendingHover;
        float hoverAt, closeAt;
        public bool IsOpen => panel && panel.gameObject.activeSelf;
        public bool Available => available;
        public string Details => label ? label.text : "";
        bool OnScreen => !anchorGroup || anchorGroup.alpha > .01f;

        /// <param name="mark">Add the small "i" mark. Seat tags leave it out: the whole tag is the target and
        /// the table should carry as little permanent text as possible.</param>
        public static PlayerPlateDetails Attach(RectTransform plate, bool mark = true)
        {
            var detail = plate.gameObject.AddComponent<PlayerPlateDetails>();
            detail.anchorGroup = plate.GetComponent<CanvasGroup>();
            var hit = plate.GetComponent<Image>();
            hit.raycastTarget = true;
            detail.button = plate.gameObject.AddComponent<Button>();
            detail.button.targetGraphic = hit;
            detail.button.transition = Selectable.Transition.None;
            detail.button.onClick.AddListener(detail.TogglePinned);
            if (mark)
            {
                // A steady information mark is unambiguous; a long hover-brightened line flickered
                // whenever the world-anchored nameplate drifted beneath a stationary mouse.
                detail.detailMark = Ui.Panel(plate, "Details affordance", new Color(.9f, .84f, .69f, .18f), false);
                detail.detailMark.sprite = PlaceholderArt.Circle;
                detail.detailMark.rectTransform.Place(new Vector2(.5f, 1), new Vector2(.5f, .5f),
                    new Vector2(-127, -18), new Vector2(14, 14));
                var info = Ui.Label(detail.detailMark.transform, "Info", "i", 12, new Color(.9f, .84f, .69f, .70f));
                info.rectTransform.Fill();
            }
            var bg = Ui.Panel(plate, "Player details", new Color(.11f, .12f, .14f, .97f));
            detail.panel = bg.rectTransform;
            detail.panel.Place(new Vector2(.5f, 1), new Vector2(.5f, 0), new Vector2(0, 10), new Vector2(330, 94));
            var group = detail.panel.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            detail.label = Ui.Label(detail.panel, "Public details", "", 21, PlaceholderArt.Bone);
            detail.label.supportRichText = false;
            detail.label.rectTransform.Fill(7);
            detail.Close();
            return detail;
        }

        public void SetContent(string text)
        {
            label.text = text ?? "";
            if (label.text.Length == 0) Close();
        }

        public void SetAvailable(bool value)
        {
            available = value;
            if (button) button.interactable = value && OnScreen;
            if (button && button.targetGraphic) button.targetGraphic.raycastTarget = value;
            if (!value) Close();
        }

        public void Close()
        {
            if (panel) panel.gameObject.SetActive(false);
            pinned = pendingHover = hovered = selected = false;
            if (openPlate == this) openPlate = null;
        }

        void Open()
        {
            if (!available || !OnScreen || !isActiveAndEnabled || Details.Length == 0) return;
            if (openPlate && openPlate != this) openPlate.Close();
            openPlate = this;
            if (!IsOpen) closeAt = Time.unscaledTime + 5;
            panel.gameObject.SetActive(true);
            pendingHover = false;
        }

        void TogglePinned()
        {
            if (!available) return;
            if (pinned) { Close(); return; }
            pinned = true;
            Open();
        }

        public void OnPointerEnter(PointerEventData data)
        { if (available) { hovered = pendingHover = true; hoverAt = Time.unscaledTime + .15f; } }
        public void OnPointerExit(PointerEventData data)
        { hovered = pendingHover = false; if (!pinned && !selected) Close(); }
        public void OnSelect(BaseEventData data) { selected = true; Open(); }
        public void OnDeselect(BaseEventData data) { selected = false; Close(); }
        public void OnCancel(BaseEventData data) => Close();
        public bool IsRaycastLocationValid(Vector2 point, Camera camera) => available && OnScreen;

        void Update()
        {
            if (button) button.interactable = available && OnScreen;
            if (!OnScreen) { Close(); return; }
            if (pendingHover && hovered && Time.unscaledTime >= hoverAt) Open();
            if (IsOpen && Time.unscaledTime >= closeAt) Close();
        }

        void OnDisable() => Close();
    }
}
