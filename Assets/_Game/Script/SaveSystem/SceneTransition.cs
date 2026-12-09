using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

public sealed class SceneTransition : MonoBehaviour
{
    [SerializeField] private GameObject panel;
    [SerializeField] private AnimationClip dustRise;
    [SerializeField] private AnimationClip dustFall;

    private static SceneTransition instance;
    private bool busy;
    private EventSystem navigationOwner;
    private bool previousNavigation;

    internal static bool IsBusy => instance != null && instance.busy;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        SceneManager.sceneLoaded -= RevealInitialScene;
        instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize()
    {
        var prefab = Resources.Load<SceneTransition>("SceneTransitionCanvas");
        if (prefab == null || prefab.panel == null || prefab.dustRise == null || prefab.dustFall == null)
        {
            Debug.LogError("SceneTransitionCanvas requires the TransitionPanel and both dust clips.");
            return;
        }

        instance = Instantiate(prefab);
        DontDestroyOnLoad(instance.gameObject);
        SceneManager.sceneLoaded += RevealInitialScene;
    }

    private void Awake()
    {
        // The persistent canvas samples its clips directly to hold the exact covered pose.
        if (panel.TryGetComponent(out Animator animator))
            animator.enabled = false;
        panel.SetActive(false);
    }

    private static void RevealInitialScene(Scene scene, LoadSceneMode mode)
    {
        SceneManager.sceneLoaded -= RevealInitialScene;
        if (mode == LoadSceneMode.Single && WorldFlow.IsMainMenuScene(scene) && !IsBusy)
            instance.StartCoroutine(instance.Transition(null, null));
    }

    internal static bool TryLoad(string scene, Action onLoadStarted)
    {
        if (instance == null || IsBusy || !WorldFlow.CanLoad(scene))
            return false;

        instance.StartCoroutine(instance.Transition(scene, onLoadStarted));
        return true;
    }

    private static AsyncOperation BeginSceneLoad(string scene)
    {
        try
        {
            var operation = SceneManager.LoadSceneAsync(scene, LoadSceneMode.Single);
            if (operation != null)
                return operation;

            Debug.LogError($"Could not begin loading scene '{scene}'.");
        }
        catch (Exception error)
        {
            Debug.LogException(error);
        }
        return null;
    }

    private IEnumerator Transition(string destination, Action onLoadStarted)
    {
        busy = true;
        SuspendNavigation();
        panel.SetActive(true);
        try
        {
            if (destination != null)
            {
                GameSfx.Play(Sfx.DustTransition);
                yield return Play(dustRise);
                // Render the covered pose before loading can stall the main thread.
                yield return null;
                var operation = BeginSceneLoad(destination);
                if (operation != null)
                {
                    onLoadStarted?.Invoke();
                    yield return operation;
                }
            }

            GameSfx.Play(Sfx.DustTransition);
            dustFall.SampleAnimation(panel, 0f);
            yield return null;
            yield return Play(dustFall);
        }
        finally
        {
            panel.SetActive(false);
            RestoreNavigation();
            busy = false;
        }
    }

    private IEnumerator Play(AnimationClip clip)
    {
        float elapsed = 0f;
        while (elapsed < clip.length)
        {
            clip.SampleAnimation(panel, elapsed);
            yield return null;
            // A slow frame should stretch the animation instead of skipping it.
            elapsed += Mathf.Min(Time.unscaledDeltaTime, 1f / 15f);
        }
        clip.SampleAnimation(panel, clip.length);
    }

    private void SuspendNavigation()
    {
        navigationOwner = EventSystem.current;
        if (navigationOwner == null)
            return;

        previousNavigation = navigationOwner.sendNavigationEvents;
        navigationOwner.sendNavigationEvents = false;
    }

    private void RestoreNavigation()
    {
        if (navigationOwner != null)
            navigationOwner.sendNavigationEvents = previousNavigation;
        navigationOwner = null;
    }

    private void OnDestroy() => RestoreNavigation();
}
