using UnityEngine;

public sealed class MissionInteraction : InteractionProximity
{
    [SerializeField] private Mission mission;
    [SerializeField] private GameObject indicator;
    [SerializeField] private MissionHudController hud;
    [SerializeField] private string entranceId;
    [SerializeField] private Transform returnPoint;

    private Outline outline;

    public string EntranceId => entranceId;

    protected override void Awake()
    {
        base.Awake();
        if (transform.parent != null)
            outline = transform.parent.GetComponentInChildren<Outline>(includeInactive: true);
    }

    private void Start() => RefreshOutline();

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

    internal void RefreshOutline()
    {
        bool available = CanPlay;
        if (outline != null)
        {
            outline.OutlineColor = mission != null && mission.HasRecord ? Color.green : Color.yellow;
            outline.enabled = available;
        }
        if (!available)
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
