public sealed class HostageTarget : Target
{
    protected override void OnHit(TargetHitSource source, HitResolution hit)
    {
        hit.RegisterHostageHit();
    }
}
