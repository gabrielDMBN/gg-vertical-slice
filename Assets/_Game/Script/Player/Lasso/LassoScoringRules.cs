using UnityEngine;

[CreateAssetMenu(menuName = "Mission/Lasso Scoring Rules")]
public sealed class LassoScoringRules : ScriptableObject
{
    [SerializeField, Min(0)] private int pointsPerCapture = 100;
    [SerializeField, Min(0)] private int missPenalty = 15;
    [SerializeField, Min(0)] private int pointsPerRemainingSecond = 5;

    public int PointsPerCapture => pointsPerCapture;
    public int MissPenalty => missPenalty;
    public int TimeBonus(float remaining) => Mathf.FloorToInt(Mathf.Max(0f, remaining)) * pointsPerRemainingSecond;
}
