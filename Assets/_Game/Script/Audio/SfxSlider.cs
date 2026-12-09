using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class SfxSlider : Slider
{
    public override void OnPointerEnter(PointerEventData eventData)
    {
        base.OnPointerEnter(eventData);
        if (IsActive() && IsInteractable())
            GameSfx.Play(Sfx.UiPointerHover);
    }

    public override void OnSelect(BaseEventData eventData)
    {
        base.OnSelect(eventData);
        if (eventData is AxisEventData && IsActive() && IsInteractable())
            GameSfx.Play(Sfx.UiHover);
    }
}
