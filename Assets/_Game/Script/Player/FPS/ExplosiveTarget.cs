using UnityEngine;

public sealed class ExplosiveTarget : Target
{
    [SerializeField, Min(0)] private float radius = 3f;
    [SerializeField] private LayerMask targetMask = 1;
    [SerializeField, Min(0)] private float damageDelayMs = 80f;
    [SerializeField, Min(0)] private float shakeDegrees = 4f;
    [SerializeField, Min(0)] private float shakeDuration = 0.35f;
    [SerializeField, Min(0)] private float shakeRange = 25f;

    protected override void OnHit(TargetHitSource source, HitResolution hit)
    {
        FPSCameraShake.EmitExplosion(transform.position, shakeDegrees, shakeDuration, shakeRange);
        Physics.SyncTransforms();
        Collider[] overlaps = Physics.OverlapSphere(transform.position, radius,
            targetMask & Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float delaySeconds = damageDelayMs / 1000f;
        foreach (Collider overlap in overlaps)
            hit.Enqueue(overlap.GetComponentInParent<Target>(), TargetHitSource.Explosion, delaySeconds);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, radius);
    }
}
