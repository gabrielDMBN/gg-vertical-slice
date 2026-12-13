using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed class LassoMissionManager : MonoBehaviour
{
    [SerializeField] private LassoController player;
    [SerializeField] private LassoHudView hud;
    [SerializeField] private Mission mission;
    [SerializeField] private LassoScoringRules scoringRules;
    [SerializeField] private Transform targets;
    [SerializeField] private BoxCollider arena;
    [SerializeField, Min(1f)] private float roundDuration = 60f;
    [SerializeField, Min(0f)] private float initialRunDelay = 5f;
    [SerializeField, Min(0.1f)] private float runDuration = 7f;
    [SerializeField, Min(0f)] private float moodInterval = 0.75f;

    [Header("Result Delay (seconds)")]
    [SerializeField, Min(0f)] private float victoryDelay = 0.5f;
    [SerializeField, Min(0f)] private float defeatDelay = 0.5f;

    [Header("Points Popup")]
    [SerializeField] private PointsPopup pointsPopupPrefab;
    [SerializeField] private Color capturePointsColor = new(0.55f, 1f, 0.45f);
    [SerializeField] private Color missPointsColor = new(1f, 0.35f, 0.35f);
    [SerializeField, Min(0f)] private float pointsPopupHeight = 0.25f;

    private readonly List<HorseTarget> remaining = new();
    private readonly List<HorseTarget> selection = new();
    private HorseTarget running;
    private HorseTarget previousRunner;
    private InputAction restart;
    private float timeLeft;
    private float moodTime;
    private int score;
    private int shownSeconds = -1;
    private bool playing;
    private bool restarting;

    private void Start()
    {
        if (player == null || hud == null || mission == null || scoringRules == null || targets == null || arena == null)
        {
            Debug.LogError("LassoMissionManager requires the player, HUD, mission, rules, horse group and arena.", this);
            enabled = false;
            return;
        }

        remaining.AddRange(targets.GetComponentsInChildren<HorseTarget>());
        if (remaining.Count == 0)
        {
            Debug.LogError("The lasso mission has no active horse targets.", this);
            enabled = false;
            return;
        }

        restart = InputSystem.actions?.FindAction("LassoMinigame/Restart");
        player.ThrowResolved += OnThrowResolved;
        player.SetRoundOpen(true);
        timeLeft = roundDuration;
        moodTime = initialRunDelay;
        playing = true;
        foreach (HorseTarget horse in remaining)
            horse.SetMood(false, true, arena);
        if (moodTime <= 0f)
            ChooseRunner();
        hud.ShowPlaying();
        RefreshHud();
    }

    private void Update()
    {
        if (restarting || GameMenuController.BlocksGameplay || WorldFlow.IsLoading)
            return;

        if (Application.isFocused && restart?.WasPressedThisFrame() == true &&
            WorldFlow.TryRestartMinigame(gameObject.scene.path, OnRestartStarted))
            return;

        if (!playing)
            return;

        timeLeft = Mathf.Max(0f, timeLeft - Time.deltaTime);
        if (timeLeft <= 0f)
        {
            Finish(false);
            return;
        }
        if (Mathf.CeilToInt(timeLeft) != shownSeconds)
            RefreshHud();

        moodTime -= Time.deltaTime;
        if (moodTime > 0f)
            return;

        if (running != null)
            StopRunner(true);
        else
            ChooseRunner();
    }

    private void OnRestartStarted()
    {
        restarting = true;
        playing = false;
        player.SetRoundOpen(false);
        StopRunner(false);
    }

    private void ChooseRunner()
    {
        if (selection.Count == 0)
        {
            selection.AddRange(remaining);
            for (int i = selection.Count - 1; i > 0; i--)
            {
                int other = Random.Range(0, i + 1);
                (selection[i], selection[other]) = (selection[other], selection[i]);
            }

            int last = selection.Count - 1;
            if (last > 0 && selection[last] == previousRunner)
            {
                int other = Random.Range(0, last);
                (selection[last], selection[other]) = (selection[other], selection[last]);
            }
        }

        int index = selection.Count - 1;
        running = selection[index];
        selection.RemoveAt(index);
        previousRunner = running;
        running.SetMood(true, true, arena);
        moodTime = runDuration;
    }

    private void StopRunner(bool showIndicator)
    {
        if (running != null)
            running.SetMood(false, showIndicator, arena);
        running = null;
        moodTime = moodInterval;
    }

    private void OnThrowResolved(IReadOnlyCollection<HorseTarget> contacts, Vector3? landingPosition)
    {
        if (!playing || WorldFlow.IsLoading)
            return;

        foreach (HorseTarget horse in contacts)
        {
            if (horse != running || !remaining.Remove(horse))
                continue;

            StopRunner(false);
            GameSfx.Play(Sfx.LassoCapture);
            horse.PlayDespawn();
            int points = scoringRules.PointsPerCapture;
            score += points;
            ShowPointsPopup(landingPosition, $"+{points}", capturePointsColor, points);
            if (remaining.Count == 0)
                Finish(true, horse);
            else
                RefreshHud();
            return;
        }

        int penalty = scoringRules.MissPenalty;
        score -= penalty;
        ShowPointsPopup(landingPosition, $"-{penalty}", missPointsColor, -penalty);
        RefreshHud();
    }

    private void ShowPointsPopup(Vector3? landingPosition, string message, Color color, int points)
    {
        if (pointsPopupPrefab != null && landingPosition is Vector3 position)
            pointsPopupPrefab.Spawn(message, position + Vector3.up * pointsPopupHeight,
                transform, color, points);
    }

    private void Finish(bool won, HorseTarget finalHorse = null)
    {
        playing = false;
        player.SetRoundOpen(false, cancelCurrentThrow: !won);
        StopRunner(false);
        foreach (HorseTarget horse in remaining)
            horse.SetMood(false, false, arena);

        int bonus = won ? scoringRules.TimeBonus(timeLeft) : 0;
        score += bonus;
        if (won)
        {
            WorldFlow.ReportTutorialVictory(gameObject.scene);
            mission.RecordScore(score);
        }
        RefreshHud();
        StartCoroutine(ShowResultAfterDelay(won, finalHorse, bonus));
    }

    private IEnumerator ShowResultAfterDelay(bool won, HorseTarget finalHorse, int bonus)
    {
        double showAt = Time.timeAsDouble + (won ? victoryDelay : defeatDelay);
        while (isActiveAndEnabled && !restarting && !WorldFlow.IsLoading)
        {
            bool despawning = finalHorse != null && finalHorse.gameObject.activeInHierarchy;
            if (!GameMenuController.BlocksGameplay && !despawning && Time.timeAsDouble >= showAt)
            {
                GameSfx.Play(won ? Sfx.Victory : Sfx.Defeat);
                hud.ShowResult(won, score, bonus, mission.BestScore);
                yield break;
            }
            yield return null;
        }
    }

    private void RefreshHud()
    {
        shownSeconds = Mathf.CeilToInt(timeLeft);
        hud.UpdateValues(shownSeconds, remaining.Count, score);
    }

    private void OnDisable()
    {
        if (player != null)
        {
            player.ThrowResolved -= OnThrowResolved;
            if (playing)
                player.SetRoundOpen(false);
        }
        playing = false;
        StopRunner(false);
    }
}
