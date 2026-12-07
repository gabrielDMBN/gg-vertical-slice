using System;
using UnityEngine;

[DefaultExecutionOrder(200)]
public sealed class PlayerSpriteAnimation : DirectionalSpriteAnimation
{
    private static readonly int WalkPlaybackSpeed = Animator.StringToHash("WalkPlaybackSpeed");

    [SerializeField, Range(0.05f, 1f)] private float minimumWalkPlaybackSpeed = 0.15f;
    [SerializeField, Range(1f, 45f)] private float diagonalEntryAngle = 16f;
    [SerializeField, Min(0f)] private float diagonalExitDelay = 0.1f;

    private PlayerMovement movement;
    private bool? hasSpeedParameter;
    private Facing? pendingCardinal;
    private float pendingCardinalTime;
    private int? throwState;
    private int throwStartedFrame;

    protected override float DiagonalEntrySlope => Mathf.Tan(diagonalEntryAngle * Mathf.Deg2Rad);
    protected override string AlternateMovingStatePrefix => "hurtWalking";
    protected override bool UseAlternateMovingStates => movement != null && movement.IsHurt;
    public bool IsThrowPlaying => throwState.HasValue && isActiveAndEnabled;

    protected override void Awake()
    {
        base.Awake();
        movement = MovementRoot.GetComponentInParent<PlayerMovement>();
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        hasSpeedParameter = null;
        pendingCardinal = null;
        throwState = null;
    }

    public static Vector3 ToCameraRelativeDirection(Camera camera, Vector2 input)
    {
        GetCameraAxes(camera, out Vector3 forward, out Vector3 right);
        return (right * input.x + forward * input.y).normalized;
    }

    public bool TryPlayThrow(Vector3 worldDirection)
    {
        Animator animator = SpriteAnimator;
        if (!isActiveAndEnabled || !animator.isActiveAndEnabled || animator.layerCount == 0)
            return false;

        int state = GetDirectionalStateHash("throw", worldDirection);
        if (!animator.HasState(0, state))
            return false;

        pendingCardinal = null;
        throwState = state;
        throwStartedFrame = Time.frameCount;
        PlayAnimationOverride(state);
        return true;
    }

    public void CancelThrow() => throwState = null;

    protected override bool IsOverridingLocomotion()
    {
        if (!throwState.HasValue)
            return false;

        AnimatorStateInfo current = SpriteAnimator.GetCurrentAnimatorStateInfo(0);
        if (SpriteAnimator.isActiveAndEnabled && (current.fullPathHash == throwState.Value
                ? current.normalizedTime < 1f
                : Time.frameCount <= throwStartedFrame + 1))
            return true;

        throwState = null;
        return false;
    }

    protected override Facing SelectMovementFacing(Vector3 displacement, bool moving, float deltaTime)
    {
        if (movement == null)
            return base.SelectMovementFacing(displacement, moving, deltaTime);

        if (!moving || !movement.HasMovementInput)
        {
            pendingCardinal = null;
            return CurrentFacing;
        }

        Facing candidate = base.SelectMovementFacing(displacement, moving, deltaTime);
        if (CurrentFacing < Facing.NorthLeft || candidate >= Facing.NorthLeft)
        {
            pendingCardinal = null;
            return candidate;
        }

        if (pendingCardinal != candidate)
        {
            pendingCardinal = candidate;
            pendingCardinalTime = 0f;
        }
        else
            pendingCardinalTime += deltaTime;

        return pendingCardinalTime >= diagonalExitDelay ? candidate : CurrentFacing;
    }

    protected override void UpdatePlaybackSpeed(Animator target, float movementSpeed)
    {
        hasSpeedParameter ??= Array.Exists(target.parameters, parameter =>
            parameter.nameHash == WalkPlaybackSpeed && parameter.type == AnimatorControllerParameterType.Float);
        if (hasSpeedParameter != true)
            return;

        float multiplier = 1f;
        if (movementSpeed > 0f && movement != null && movement.MaxMoveSpeed > 0f)
            multiplier = Mathf.Clamp(movementSpeed / movement.MaxMoveSpeed, minimumWalkPlaybackSpeed, 1f);

        target.SetFloat(WalkPlaybackSpeed, multiplier);
    }
}
