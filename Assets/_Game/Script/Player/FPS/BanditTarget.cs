using UnityEngine;

public sealed class BanditTarget : Target
{
    [SerializeField] private PlayerFPSController player;
    private FPSScoringRules scoringRules;

    public void ConfigureMission(PlayerFPSController owner, FPSScoringRules rules)
    {
        player = owner;
        scoringRules = rules;
    }

    protected override void OnHit(TargetHitSource source, HitResolution hit, Vector3? impactPoint)
    {
        int points = scoringRules != null
            ? scoringRules.BanditPoints(source, ElapsedFractionAfter(scoringRules.BanditScoreDecayDelay))
            : 0;
        hit.RegisterBanditHit(points, impactPoint ?? PopupAnchor);
    }

    protected override void OnExpired()
    {
        if (player != null)
            player.LoseLife();
    }

    protected override void OnTimedOutRemoved(Vector3 position) => RequestPopup(FPSTargetPopup.BanditEscaped, position);
}
