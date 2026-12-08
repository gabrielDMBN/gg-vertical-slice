using UnityEngine;

[CreateAssetMenu(menuName = "Guava Town/World Flow Settings")]
public sealed class WorldFlowSettings : ScriptableObject
{
    [Tooltip("Full scene path from the Build Profiles scene list.")]
    public string mainMenuScene;
    [Tooltip("Full scene path from the Build Profiles scene list.")]
    public string tutorialScene;
    [Tooltip("Full scene path from the Build Profiles scene list.")]
    public string cityScene;
    [Tooltip("Mission assets whose records are cleared when resetting the save.")]
    public Mission[] missionsWithRecords = System.Array.Empty<Mission>();
}
