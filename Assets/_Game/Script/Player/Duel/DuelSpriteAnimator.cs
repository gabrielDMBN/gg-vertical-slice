using UnityEngine;

[RequireComponent(typeof(Animator), typeof(SpriteRenderer))]
public abstract class DuelSpriteAnimator : MonoBehaviour
{
    protected enum Facing { N, S, L, R, NL, NR, SL, SR }

    [SerializeField] private Facing facing = Facing.S;
    [SerializeField] private GameObject shadow;

    private Animator animator;
    private int? activeState;

    public bool AnimationFinished
    {
        get
        {
            if (!activeState.HasValue)
                return true;

            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
            return state.fullPathHash == activeState.Value && state.normalizedTime >= 1f;
        }
    }

    protected void Awake() => animator = GetComponent<Animator>();

    public void PlayIdle()
    {
        if (shadow != null)
            shadow.SetActive(true);
        Play("idle");
    }

    public void PlayShoot() => Play("shootGun");

    public void PlayDead()
    {
        if (shadow != null)
            shadow.SetActive(false);
        Play("dead");
    }

    protected void Play(string statePrefix)
    {
        string stateName = $"{statePrefix}_{facing}";
        activeState = null;
        if (animator.layerCount == 0)
        {
            Debug.LogError($"O Animator do duelo precisa de um controller para tocar {stateName}.", this);
            return;
        }

        int stateHash = Animator.StringToHash($"{animator.GetLayerName(0)}.{stateName}");
        if (!animator.HasState(0, stateHash))
        {
            Debug.LogError($"Estado ausente no Animator do duelo: {stateName}.", this);
            return;
        }

        activeState = stateHash;
        animator.Play(stateHash, 0, 0f);
    }

    private void LateUpdate()
    {
        Camera camera = Camera.main;
        if (camera != null)
            transform.rotation = camera.transform.rotation;
    }
}
