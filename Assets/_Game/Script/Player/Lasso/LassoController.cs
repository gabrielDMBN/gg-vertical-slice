using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(250)]
public sealed class LassoController : MonoBehaviour
{
    private enum State { Idle, Charging, Windup, Flying, Landed }

    [SerializeField] private LassoVisual rope;
    [SerializeField] private LassoAimIndicator indicator;

    [Header("Mira")]
    [SerializeField, Min(0.01f)] private float chargeDuration = 1f;
    [SerializeField, Min(0f)] private float initialAimDistance = 2f;
    [SerializeField, Min(0.01f)] private float maxRange = 6f;
    [SerializeField, Min(0f)] private float maxAimRadius = 1.5f;
    [SerializeField, Min(0f)] private float minAimRadius = 0.2f;
    [SerializeField] private LayerMask groundMask;
    [SerializeField, Min(0.01f)] private float groundProbeHeight = 6f;
    [SerializeField, Min(0.01f)] private float groundProbeDepth = 10f;

    [Header("Arremesso")]
    [SerializeField, Min(0f)] private float throwWindupDelay = 0.25f;
    [SerializeField, Min(0.01f)] private float landingRadius = 0.4f;
    [SerializeField, Min(0.01f)] private float flightDuration = 0.31f;
    [SerializeField, Min(0f)] private float arcHeight = 0.85f;
    [SerializeField, Min(0f)] private float landedDuration = 0.32f;
    [SerializeField] private LayerMask targetMask = 1;
    [SerializeField, Min(0.01f)] private float captureTolerance = 0.1f;

    [Header("Gizmos")]
    [SerializeField] private bool showCaptureGizmos;
    [SerializeField, Min(0.1f)] private float captureGizmoDuration = 1.5f;

    private readonly HashSet<HorseTarget> caughtTargets = new();
    private PlayerMovement movement;
    private PlayerSpriteAnimation sprite;
    private InputAction throwAction;
    private State state;
    private bool beginRequested;
    private bool releaseRequested;
    private bool hasAim;
    private bool throwMovementBlocked;
    private float elapsed;
    private Vector3 aimCenter;
    private float aimRadius;
    private Vector3 flightOrigin;
    private Vector3 landingCenter;
    private Quaternion landingRotation;
    private CaptureArea lastCapture;
    private float captureGizmoExpiresAt;

    public bool IsCharging => isActiveAndEnabled && state == State.Charging;
    public float ChargeProgress => IsCharging ? Mathf.Clamp01(elapsed / chargeDuration) : 0f;

    private readonly struct CaptureArea
    {
        public readonly Matrix4x4 LocalToWorld;
        public readonly float Tolerance;
        public readonly int Segments;
        private readonly float radius;

        public CaptureArea(Vector3 center, Quaternion rotation, float radius, float tolerance)
        {
            LocalToWorld = Matrix4x4.TRS(center, rotation, Vector3.one);
            this.radius = radius;
            Tolerance = tolerance;
            Segments = Mathf.Max(1, Mathf.CeilToInt(2f * radius / tolerance));
        }

        public void GetChord(int index, out Vector3 start, out Vector3 end)
        {
            float offset = Mathf.Lerp(-radius, radius, (float)index / Segments);
            float halfChord = Mathf.Sqrt(Mathf.Max(0f, radius * radius - offset * offset));
            start = new Vector3(-halfChord, 0f, offset);
            end = new Vector3(halfChord, 0f, offset);
        }
    }

    private void Awake()
    {
        movement = GetComponentInParent<PlayerMovement>();
        sprite = movement != null ? movement.GetComponentInChildren<PlayerSpriteAnimation>() : null;
        if (movement != null && sprite != null && rope != null && indicator != null)
            return;

        Debug.LogError("LassoController requires movement, a directional sprite, a rope and an aim indicator.", this);
        enabled = false;
    }

    private void Start()
    {
        throwAction = InputSystem.actions?.FindAction("LassoMinigame/Throw");
        if (throwAction == null)
            Debug.LogError("Missing project input action LassoMinigame/Throw.", this);
    }

    public void BeginSpin()
    {
        if (isActiveAndEnabled && state == State.Idle)
            beginRequested = true;
    }

    public void Throw()
    {
        if (isActiveAndEnabled && (state == State.Charging || beginRequested))
            releaseRequested = true;
    }

