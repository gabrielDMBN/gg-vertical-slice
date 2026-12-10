using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;

public sealed class DuelMinigameManager : MonoBehaviour
{
    private enum Phase { Waiting, Reacting, ShotReactionDelay, Resolving, Armed, EnemyDefeated, Finished }

    [SerializeField] private PlayerDuelSpriteAnimation player;
    [SerializeField] private EnemyDuelController enemy;
    [SerializeField] private DuelHudView hud;
    [SerializeField] private Mission mission;
    [SerializeField] private DuelScoringRules scoringRules;
    [SerializeField] private DuelCameraZoom cameraZoom;
    [SerializeField] private FPSCameraShake cameraShake;
    [SerializeField] private PointsPopup pointsPopupPrefab;
    [SerializeField] private Transform pointsPopupAnchor;
    [SerializeField] private Color dodgePointsColor = new(0.55f, 1f, 0.45f);
    [SerializeField] private Color hitPenaltyColor = new(1f, 0.35f, 0.35f);
    [SerializeField, Min(1)] private int requiredDodges = 5;
    [SerializeField, Min(1)] private int startingLives = 3;
    [Tooltip("Segundos de espera antes do primeiro turno do duelo.")]
    [SerializeField, Min(0f)] private float startCooldown = 3f;
    [SerializeField, Min(0f)] private float choiceDelay = 1.5f;
    [Tooltip("Segundos de antecedência do zoom em relação à seta de desvio.")]
    [SerializeField, Min(0f)] private float zoomLeadTime = 0.2f;
    [Tooltip("Segundos entre o início de shootGun e o início do desvio após acertar a direção.")]
    [SerializeField, Min(0f)] private float successfulDodgeDelay = 1.4f;
    [FormerlySerializedAs("playerDeathDelay")]
    [Tooltip("Segundos entre o início de shootGun e o início de dead em quem recebeu o tiro.")]
    [SerializeField, Min(0f)] private float shotDeathDelay = 1.5f;
    [Tooltip("Segundos até o tremor de câmera após iniciar o tiro de qualquer personagem.")]
    [SerializeField, Min(0f)] private float shotShakeDelay = 1.5f;
    [SerializeField, Min(0f)] private float victoryDelay = 0.35f;

    private InputActionMap controls;
    private InputAction[] dodgeActions;
    private InputAction shoot;
    private InputAction restart;
    private Phase phase;
    private DuelDirection enemyChoice;
    private DuelDirection? pressedDirection;
    private float remainingStartCooldown;
    private float remainingTime;
    private float reactionWindow;
    private float shakeTimeRemaining = -1f;
    private bool shotMissed;
    private DuelSpriteAnimator shotVictim;
    private int pendingPopupPoints;
    private int remainingDodges;
    private int lives;
    private int score;
    private bool restarting;

    internal bool IsShowingReactionPrompt => isActiveAndEnabled && phase == Phase.Reacting;

    private void OnEnable()
    {
        controls = InputSystem.actions?.FindActionMap("DuelMinigame");
        if (player == null || enemy == null || hud == null || mission == null ||
            scoringRules == null || controls == null || cameraZoom == null || cameraShake == null)
        {
            Debug.LogError("DuelMinigameManager precisa do jogador, inimigo, HUD, missão, regras, câmera e ações do duelo.", this);
            enabled = false;
            return;
        }

        dodgeActions = new[] { controls["Up"], controls["Down"], controls["Left"], controls["Right"] };
        shoot = controls["Shoot"];
        restart = controls["Restart"];
        foreach (InputAction action in dodgeActions)
            action.performed += OnDodgePressed;
        controls.Enable();
    }

    private void Start()
    {
        remainingDodges = requiredDodges;
        lives = startingLives;
        hud.ShowPlaying();
        RefreshHud();
        enemy.HideChoice();
        player.ShowShootIndicator(false);
        remainingStartCooldown = Mathf.Max(0f, startCooldown);
        BeginTurn();
    }

    private void OnDisable()
    {
        if (dodgeActions == null)
            return;

        foreach (InputAction action in dodgeActions)
            action.performed -= OnDodgePressed;
        controls.Disable();
        dodgeActions = null;
        pressedDirection = null;
        shakeTimeRemaining = -1f;
        pendingPopupPoints = 0;
        if (enemy != null)
            enemy.HideChoice();
        if (cameraZoom != null)
            cameraZoom.SetReactionZoom(false);
    }

    private void OnDodgePressed(InputAction.CallbackContext context)
    {
        if (phase == Phase.Reacting && !pressedDirection.HasValue && !restarting &&
            Application.isFocused && !GameMenuController.BlocksGameplay && !WorldFlow.IsLoading)
        {
            pressedDirection = (DuelDirection)Array.IndexOf(dodgeActions, context.action);
            GameSfx.Play(Sfx.Interact);
        }
    }

