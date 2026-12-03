using UnityEngine;

[CreateAssetMenu(menuName = "Dialogue/Speaker")]
public sealed class DialogueSpeaker : ScriptableObject
{
    [SerializeField] private string displayName;
    [SerializeField] private Sprite portrait;

    public string DisplayName => displayName;
    public Sprite Portrait => portrait;
}
