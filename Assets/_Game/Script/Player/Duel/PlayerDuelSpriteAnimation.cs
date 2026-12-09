using UnityEngine;

public sealed class PlayerDuelSpriteAnimation : DuelSpriteAnimator
{
    [SerializeField] private GameObject shootIndicator;

    public void ShowShootIndicator(bool visible) => shootIndicator.SetActive(visible);

    public void PlayDodge(DuelDirection direction)
    {
        GameSfx.Play(Sfx.DodgeCloth);
        Play(direction switch
        {
            DuelDirection.Up => "dodgeBack",
            DuelDirection.Down => "ducking",
            _ => "dodgeRight"
        });
    }
}
