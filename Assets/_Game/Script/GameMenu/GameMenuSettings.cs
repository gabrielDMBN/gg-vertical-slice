using UnityEngine;

public static class GameMenuSettings
{
    private const string MusicKey = "settings.volume.music";
    private const string EffectsKey = "settings.volume.effects";
    private const string MouseKey = "settings.sensitivity.mouse";
    private const string GamepadKey = "settings.sensitivity.gamepad";

    public static float MusicVolume
    {
        get => Mathf.Clamp(PlayerPrefs.GetFloat(MusicKey, 100f), 0f, 100f);
        set => PlayerPrefs.SetFloat(MusicKey, Mathf.Clamp(value, 0f, 100f));
    }

    public static float EffectsVolume
    {
        get => Mathf.Clamp(PlayerPrefs.GetFloat(EffectsKey, 100f), 0f, 100f);
        set => PlayerPrefs.SetFloat(EffectsKey, Mathf.Clamp(value, 0f, 100f));
    }

    public static float MouseSensitivity
    {
        get => GetMouseSensitivity(25f);
        set => PlayerPrefs.SetFloat(MouseKey, Mathf.Clamp(value, 1f, 100f));
    }

    public static float GamepadSensitivity
    {
        get => GetGamepadSensitivity(50f);
        set => PlayerPrefs.SetFloat(GamepadKey, Mathf.Clamp(value, 1f, 100f));
    }

    public static float GetMouseSensitivity(float fallback) => Mathf.Clamp(PlayerPrefs.GetFloat(MouseKey, fallback), 1f, 100f);
    public static float GetGamepadSensitivity(float fallback) => Mathf.Clamp(PlayerPrefs.GetFloat(GamepadKey, fallback), 1f, 100f);
}
