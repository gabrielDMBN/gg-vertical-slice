using System;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed class PlayerFPSController : MonoBehaviour
{
    private const float MinSensitivity = 1f;
    private const float MaxSensitivity = 100f;
    private const float DefaultSensitivity = 50f;
    private const float DefaultMouseDegreesPerPixel = 0.15f;
    private const float DefaultGamepadDegreesPerSecond = 180f;

    [SerializeField] private Transform aimPivot;
    [SerializeField, Range(MinSensitivity, MaxSensitivity)] private float mouseSensitivity = DefaultSensitivity;
    [SerializeField, Range(MinSensitivity, MaxSensitivity)] private float gamepadSensitivity = DefaultSensitivity;
    [SerializeField, Min(0)] private int initialAmmo = 6;
    [SerializeField, Min(0)] private int initialLives = 3;
    [SerializeField, Min(0)] private float shotCooldown = 0.3f;
    [SerializeField, Min(0.01f)] private float range = 100f;
    [SerializeField] private LayerMask hitMask = Physics.DefaultRaycastLayers & ~(1 << 3);

    [Header("Aim Zoom")]
    [SerializeField, Range(0.1f, 1f)] private float aimFovMultiplier = 0.75f;
    [SerializeField, Min(1f)] private float aimTransitionSpeed = 16f;

    private bool discardNextMouseDelta;
    private float yaw;
    private float pitch;
    private float nextShotTime;
    private CinemachineCamera aimCamera;
    private float normalFov;
    private FPSCameraShake cameraShake;
    private FPSImpactMarks impactMarks;
    private InputAction mouseLook;
    private InputAction gamepadLook;
    private InputAction mouseFire;
    private InputAction gamepadFire;
    private InputAction mouseAim;
    private InputAction gamepadAim;

    public float AimBlend { get; private set; }
    public int AmmoRemaining { get; private set; }
    public int LivesRemaining { get; private set; }
    public int PendingShots { get; private set; }
    private bool roundOpen = true;
    public float MouseSensitivity
    {
        get => GameMenuSettings.GetMouseSensitivity(mouseSensitivity);
        set => GameMenuSettings.MouseSensitivity = value;
    }

    public float GamepadSensitivity
    {
        get => GameMenuSettings.GetGamepadSensitivity(gamepadSensitivity);
        set => GameMenuSettings.GamepadSensitivity = value;
    }

    public event Action ShotFired;
    public event Action<TargetHitResult> ShotResolved;
    public event Action MissionFailed;
    public event Action<int> LivesChanged;

    private void Awake()
    {
        aimCamera = aimPivot.GetComponent<CinemachineCamera>();
        if (aimCamera != null)
            normalFov = aimCamera.Lens.FieldOfView;

        cameraShake = aimPivot.GetComponent<FPSCameraShake>();
        impactMarks = GetComponent<FPSImpactMarks>();
        AmmoRemaining = initialAmmo;
        LivesRemaining = initialLives;

        InputActionMap map = InputSystem.actions?.FindActionMap("FPSMinigame");
        mouseLook = map?.FindAction("MouseLook");
        gamepadLook = map?.FindAction("GamepadLook");
        mouseFire = map?.FindAction("MouseFire");
        gamepadFire = map?.FindAction("GamepadFire");
        mouseAim = map?.FindAction("MouseAim");
        gamepadAim = map?.FindAction("GamepadAim");
        if (mouseLook == null || gamepadLook == null || mouseFire == null || gamepadFire == null
            || mouseAim == null || gamepadAim == null)
        {
            Debug.LogError("PlayerFPSController requires the project-wide FPSMinigame input actions.", this);
            enabled = false;
        }
    }

    private void OnEnable()
    {
        yaw = 0f;
        pitch = 0f;
        ApplyAimRotation();
        if (!GameMenuController.IsPaused)
            LockCursorForLook();
    }

    private void OnDisable()
    {
        AimBlend = 0f;
        if (aimCamera != null)
            aimCamera.Lens.FieldOfView = normalFov;
        SetCursorLocked(false);
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused && isActiveAndEnabled)
            SetCursorLocked(false);
    }

    private void Update()
    {
        if (!Application.isFocused || !roundOpen || GameMenuController.BlocksGameplay)
        {
            UpdateAimZoom(false);
            return;
        }

        bool mouseLocked = Cursor.lockState == CursorLockMode.Locked;
        bool clicked = mouseFire.WasPressedThisFrame();
        if (clicked && !mouseLocked)
            LockCursorForLook();

        UpdateAimZoom(gamepadAim.IsPressed() || (mouseLocked && mouseAim.IsPressed()));

        float gamepadSpeed = DefaultGamepadDegreesPerSecond * (GamepadSensitivity / DefaultSensitivity);
        Vector2 look = gamepadLook.ReadValue<Vector2>() * (gamepadSpeed * Time.deltaTime);
        if (mouseLocked)
        {
            // Cursor capture can generate a mouse delta as the pointer moves to the center.
            if (!discardNextMouseDelta)
                look += mouseLook.ReadValue<Vector2>() * (DefaultMouseDegreesPerPixel * (MouseSensitivity / DefaultSensitivity));
            discardNextMouseDelta = false;
        }
        yaw = Mathf.Repeat(yaw + look.x, 360f);
        pitch = Mathf.Clamp(pitch - look.y, -85f, 85f);
        ApplyAimRotation();

        if (gamepadFire.WasPressedThisFrame() || (mouseLocked && clicked))
            TryFire();
    }

    private void UpdateAimZoom(bool aiming)
    {
        float target = aiming ? 1f : 0f;
        if (AimBlend == target || Time.deltaTime <= 0f)
            return;

        float blend = 1f - Mathf.Exp(-aimTransitionSpeed * Time.deltaTime);
        AimBlend = Mathf.Lerp(AimBlend, target, blend);
        if (Mathf.Abs(AimBlend - target) < 0.001f)
            AimBlend = target;

        if (aimCamera != null)
            aimCamera.Lens.FieldOfView = Mathf.Lerp(normalFov, Mathf.Max(1f, normalFov * aimFovMultiplier), AimBlend);
    }

    public bool TryFire()
    {
        if (GameMenuController.BlocksGameplay || !roundOpen || !isActiveAndEnabled || AmmoRemaining == 0 || Time.time < nextShotTime)
            return false;

        AmmoRemaining--;
        nextShotTime = Time.time + shotCooldown;
        GameSfx.Play(Sfx.Revolver);

        Quaternion recoil = cameraShake != null ? cameraShake.ShotRotation : Quaternion.identity;
        Vector3 direction = aimPivot.rotation * recoil * Vector3.forward;
        Physics.SyncTransforms();
        RaycastHit[] impacts = Physics.RaycastAll(aimPivot.position, direction,
            range, hitMask & Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        Array.Sort(impacts, (first, second) => first.distance.CompareTo(second.distance));

        var resolution = new Target.HitResolution();
        resolution.HostageHit += NotifyMissionFailed;
        var markedTargets = new System.Collections.Generic.HashSet<Target>();
        bool hitSomething = false;
        foreach (RaycastHit impact in impacts)
        {
            Target target = impact.collider.GetComponentInParent<Target>();
            if (target == null)
            {
                hitSomething = true;
                if (impactMarks != null)
                    impactMarks.Place(impact);
                break;
            }
            if (!target.CanReceiveHit)
                continue;

            hitSomething = true;
            if (impactMarks != null && markedTargets.Add(target))
                impactMarks.Place(impact);
            resolution.Enqueue(target, TargetHitSource.Shot, impactPoint: impact.point);
            if (target is not BanditTarget)
                break;
        }

        if (!hitSomething)
            GameSfx.Play(Sfx.MissedShot);

        PendingShots++;
        ResolveShot(resolution);
        return true;
    }

    private async void ResolveShot(Target.HitResolution resolution)
    {
        try
        {
            ShotFired?.Invoke();
            TargetHitResult result = await resolution.ResolveAsync();
            if (this == null)
                return;

            ShotResolved?.Invoke(result);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception, this);
        }
        finally
        {
            PendingShots--;
        }
    }

    private void NotifyMissionFailed()
    {
        if (this != null)
            MissionFailed?.Invoke();
    }

    public void LoseLife()
    {
        if (!roundOpen || LivesRemaining == 0)
            return;

        LivesRemaining--;
        LivesChanged?.Invoke(LivesRemaining);
    }

    public void StopRound()
    {
        roundOpen = false;
        SetCursorLocked(false);
    }

    private void ApplyAimRotation()
    {
        aimPivot.rotation = transform.rotation * Quaternion.Euler(pitch, yaw, 0f);
    }

    private void LockCursorForLook()
    {
        discardNextMouseDelta = true;
        SetCursorLocked(true);
    }

    public bool CanRestoreMenuCursor => roundOpen && isActiveAndEnabled && Application.isFocused;

    public void DiscardNextMouseDelta() => discardNextMouseDelta = true;

    public void RestoreMenuCursor()
    {
        if (CanRestoreMenuCursor)
            LockCursorForLook();
    }

    private static void SetCursorLocked(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}
