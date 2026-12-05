public sealed class HostageTarget : Target
{
    protected override void OnHit(TargetHitSource source, HitResolution hit)
    {
        RequestPopup(FPSTargetPopup.HostageHit, PopupAnchor);
        hit.RegisterHostageHit();
    }
}
