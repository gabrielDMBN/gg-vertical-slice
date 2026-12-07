using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(200)]
[RequireComponent(typeof(Animator), typeof(SpriteRenderer))]
public class DirectionalSpriteAnimation : MonoBehaviour
{
    protected enum Facing { North, South, Left, Right, NorthLeft, NorthRight, SouthLeft, SouthRight }

    private const float MinimumSpeed = 0.05f;
    private const float DiagonalSlope = 0.41421356f; // tan(22.5°)
    private const float DiagonalTolerance = 0.02f;
    private static readonly string[] Suffixes = { "N", "S", "L", "R", "NL", "NR", "SL", "SR" };
    private static readonly Facing[] ClockwiseFacings =
    {
        Facing.North, Facing.NorthRight, Facing.Right, Facing.SouthRight,
        Facing.South, Facing.SouthLeft, Facing.Left, Facing.NorthLeft
    };

    [SerializeField] private Transform movementRoot;
    [SerializeField] private string idleStatePrefix = "idle";
    [SerializeField] private string movingStatePrefix = "walking";

    private readonly int?[] idleStates = new int?[Suffixes.Length];
    private readonly int?[] movingStates = new int?[Suffixes.Length];
    private readonly int?[] alternateMovingStates = new int?[Suffixes.Length];
    private Animator animator;
    private Vector3 previousPosition;
    private Facing facing = Facing.South;
    private Facing cardinalFacing = Facing.South;
    private int? activeState;
    private bool activeStateWasMoving;
    private bool checkedStates;
    private bool canAnimate;

    protected Transform MovementRoot => movementRoot;
    protected Animator SpriteAnimator => animator;
    protected Facing CurrentFacing => facing;
    protected virtual float DiagonalEntrySlope => DiagonalSlope;
    protected virtual bool PreserveMovingPhase => false;
    protected virtual string AlternateMovingStatePrefix => null;
    protected virtual bool UseAlternateMovingStates => false;

    public Vector3 FacingWorldDirection
    {
        get
        {
            GetCameraAxes(Camera.main, out Vector3 forward, out Vector3 right);
            return facing switch
            {
                Facing.North => forward,
                Facing.South => -forward,
                Facing.Left => -right,
                Facing.Right => right,
                Facing.NorthLeft => (forward - right).normalized,
                Facing.NorthRight => (forward + right).normalized,
                Facing.SouthLeft => (-forward - right).normalized,
                _ => (-forward + right).normalized
            };
        }
    }

    protected virtual void Awake()
    {
        animator = GetComponent<Animator>();
        if (movementRoot == null)
            movementRoot = transform.parent != null ? transform.parent : transform;
    }

    protected virtual void OnEnable()
    {
        previousPosition = movementRoot.position;
        checkedStates = false;
        activeState = null;
    }

    protected void Update()
    {
        Vector3 position = movementRoot.position;
        Vector3 displacement = position - previousPosition;
        previousPosition = position;
        if (GameMenuController.BlocksGameplay)
            return;

        if (IsOverridingLocomotion())
            return;

        float deltaTime = Time.deltaTime;
        Vector3 velocity = MovementVelocity(displacement, deltaTime);
        velocity.y = 0f;
        float horizontalSpeed = velocity.magnitude;
        bool moving = horizontalSpeed > MinimumSpeed;
        facing = SelectMovementFacing(velocity, moving, deltaTime);

        if (!checkedStates)
        {
            canAnimate = FindStates();
            checkedStates = true;
        }

        if (!canAnimate)
            return;

        UpdatePlaybackSpeed(animator, moving ? horizontalSpeed : 0f);
        int?[] states = moving ? movingStates : idleStates;
        if (moving && UseAlternateMovingStates &&
            (alternateMovingStates[(int)facing].HasValue || alternateMovingStates[(int)cardinalFacing].HasValue))
            states = alternateMovingStates;

        Facing stateFacing = states[(int)facing].HasValue ? facing : cardinalFacing;
        int? state = states[(int)stateFacing];
        if (!state.HasValue || activeState == state)
            return;

        float normalizedTime = 0f;
        if (PreserveMovingPhase && moving && activeStateWasMoving && activeState.HasValue)
        {
            AnimatorStateInfo current = animator.GetCurrentAnimatorStateInfo(0);
            if (current.fullPathHash == activeState.Value)
                normalizedTime = Mathf.Repeat(current.normalizedTime, 1f);
        }
        animator.Play(state.Value, 0, normalizedTime);
        activeState = state;
        activeStateWasMoving = moving;
        OnDirectionalAnimationChanged(Suffixes[(int)stateFacing]);
    }

    protected virtual void OnDirectionalAnimationChanged(string direction) { }

