using UnityEngine;

public class NpcDialogue : MonoBehaviour
{
    [SerializeField] private NpcProximity proximity;
    [SerializeField] private GameObject talkIndicator;

    private NpcFleeMovement movement;

    public bool CanInteract => isActiveAndEnabled && (movement == null || !movement.IsFleeing);

    private void Awake()
    {
        movement = GetComponent<NpcFleeMovement>();
    }

    private void LateUpdate()
    {
        bool available = CanInteract && proximity != null
            && proximity.FindClosestPlayer(transform.position) != null;
        SetIndicatorVisible(available);
    }

    private void OnDisable() => SetIndicatorVisible(false);

    private void SetIndicatorVisible(bool visible)
    {
        if (talkIndicator != null && talkIndicator.activeSelf != visible)
            talkIndicator.SetActive(visible);
    }

    public void Interact()
    {
        if (!CanInteract)
            return;

        Debug.Log($"Interação com {gameObject.name}.", this);
    }
}
