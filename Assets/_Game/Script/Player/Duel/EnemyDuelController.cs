using UnityEngine;

public enum DuelDirection { Up, Down, Left, Right }

public sealed class EnemyDuelController : MonoBehaviour
{
    [SerializeField, Min(0.01f)] private float reactionTime = 0.9f;
    [SerializeField] private EnemyDuelSpriteAnimator spriteAnimator;
    [SerializeField] private GameObject choiceIndicator;
    [SerializeField] private GameObject up;
    [SerializeField] private GameObject down;
    [SerializeField] private GameObject left;
    [SerializeField] private GameObject right;

    public float ReactionTime => Mathf.Max(0.01f, reactionTime);
    public EnemyDuelSpriteAnimator SpriteAnimator => spriteAnimator;

    public DuelDirection ShowRandomChoice()
    {
        var direction = (DuelDirection)Random.Range(0, 4);
        up.SetActive(direction == DuelDirection.Up);
        down.SetActive(direction == DuelDirection.Down);
        left.SetActive(direction == DuelDirection.Left);
        right.SetActive(direction == DuelDirection.Right);
        choiceIndicator.SetActive(true);
        return direction;
    }

    public void HideChoice() => choiceIndicator.SetActive(false);
}
