using UnityEngine;
using UnityEngine.Serialization;

[RequireComponent(typeof(Rigidbody), typeof(SphereCollider))]
public class NpcFleeMovement : MonoBehaviour
{
    private static readonly int IsRolling = Animator.StringToHash("IsRolling");
    private const float PursuitGraceTime = 0.2f;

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

    internal event System.Action FleeStarted;

    public bool IsFleeing => fleeing;
    internal bool IsAtGuidePoint => guidePoint != null && !fleeing &&
        Horizontal(guidePoint.position - body.position).sqrMagnitude <= 0.01f;

    internal void SetGuidePoint(Transform point, PlayerMovement player)
    {
        guidePoint = point;
        guidePlayer = player;
    }

    internal void PlaceGuideAt(Transform point)
    {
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
        Vector3 position = body.position;
        if (GameMenuController.BlocksGameplay)
        {
            previousPosition = position;
            SetHorizontalVelocity(Vector3.zero);
            UpdateLegacyVisual(Vector3.zero);
            GameSfx.StopLoop(rollingAudio);
            return;
        }

        bool moved = Horizontal(position - previousPosition).sqrMagnitude > 0.000001f;
        if (moved)
            GameSfx.StartLoop(ref rollingAudio, this, Sfx.NpcRolling);
        else
            GameSfx.StopLoop(rollingAudio);

        if (fleeing)
        {
            distanceTravelled += Horizontal(position - previousPosition).magnitude;
            UpdatePursuit(position);
            if (distanceTravelled >= escapeTravelDistance && pursuitTimeLeft <= 0f)
                fleeing = false;
        }

        if (!fleeing && canFlee)
            TryStartEscape(position);

        previousPosition = position;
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

        fleeing = true;
        returningToGuidePoint = guidePoint != null;
        pursuer = player;
        distanceTravelled = 0f;
        pursuitTimeLeft = 0f;
        escapeHeading = away.sqrMagnitude > 0.0001f ? away.normalized : Vector3.forward;
        UpdatePursuit(position);
        GameSfx.Play(Sfx.NpcFlee);
        FleeStarted?.Invoke();
    }

    private void UpdatePursuit(Vector3 position)
    {
        if (pursuer == null || !pursuer.isActiveAndEnabled || !pursuer.Body.enabled)
        {
            pursuitTimeLeft = 0f;
            return;
        }

        Vector3 away = Horizontal(position - pursuer.transform.position);
        if (away.sqrMagnitude > 0.0001f)
            escapeHeading = away.normalized;

        Vector3 playerVelocity = Horizontal(pursuer.Body.velocity);
        float playerSpeed = playerVelocity.magnitude;
        bool movingTowardNpc = playerSpeed > 0.2f
            && Vector3.Dot(playerVelocity, escapeHeading) > playerSpeed * 0.5f;
        pursuitTimeLeft = movingTowardNpc ? PursuitGraceTime : pursuitTimeLeft - Time.fixedDeltaTime;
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
        fleeing = false;
        pursuer = null;
        if (body != null)
            SetHorizontalVelocity(Vector3.zero);
        UpdateLegacyVisual(Vector3.zero);
    }
}
