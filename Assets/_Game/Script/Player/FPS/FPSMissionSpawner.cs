using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed class FPSMissionSpawner : MonoBehaviour
{
    [Serializable]
    private sealed class SpawnEntry
    {
        public GameObject prefab;
        [Min(0)] public float spawnTime;
        public Transform startPoint;
        public Transform endPoint;
        public TargetMovementMode movementMode;
        [Min(0)] public float speed = 1.2f;
        [Min(0)] public float lifetime = 8f;
    }

    [SerializeField] private PlayerFPSController player;
    [SerializeField] private Mission mission;
    [SerializeField] private FPSScoringRules scoringRules;
    [SerializeField] private Canvas hudCanvas;
    [SerializeField] private PointsPopup pointsPopupPrefab;

    [Header("Result Delay (seconds)")]
    [SerializeField, Min(0f)] private float victoryDelay = 0.5f;
    [SerializeField, Min(0f)] private float defeatDelay = 0.5f;

    [Header("Popup Colors")]
    [SerializeField] private Color banditPointsColor = new(0.55f, 1f, 0.45f);
    [SerializeField] private Color bonusPointsColor = new(1f, 0.85f, 0.25f);
    [SerializeField] private Color explosionColor = new(1f, 0.55f, 0.25f);
    [SerializeField] private Color hostageHitColor = new(1f, 0.35f, 0.35f);
    [SerializeField] private Color banditEscapedColor = Color.white;

    [Header("Spawn Schedule")]
    [SerializeField] private SpawnEntry[] entries = Array.Empty<SpawnEntry>();

    private SpawnEntry[] schedule;
    private double startedAt;
    private int nextEntry;
    private int remainingTargets;
    private int score;
    private int ammoBonus;
    private bool defeat;
    private bool finished;
    private bool restarting;
    private FPSScoringRules activeRules;
    private InputAction restartAction;
    private FPSHudView hud;

    private void Start()
    {
        if (player == null)
        {
            Debug.LogError("FPSMissionSpawner requires a PlayerFPSController.", this);
            enabled = false;
            return;
        }

        activeRules = scoringRules != null ? scoringRules : ScriptableObject.CreateInstance<FPSScoringRules>();
        restartAction = InputSystem.actions?.FindAction("FPSMinigame/Restart");
        hud = hudCanvas != null ? hudCanvas.GetComponentInChildren<FPSHudView>(true) : null;
        if (hud != null)
        {
            hud.ShowPlaying();
            RefreshHud();
        }
        player.ShotFired += RefreshHud;
        player.ShotResolved += OnShotResolved;
        player.LivesChanged += OnLivesChanged;
        player.MissionFailed += OnDefeat;
        schedule = entries.Where(IsValidEntry).OrderBy(entry => entry.spawnTime).ToArray();
        remainingTargets = schedule.Count(entry => !entry.prefab.TryGetComponent<ExplosiveTarget>(out _));
        startedAt = Time.timeAsDouble;
        if (player.LivesRemaining == 0)
            OnDefeat();
        else
            SpawnDueTargets();
    }

    private bool IsValidEntry(SpawnEntry entry)
    {
        if (entry?.prefab != null && entry.startPoint != null && entry.prefab.TryGetComponent<Target>(out _))
            return true;

        Debug.LogWarning("An FPS spawn entry needs a target prefab and a start point.", this);
        return false;
    }

    private void Update()
    {
        if (GameMenuController.BlocksGameplay || WorldFlow.IsLoading)
            return;

        if (!restarting && Application.isFocused && restartAction?.WasPressedThisFrame() == true
            && WorldFlow.TryRestartMinigame(gameObject.scene.path, OnRestartStarted))
            return;

        if (!defeat && !finished && !restarting)
            SpawnDueTargets();
    }

    private void OnRestartStarted()
    {
        restarting = true;
        player.StopRound();
    }

    private void LateUpdate()
    {
        if (GameMenuController.BlocksGameplay || WorldFlow.IsLoading)
            return;

        if (finished || restarting || player.PendingShots > 0 || (!defeat && remainingTargets > 0))
            return;

        finished = true;
        player.StopRound();
        if (!defeat)
        {
            WorldFlow.ReportTutorialVictory(gameObject.scene);
            ammoBonus = activeRules.AmmoBonus(player.AmmoRemaining);
            score += ammoBonus;
            if (mission != null)
                mission.RecordScore(score);
        }
        RefreshHud();
        StartCoroutine(ShowResultAfterDelay());
    }

    private IEnumerator ShowResultAfterDelay()
    {
        double showAt = Time.timeAsDouble + (defeat ? defeatDelay : victoryDelay);
        while (isActiveAndEnabled && !restarting && !WorldFlow.IsLoading)
        {
            if (!GameMenuController.BlocksGameplay && Time.timeAsDouble >= showAt)
            {
                GameSfx.Play(defeat ? Sfx.Defeat : Sfx.Victory);
                if (hud != null)
                    hud.ShowResult(defeat, score, ammoBonus, mission != null ? mission.BestScore : 0);
                yield break;
            }
            yield return null;
        }
    }

    private void OnShotResolved(TargetHitResult result)
    {
        int points = activeRules.ShotPoints(result);
        score += points;
        ShowShotPopups(result, points);
        RefreshHud();
    }

    private void ShowShotPopups(TargetHitResult result, int shotPoints)
    {
        if (pointsPopupPrefab == null || result.BanditHits.Count == 0)
            return;

        Transform cameraTransform = Camera.main?.transform;
        Vector3 firstPosition = default;
        int rawPoints = 0;
        int basePoints = 0;
        for (int i = 0; i < result.BanditHits.Count; i++)
        {
            BanditHitFeedback hit = result.BanditHits[i];
            rawPoints += hit.Points;
            int cumulativePoints = activeRules.BaseShotPoints(rawPoints);
            Vector3 position = hit.Position;
            if (i == 0)
                firstPosition = position;

            int points = cumulativePoints - basePoints;
            pointsPopupPrefab.Spawn($"+{points}", position, transform, banditPointsColor, points);
            basePoints = cumulativePoints;
        }

        int bonus = shotPoints - basePoints;
        if (bonus > 0)
        {
            Vector3 up = cameraTransform != null ? cameraTransform.up : Vector3.up;
            pointsPopupPrefab.Spawn($"+{bonus}", firstPosition + up * 0.45f, transform, bonusPointsColor, bonus);
        }
    }

    private void ShowTargetPopup(FPSTargetPopup type, Vector3 anchor)
    {
        if (finished || pointsPopupPrefab == null)
            return;

        (string message, Color color) = type switch
        {
            FPSTargetPopup.Explosion => ("BOOM!", explosionColor),
            FPSTargetPopup.HostageHit => ("-REFEM", hostageHitColor),
            FPSTargetPopup.BanditEscaped => ("FUGIU!", banditEscapedColor),
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
        };
        pointsPopupPrefab.Spawn(message, OffsetPopup(anchor, Camera.main?.transform), transform, color);
    }

    private static Vector3 OffsetPopup(Vector3 anchor, Transform cameraTransform)
    {
        Vector3 right = cameraTransform != null ? cameraTransform.right : Vector3.right;
        Vector3 up = cameraTransform != null ? cameraTransform.up : Vector3.up;
        Vector3 forward = cameraTransform != null ? cameraTransform.forward : Vector3.forward;
        return anchor + right * UnityEngine.Random.Range(-0.18f, 0.18f)
            + up * UnityEngine.Random.Range(0.12f, 0.30f) - forward * 0.40f;
    }

    private void RefreshHud()
    {
        if (hud != null)
            hud.UpdateValues(player.AmmoRemaining, player.LivesRemaining, score);
    }

    private void OnLivesChanged(int lives)
    {
        RefreshHud();
        if (lives == 0)
            OnDefeat();
    }

    private void OnDefeat()
    {
        defeat = true;
        player.StopRound();
    }

    private void OnTargetRemoved() => remainingTargets--;

    private void OnDestroy()
    {
        if (player != null)
        {
            player.ShotFired -= RefreshHud;
            player.ShotResolved -= OnShotResolved;
            player.LivesChanged -= OnLivesChanged;
            player.MissionFailed -= OnDefeat;
        }

        if (scoringRules == null && activeRules != null)
            Destroy(activeRules);
    }

    private void SpawnDueTargets()
    {
        double elapsed = Time.timeAsDouble - startedAt;
        while (nextEntry < schedule.Length && schedule[nextEntry].spawnTime <= elapsed)
        {
            SpawnEntry entry = schedule[nextEntry++];
            Vector3 start = entry.startPoint.position;
            Target target = Instantiate(entry.prefab.GetComponent<Target>(), start, entry.startPoint.rotation, transform);
            target.PopupRequested += ShowTargetPopup;
            if (target is not ExplosiveTarget)
                target.Removed += OnTargetRemoved;
            if (target is BanditTarget bandit)
                bandit.ConfigureMission(player, activeRules);

            Vector3 end = entry.endPoint != null ? entry.endPoint.position : start;
            target.ConfigureSpawn(start, end, entry.movementMode, entry.speed, entry.lifetime);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        foreach (SpawnEntry entry in entries)
        {
            if (entry?.startPoint == null)
                continue;

            Gizmos.DrawWireSphere(entry.startPoint.position, 0.12f);
            if (entry.endPoint != null)
                Gizmos.DrawLine(entry.startPoint.position, entry.endPoint.position);
        }
    }
}
