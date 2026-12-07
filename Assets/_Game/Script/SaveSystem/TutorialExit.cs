using TMPro;
using UnityEngine;

public sealed class TutorialExit : InteractionProximity
{
    [SerializeField] private TextMeshPro label;

    protected override void Awake()
    {
        base.Awake();
        
    }

    private void LateUpdate()
    {
        if (Camera.main is Camera camera)
            label.transform.rotation = camera.transform.rotation;
    }

    public override bool CanInteract => WorldFlow.CanCompleteTutorial;

    public override void SetSelected(bool selected)
    {
        if (label != null)
            label.color = selected ? new Color(1f, 0.85f, 0.3f) : Color.white;
    }

    public override void Interact(PlayerMovement player) => WorldFlow.CompleteTutorial();
}
