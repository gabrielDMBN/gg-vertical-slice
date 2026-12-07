using UnityEngine;

[CreateAssetMenu(menuName = "Guava Town/World Flow Settings")]
public sealed class WorldFlowSettings : ScriptableObject
{
    [Tooltip("Full scene path from the Build Profiles scene list.")]
    public string tutorialScene;
    [Tooltip("Full scene path from the Build Profiles scene list.")]
    public string cityScene;
}
