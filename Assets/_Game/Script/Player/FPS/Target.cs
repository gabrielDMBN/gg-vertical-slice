using System.Collections.Generic;
using UnityEngine;

public enum TargetHitSource { Shot, Explosion }
public enum TargetMovementMode { PingPong, StopAtEnd }
public enum FPSTargetPopup { Explosion, HostageHit, BanditEscaped }

public readonly struct BanditHitFeedback
{
    public int Points { get; }
    public Vector3 Position { get; }

    public BanditHitFeedback(int points, Vector3 position)
    {
        Points = points;
        Position = position;
    }
}

public readonly struct TargetHitResult
{
    private readonly BanditHitFeedback[] banditHits;
    public int BanditsHit { get; }
    public int BanditPoints { get; }
    public bool HostageHit { get; }
    public IReadOnlyList<BanditHitFeedback> BanditHits => banditHits ?? System.Array.Empty<BanditHitFeedback>();

    public TargetHitResult(int banditsHit, int banditPoints, bool hostageHit, BanditHitFeedback[] banditHits = null)
    {
        BanditsHit = banditsHit;
        BanditPoints = banditPoints;
        HostageHit = hostageHit;
        this.banditHits = banditHits;
    }
}

[DisallowMultipleComponent]
[RequireComponent(typeof(TargetVisuals))]
public abstract class Target : MonoBehaviour
{
    [Tooltip("Seconds on screen. Zero keeps the target active until hit.")]
    [SerializeField, Min(0)] private float lifetime = 30f;
    [SerializeField, Min(0)] private float moveSpeed = 1.2f;

    private TargetVisuals visuals;
    private float appearedAt;
    private bool resolved;
    private bool despawnStarted;
    private Vector3 despawnPopupOffset;
    private Vector3 routeStart;
    private Vector3 routeEnd;
    private float routeLength;
    private TargetMovementMode movementMode;

    public float MoveSpeed => moveSpeed;
    public event System.Action Removed;
    public event System.Action<FPSTargetPopup, Vector3> PopupRequested;
    public bool CanReceiveHit => !resolved && isActiveAndEnabled && !HasTimedOut;
    protected Vector3 PopupAnchor => visuals.PopupAnchor;

    private void Awake() => visuals = GetComponent<TargetVisuals>();
    private void OnEnable()
    {
        if (resolved)
            return;

        appearedAt = Time.time;
        despawnStarted = false;
    }

    private void Update()
    {
        if (resolved || GameMenuController.BlocksGameplay)
            return;

        if (HasTimedOut)
        {
            Expire();
            return;
        }

        if (!despawnStarted && lifetime > 0f)
        {
            float despawnDuration = visuals.DespawnDuration;
            if (despawnDuration > 0f && Time.time >= appearedAt + lifetime - despawnDuration)
            {
                despawnPopupOffset = transform.InverseTransformPoint(PopupAnchor);
                despawnStarted = true;
                visuals.PlayDespawn();
            }
        }

        if (routeLength > 0f && moveSpeed > 0f)
        {
            float distance = (Time.time - appearedAt) * moveSpeed;
            float traveled = movementMode == TargetMovementMode.PingPong
                ? Mathf.PingPong(distance, routeLength)
                : Mathf.Min(distance, routeLength);
            transform.position = Vector3.Lerp(routeStart, routeEnd, traveled / routeLength);
        }
    }

    public void ConfigureSpawn(Vector3 start, Vector3 end, TargetMovementMode mode, float speed, float duration)
    {
        routeStart = start;
        routeEnd = end;
        routeLength = Vector3.Distance(start, end);
        movementMode = mode;
        moveSpeed = Mathf.Max(0f, speed);
        lifetime = Mathf.Max(0f, duration);
        appearedAt = Time.time;
    }

    private bool HasTimedOut => lifetime > 0f && Time.time - appearedAt >= lifetime;

    protected float ElapsedFractionAfter(float delay)
    {
        float decayDuration = lifetime - delay;
        return lifetime > 0f && decayDuration > 0f
            ? Mathf.Clamp01((Time.time - appearedAt - delay) / decayDuration)
            : 0f;
    }

    public async Awaitable<TargetHitResult> HitAsync(TargetHitSource source)
    {
        if (resolved || !isActiveAndEnabled)
            return default;

        var hit = new HitResolution();
        hit.Enqueue(this, source);
        return await hit.ResolveAsync();
    }

    public void Expire()
    {
        if (resolved || !isActiveAndEnabled)
            return;

        resolved = true;
        bool timedOut = HasTimedOut;
        Vector3 popupPosition = despawnStarted ? transform.TransformPoint(despawnPopupOffset) : PopupAnchor;
        OnExpired();
        Remove();
        if (timedOut)
            OnTimedOutRemoved(popupPosition);
    }

    protected virtual void OnExpired() { }
    protected virtual void OnTimedOutRemoved(Vector3 position) { }
    protected abstract void OnHit(TargetHitSource source, HitResolution hit, Vector3? impactPoint);

    protected void RequestPopup(FPSTargetPopup type, Vector3 position) => PopupRequested?.Invoke(type, position);

    private void ResolveHit(TargetHitSource source, HitResolution hit, Vector3? impactPoint)
    {
        if (resolved || !isActiveAndEnabled)
            return;
        if (HasTimedOut)
        {
            Expire();
            return;
        }

        resolved = true;
        OnHit(source, hit, impactPoint);
        visuals.PlayHit();
        Remove();
    }

    private void Remove()
    {
        gameObject.SetActive(false);
        Destroy(gameObject);
        Removed?.Invoke();
    }

    public sealed class HitResolution
    {
        private readonly SortedDictionary<double, Queue<(Target target, TargetHitSource source, Vector3? impactPoint)>> pending = new();
        private readonly List<BanditHitFeedback> banditHits = new();
        private int banditPoints;
        private bool hostageHit;
        public event System.Action HostageHit;

        public void RegisterBanditHit(int points, Vector3 position)
        {
            banditHits.Add(new BanditHitFeedback(points, position));
            banditPoints += points;
        }

        public void RegisterHostageHit()
        {
            if (hostageHit)
                return;

            hostageHit = true;
            HostageHit?.Invoke();
        }

        public void Enqueue(Target target, TargetHitSource source, float delaySeconds = 0f, Vector3? impactPoint = null)
        {
            if (target == null || !target.CanReceiveHit)
                return;

            double dueAt = Time.timeAsDouble + delaySeconds;
            if (!pending.TryGetValue(dueAt, out var batch))
            {
                batch = new Queue<(Target target, TargetHitSource source, Vector3? impactPoint)>();
                pending.Add(dueAt, batch);
            }

            batch.Enqueue((target, source, impactPoint));
        }

        public async Awaitable<TargetHitResult> ResolveAsync()
        {
            while (pending.Count > 0)
            {
                double dueAt;
                Queue<(Target target, TargetHitSource source, Vector3? impactPoint)> batch;
                using (var entries = pending.GetEnumerator())
                {
                    entries.MoveNext();
                    (dueAt, batch) = (entries.Current.Key, entries.Current.Value);
                }

                if (dueAt > Time.timeAsDouble)
                {
                    await Awaitable.WaitForSecondsAsync((float)(dueAt - Time.timeAsDouble));
                    continue;
                }

                pending.Remove(dueAt);
                while (batch.TryDequeue(out var hit))
                {
                    if (hit.target != null)
                        hit.target.ResolveHit(hit.source, this, hit.impactPoint);
                }
            }

            return new TargetHitResult(banditHits.Count, banditPoints, hostageHit, banditHits.ToArray());
        }
    }
}
