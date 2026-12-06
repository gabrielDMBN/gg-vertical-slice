using TMPro;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class PointsPopupAnimation : MonoBehaviour
{
    private const float ImpactEnd = 0.07f;
    private const float ShakeDuration = 0.28f;
    private const float ShakeDistanceInLines = 0.65f;
    private const float ShakeTiltDegrees = 24f;
    private const float ReboundBottom = 0.12f;
    private const float ReboundEnd = 0.18f;
    private const float ExitDuration = 0.26f;
    private const float RiseAtExit = 0.60f;

    private static readonly Vector3 ImpactStartScale = new(0.75f, 0.85f, 1f);
    private static readonly Vector3 ImpactPeakScale = new(1.22f, 1.12f, 1f);
    private static readonly Vector3 ReboundScale = new(0.97f, 1.04f, 1f);

    [SerializeField] private TMP_Text label;
    [SerializeField, Range(0f, 3f)] private float impactIntensity = 1f;
    [SerializeField, Range(-20f, 20f)] private float tiltDegrees = 5f;
    [SerializeField, Min(0f), Tooltip("Total rise in text line heights.")] private float riseDistance = 1f;
    [SerializeField, Min(0f), Tooltip("Seconds at full size after the rebound.")] private float readTime = 0.28f;

    private Vector3 originalPosition;
    private Vector3 originalScale;
    private Quaternion originalRotation;
    private float originalAlpha;
    private float localRise;
    private float localShakeDistance;
    private float impactDirection;

    private float ExitStart => ReboundEnd + readTime;
    internal float Duration => ExitStart + ExitDuration;

    internal void Begin(string message, Color? color)
    {
        if (message != null)
            label.text = message;
        if (color.HasValue)
            label.color = color.Value;

        originalPosition = transform.localPosition;
        originalScale = transform.localScale;
        originalRotation = transform.localRotation;
        originalAlpha = label.alpha;

        label.ForceMeshUpdate();
        TMP_TextInfo textInfo = label.textInfo;
        float lineHeight = textInfo.lineCount > 0 ? textInfo.lineInfo[0].lineHeight : 0f;
        float localLineHeight = lineHeight * Mathf.Abs(originalScale.y);
        localRise = localLineHeight * riseDistance;
        localShakeDistance = localLineHeight * ShakeDistanceInLines;
        impactDirection = Random.value < 0.5f ? -1f : 1f;
        Sample(0f);
    }

    internal void Sample(float elapsed)
    {
        Vector3 scale = Vector3.one;
        float tilt = 0f;
        float exit = Mathf.InverseLerp(ExitStart, Duration, elapsed);

        if (elapsed < ImpactEnd)
        {
            float remaining = 1f - elapsed / ImpactEnd;
            float progress = 1f - remaining * remaining * remaining;
            scale = Vector3.Lerp(ImpactStartScale, ImpactPeakScale, progress);
            tilt = Mathf.Lerp(tiltDegrees, -0.4f * tiltDegrees, progress);
        }
        else if (elapsed < ReboundBottom)
        {
            float progress = Mathf.InverseLerp(ImpactEnd, ReboundBottom, elapsed);
            scale = Vector3.Lerp(ImpactPeakScale, ReboundScale, Mathf.SmoothStep(0f, 1f, progress));
            tilt = Mathf.SmoothStep(-0.4f * tiltDegrees, 0f, progress);
        }
        else if (elapsed < ReboundEnd)
        {
            float progress = Mathf.InverseLerp(ReboundBottom, ReboundEnd, elapsed);
            scale = Vector3.Lerp(ReboundScale, Vector3.one, Mathf.SmoothStep(0f, 1f, progress));
        }

        scale = Vector3.LerpUnclamped(Vector3.one, scale, impactIntensity);
        float fade = exit * exit;
        float rise = elapsed < ExitStart
            ? RiseAtExit * Mathf.InverseLerp(0f, ExitStart, elapsed)
            : Mathf.Lerp(RiseAtExit, 1f, exit);

        float shakeProgress = Mathf.InverseLerp(0f, ShakeDuration, elapsed);
        float shakePhase = shakeProgress * 2f * Mathf.PI;
        float shakeStrength = (1f - shakeProgress) * impactIntensity;
        float lateralShake = localShakeDistance * Mathf.Sin(shakePhase) * shakeStrength;
        float rollShake = ShakeTiltDegrees * Mathf.Cos(shakePhase) * shakeStrength;
        transform.localPosition = originalPosition + Vector3.up * (localRise * rise)
            + Vector3.right * (impactDirection * lateralShake);
        float impactTilt = impactDirection * (tilt + rollShake);
        transform.localRotation = originalRotation * Quaternion.AngleAxis(impactTilt, Vector3.forward);
        transform.localScale = Vector3.Scale(originalScale, scale) * Mathf.Lerp(1f, 0.94f, fade);
        label.alpha = originalAlpha * (1f - fade);
    }
}