    private void Update()
    {
        DuelDirection? attempt = pressedDirection;
        pressedDirection = null;
        if (restarting || !Application.isFocused || GameMenuController.BlocksGameplay || WorldFlow.IsLoading)
            return;

        if (restart.WasPressedThisFrame() && WorldFlow.TryRestartMinigame(gameObject.scene.path, () => restarting = true))
            return;

        UpdateShotShake();

        switch (phase)
        {
            case Phase.Waiting:
                float cooldownStep = Mathf.Min(remainingStartCooldown, Time.deltaTime);
                remainingStartCooldown -= cooldownStep;
                if (remainingStartCooldown > 0f)
                    break;

                remainingTime -= Time.deltaTime - cooldownStep;
                if (remainingTime <= zoomLeadTime)
                    cameraZoom.SetReactionZoom(true);
                if (remainingTime <= 0f)
                    OpenReactionWindow();
                break;
            case Phase.Reacting:
                remainingTime -= Time.deltaTime;
                if (remainingTime <= 0f || attempt.HasValue)
                    ResolveTurn(remainingTime > 0f && attempt == enemyChoice);
                break;
            case Phase.ShotReactionDelay:
                remainingTime -= Time.deltaTime;
                if (remainingTime <= 0f)
                    PlayShotReaction();
                break;
            case Phase.Resolving:
                if (shakeTimeRemaining < 0f && player.AnimationFinished && enemy.SpriteAnimator.AnimationFinished)
                    EndTurn();
                break;
            case Phase.Armed:
                if (shoot.WasPressedThisFrame())
                    FirePlayerShot();
                break;
            case Phase.EnemyDefeated:
                if (player.AnimationFinished && enemy.SpriteAnimator.AnimationFinished)
                {
                    remainingTime -= Time.deltaTime;
                    if (remainingTime <= 0f && shakeTimeRemaining < 0f)
                        Finish(true);
                }
                break;
        }
    }

    private void BeginTurn()
    {
        player.PlayIdle();
        enemy.SpriteAnimator.PlayIdle();
        remainingTime = choiceDelay;
        phase = Phase.Waiting;
    }

    private void OpenReactionWindow()
    {
        enemyChoice = enemy.ShowRandomChoice();
        reactionWindow = enemy.ReactionTime;
        remainingTime = reactionWindow;
        phase = Phase.Reacting;
    }

    private void ResolveTurn(bool dodged)
    {
        enemy.HideChoice();
        cameraZoom.SetReactionZoom(false);

        int pointsDelta;
        if (dodged)
        {
            remainingDodges--;
            pointsDelta = scoringRules.PointsForDodge(remainingTime, reactionWindow);
        }
        else
        {
            lives--;
            pointsDelta = -scoringRules.HitPenalty;
        }

        score += pointsDelta;
        RefreshHud();
        BeginShot(enemy.SpriteAnimator, dodged ? null : player, pointsDelta);
    }

    private void FirePlayerShot()
    {
        player.ShowShootIndicator(false);
        BeginShot(player, enemy.SpriteAnimator);
    }

    private void BeginShot(DuelSpriteAnimator shooter, DuelSpriteAnimator victim, int pointsDelta = 0)
    {
        shooter.PlayShoot();
        shotMissed = victim == null;
        ScheduleShotShake();
        shotVictim = victim;
        pendingPopupPoints = pointsDelta;
        remainingTime = victim != null ? shotDeathDelay : successfulDodgeDelay;
        if (remainingTime > 0f)
            phase = Phase.ShotReactionDelay;
        else
            PlayShotReaction();
    }

    private void PlayShotReaction()
    {
        if (shotVictim == null)
            player.PlayDodge(enemyChoice);
        else
        {
            shotVictim.PlayDead();
            GameSfx.Play(Sfx.DuelHitScream);
        }

        int pointsDelta = pendingPopupPoints;
        pendingPopupPoints = 0;
        if (pointsDelta != 0 && pointsPopupPrefab != null && pointsPopupAnchor != null)
        {
            Color color = pointsDelta > 0 ? dodgePointsColor : hitPenaltyColor;
            pointsPopupPrefab.Spawn(pointsDelta.ToString("+0;-0"), pointsPopupAnchor.position, transform, color, pointsDelta);
        }

        if (shotVictim == enemy.SpriteAnimator)
        {
            remainingTime = victoryDelay;
            phase = Phase.EnemyDefeated;
        }
        else
            phase = Phase.Resolving;
    }

    private void ScheduleShotShake()
    {
        if (shotShakeDelay > 0f)
            shakeTimeRemaining = shotShakeDelay;
        else
            PlayShotShake();
    }

    private void UpdateShotShake()
    {
        if (shakeTimeRemaining < 0f)
            return;

        shakeTimeRemaining -= Time.deltaTime;
        if (shakeTimeRemaining <= 0f)
        {
            shakeTimeRemaining = -1f;
            PlayShotShake();
        }
    }

    private void PlayShotShake()
    {
        cameraShake.PlayShot();
        GameSfx.Play(Sfx.Revolver);
        if (shotMissed)
            GameSfx.Play(Sfx.MissedShot);
    }

    private void EndTurn()
    {
        if (lives == 0)
            Finish(false);
        else if (remainingDodges == 0)
        {
            player.PlayIdle();
            enemy.SpriteAnimator.PlayIdle();
            player.ShowShootIndicator(true);
            phase = Phase.Armed;
        }
        else
            BeginTurn();
    }

    private void Finish(bool won)
    {
        phase = Phase.Finished;
        GameSfx.Play(won ? Sfx.Victory : Sfx.Defeat);
        if (won)
        {
            WorldFlow.ReportTutorialVictory(gameObject.scene);
            mission.RecordScore(score);
        }
        hud.ShowResult(won, score, mission.BestScore);
    }

    private void RefreshHud() => hud.UpdateValues(lives, remainingDodges, score);
}
