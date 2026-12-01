using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LiarsDen.Presentation
{
    /// <summary>Small, responsive button movement. Uses unscaled time so menus stay tactile when the game pauses.</summary>
    public sealed class UiMotion : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
    {
        Selectable selectable;
        bool hovered, selected, pressed;
        float scale = 1, velocity, release;

        void Awake() => selectable = GetComponent<Selectable>();
        void OnDisable()
        {
            hovered = selected = pressed = false;
            scale = 1;
            velocity = 0;
            release = 0;
            transform.localScale = Vector3.one;
        }

        void Update()
        {
            bool enabledInput = selectable && selectable.IsInteractable();
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            release = Mathf.MoveTowards(release, 0, dt * 0.15f);
            float target = !enabledInput ? 1 : pressed ? 0.965f : (hovered || selected ? 1.028f : 1) + release;
            scale = Mathf.SmoothDamp(scale, target, ref velocity, pressed ? 0.045f : 0.075f, 10, dt);
            var size = Vector3.one * scale;
            if ((transform.localScale - size).sqrMagnitude > 0.000001f) transform.localScale = size;
        }

        public void OnPointerEnter(PointerEventData data) => hovered = true;
        public void OnPointerExit(PointerEventData data) { hovered = false; pressed = false; }
        public void OnPointerDown(PointerEventData data) { if (data.button == PointerEventData.InputButton.Left) pressed = true; }
        public void OnPointerUp(PointerEventData data)
        {
            if (pressed && hovered && selectable && selectable.IsInteractable()) release = 0.018f;
            pressed = false;
        }
        public void OnSelect(BaseEventData data) => selected = true;
        public void OnDeselect(BaseEventData data) { selected = false; pressed = false; }
    }
}
