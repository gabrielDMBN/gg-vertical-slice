using UnityEngine;

public sealed class HorseTarget : MonoBehaviour
{
    [SerializeField] private GameObject catchIndicator;
    [SerializeField] private GameObject fearIndicator;
    [SerializeField] private HorseWanderMovement running;

    public void SetMood(bool happy, bool showIndicator, BoxCollider arena)
    {
        if (catchIndicator != null)
            catchIndicator.SetActive(happy && showIndicator);
        if (fearIndicator != null)
            fearIndicator.SetActive(!happy && showIndicator);
        if (running != null)
            running.SetRunning(happy ? arena : null);
    }

    public void LogCapture() => Debug.Log($"Laço capturou: {name}", this);
}
