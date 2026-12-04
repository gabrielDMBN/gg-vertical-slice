using System;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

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
        if (!restarting && Application.isFocused && restartAction?.WasPressedThisFrame() == true)
        {
            if (SceneManager.LoadSceneAsync(gameObject.scene.path) != null)
            {
                restarting = true;
                player.StopRound();
            }
        }

        if (!defeat && !finished && !restarting)
            SpawnDueTargets();
    }

    private void LateUpdate()
    {
        if (finished || restarting || player.PendingShots > 0 || (!defeat && remainingTargets > 0))
            return;

        finished = true;
        player.StopRound();
        if (!defeat)
        {
            ammoBonus = activeRules.AmmoBonus(player.AmmoRemaining);
            score += ammoBonus;
            if (mission != null)
                mission.RecordScore(score);
        }
        RefreshHud();
        if (hud != null)
            hud.ShowResult(defeat, score, ammoBonus, mission != null ? mission.BestScore : 0);
    }

    private void OnShotResolved(TargetHitResult result)
    {
        score += activeRules.ShotPoints(result);
        RefreshHud();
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
