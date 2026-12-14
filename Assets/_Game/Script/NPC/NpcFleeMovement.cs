using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Serialization;

[RequireComponent(typeof(Rigidbody), typeof(SphereCollider))]
public class NpcFleeMovement : MonoBehaviour
{
    private static readonly int IsRolling = Animator.StringToHash("IsRolling");
    private const float PursuitGraceTime = 0.5f;
    private const float EscapeRetryDelay = 0.1f;
    private const float EscapeReplanDistance = 2f;
    private const float NavigationRetryDelay = 0.5f;
    private const float GuideArrivalDistance = 0.2f;
    private static readonly int[] EscapeAngles = { 0, 45, -45, 90, -90 };

    [SerializeField] private NpcProximity proximity;
    [SerializeField] private Animator animator;
    [SerializeField] private Transform visualPivot;
    [SerializeField, Min(0.01f)] private float fleeDistance = 2f;
    [FormerlySerializedAs("stopDistance")]
    [SerializeField, Min(0.01f), Tooltip("Minimum distance the NPC travels after a player gets too close.")]
    private float escapeTravelDistance = 2.7f;
    [SerializeField, Min(0.01f)] private float walkSpeed = 4f;
    [SerializeField, Min(0.01f)] private float fleeSpeed = 7f;

    private Rigidbody body;
    private SphereCollider sphere;
    private AudioSource rollingAudio;
    private double rollingUntil;
    private bool fleeing;
    private PlayerInteraction pursuer;
    private Vector3 previousPosition;
    private Vector3 escapeHeading;
    private float distanceTravelled;
    private float pursuitTimeLeft;
    private int preferredSide = 1;
    private Transform guidePoint;
    private PlayerMovement guidePlayer;
    private bool canFlee = true;
    private bool returningToGuidePoint;
    private NavMeshAgent navigation;
    private NavMeshPath navigationPath;
    private Vector3? guideDestination;
    private float nextPathAttempt;
    private float nextEscapeAttempt;
    private bool guideAutoBraking;

    internal event System.Action FleeStarted;

    public bool IsFleeing => fleeing;
    internal bool IsAtGuidePoint => guidePoint != null && !fleeing &&
        (navigation != null
            ? guideDestination is Vector3 destination && HasReached(destination, GuideArrivalDistance)
            : Horizontal(guidePoint.position - body.position).sqrMagnitude <= 0.01f);

    internal void EnableNavigation(NavMeshSurface surface)
    {
        if (surface == null || !TryGetComponent(out NavMeshAgent agent))
            return;

        if (!TrySample(agent, transform.position, out Vector3 start))
        {
            Debug.LogWarning("The tutorial guide starts outside the navigation surface.", this);
            return;
        }

        Vector3 originalPosition = transform.position;
        transform.position = start + Vector3.up * agent.baseOffset;
        agent.updateRotation = false;
        agent.updateUpAxis = false;
        agent.enabled = true;
        if (!agent.isOnNavMesh)
        {
            agent.enabled = false;
            transform.position = originalPosition;
            Debug.LogWarning("The tutorial guide could not join the navigation surface.", this);
            return;
        }

        body.linearVelocity = Vector3.zero;
        body.isKinematic = true;
        body.useGravity = false;
        body.interpolation = RigidbodyInterpolation.None;
        navigation = agent;
        guideAutoBraking = agent.autoBraking;
        navigationPath = new NavMeshPath();
        previousPosition = transform.position;
    }

    internal void SetGuidePoint(Transform point, PlayerMovement player)
    {
        guidePoint = point;
        guidePlayer = player;
        if (navigation == null)
            return;

        guideDestination = null;
        nextPathAttempt = 0f;
        if (!fleeing)
            StopNavigation();
    }

    internal void PlaceGuideAt(Transform point)
    {
        if (navigation != null)
        {
            if (TrySample(navigation, point.position, out Vector3 destination) && navigation.Warp(destination))
            {
                StopNavigation();
                previousPosition = transform.position;
            }
            return;
        }

        Vector3 position = point.position;
        position.y = body.position.y;
        body.position = position;
        previousPosition = position;
        SetHorizontalVelocity(Vector3.zero);
    }

