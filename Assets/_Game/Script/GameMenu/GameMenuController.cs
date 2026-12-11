using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(GameMenuView), typeof(Canvas))]
public sealed class GameMenuController : MonoBehaviour
{
    [SerializeField] private AudioMixer mixer;
    [SerializeField] private AudioMixerGroup effectsGroup;

    private static GameMenuController instance;
    private static int lastResumeFrame = -1;

    private GameMenuView view;
    private Canvas menuCanvas;
    private readonly List<Canvas> hiddenOverlayCanvases = new();
    private InputAction pauseAction;
    private InputAction cancelAction;
    private float previousTimeScale;
    private bool previousAudioPause;
    private CursorLockMode previousCursorLock;
    private bool previousCursorVisible;
    private GameObject previousSelection;
    private PlayerFPSController previousFpsPlayer;
    private CanvasMenuController mainMenuOptionsOwner;
    private bool paused;
    private int lastCommandFrame = -1;

    public static bool IsPaused => instance != null && instance.paused;
    public static bool BlocksGameplay => IsPaused || WorldFlow.IsLoading || lastResumeFrame == Time.frameCount;
    public static AudioMixerGroup EffectsGroup => instance != null ? instance.effectsGroup : null;

    internal static bool TryOpenMainMenuOptions(CanvasMenuController owner)
    {
        if (instance == null || instance.paused || instance.mainMenuOptionsOwner != null
            || !WorldFlow.IsMainMenu || WorldFlow.IsLoading)
            return false;

        instance.mainMenuOptionsOwner = owner;
        instance.ConfigureMenuCanvas(owner.gameObject.scene);
        instance.view.ShowOptions();
        return true;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
        lastResumeFrame = -1;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void CreateMenu()
    {
        var prefab = Resources.Load<GameMenuController>("GameMenuCanvas");
        if (prefab != null)
            Instantiate(prefab);
        else
            Debug.LogError("The GameMenuCanvas prefab is missing from Resources.");
    }

    private void Awake()
    {
        if (instance != null)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);
        gameObject.AddComponent<GameSfx>().Initialize(effectsGroup);
        view = GetComponent<GameMenuView>();
        menuCanvas = GetComponent<Canvas>();
        view.Hide();
        view.ResumeButton.onClick.AddListener(Resume);
        view.OptionsButton.onClick.AddListener(view.ShowOptions);
        view.QuitButton.onClick.AddListener(ReturnToMainMenu);
        view.BackButton.onClick.AddListener(BackFromOptions);
        view.MissionReturnButton.onClick.AddListener(ReturnFromMinigame);
        if (view.ResetSaveButton != null)
            view.ResetSaveButton.onClick.AddListener(ResetSave);
        view.MusicVolume.SetValueWithoutNotify(GameMenuSettings.MusicVolume);
        view.EffectsVolume.SetValueWithoutNotify(GameMenuSettings.EffectsVolume);
        view.MouseSensitivity.SetValueWithoutNotify(GameMenuSettings.MouseSensitivity);
        view.GamepadSensitivity.SetValueWithoutNotify(GameMenuSettings.GamepadSensitivity);
        view.MusicVolume.onValueChanged.AddListener(SetMusicVolume);
        view.EffectsVolume.onValueChanged.AddListener(SetEffectsVolume);
        view.MouseSensitivity.onValueChanged.AddListener(value => GameMenuSettings.MouseSensitivity = value);
        view.GamepadSensitivity.onValueChanged.AddListener(value => GameMenuSettings.GamepadSensitivity = value);
        SceneManager.activeSceneChanged += OnSceneChanged;
    }

    private void Start()
    {
        if (instance != this)
            return;

        ConfigureMenuCanvas(SceneManager.GetActiveScene());
        ApplyVolume("MusicVolume", GameMenuSettings.MusicVolume);
        ApplyVolume("EffectsVolume", GameMenuSettings.EffectsVolume);
        GetComponent<GameMusic>()?.Initialize();
        pauseAction = InputSystem.actions?.FindAction("Global/Pause");
        cancelAction = InputSystem.actions?.FindAction("UI/Cancel");
        if (pauseAction == null || cancelAction == null)
        {
            Debug.LogError("GameMenuCanvas requires Global/Pause and UI/Cancel in the project Input Actions.", this);
            return;
        }

        pauseAction.performed += OnPausePressed;
        pauseAction.Enable();
        cancelAction.performed += OnCancelPressed;
    }

    private void OnPausePressed(InputAction.CallbackContext context)
    {
        if (lastCommandFrame == Time.frameCount || WorldFlow.IsLoading)
            return;

        lastCommandFrame = Time.frameCount;
        if (WorldFlow.IsMainMenu)
        {
            if (mainMenuOptionsOwner != null)
                BackFromOptions();
            return;
        }

        if (!paused)
            Open();
        else if (view.ShowingOptions)
            BackFromOptions();
        else
            Resume();
    }

    private void OnCancelPressed(InputAction.CallbackContext context)
    {
        // Esc belongs to the global action even if the UI Cancel binding also matches it.
        bool isEscape = context.control.device is Keyboard keyboard && context.control == keyboard.escapeKey;
        if ((paused || mainMenuOptionsOwner != null) && !isEscape)
            OnPausePressed(context);
    }

