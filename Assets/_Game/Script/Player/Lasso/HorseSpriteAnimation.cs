using UnityEngine;

[DefaultExecutionOrder(200)]
public sealed class HorseSpriteAnimation : DirectionalSpriteAnimation
{
    [SerializeField] private Transform positions;

    private HorseWanderMovement movement;
    private Transform spritePosition;

    protected override bool PreserveMovingPhase => true;

    protected override void Awake()
    {
        base.Awake();
        movement = MovementRoot.GetComponent<HorseWanderMovement>();
    }

    protected override Vector3 MovementVelocity(Vector3 displacement, float deltaTime) =>
        movement != null ? movement.Velocity : base.MovementVelocity(displacement, deltaTime);

    protected override void OnDirectionalAnimationChanged(string direction) =>
        spritePosition = positions != null ? positions.Find(direction) : null;

    protected override void LateUpdate()
    {
        base.LateUpdate();
        if (spritePosition != null)
            transform.position = spritePosition.position;
    }
}
