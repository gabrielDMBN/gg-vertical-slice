using UnityEngine;

public class NpcProximity : InteractionProximity
{
    [SerializeField] private NpcDialogue dialogue;

    public override bool CanInteract => dialogue != null && dialogue.CanInteract;
    public override void SetSelected(bool selected)
    {
        if (dialogue != null)
            dialogue.SetIndicatorVisible(selected);
    }

    public override void Interact(PlayerMovement player) => dialogue.Interact(player);
}
