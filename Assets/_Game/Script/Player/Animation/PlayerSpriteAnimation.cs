using System;
using UnityEngine;

[DefaultExecutionOrder(200)]
public sealed class PlayerSpriteAnimation : DirectionalSpriteAnimation
{
    private static readonly int WalkPlaybackSpeed = Animator.StringToHash("WalkPlaybackSpeed");

    [SerializeField, Range(0.05f, 1f)] private float minimumWalkPlaybackSpeed = 0.15f;

    private PlayerMovement movement;
    private bool? hasSpeedParameter;

    protected override void Awake()
    {
        base.Awake();
        movement = MovementRoot.GetComponentInParent<PlayerMovement>();
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        hasSpeedParameter = null;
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
