using UnityEngine;
using UnityEngine.Rendering;

[RequireComponent(typeof(LineRenderer))]
public sealed class LassoAimIndicator : MonoBehaviour
{
    [SerializeField] private Material material;
    [SerializeField] private Color color = new(0.04f, 0.36f, 0.30f);
    [SerializeField, Min(0.01f)] private float width = 0.045f;
    [SerializeField, Range(16, 128)] private int segments = 64;
    [SerializeField, Min(0f)] private float groundClearance = 0.045f;
    [SerializeField] private bool smoothMovement = true;
    [SerializeField, Min(1f)] private float movementLerpSpeed = 35f;

    private LineRenderer line;
    private Vector3[] points;
    private MaterialPropertyBlock properties;
    private Vector3 renderedCenter;

    private void Awake()
    {
        line = GetComponent<LineRenderer>();
        line.enabled = false;
        if (material == null)
        {
            Debug.LogError("LassoAimIndicator requires a material.", this);
            enabled = false;
            return;
        }

        line.sharedMaterial = material;
        line.loop = true;
        line.useWorldSpace = true;
        line.alignment = LineAlignment.View;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.widthCurve = AnimationCurve.Constant(0f, 1f, 1f);
        properties = new MaterialPropertyBlock();
    }

    public void Show(Vector3 center, Vector3 normal, float radius)
    {
        if (smoothMovement && line.enabled)
        {
            float blend = 1f - Mathf.Exp(-movementLerpSpeed * Time.deltaTime);
            renderedCenter = Vector3.Lerp(renderedCenter, center, blend);
        }
        else
            renderedCenter = center;

        if (points == null || points.Length != segments)
        {
            points = new Vector3[segments];
            line.positionCount = segments;
        }

        Vector3 offset = normal * groundClearance;
        for (int i = 0; i < points.Length; i++)
        {
            float angle = 2f * Mathf.PI * i / points.Length;
            Vector3 radial = new(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
            if (normal.y > 0.001f)
                radial.y = -Vector3.Dot(radial, normal) / normal.y;
            points[i] = renderedCenter + radial + offset;
        }

        properties.SetColor("_BaseColor", color);
        line.SetPropertyBlock(properties);
        line.widthMultiplier = width;
        line.SetPositions(points);
        line.enabled = radius > 0f;
    }

    public void Hide()
    {
        if (line != null)
            line.enabled = false;
    }

    private void OnDisable() => Hide();
}
