using UnityEngine;

[CreateAssetMenu(menuName = "Mission/Mission")]
public sealed class Mission : ScriptableObject
{
    [SerializeField] private string missionName;
    [SerializeField] private Sprite image;
    [SerializeField, TextArea] private string description;
    [SerializeField] private string difficulty;
    [SerializeField, Min(0)] private int bestScore;
    [SerializeField] private string recordId;
    [SerializeField] private string missionType;
    [SerializeField] private Sprite typeIcon;
    [SerializeField] private string sceneName;

    public string MissionName => missionName;
    public Sprite Image => image;
    public string Description => description;
    public int BestScore => Mathf.Max(bestScore, PlayerPrefs.GetInt(RecordKey, 0));
    public bool HasRecord => PlayerPrefs.HasKey(RecordKey);
    private string RecordKey => $"Mission.BestScore.{(string.IsNullOrWhiteSpace(recordId) ? $"{sceneName}/{name}" : recordId)}";

    public void RecordScore(int score)
    {
        if (score <= BestScore)
            return;

        PlayerPrefs.SetInt(RecordKey, score);
        PlayerPrefs.Save();
    }
    public string MissionType => missionType;
    public Sprite TypeIcon => typeIcon;
    public string SceneName => sceneName;
}