    private void LateUpdate()
    {
        if (GameMenuController.BlocksGameplay || movement.IsInteractionBlockingMovement || !sprite.isActiveAndEnabled ||
            !movement.isActiveAndEnabled || !rope.isActiveAndEnabled || !indicator.isActiveAndEnabled ||
            !Application.isFocused)
        {
            ResetThrow();
            return;
        }

        if (throwAction?.WasPressedThisFrame() == true)
            BeginSpin();
        if (throwAction?.WasReleasedThisFrame() == true)
            Throw();

        Vector3 direction = sprite.FacingWorldDirection;
        if (beginRequested)
        {
            beginRequested = false;
            state = State.Charging;
            elapsed = 0f;
            rope.BeginSpin(direction);
            UpdateAim(direction);
            if (releaseRequested)
                BeginWindup();
            return;
        }

        float deltaTime = Time.deltaTime;
        switch (state)
        {
            case State.Charging:
                if (releaseRequested)
                {
                    UpdateAim(direction);
                    BeginWindup();
                }
                else
                {
                    elapsed = Mathf.Min(chargeDuration, elapsed + deltaTime);
                    UpdateAim(direction);
                    rope.RenderSpin(direction, deltaTime);
                }
                break;
            case State.Windup:
                elapsed += deltaTime;
                if (elapsed >= throwWindupDelay)
                    BeginFlight();
                break;
            case State.Flying:
                AdvanceFlight(deltaTime);
                break;
            case State.Landed:
                UpdateLanded(direction, deltaTime);
                break;
        }
    }

    private void UpdateAim(Vector3 direction)
    {
        float charge = ChargeProgress;
        float largeRadius = Mathf.Min(maxAimRadius, maxRange);
        float smallRadius = Mathf.Min(minAimRadius, largeRadius);
        float nearDistance = Mathf.Min(initialAimDistance, maxRange - largeRadius);
        float farDistance = maxRange - smallRadius;
        float distance = Mathf.Lerp(nearDistance, farDistance, charge);
        aimRadius = Mathf.Lerp(largeRadius, smallRadius, charge);
        Vector3 candidate = movement.transform.position + direction * distance;
        hasAim = TryGetGround(candidate, out RaycastHit ground);
        if (hasAim)
        {
            aimCenter = ground.point;
            indicator.Show(aimCenter, ground.normal, aimRadius);
        }
        else
            indicator.Hide();
    }

    private void BeginWindup()
    {
        releaseRequested = false;
        indicator.Hide();
        if (!hasAim)
        {
            ResetThrow();
            return;
        }

        flightOrigin = rope.FlightOrigin;
        sprite.TryPlayThrow();
        movement.SetLassoThrowMovementBlocked(true);
        throwMovementBlocked = true;
        state = State.Windup;
        elapsed = 0f;
        if (throwWindupDelay <= 0f)
            BeginFlight();
    }

    private void BeginFlight()
    {
        Vector2 offset = Random.insideUnitCircle * aimRadius;
        Vector3 candidate = aimCenter + new Vector3(offset.x, 0f, offset.y);
        if (!TryGetGround(candidate, out RaycastHit ground))
        {
            ResetThrow();
            return;
        }

        Vector3 towardLanding = Vector3.ProjectOnPlane(ground.point - movement.transform.position, Vector3.up);
        Vector3 surfaceForward = Vector3.ProjectOnPlane(towardLanding, ground.normal);
        landingRotation = surfaceForward.sqrMagnitude > 0.0001f
            ? Quaternion.LookRotation(surfaceForward, ground.normal)
            : Quaternion.FromToRotation(Vector3.up, ground.normal);
        landingCenter = ground.point + ground.normal * rope.GroundClearance;
        state = State.Flying;
        elapsed = 0f;
    }

    private bool TryGetGround(Vector3 candidate, out RaycastHit ground)
    {
        candidate.y = movement.transform.position.y + groundProbeHeight;
        return Physics.Raycast(candidate, Vector3.down, out ground, groundProbeHeight + groundProbeDepth,
            groundMask, QueryTriggerInteraction.Ignore);
    }

