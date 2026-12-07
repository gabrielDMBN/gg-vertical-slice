using UnityEngine;

[DisallowMultipleComponent]
public sealed class NpcTalkPulse : MonoBehaviour
{
    [SerializeField, Range(0f, 0.25f)] private float amplitude = 0.08f;
    [SerializeField, Min(0f)] private float cyclesPerSecond = 2f;

    private NpcDialogue dialogue;
    private Vector3 originalScale;
    private float phase;
    private bool pulsing;

    private void Awake() => dialogue = GetComponentInParent<NpcDialogue>();

    private void LateUpdate()
    {
        if (dialogue == null || !dialogue.IsSpeaking)
        {
            RestoreScale();
            return;
        }

        if (GameMenuController.BlocksGameplay)
            return;

        if (!pulsing)
        {
            originalScale = transform.localScale;
            phase = 0f;
            pulsing = true;
        }

        const float fullCycle = 2f * Mathf.PI;
        transform.localScale = originalScale * (1f + amplitude * Mathf.Sin(phase));
        phase = Mathf.Repeat(phase + Time.deltaTime * cyclesPerSecond * fullCycle, fullCycle);
    }

    private void OnDisable() => RestoreScale();

    private void RestoreScale()
    {
        if (!pulsing)
            return;

        transform.localScale = originalScale;
        pulsing = false;
    }
}
