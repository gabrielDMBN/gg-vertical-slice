using UnityEngine;

[CreateAssetMenu(menuName = "Mission/FPS Scoring Rules")]
public sealed class FPSScoringRules : ScriptableObject
{
    [SerializeField, Min(0)] private int maxBanditPoints = 100;
    [SerializeField, Min(0)] private int minBanditPoints = 10;
    [SerializeField, Min(1)] private float multiHitMultiplier = 1.5f;
    [SerializeField, Min(0)] private float scoreMultiplier = 1f;
    [SerializeField, Min(0)] private int pointsPerRemainingRound = 10;

    public int BanditPoints(TargetHitSource source, float elapsed)
    {
        return source == TargetHitSource.Explosion ? maxBanditPoints
            : Mathf.RoundToInt(Mathf.Lerp(maxBanditPoints, Mathf.Min(minBanditPoints, maxBanditPoints), elapsed));
    }

    public int ShotPoints(TargetHitResult result)
    {
        float multiplier = result.BanditsHit >= 2 ? multiHitMultiplier : 1f;
        return Mathf.RoundToInt(result.BanditPoints * multiplier * scoreMultiplier);
    }

    public int AmmoBonus(int ammo) => Mathf.RoundToInt(ammo * pointsPerRemainingRound * scoreMultiplier);
}
