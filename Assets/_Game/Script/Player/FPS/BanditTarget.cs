using UnityEngine;

public sealed class BanditTarget : Target
{
    [SerializeField] private PlayerFPSController player;
    private FPSScoringRules scoringRules;

    internal void ConfigureMission(PlayerFPSController owner, FPSScoringRules rules)
    {
        player = owner;
        scoringRules = rules;
    }

    protected override void OnHit(TargetHitSource source, HitResolution hit)
    {
        if (scoringRules != null)
            hit.Result.BanditPoints += scoringRules.BanditPoints(source, ElapsedFraction);
        hit.Result.BanditsHit++;
    }

    protected override void OnExpired()
    {
        if (player != null)
            player.LoseLife();
    }
}
