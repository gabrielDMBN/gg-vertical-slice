using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class SfxButton : Button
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

    public override void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left && IsActive() && IsInteractable())
            GameSfx.Play(Sfx.UiClick);
        base.OnPointerClick(eventData);
    }

    public override void OnSubmit(BaseEventData eventData)
    {
        if (IsActive() && IsInteractable())
            GameSfx.Play(Sfx.UiClick);
        base.OnSubmit(eventData);
    }
}