    private void Open()
    {
        if (WorldFlow.IsLoading || FindFirstObjectByType<DuelMinigameManager>()?.IsShowingReactionPrompt == true)
            return;

        Scene scene = SceneManager.GetActiveScene();
        ConfigureMenuCanvas(scene);
        previousTimeScale = Time.timeScale;
        previousAudioPause = AudioListener.pause;
        previousCursorLock = Cursor.lockState;
        previousCursorVisible = Cursor.visible;
        previousSelection = EventSystem.current?.currentSelectedGameObject;
        previousFpsPlayer = FindFirstObjectByType<PlayerFPSController>();

        paused = true;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        HideSceneOverlays(scene);
        view.ShowMain(WorldFlow.CanReturnFromMinigame);
    }

    private void ReturnFromMinigame()
    {
        if (paused)
            WorldFlow.TryReturnFromMinigame();
    }

    private void ResetSave()
    {
        if (!paused && mainMenuOptionsOwner == null)
            return;

        if (WorldFlow.TryResetSave() && mainMenuOptionsOwner != null)
            BackFromOptions();
    }

    private void BackFromOptions()
    {
        if (WorldFlow.IsLoading)
            return;

        if (paused)
            view.ShowMain(WorldFlow.CanReturnFromMinigame, returningFromOptions: true);
        else if (mainMenuOptionsOwner != null)
        {
            var owner = mainMenuOptionsOwner;
            ClearMainMenuOptions();
            owner.ReturnFromOptions();
        }
    }

    private void ClearMainMenuOptions()
    {
        mainMenuOptionsOwner = null;
        view.Hide();
        PlayerPrefs.Save();
    }

    private void Resume()
    {
        if (!WorldFlow.IsLoading)
            Close(restoreSceneState: true);
    }

    private void Close(bool restoreSceneState)
    {
        if (!paused)
            return;

        paused = false;
        lastResumeFrame = Time.frameCount;
        Time.timeScale = previousTimeScale;
        AudioListener.pause = previousAudioPause;
        view.Hide();
        RestoreSceneOverlays();
        PlayerPrefs.Save();

        if (restoreSceneState)
        {
            if (previousFpsPlayer == null || previousFpsPlayer.CanRestoreMenuCursor)
            {
                Cursor.lockState = previousCursorLock;
                Cursor.visible = previousCursorVisible;
                if (previousCursorLock == CursorLockMode.Locked && previousFpsPlayer != null)
                    previousFpsPlayer.DiscardNextMouseDelta();
            }

            var events = EventSystem.current;
            if (events != null)
                events.SetSelectedGameObject(previousSelection != null && previousSelection.activeInHierarchy
                    ? previousSelection : null);
        }

        previousSelection = null;
        previousFpsPlayer = null;
    }

    private void ConfigureMenuCanvas(Scene scene)
    {
        Camera camera = Camera.main;
        if (camera != null && camera.isActiveAndEnabled && camera.gameObject.scene == scene
            && camera.farClipPlane > camera.nearClipPlane)
        {
            menuCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            menuCanvas.worldCamera = camera;
            float clipRange = camera.farClipPlane - camera.nearClipPlane;
            menuCanvas.planeDistance = camera.nearClipPlane + Mathf.Min(0.1f, clipRange * 0.5f);
        }
        else
        {
            menuCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            menuCanvas.worldCamera = null;
        }
    }

    private void HideSceneOverlays(Scene scene)
    {
        if (menuCanvas.renderMode != RenderMode.ScreenSpaceCamera)
            return;

        foreach (GameObject root in scene.GetRootGameObjects())
        foreach (Canvas canvas in root.GetComponentsInChildren<Canvas>())
        {
            if (!canvas.isRootCanvas || !canvas.isActiveAndEnabled
                || canvas.renderMode != RenderMode.ScreenSpaceOverlay)
                continue;

            hiddenOverlayCanvases.Add(canvas);
            canvas.enabled = false;
        }
    }

    private void RestoreSceneOverlays()
    {
        foreach (Canvas canvas in hiddenOverlayCanvases)
        {
            if (canvas != null)
                canvas.enabled = true;
        }
        hiddenOverlayCanvases.Clear();
    }

    private void OnSceneChanged(Scene previous, Scene next)
    {
        ConfigureMenuCanvas(next);
        if (WorldFlow.IsMainMenuScene(previous))
            ClearMainMenuOptions();

        if (!paused)
            return;

        Close(restoreSceneState: false);
        var fps = FindFirstObjectByType<PlayerFPSController>();
        if (fps != null && fps.gameObject.scene == next)
            fps.RestoreMenuCursor();
    }

    private void SetMusicVolume(float value)
    {
        GameMenuSettings.MusicVolume = value;
        ApplyVolume("MusicVolume", value);
    }

    private void SetEffectsVolume(float value)
    {
        GameMenuSettings.EffectsVolume = value;
        ApplyVolume("EffectsVolume", value);
    }

    private void ApplyVolume(string parameter, float percentage)
    {
        float decibels = percentage <= 0f ? -80f : 20f * Mathf.Log10(percentage / 100f);
        if (mixer == null || !mixer.SetFloat(parameter, decibels))
            Debug.LogError($"Could not set audio mixer parameter {parameter}.", this);
    }

    private void ReturnToMainMenu()
    {
        if (paused && !WorldFlow.TryReturnToMainMenu() && !WorldFlow.IsLoading)
            Debug.LogError("Could not load the configured main menu scene.", this);
    }

    private void OnDestroy()
    {
        if (instance != this)
            return;

        Close(restoreSceneState: true);
        if (mainMenuOptionsOwner != null)
            ClearMainMenuOptions();
        if (pauseAction != null)
            pauseAction.performed -= OnPausePressed;
        if (cancelAction != null)
            cancelAction.performed -= OnCancelPressed;
        SceneManager.activeSceneChanged -= OnSceneChanged;
        instance = null;
    }
}
