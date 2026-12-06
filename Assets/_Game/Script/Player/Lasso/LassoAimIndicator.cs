using UnityEngine;
using UnityEngine.Rendering;

[RequireComponent(typeof(LineRenderer))]
public sealed class LassoAimIndicator : MonoBehaviour
{
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

    [SerializeField] private Material material;
    [SerializeField, Min(0.01f)] private float width = 0.045f;
    [SerializeField, Range(16, 128)] private int segments = 64;
    [SerializeField, Min(0f)] private float groundClearance = 0.045f;
    [SerializeField] private bool smoothMovement = true;
    [SerializeField, Min(1f)] private float movementLerpSpeed = 35f;

    private LineRenderer line;
    private Vector3[] points;
    private Material runtimeMaterial;
    private Vector3 renderedCenter;
    private Outline outline;
    private bool usesEmission;
    private float emissionIntensity;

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

        runtimeMaterial = new Material(material);
        line.sharedMaterial = runtimeMaterial;
        line.loop = true;
        line.useWorldSpace = true;
        line.alignment = LineAlignment.View;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.widthCurve = AnimationCurve.Constant(0f, 1f, 1f);
        TryGetComponent(out outline);
        usesEmission = runtimeMaterial.HasProperty(EmissionColor) && runtimeMaterial.IsKeywordEnabled("_EMISSION");
        if (usesEmission)
        {
            float intensity = runtimeMaterial.GetColor(EmissionColor).maxColorComponent;
            emissionIntensity = intensity > 0f ? intensity : 1f;
        }
    }

    public void Show(Vector3 center, Vector3 normal, float radius, float charge)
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

        Color color = LassoCanvasVisual.ColorForCharge(charge);
        if (usesEmission)
        {
            runtimeMaterial.SetColor(EmissionColor, new Color(
                color.r * emissionIntensity, color.g * emissionIntensity, color.b * emissionIntensity, color.a));
        }
        else
            runtimeMaterial.SetColor(BaseColor, color);

        if (outline != null)
        {
            color.a = outline.OutlineColor.a;
            if (outline.OutlineColor != color)
                outline.OutlineColor = color;
        }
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

    private void OnDestroy()
    {
        if (runtimeMaterial != null)
            Destroy(runtimeMaterial);
    }
}
