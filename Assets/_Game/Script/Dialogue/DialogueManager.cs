using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

public enum DialogueModeOverride
{
    UseLineMode,
    Normal,
    ActiveTutorial
}

[Serializable]
public sealed class DialogueStep
{
    [SerializeField] private DialogueLine line;
    [SerializeField] private DialogueModeOverride mode;
    [SerializeField] private UnityEvent onCompleted = new();

    public DialogueLine Line => line;
    public bool BlocksMovement => mode switch
    {
        DialogueModeOverride.Normal => true,
        DialogueModeOverride.ActiveTutorial => false,
        _ => line.Mode == DialogueMode.Normal
    };

    public DialogueStep(DialogueLine line, DialogueModeOverride mode = DialogueModeOverride.UseLineMode)
    {
        this.line = line;
        this.mode = mode;
    }

    public void AddCompletionListener(UnityAction listener) => onCompleted.AddListener(listener);
    public void Complete() => onCompleted?.Invoke();

    internal DialogueStep WithCompletionListener(UnityAction listener)
    {
        var step = new DialogueStep(line, mode);
        step.AddCompletionListener(Complete);
        step.AddCompletionListener(listener);
        return step;
    }
}

public sealed class DialogueManager : MonoBehaviour
{
    [SerializeField] private DialogueView view;
    [SerializeField] private Material dialogueImageMaterial;
    [SerializeField] private Material dialogueLineMaterial;
    [SerializeField] private Material dialogueSpeakerMaterial;
    [SerializeField, Min(1), Tooltip("Velocidade padrão de revelação do texto das falas.")]
    private float charactersPerSecond = 40f;
    private AudioSource voice;
    private AudioSource gibberish;
    private AudioSource typing;
    private InputAction interactAction;
    private int stepStartedFrame;
    private static int skipFrame = -1;

    private DialogueStep[] sequence;
    private PlayerMovement player;
    private bool requiresPlayer;
    private bool typingOnly;
    private int stepIndex;
    private float elapsed;
    private float duration;

    public bool IsPlaying => sequence != null;
    internal static bool SkippedThisFrame => skipFrame == Time.frameCount;
    public NpcDialogue ActiveNpc { get; private set; }

    private void Awake()
    {
        interactAction = InputSystem.actions?.FindAction("Player/Interact");
        voice = gameObject.AddComponent<AudioSource>();
        voice.playOnAwake = false;
        voice.spatialBlend = 0f;
        voice.outputAudioMixerGroup = GameMenuController.EffectsGroup;
        if (view != null)
        {
            if (dialogueImageMaterial != null)
                view.SetOverlayMaterials(dialogueImageMaterial, dialogueLineMaterial, dialogueSpeakerMaterial);
            view.Hide();
        }
    }

    public bool TryPlay(IReadOnlyList<DialogueStep> steps, PlayerMovement target, NpcDialogue source = null)
    {
        if (target == null || target.IsInspectingItem)
            return false;

        return TryPlaySequence(steps, target, source);
    }

    public bool TryPlayTutorial(DialogueLine line, bool typingOnly = false)
    {
        if (line == null || line.Mode != DialogueMode.ActiveTutorial)
            return false;

        return TryPlaySequence(new[] { new DialogueStep(line) }, null, null, typingOnly);
    }

    private bool TryPlaySequence(IReadOnlyList<DialogueStep> steps, PlayerMovement target, NpcDialogue source,
        bool typingOnly = false)
    {
        if (GameMenuController.BlocksGameplay || !isActiveAndEnabled || IsPlaying || view == null ||
            steps == null || steps.Count == 0)
            return false;

        var pending = new DialogueStep[steps.Count];
        for (int index = 0; index < pending.Length; index++)
        {
            DialogueStep step = steps[index];
            if (step == null || step.Line == null)
                return false;

            pending[index] = step;
        }

        sequence = pending;
        this.typingOnly = typingOnly;
        ActiveNpc = source;
        player = target;
        requiresPlayer = target != null;
        stepIndex = 0;
        ShowCurrentStep();
        return true;
    }

    private void Update()
    {
        if (!IsPlaying || GameMenuController.BlocksGameplay)
            return;

        if (view == null || (requiresPlayer && player == null))
        {
            Cancel();
            return;
        }

        bool skip = Time.frameCount != stepStartedFrame && !SkippedThisFrame
            && interactAction?.WasPressedThisFrame() == true;
        elapsed += Time.deltaTime;
        if (!skip && elapsed < duration)
        {
            view.Reveal(elapsed);
            if (!view.IsTyping)
                GameSfx.StopLoop(typing);
            return;
        }

        if (skip)
        {
            skipFrame = Time.frameCount;
            GameSfx.Play(Sfx.Interact);
        }

        DialogueStep completed = sequence[stepIndex++];
        if (stepIndex == sequence.Length)
            Cancel();
        else
            ShowCurrentStep();

        completed.Complete();
    }

    private void ShowCurrentStep()
    {
        stepStartedFrame = Time.frameCount;
        DialogueStep step = sequence[stepIndex];
        if (player != null)
            player.SetDialogueMovementBlocked(step.BlocksMovement);
        elapsed = 0f;
        duration = step.Line.Duration;
        float speed = step.Line.RevealSpeed > 0f ? step.Line.RevealSpeed : Mathf.Max(1f, charactersPerSecond);
        view.Show(step.Line, speed);

        if (view.IsTyping)
            GameSfx.StartLoop(ref typing, this, Sfx.NpcTyping);
        else
            GameSfx.StopLoop(typing);

        if (!typingOnly && step.Line.AudioClip == null)
            GameSfx.StartLoop(ref gibberish, this, Sfx.NpcGibberish);
        else
            GameSfx.StopLoop(gibberish);

        if (voice != null)
        {
            voice.Stop();
            voice.clip = typingOnly ? null : step.Line.AudioClip;
            if (voice.clip != null)
                voice.Play();
        }
    }

    public void Cancel()
    {
        sequence = null;
        GameSfx.StopLoop(gibberish);
        GameSfx.StopLoop(typing);
        ActiveNpc = null;
        if (player != null)
            player.SetDialogueMovementBlocked(false);
        player = null;
        requiresPlayer = false;

        if (voice != null)
        {
            voice.Stop();
            voice.clip = null;
        }
        if (view != null)
            view.Hide();
    }

    private void OnDisable() => Cancel();
}
