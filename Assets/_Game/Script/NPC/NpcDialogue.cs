using UnityEngine;

public class NpcDialogue : MonoBehaviour
{
    [SerializeField] private NpcProximity proximity;
    [SerializeField] private GameObject talkIndicator;
    [SerializeField] private DialogueManager dialogueManager;
    [SerializeField] private DialogueStep[] dialogue = System.Array.Empty<DialogueStep>();

    private NpcFleeMovement movement;

    public bool CanInteract => isActiveAndEnabled && (movement == null || !movement.IsFleeing)
        && (dialogueManager == null || !dialogueManager.IsPlaying);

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

    public void Interact(PlayerMovement player)
    {
        if (!CanInteract)
            return;

        if (dialogueManager != null)
            dialogueManager.TryPlay(dialogue, player);
        else
            Debug.Log($"Interação com {gameObject.name}.", this);
    }
}
