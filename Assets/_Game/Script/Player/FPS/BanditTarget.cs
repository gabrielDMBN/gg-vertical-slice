using UnityEngine;

public sealed class BanditTarget : Target
{
    [SerializeField] private PlayerFPSController player;
    [SerializeField, Min(0)] private int maxPoints = 100;
    [SerializeField, Min(0)] private int minPoints = 10;

    protected override void OnHit(TargetHitSource source, HitResolution hit)
    {
        int points = source == TargetHitSource.Explosion
            ? maxPoints
            : Mathf.RoundToInt(Mathf.Lerp(maxPoints, Mathf.Min(minPoints, maxPoints), ElapsedFraction));
        hit.Result.BanditPoints += points;
        hit.Result.BanditsHit++;
    }

    protected override void OnExpired()
    {
        if (player != null)
            player.LoseLife();
    }
}
