using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

public sealed class GameSfx : MonoBehaviour
{
    private static GameSfx instance;
    private GameSfxCatalog catalog;
    private AudioMixerGroup effectsGroup;
    private AudioSource gameplay;
    private AudioSource interfaceAudio;
    private AudioSource ambience;
    private readonly Dictionary<Sfx, AudioSource> pitchedSources = new();

    internal void Initialize(AudioMixerGroup group)
    {
        instance = this;
        effectsGroup = group;
        catalog = Resources.Load<GameSfxCatalog>("GameSfx");
        if (catalog == null || effectsGroup == null)
        {
            Debug.LogError("GameSfx requires the GameSfx catalog and the SFX mixer group.", this);
            return;
        }

        gameplay = CreateSource(gameObject);
        interfaceAudio = CreateSource(gameObject);
        interfaceAudio.ignoreListenerPause = true;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    internal static void Play(Sfx effect)
    {
        if (instance == null || instance.gameplay == null)
            return;

        var settings = instance.catalog.GetEffect(effect);
        AudioClip clip = settings?.PickClip(instance.catalog);
        if (clip == null)
            return;

        AudioSource output = effect is Sfx.UiHover or Sfx.UiPointerHover or Sfx.UiClick or Sfx.DustTransition
            ? instance.interfaceAudio
            : instance.gameplay;
        if (settings.Pitch != 1f)
            output = instance.GetPitchedSource(effect, output.ignoreListenerPause, settings.Pitch);
        output.PlayOneShot(clip, settings.Volume);
    }

    internal static void StartLoop(ref AudioSource source, Component owner, Sfx effect)
    {
        if (instance == null || instance.gameplay == null)
            return;

        var settings = instance.catalog.GetEffect(effect);
        AudioClip clip = settings?.PickClip(instance.catalog);
        if (clip == null)
            return;

        if (source == null)
        {
            source = instance.CreateSource(owner.gameObject);
            source.loop = true;
        }
        source.volume = settings.Volume;
        source.pitch = settings.Pitch;
        if (source.clip == clip)
            return;

        source.clip = clip;
        source.Play();
    }

    internal static void StopLoop(AudioSource source)
    {
        if (source == null || source.clip == null)
            return;

        source.Stop();
        source.clip = null;
    }

    private AudioSource CreateSource(GameObject owner)
    {
        var source = owner.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.outputAudioMixerGroup = effectsGroup;
        return source;
    }

    private AudioSource GetPitchedSource(Sfx effect, bool ignoreListenerPause, float pitch)
    {
        if (!pitchedSources.TryGetValue(effect, out AudioSource source))
        {
            source = CreateSource(gameObject);
            source.ignoreListenerPause = ignoreListenerPause;
            pitchedSources.Add(effect, source);
        }

        source.pitch = pitch;
        return source;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single)
            return;

        bool isGameMap = scene.path.StartsWith("Assets/_Game/Scenes/", System.StringComparison.Ordinal)
            && !WorldFlow.IsMainMenuScene(scene)
            && scene.name is not ("Boot" or "SpriteBaking" or "TransitionTest");
        if (isGameMap)
            StartLoop(ref ambience, this, Sfx.DesertAmbience);
        else
            StopLoop(ambience);
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (instance == this)
            instance = null;
    }
}
