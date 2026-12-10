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

        return scene.path switch
        {
            "Assets/_Game/Scenes/LassoTest.unity" => lasso,
            "Assets/_Game/Scenes/DuelTest.unity" => duel,
            "Assets/_Game/Scenes/FpsTest.unity" => fps,
            _ => null
        };
    }

    private void OnDestroy() => SceneManager.sceneLoaded -= OnSceneLoaded;
}
