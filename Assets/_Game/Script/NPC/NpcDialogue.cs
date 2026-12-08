using UnityEngine;

public class NpcDialogue : MonoBehaviour
{
    [SerializeField] private GameObject talkIndicator;
    [SerializeField] private DialogueManager dialogueManager;
    [SerializeField] private DialogueStep[] dialogue = System.Array.Empty<DialogueStep>();

    private NpcFleeMovement movement;
    private TutorialSequence tutorial;

    public bool IsSpeaking => isActiveAndEnabled && dialogueManager != null && dialogueManager.ActiveNpc == this;

    public bool CanInteract => isActiveAndEnabled && (movement == null || !movement.IsFleeing)
        && (tutorial == null || tutorial.CanTalk)
        && (dialogueManager == null || !dialogueManager.IsPlaying);

    internal void SetTutorial(TutorialSequence sequence) => tutorial = sequence;

    private void Awake()
    {
        movement = GetComponent<NpcFleeMovement>();
    }

    private void OnDisable() => SetIndicatorVisible(false);

    public void SetIndicatorVisible(bool visible)
    {
        if (talkIndicator != null && talkIndicator.activeSelf != visible)
            talkIndicator.SetActive(visible);
    }

    public void Interact(PlayerMovement player)
    {
        if (!CanInteract)
            return;

        if (tutorial != null)
            tutorial.Talk(player);
        else if (dialogueManager != null)
            dialogueManager.TryPlay(dialogue, player, this);
        else
            Debug.Log($"Interação com {gameObject.name}.", this);
    }
}
