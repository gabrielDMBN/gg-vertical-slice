using UnityEngine;

[CreateAssetMenu(menuName = "Mission/Mission")]
public sealed class Mission : ScriptableObject
{
    [SerializeField] private string missionName;
    [SerializeField] private Sprite image;
    [SerializeField, TextArea] private string description;
    [SerializeField, Min(0)] private int bestScore;
    [SerializeField] private string missionType;
    [SerializeField] private Sprite typeIcon;
    [SerializeField] private string sceneName;

    public string MissionName => missionName;
    public Sprite Image => image;
    public string Description => description;
    public int BestScore => bestScore;
    public string MissionType => missionType;
    public Sprite TypeIcon => typeIcon;
    public string SceneName => sceneName;
}
