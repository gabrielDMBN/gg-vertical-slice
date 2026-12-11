using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
public sealed class GameMusic : MonoBehaviour
{
    [SerializeField] private AudioMixerGroup musicGroup;
    [SerializeField] private AudioClip menu;
    [SerializeField] private AudioClip townAndTutorial;
    [SerializeField] private AudioClip lasso;
    [SerializeField] private AudioClip duel;
    [SerializeField] private AudioClip fps;

    private AudioSource source;

    internal void Initialize()
    {
        if (musicGroup == null)
        {
            Debug.LogError("GameMusic requires the Music mixer group.", this);
            return;
        }

        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = true;
        source.spatialBlend = 0f;
        source.ignoreListenerPause = true;
        source.outputAudioMixerGroup = musicGroup;

        SceneManager.sceneLoaded += OnSceneLoaded;
        PlayForScene(SceneManager.GetActiveScene());
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single)
            PlayForScene(scene);
    }

    private void PlayForScene(Scene scene)
    {
        AudioClip track = TrackForScene(scene);
        if (source.clip == track)
            return;

        source.Stop();
        source.clip = track;
        if (track != null)
            source.Play();
    }

    private AudioClip TrackForScene(Scene scene)
    {
        if (WorldFlow.IsMainMenuScene(scene))
            return menu;
        if (WorldFlow.IsTutorialScene(scene) || WorldFlow.IsCityScene(scene))
            return townAndTutorial;

        if (!scene.IsValid() || !scene.isLoaded)
            return null;

        GameObject[] roots = scene.GetRootGameObjects();
        if (HasActiveManager<FPSMissionSpawner>(roots))
            return fps;
        if (HasActiveManager<DuelMinigameManager>(roots))
            return duel;
        if (HasActiveManager<LassoMissionManager>(roots))
            return lasso;
        return null;
    }

    private static bool HasActiveManager<T>(GameObject[] roots) where T : MonoBehaviour
    {
        foreach (GameObject root in roots)
        foreach (T manager in root.GetComponentsInChildren<T>())
        {
            if (manager.isActiveAndEnabled)
                return true;
        }
        return false;
    }

    private void OnDestroy() => SceneManager.sceneLoaded -= OnSceneLoaded;
}