    protected virtual Vector3 MovementVelocity(Vector3 displacement, float deltaTime) =>
        deltaTime > 0f ? displacement / deltaTime : Vector3.zero;

    protected virtual void UpdatePlaybackSpeed(Animator target, float movementSpeed) { }

    protected virtual bool IsOverridingLocomotion() => false;

    protected virtual Facing SelectMovementFacing(Vector3 displacement, bool moving, float deltaTime) =>
        moving ? ResolveFacing(displacement, Camera.main) : facing;

    protected int GetDirectionalStateHash(string prefix, Vector3 worldDirection)
    {
        GetCameraAxes(Camera.main, out Vector3 forward, out Vector3 right);
        float horizontal = Vector3.Dot(worldDirection, right);
        float vertical = Vector3.Dot(worldDirection, forward);
        Facing direction = facing;
        if (horizontal * horizontal + vertical * vertical > 0.000001f)
        {
            float angle = Mathf.Atan2(horizontal, vertical) * Mathf.Rad2Deg;
            int sector = Mathf.RoundToInt(angle / 45f);
            direction = ClockwiseFacings[(sector + 8) % ClockwiseFacings.Length];
        }

        return Animator.StringToHash(animator.GetLayerName(0) + "." + prefix + "_" + Suffixes[(int)direction]);
    }

    protected void PlayAnimationOverride(int stateHash)
    {
        activeState = null;
        animator.Play(stateHash, 0, 0f);
    }

    private Facing ResolveFacing(Vector3 displacement, Camera camera)
    {
        GetCameraAxes(camera, out Vector3 forward, out Vector3 right);
        float horizontal = Vector3.Dot(displacement, right);
        float vertical = Vector3.Dot(displacement, forward);
        Facing verticalFacing = vertical >= 0f ? Facing.North : Facing.South;
        Facing horizontalFacing = horizontal >= 0f ? Facing.Right : Facing.Left;
        float horizontalMagnitude = Mathf.Abs(horizontal);
        float verticalMagnitude = Mathf.Abs(vertical);
        float difference = horizontalMagnitude - verticalMagnitude;
        bool tied = Mathf.Abs(difference) <= displacement.magnitude * DiagonalTolerance;
        if (!tied || (cardinalFacing != horizontalFacing && cardinalFacing != verticalFacing))
            cardinalFacing = !tied && difference > 0f ? horizontalFacing : verticalFacing;

        if (Mathf.Min(horizontalMagnitude, verticalMagnitude) < Mathf.Max(horizontalMagnitude, verticalMagnitude) * DiagonalEntrySlope)
            return cardinalFacing;

        return (verticalFacing, horizontalFacing) switch
        {
            (Facing.North, Facing.Left) => Facing.NorthLeft,
            (Facing.North, Facing.Right) => Facing.NorthRight,
            (Facing.South, Facing.Left) => Facing.SouthLeft,
            _ => Facing.SouthRight
        };
    }

    protected static void GetCameraAxes(Camera camera, out Vector3 forward, out Vector3 right)
    {
        forward = Vector3.forward;
        if (camera != null)
        {
            forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.0001f)
                forward = Vector3.ProjectOnPlane(camera.transform.up, Vector3.up);
            forward.Normalize();
        }

        right = Vector3.Cross(Vector3.up, forward);
    }

    private bool FindStates()
    {
        if (animator.runtimeAnimatorController == null || animator.layerCount == 0)
        {
            Debug.LogError("DirectionalSpriteAnimation precisa de um Animator Controller com os estados direcionais.", this);
            return false;
        }

        string layer = animator.GetLayerName(0);
        var missing = new List<string>();
        string alternatePrefix = AlternateMovingStatePrefix;
        for (int i = 0; i < Suffixes.Length; i++)
        {
            bool required = i < (int)Facing.NorthLeft;
            idleStates[i] = FindState(layer, idleStatePrefix + "_" + Suffixes[i], required, missing);
            movingStates[i] = FindState(layer, movingStatePrefix + "_" + Suffixes[i], required, missing);
            if (!string.IsNullOrEmpty(alternatePrefix))
                alternateMovingStates[i] = FindState(layer, alternatePrefix + "_" + Suffixes[i], false, missing);
        }

        if (missing.Count == 0)
            return true;

        Debug.LogError("Estados direcionais ausentes no Animator: " + string.Join(", ", missing), this);
        return false;
    }

    private int? FindState(string layer, string state, bool required, List<string> missing)
    {
        int hash = Animator.StringToHash(layer + "." + state);
        if (animator.HasState(0, hash))
            return hash;

        if (required)
            missing.Add(state);
        return null;
    }

    protected virtual void LateUpdate()
    {
        Camera camera = Camera.main;
        if (camera != null)
            transform.rotation = camera.transform.rotation;
    }
}
