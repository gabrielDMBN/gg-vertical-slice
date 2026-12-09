using UnityEngine;

[DisallowMultipleComponent]
public sealed class MovementDustEmitter : MonoBehaviour
{
    private const float MinMovement = 0.0001f;
    private const float TeleportDistance = 5f;
    private const int MaxPuffsPerFrame = 4;

    [SerializeField] private ParticleSystem dustPrefab;
    [SerializeField] private bool playSandFootsteps;
    [SerializeField, Min(0.01f), Tooltip("Horizontal distance in world units between puffs.")]
    private float distanceBetweenPuffs = 0.9f;
    [SerializeField, Min(0.01f), Tooltip("Seconds before a spawned puff is removed.")]
    private float puffLifetime = 2f;

    private Vector3 previousPosition;
    private float distanceSincePuff;

    private void OnEnable()
    {
        previousPosition = transform.position;
        distanceSincePuff = 0f;
    }

    private void LateUpdate()
    {
        Vector3 start = previousPosition;
        Vector3 end = transform.position;
        previousPosition = end;
        if (GameMenuController.BlocksGameplay)
            return;

        Vector3 movement = end - start;
        movement.y = 0f;
        float distance = movement.magnitude;
        if (distance >= TeleportDistance)
        {
            distanceSincePuff = 0f;
            return;
        }

        if (distance < MinMovement || dustPrefab == null)
            return;

        float spacing = Mathf.Max(0.01f, distanceBetweenPuffs);
        float distanceToNext = spacing - distanceSincePuff % spacing;
        for (int count = 0; count < MaxPuffsPerFrame && distanceToNext <= distance; count++)
        {
            Vector3 position = Vector3.Lerp(start, end, distanceToNext / distance);
            ParticleSystem puff = Instantiate(dustPrefab, position, transform.rotation);
            puff.Play(withChildren: true);
            if (playSandFootsteps)
                GameSfx.Play(Sfx.SandFootstep);
            Destroy(puff.gameObject, puffLifetime);
            distanceToNext += spacing;
        }

        distanceSincePuff = (distanceSincePuff + distance) % spacing;
    }
}
