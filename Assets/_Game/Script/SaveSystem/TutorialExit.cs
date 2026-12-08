using TMPro;
using UnityEngine;

public sealed class TutorialExit : InteractionProximity
{
    [SerializeField] private TextMeshPro label;
    [SerializeField] private GameObject indicator;

    private void LateUpdate()
    {
        if (label != null && Camera.main is Camera camera)
            label.transform.rotation = camera.transform.rotation;
    }

    public override bool CanInteract => WorldFlow.CanCompleteTutorial;

    public override void SetSelected(bool selected)
    {
        if (indicator != null)
            indicator.SetActive(selected);
    }

    public override void Interact(PlayerMovement player) => WorldFlow.CompleteTutorial();
}
