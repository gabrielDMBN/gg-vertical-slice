using UnityEngine;

[CreateAssetMenu(menuName = "Mission/Mission")]
public sealed class Mission : ScriptableObject
{
    private enum DifficultyLevel
    {
        [InspectorName("1")] Level1 = 1,
        [InspectorName("2")] Level2 = 2,
        [InspectorName("3")] Level3 = 3
    }

    [SerializeField] private string missionName;
    [SerializeField] private Sprite image;
    [SerializeField, TextArea] private string description;
    [SerializeField] private DifficultyLevel difficulty = DifficultyLevel.Level1;
    [SerializeField, Min(0)] private int bestScore;
    [SerializeField] private string recordId;
    [SerializeField] private string missionType;
    [SerializeField] private Sprite typeIcon;
    [SerializeField] private string sceneName;

    public string MissionName => missionName;
    public Sprite Image => image;
    public string Description => description;
    public int Difficulty => Mathf.Clamp((int)difficulty, 1, 3);
    public int BestScore => Mathf.Max(bestScore, PlayerPrefs.GetInt(RecordKey, 0));
    public bool HasRecord => PlayerPrefs.HasKey(RecordKey);
    private string RecordKey => $"Mission.BestScore.{(string.IsNullOrWhiteSpace(recordId) ? $"{sceneName}/{name}" : recordId)}";

    internal void ClearRecord() => PlayerPrefs.DeleteKey(RecordKey);

    public void RecordScore(int score)
    {
        int best = BestScore;
        if (HasRecord && score <= best)
            return;

        PlayerPrefs.SetInt(RecordKey, Mathf.Max(score, best));
        PlayerPrefs.Save();
    }
    public string MissionType => missionType;
    public Sprite TypeIcon => typeIcon;
    public string SceneName => sceneName;
}
