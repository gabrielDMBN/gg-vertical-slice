using UnityEngine;

[CreateAssetMenu(menuName = "Mission/Duel Scoring Rules")]
public sealed class DuelScoringRules : ScriptableObject
{
    [SerializeField, Min(0)] private int dodgePoints = 50;
    [SerializeField, Min(0)] private int maxReactionBonus = 50;
    [SerializeField, Min(0)] private int hitPenalty = 25;

    public int HitPenalty => hitPenalty;

    public int PointsForDodge(float timeRemaining, float reactionWindow) =>
        dodgePoints + Mathf.CeilToInt(maxReactionBonus * Mathf.Clamp01(timeRemaining / reactionWindow));
}
