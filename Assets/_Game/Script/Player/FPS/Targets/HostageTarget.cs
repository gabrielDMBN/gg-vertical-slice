using UnityEngine;

public sealed class HostageTarget : Target
{
    protected override void OnHit(TargetHitSource source, HitResolution hit, Vector3? impactPoint)
    {
        RequestPopup(FPSTargetPopup.HostageHit, PopupAnchor);
        hit.RegisterHostageHit();
    }
}
