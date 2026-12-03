using UnityEngine;

public enum DialogueMode
{
    Normal,
    ActiveTutorial
}

[CreateAssetMenu(menuName = "Dialogue/Line")]
public sealed class DialogueLine : ScriptableObject
{
    [SerializeField, TextArea(3, 8)] private string text;
    [SerializeField] private DialogueSpeaker speaker;
    [SerializeField] private AudioClip audioClip;
    [SerializeField, Min(0.1f)] private float duration = 5f;
    [SerializeField] private DialogueMode mode;

    public string Text => text;
    public DialogueSpeaker Speaker => speaker;
    public AudioClip AudioClip => audioClip;
    public float Duration => Mathf.Max(0.1f, duration);
    public DialogueMode Mode => mode;
}
