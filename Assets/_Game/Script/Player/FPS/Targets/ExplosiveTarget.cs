using UnityEngine;

public sealed class ExplosiveTarget : Target
{
    [SerializeField, Min(0)] private float radius = 3f;
    [SerializeField] private LayerMask targetMask = 1;
    [SerializeField, Min(0)] private float damageDelayMs = 80f;
    [SerializeField, Min(0)] private float shakeDegrees = 4f;
    [SerializeField, Min(0)] private float shakeDuration = 0.35f;
    [SerializeField, Min(0)] private float shakeRange = 25f;
    [SerializeField] private GameObject explosionEffect;
    [SerializeField, Min(0.1f)] private float effectLifetime = 5f;

    protected override void OnHit(TargetHitSource source, HitResolution hit, Vector3? impactPoint)
    {
        GameSfx.Play(Sfx.Explosion);
        RequestPopup(FPSTargetPopup.Explosion, PopupAnchor);
        FPSCameraShake.EmitExplosion(transform.position, shakeDegrees, shakeDuration, shakeRange);
        Physics.SyncTransforms();
        PlayExplosionEffect();
        Collider[] overlaps = Physics.OverlapSphere(transform.position, radius,
            targetMask & Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float delaySeconds = damageDelayMs / 1000f;
        foreach (Collider overlap in overlaps)
            hit.Enqueue(overlap.GetComponentInParent<Target>(), TargetHitSource.Explosion, delaySeconds);
    }

    private void PlayExplosionEffect()
    {
        if (explosionEffect == null)
            return;

        Collider barrelCollider = GetComponentInChildren<Collider>();
        Vector3 center = barrelCollider != null ? barrelCollider.bounds.center : transform.position;
        GameObject effect = Instantiate(explosionEffect, center, explosionEffect.transform.rotation);
        foreach (ParticleSystem particles in effect.GetComponentsInChildren<ParticleSystem>())
        {
            var main = particles.main;
            main.loop = false;
        }
        Destroy(effect, effectLifetime);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, radius);
    }
}
