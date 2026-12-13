using UnityEngine;

public sealed class HorseTarget : MonoBehaviour
{
    private static readonly int DespawnTrigger = Animator.StringToHash("despawn");
    private static readonly int DespawnState = Animator.StringToHash("Base Layer.despawn");

    [SerializeField] private GameObject catchIndicator;
    [SerializeField] private GameObject fearIndicator;
    [SerializeField] private HorseWanderMovement running;

    private bool despawning;

    public void SetMood(bool happy, bool showIndicator, BoxCollider arena)
    {
        if (catchIndicator != null)
        {
            bool ready = happy && showIndicator;
            bool becameReady = ready && !catchIndicator.activeInHierarchy;
            catchIndicator.SetActive(ready);
            if (becameReady && catchIndicator.activeInHierarchy)
                GameSfx.Play(Sfx.HorseReady);
        }
        if (fearIndicator != null)
            fearIndicator.SetActive(!happy && showIndicator);
        if (running != null)
            running.SetRunning(happy ? arena : null);
    }

    public void PlayDespawn()
    {
        if (despawning)
            return;

        despawning = true;
        foreach (Collider horseCollider in GetComponentsInChildren<Collider>())
            horseCollider.enabled = false;

        if (TryGetComponent(out Animator animator) && animator.isActiveAndEnabled
            && animator.runtimeAnimatorController != null && animator.HasState(0, DespawnState))
            animator.SetTrigger(DespawnTrigger);
        else
            FinishDespawn();
    }

    // Animation event at the end of the horse despawn clip.
    public void FinishDespawn()
    {
        if (despawning)
            gameObject.SetActive(false);
    }

    public void LogCapture() => Debug.Log($"Laço capturou: {name}", this);
}
