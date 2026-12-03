using UnityEngine;

public sealed class MissionInteraction : InteractionProximity
{
    [SerializeField] private Mission mission;
    [SerializeField] private GameObject indicator;
    [SerializeField] private MissionHudController hud;

    public override bool CanInteract => mission != null && hud != null
        && hud.isActiveAndEnabled && !hud.BlocksWorldInteraction;

    public override void SetSelected(bool selected)
    {
        if (indicator != null)
            indicator.SetActive(selected);
    }

    public override void Interact(PlayerMovement player) => hud.TryOpen(mission, player);
}
