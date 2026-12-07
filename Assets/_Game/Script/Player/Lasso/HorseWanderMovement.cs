using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public sealed class HorseWanderMovement : MonoBehaviour
{
    private static readonly float[] TurnAngles = { 0f, 35f, -35f, 70f, -70f, 110f, -110f, 180f };

    [SerializeField] private CapsuleCollider body;
    [SerializeField] private LayerMask obstacleMask;
    [SerializeField, Min(0.1f)] private float speed = 2.4f;
    [SerializeField, Min(0.1f)] private float lookAhead = 1.35f;
    [SerializeField, Min(0.1f)] private float directionInterval = 1.15f;
    [SerializeField, Min(0f)] private float obstacleClearance = 0.08f;

    private readonly RaycastHit[] hits = new RaycastHit[16];
    private readonly Collider[] overlaps = new Collider[16];
    private Rigidbody physicsBody;
    private BoxCollider arena;
    private Vector3 heading;
    private float turnIn;
    private float turnSide;

    public Vector3 Velocity { get; private set; }

    private void Awake() => physicsBody = GetComponent<Rigidbody>();

    public void SetRunning(BoxCollider bounds)
    {
        arena = bounds;
        Velocity = Vector3.zero;
        if (arena == null)
            return;

        heading = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
        turnIn = directionInterval;
        turnSide = Random.value < 0.5f ? -1f : 1f;
    }

    private void FixedUpdate()
    {
        Velocity = Vector3.zero;
        if (arena == null || body == null || GameMenuController.BlocksGameplay)
            return;

        Vector3 position = physicsBody.position;
        float step = speed * Time.fixedDeltaTime;
        turnIn -= Time.fixedDeltaTime;
        if (turnIn <= 0f)
        {
            heading = Quaternion.Euler(0f, Random.Range(-55f, 55f), 0f) * heading;
            turnIn = directionInterval;
        }

        Bounds bodyBounds = body.bounds;
        float bodyRadius = Mathf.Min(bodyBounds.extents.x, bodyBounds.extents.z);
        float radius = bodyRadius + obstacleClearance;
        Vector3 axis = Vector3.up * Mathf.Max(0f, bodyBounds.extents.y - bodyRadius);
        Vector3 start = bodyBounds.center - axis;
        Vector3 end = bodyBounds.center + axis;
        float probeDistance = Mathf.Max(step, lookAhead);
        foreach (float angle in TurnAngles)
        {
            Vector3 direction = Quaternion.Euler(0f, angle * turnSide, 0f) * heading;
            Vector3 travel = direction * step;
            if (!InsideArena(position + direction * probeDistance) ||
                !PathIsClear(start, end, radius, direction, probeDistance) ||
                !CanOccupy(start + travel, end + travel, bodyRadius))
                continue;

            heading = direction;
            Velocity = direction * speed;
            physicsBody.MovePosition(position + travel);
            return;
        }
    }

    private void OnDisable() => Velocity = Vector3.zero;

    private bool InsideArena(Vector3 position)
    {
        Vector3 offset = arena.transform.InverseTransformPoint(position) - arena.center;
        return Mathf.Abs(offset.x) <= arena.size.x * 0.5f && Mathf.Abs(offset.z) <= arena.size.z * 0.5f;
    }

    private bool PathIsClear(Vector3 start, Vector3 end, float radius, Vector3 direction, float distance)
    {
        int count = Physics.CapsuleCastNonAlloc(start, end, radius, direction, hits, distance, obstacleMask,
            QueryTriggerInteraction.Ignore);
        if (count == hits.Length)
            return false;

        for (int i = 0; i < count; i++)
            if (!hits[i].collider.transform.IsChildOf(transform))
                return false;
        return true;
    }

    private bool CanOccupy(Vector3 start, Vector3 end, float radius)
    {
        int count = Physics.OverlapCapsuleNonAlloc(start, end, radius, overlaps, obstacleMask,
            QueryTriggerInteraction.Ignore);
        if (count == overlaps.Length)
            return false;

        for (int i = 0; i < count; i++)
            if (!overlaps[i].transform.IsChildOf(transform))
                return false;
        return true;
    }
}