    private void AdvanceFlight(float deltaTime)
    {
        elapsed += deltaTime;
        float progress = Mathf.Clamp01(elapsed / flightDuration);
        float horizontalProgress = progress * (2f - progress);
        Vector3 center = Vector3.Lerp(flightOrigin, landingCenter, horizontalProgress);
        center.y = Mathf.Lerp(flightOrigin.y, landingCenter.y, progress)
            + 4f * arcHeight * progress * (1f - progress);
        rope.RenderFlight(center, landingRotation, landingRadius, progress);
        if (progress < 1f)
            return;

        state = State.Landed;
        elapsed = 0f;
        if (!sprite.IsThrowPlaying)
            ReleaseThrowMovement();
        CheckCapture();
    }

    private void UpdateLanded(Vector3 direction, float deltaTime)
    {
        elapsed += deltaTime;
        if (!sprite.IsThrowPlaying)
            ReleaseThrowMovement();

        if (elapsed < landedDuration)
            rope.RenderLanded(landingCenter, landingRotation, landingRadius, direction, deltaTime);
        else if (throwMovementBlocked)
            rope.Hide();
        else
            ResetThrow();
    }

    private void ReleaseThrowMovement()
    {
        if (!throwMovementBlocked)
            return;

        if (movement != null)
            movement.SetLassoThrowMovementBlocked(false);
        throwMovementBlocked = false;
    }

    private void CheckCapture()
    {
        caughtTargets.Clear();
        lastCapture = new CaptureArea(landingCenter, landingRotation, landingRadius, captureTolerance);
        captureGizmoExpiresAt = Time.time + captureGizmoDuration;
        // Parallel capsules cover the filled ring in its landing plane.
        for (int i = 0; i <= lastCapture.Segments; i++)
        {
            lastCapture.GetChord(i, out Vector3 start, out Vector3 end);
            Collider[] contacts = Physics.OverlapCapsule(lastCapture.LocalToWorld.MultiplyPoint3x4(start),
                lastCapture.LocalToWorld.MultiplyPoint3x4(end), lastCapture.Tolerance,
                targetMask, QueryTriggerInteraction.Collide);
            foreach (Collider contact in contacts)
            {
                var target = contact.GetComponentInParent<HorseTarget>();
                if (target != null && target.isActiveAndEnabled && caughtTargets.Add(target))
                    target.LogCapture();
            }
        }
        caughtTargets.Clear();
    }

    private void OnDrawGizmos()
    {
        if (!Application.isPlaying || !isActiveAndEnabled || !showCaptureGizmos || Time.time >= captureGizmoExpiresAt)
            return;

        Matrix4x4 previousMatrix = Gizmos.matrix;
        Color previousColor = Gizmos.color;
        Gizmos.matrix = lastCapture.LocalToWorld;
        Gizmos.color = Color.cyan;
        Vector3 side = Vector3.forward * lastCapture.Tolerance;
        for (int i = 0; i <= lastCapture.Segments; i++)
        {
            lastCapture.GetChord(i, out Vector3 start, out Vector3 end);
            Gizmos.DrawLine(start + side, end + side);
            Gizmos.DrawLine(start - side, end - side);
            DrawCaptureCap(start, -Vector3.right, lastCapture.Tolerance);
            DrawCaptureCap(end, Vector3.right, lastCapture.Tolerance);
        }
        Gizmos.matrix = previousMatrix;
        Gizmos.color = previousColor;
    }

    private static void DrawCaptureCap(Vector3 center, Vector3 outward, float radius)
    {
        const int segments = 12;
        Vector3 previous = center - Vector3.forward * radius;
        for (int i = 1; i <= segments; i++)
        {
            float angle = Mathf.PI * i / segments;
            Vector3 next = center + radius * (outward * Mathf.Sin(angle) - Vector3.forward * Mathf.Cos(angle));
            Gizmos.DrawLine(previous, next);
            previous = next;
        }
    }

    private void ResetThrow()
    {
        if (throwMovementBlocked && sprite != null)
            sprite.CancelThrow();
        ReleaseThrowMovement();
        state = State.Idle;
        beginRequested = false;
        releaseRequested = false;
        hasAim = false;
        if (indicator != null)
            indicator.Hide();
        if (rope != null)
            rope.Hide();
    }

    private void OnDisable()
    {
        captureGizmoExpiresAt = 0f;
        ResetThrow();
    }
}
