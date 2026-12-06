using UnityEngine;
using UnityEngine.Rendering;

[RequireComponent(typeof(LineRenderer))]
public sealed class LassoVisual : MonoBehaviour
{
    private const int TailSegments = 12;
    private const int LoopSegments = 64;
    private const float OpenDuration = 0.16f;
    private static readonly Vector3 LandedTailOffset = Vector3.down * 0.28f;

    [Header("Corda")]
    [SerializeField] private Material ropeMaterial;
    [SerializeField, Min(0.01f)] private float ropeWidth = 0.065f;
    [SerializeField] private Color ropeColor = new(0.28f, 0.13f, 0.06f);

    [Header("Giro")]
    [SerializeField] private float spinHeight = 1.17f;
    [SerializeField, Min(0.05f)] private float loopRadius = 0.58f;
    [SerializeField, Min(0.05f)] private float spinPeriod = 0.7f;

    private struct RopePose
    {
        public Vector3 Center;
        public Quaternion Rotation;
        public Vector2 Radii;
        public float Asymmetry;
    }

    private readonly Vector3[] points = new Vector3[TailSegments + LoopSegments + 1];
    private LineRenderer line;
    private Material materialInstance;
    private float elapsed;
    private float phase;
    private Quaternion facing;
    private Vector3 windupTail;
    private RopePose spinPose;

    public Vector3 FlightOrigin => spinPose.Center;
    public float GroundClearance => ropeWidth * 0.5f + 0.025f;

    private void Awake()
    {
        line = GetComponent<LineRenderer>();
        line.enabled = false;
        if (ropeMaterial == null)
        {
            Debug.LogError("LassoVisual requires a rope material.", this);
            enabled = false;
            return;
        }

        materialInstance = new Material(ropeMaterial);
        line.sharedMaterial = materialInstance;
        line.useWorldSpace = true;
        line.loop = false;
        line.alignment = LineAlignment.View;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.positionCount = points.Length;
        line.widthCurve = AnimationCurve.Constant(0f, 1f, 1f);
        line.startColor = Color.white;
        line.endColor = Color.white;
        line.numCornerVertices = 2;
        line.numCapVertices = 4;
    }

    public void BeginSpin(Vector3 direction)
    {
        elapsed = 0f;
        phase = 0f;
        facing = Quaternion.LookRotation(direction);
        RenderSpin(direction, 0f);
    }

    public void RenderSpin(Vector3 direction, float deltaTime)
    {
        UpdateHandFacing(direction, deltaTime);
        elapsed += deltaTime;
        phase = Mathf.Repeat(phase + deltaTime * 360f / spinPeriod, 360f);
        float radians = phase * Mathf.Deg2Rad;
        float radius = loopRadius * Mathf.Lerp(0.34f, 1f, Mathf.SmoothStep(0f, 1f, elapsed / OpenDuration));
        spinPose = new RopePose
        {
            Center = transform.parent.position + facing * new Vector3(transform.localPosition.x * 0.65f, spinHeight, 0.04f),
            Rotation = facing * Quaternion.Euler(0f, phase, 0f) *
                Quaternion.Euler(10f + 5f * Mathf.Sin(radians), 0f, 5f * Mathf.Cos(radians)),
            Radii = new Vector2(radius, radius * 0.78f),
            Asymmetry = 0.15f
        };
        windupTail = facing * new Vector3(0.22f, -0.22f, 0.04f);
        Draw(spinPose, GetHand(facing), windupTail);
    }

    public void RenderFlight(Vector3 center, Quaternion landingRotation, float landingRadius, float progress)
    {
        float shapeProgress = Mathf.SmoothStep(0f, 1f, progress);
        float stretch = Mathf.Sin(progress * Mathf.PI) * 0.3f;
        var pose = new RopePose
        {
            Center = center,
            Rotation = Quaternion.Slerp(spinPose.Rotation, landingRotation, shapeProgress),
            Radii = Vector2.Lerp(spinPose.Radii, Vector2.one * landingRadius,
                Mathf.SmoothStep(0f, 1f, progress * 6f)) +
                new Vector2(0f, landingRadius * stretch),
            Asymmetry = Mathf.Lerp(spinPose.Asymmetry, 0f, shapeProgress)
        };
        Draw(pose, GetHand(facing), Vector3.Lerp(windupTail, LandedTailOffset, progress));
    }

    public void RenderLanded(Vector3 center, Quaternion rotation, float radius, Vector3 direction, float deltaTime)
    {
        UpdateHandFacing(direction, deltaTime);
        RenderFlight(center, rotation, radius, 1f);
    }

    private Vector3 GetHand(Quaternion orientation) =>
        transform.parent.position + orientation * transform.localPosition;

    private void UpdateHandFacing(Vector3 direction, float deltaTime) =>
        facing = Quaternion.RotateTowards(facing, Quaternion.LookRotation(direction), 1080f * deltaTime);

    private void Draw(RopePose pose, Vector3 hand, Vector3 tailOffset)
    {
        Vector3 knot = LoopPoint(pose, 0f);
        for (int i = 0; i < TailSegments; i++)
        {
            float t = (float)i / TailSegments;
            points[i] = Vector3.Lerp(hand, knot, t) + tailOffset * (4f * t * (1f - t));
        }

        for (int i = 0; i < LoopSegments; i++)
            points[TailSegments + i] = LoopPoint(pose, (float)i / LoopSegments * 2f * Mathf.PI);
        points[points.Length - 1] = knot;

        line.widthMultiplier = ropeWidth;
        materialInstance.SetColor("_BaseColor", ropeColor);
        line.SetPositions(points);
        line.enabled = true;
    }

    private static Vector3 LoopPoint(RopePose pose, float angle)
    {
        float cosine = Mathf.Cos(angle);
        float narrowing = 1f - pose.Asymmetry * cosine;
        return pose.Center + pose.Rotation *
            new Vector3(pose.Radii.x * cosine, 0f, pose.Radii.y * narrowing * Mathf.Sin(angle));
    }

    public void Hide()
    {
        if (line != null)
            line.enabled = false;
    }

    private void OnDisable() => Hide();

    private void OnDestroy()
    {
        if (materialInstance != null)
            Destroy(materialInstance);
    }
}
