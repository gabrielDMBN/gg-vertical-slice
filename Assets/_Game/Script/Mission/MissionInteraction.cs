using UnityEngine;

public sealed class MissionInteraction : InteractionProximity
{
    [SerializeField] private Mission mission;
    [SerializeField] private GameObject indicator;
    [SerializeField] private MissionHudController hud;
    [SerializeField] private string entranceId;
    [SerializeField] private Transform returnPoint;

    public string EntranceId => entranceId;

    internal bool TryGetReturnPoint(PlayerMovement player, out Transform point)
    {
        point = returnPoint;
        if (point == null || player == null || !player.TryGetComponent(out CharacterController body))
            return false;

        SphereCollider trigger = GetComponent<SphereCollider>();
        return !Physics.ComputePenetration(trigger, trigger.transform.position, trigger.transform.rotation,
            body, point.position, point.rotation, out _, out _);
    }

    public override bool CanInteract => CanPlay && mission != null && hud != null
        && hud.isActiveAndEnabled && !hud.BlocksWorldInteraction;

    private bool CanPlay => !WorldFlow.IsTutorialScene(gameObject.scene) ||
        WorldFlow.CanPlayTutorialMission(entranceId);

    internal void RefreshTutorialOutline()
    {
        Outline outline = transform.parent != null ? transform.parent.GetComponentInChildren<Outline>() : null;
        if (outline != null)
            outline.enabled = CanPlay;
        if (!CanPlay)
            SetSelected(false);
    }

    public override void SetSelected(bool selected)
    {
        if (indicator != null)
            indicator.SetActive(selected);
    }

    public override void Interact(PlayerMovement player)
    {
        if (CanInteract)
            hud.TryOpen(mission, player, this);
    }
}
