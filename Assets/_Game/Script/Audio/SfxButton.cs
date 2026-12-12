using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class SfxButton : Button
{
    private TextMeshProUGUI label;
    private Color originalLabelColor;
    private bool labelShowsSelectedColor;

    protected override void OnEnable()
    {
        if (Application.isPlaying)
            label = GetComponentInChildren<TextMeshProUGUI>(true);

        base.OnEnable();
    }

    protected override void DoStateTransition(SelectionState state, bool instant)
    {
        base.DoStateTransition(state, instant);

        if (Application.isPlaying && IsActive())
            UpdateLabelColor(state == SelectionState.Selected);
    }

    protected override void InstantClearState()
    {
        base.InstantClearState();
        UpdateLabelColor(false);
    }

    private void UpdateLabelColor(bool selected)
    {
        if (label == null || labelShowsSelectedColor == selected)
            return;

        if (selected)
        {
            originalLabelColor = label.color;
            label.color = new Color(1f, 1f, 1f, originalLabelColor.a);
        }
        else
        {
            label.color = originalLabelColor;
        }

        labelShowsSelectedColor = selected;
    }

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