    internal void SetGuideFleeAllowed(bool allowed) => canFlee = allowed;

    private void OnDrawGizmosSelected()
    {
        const int segments = 64;
        Color previousColor = Gizmos.color;
        Gizmos.color = new Color(1f, 0.55f, 0.1f);

        Vector3 center = transform.position;
        Vector3 previousPoint = center + Vector3.right * fleeDistance;
        for (int i = 1; i <= segments; i++)
        {
            float angle = i * (2f * Mathf.PI / segments);
            Vector3 point = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * fleeDistance;
            Gizmos.DrawLine(previousPoint, point);
            previousPoint = point;
        }

        Gizmos.color = previousColor;
    }

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        sphere = GetComponent<SphereCollider>();
    }

    private void OnEnable() => previousPosition = body.position;

    private void FixedUpdate()
    {
        Vector3 position = navigation != null ? transform.position : body.position;
        Vector3 movement = Horizontal(position - previousPosition);
        if (GameMenuController.BlocksGameplay)
        {
            previousPosition = position;
            if (navigation == null)
                SetHorizontalVelocity(Vector3.zero);
            UpdateLegacyVisual(Vector3.zero);
            GameSfx.StopLoop(rollingAudio);
            return;
        }

        bool moved = movement.sqrMagnitude > 0.000001f;
        if (navigation == null)
            UpdateRollingAudio(moved);

        if (fleeing)
        {
            distanceTravelled += movement.magnitude;
            UpdatePursuit(position);
            bool hasClearance = pursuer == null ||
                Horizontal(position - pursuer.transform.position).sqrMagnitude >= fleeDistance * fleeDistance;
            if (pursuitTimeLeft <= 0f && hasClearance &&
                (distanceTravelled >= escapeTravelDistance || (navigation != null && !HasEscapePath())))
                EndEscape();
        }

        if (!fleeing && canFlee)
            TryStartEscape(position);

        previousPosition = position;
        if (navigation != null)
        {
            UpdateNavigation(position);
            UpdateLegacyVisual(moved ? movement.normalized : Vector3.zero);
            return;
        }

        Vector3 direction = Vector3.zero;
        float speed = fleeSpeed;
        if (fleeing)
        {
            direction = FindClearDirection(escapeHeading, speed);
        }
        else if (guidePoint != null)
        {
            Vector3 offset = Horizontal(guidePoint.position - position);
            float distance = offset.magnitude;
            if (distance <= 0.1f)
                returningToGuidePoint = false;
            else if (!returningToGuidePoint || HasSpaceAtGuidePoint(position))
            {
                speed = Mathf.Min(walkSpeed, distance / Time.fixedDeltaTime);
                direction = FindClearDirection(offset / distance, speed);
            }
        }

        SetHorizontalVelocity(direction * speed);
        UpdateLegacyVisual(direction);
    }

    private bool HasSpaceAtGuidePoint(Vector3 position)
    {
        if (guidePlayer == null)
            return true;

        Vector3 playerPosition = guidePlayer.transform.position;
        float clearance = fleeDistance + 0.25f;
        return Horizontal(playerPosition - guidePoint.position).sqrMagnitude > clearance * clearance &&
            Horizontal(playerPosition - position).sqrMagnitude > clearance * clearance;
    }

    private void UpdateLegacyVisual(Vector3 direction)
    {
        if (animator == null || !animator.isActiveAndEnabled)
            return;

        animator.SetBool(IsRolling, direction != Vector3.zero);
        if (visualPivot != null && direction != Vector3.zero)
        {
            // The clip rolls toward the mesh's local negative Z.
            visualPivot.rotation = Quaternion.LookRotation(-direction, Vector3.up);
        }
    }

    private void TryStartEscape(Vector3 position)
    {
        PlayerInteraction player = proximity.FindClosestPlayer(position);
        if (player == null)
            return;

        Vector3 away = Horizontal(position - player.transform.position);
        if (away.sqrMagnitude >= fleeDistance * fleeDistance)
            return;

        Vector3 heading = away.sqrMagnitude > 0.0001f ? away.normalized : Vector3.forward;
        fleeing = true;
        returningToGuidePoint = guidePoint != null;
        pursuer = player;
        distanceTravelled = 0f;
        pursuitTimeLeft = PursuitGraceTime;
        escapeHeading = heading;
        UpdatePursuit(position);
        if (navigation != null)
        {
            StopNavigation();
            navigation.autoBraking = false;
            nextEscapeAttempt = 0f;
        }
        GameSfx.Play(Sfx.NpcFlee);
        FleeStarted?.Invoke();
    }

    private void UpdatePursuit(Vector3 position)
    {
        if (pursuer == null || !pursuer.isActiveAndEnabled || !pursuer.Body.enabled)
        {
            pursuer = null;
            pursuitTimeLeft = 0f;
            return;
        }

        Vector3 away = Horizontal(position - pursuer.transform.position);
        if (away.sqrMagnitude > 0.0001f)
            escapeHeading = away.normalized;

        Vector3 playerVelocity = Horizontal(pursuer.Body.velocity);
        float playerSpeed = playerVelocity.magnitude;
        bool movingTowardNpc = playerSpeed > 0.2f
            && Vector3.Dot(playerVelocity, escapeHeading) > playerSpeed * 0.15f;
        pursuitTimeLeft = movingTowardNpc ? PursuitGraceTime : pursuitTimeLeft - Time.fixedDeltaTime;
    }

    private void Update()
    {
        if (navigation == null)
            return;

        bool onMesh = navigation.isOnNavMesh;
        if (onMesh)
            navigation.isStopped = GameMenuController.BlocksGameplay;

        // NavMesh velocity updates per frame, independently of the physics ticks.
        if (!onMesh || GameMenuController.BlocksGameplay)
            GameSfx.StopLoop(rollingAudio);
        else
            UpdateRollingAudio(Horizontal(navigation.velocity).sqrMagnitude > 0.0025f);
    }

    private void UpdateRollingAudio(bool moving)
    {
        if (moving)
        {
            // Keep the loop continuous through brief stops while replanning.
            rollingUntil = Time.timeAsDouble + 0.08;
            if (rollingAudio == null || rollingAudio.clip == null)
                GameSfx.StartLoop(ref rollingAudio, this, Sfx.NpcRolling);
        }
        else if (Time.timeAsDouble >= rollingUntil)
            GameSfx.StopLoop(rollingAudio);
    }

    private void UpdateNavigation(Vector3 position)
    {
        if (!navigation.isOnNavMesh || navigation.pathPending)
            return;

        if (fleeing)
        {
            if ((HasEscapePath() && navigation.remainingDistance > EscapeReplanDistance) ||
                Time.time < nextEscapeAttempt)
                return;

            nextEscapeAttempt = Time.time + EscapeRetryDelay;
            if (!TryNavigateAway(position, escapeTravelDistance * 2f))
                TryNavigateAway(position, escapeTravelDistance);
            return;
        }

        if (guidePoint == null || (returningToGuidePoint && !HasSpaceAtGuidePoint(position)))
        {
            StopNavigation();
            return;
        }

        if (IsAtGuidePoint)
        {
            returningToGuidePoint = false;
            StopNavigation();
            return;
        }

        if (HasUsablePath() || Time.time < nextPathAttempt)
            return;

        nextPathAttempt = Time.time + NavigationRetryDelay;
        if (TrySample(navigation, guidePoint.position, out Vector3 destination) &&
            TrySetNavigationPath(destination, walkSpeed))
            guideDestination = destination;
    }

    private bool HasEscapePath() => navigation.isOnNavMesh && navigation.hasPath &&
        !navigation.isPathStale && navigation.pathStatus == NavMeshPathStatus.PathComplete &&
        !HasReached(navigation.destination, GuideArrivalDistance);

    private bool TryNavigateAway(Vector3 position, float travelDistance)
    {
        Vector3 playerPosition = pursuer != null ? pursuer.transform.position : position - escapeHeading;
        float initialDistance = Horizontal(position - playerPosition).sqrMagnitude;
        foreach (int angle in EscapeAngles)
        {
            Vector3 direction = Quaternion.AngleAxis(angle, Vector3.up) * escapeHeading;
            Vector3 target = position + direction * travelDistance;
            if (TrySample(navigation, target, out Vector3 destination) &&
                Horizontal(destination - playerPosition).sqrMagnitude > initialDistance &&
                Horizontal(destination - position).sqrMagnitude >= 1f &&
                navigation.CalculatePath(destination, navigationPath) &&
                navigationPath.status == NavMeshPathStatus.PathComplete &&
                StartsAwayFromPlayer(position) && navigation.SetPath(navigationPath))
            {
                navigation.speed = fleeSpeed;
                return true;
            }
        }
        return false;
    }

    private bool StartsAwayFromPlayer(Vector3 position)
    {
        foreach (Vector3 corner in navigationPath.corners)
        {
            Vector3 offset = Horizontal(corner - position);
            if (offset.sqrMagnitude > 0.01f)
                return Vector3.Dot(offset.normalized, escapeHeading) >= -0.01f;
        }
        return false;
    }

    private void EndEscape()
    {
        fleeing = false;
        pursuer = null;
        if (navigation != null)
            navigation.autoBraking = guideAutoBraking;
        StopNavigation();
    }

    private bool TrySetNavigationPath(Vector3 destination, float speed)
    {
        if (!navigation.CalculatePath(destination, navigationPath) ||
            navigationPath.status != NavMeshPathStatus.PathComplete || !navigation.SetPath(navigationPath))
            return false;

        navigation.speed = speed;
        return true;
    }

    private bool HasUsablePath() => navigation.hasPath && !navigation.isPathStale &&
        navigation.pathStatus == NavMeshPathStatus.PathComplete &&
        (navigation.velocity.sqrMagnitude > 0.01f || Time.time < nextPathAttempt);

    private static bool TrySample(NavMeshAgent agent, Vector3 position, out Vector3 destination)
    {
        var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
        bool found = NavMesh.SamplePosition(position, out NavMeshHit hit, 1.75f, filter);
        destination = hit.position;
        return found;
    }

    private bool HasReached(Vector3 destination, float distance)
    {
        Vector3 offset = destination - transform.position;
        return Mathf.Abs(offset.y + navigation.baseOffset) <= 0.6f &&
            Horizontal(offset).sqrMagnitude <= distance * distance;
    }

    private void StopNavigation()
    {
        if (navigation != null && navigation.isOnNavMesh && (navigation.hasPath || navigation.pathPending))
            navigation.ResetPath();
    }

    private static Vector3 Horizontal(Vector3 vector)
    {
        vector.y = 0f;
        return vector;
    }

    private Vector3 FindClearDirection(Vector3 heading, float speed)
    {
        if (HasClearPath(heading, speed))
            return heading;

        for (int angle = 45; angle <= 90; angle += 45)
        {
            Vector3 preferred = Quaternion.AngleAxis(angle * preferredSide, Vector3.up) * heading;
            if (HasClearPath(preferred, speed))
                return preferred;

            Vector3 alternate = Quaternion.AngleAxis(-angle * preferredSide, Vector3.up) * heading;
            if (HasClearPath(alternate, speed))
            {
                preferredSide = -preferredSide;
                return alternate;
            }
        }

        return Vector3.zero;
    }

    private bool HasClearPath(Vector3 direction, float speed)
    {
        Vector3 scale = sphere.transform.lossyScale;
        float radius = sphere.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
        Vector3 center = sphere.transform.TransformPoint(sphere.center);
        float castDistance = Mathf.Max(radius, speed * Time.fixedDeltaTime);
        // Leave a small margin so the horizontal sweep clears the supporting floor.
        return !Physics.SphereCast(center, radius * 0.95f, direction, out _, castDistance,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
    }

    private void SetHorizontalVelocity(Vector3 velocity)
    {
        velocity.y = body.linearVelocity.y;
        body.linearVelocity = velocity;
    }

    private void OnDisable()
    {
        GameSfx.StopLoop(rollingAudio);
        EndEscape();
        if (body != null && navigation == null)
            SetHorizontalVelocity(Vector3.zero);
        UpdateLegacyVisual(Vector3.zero);
    }
}
