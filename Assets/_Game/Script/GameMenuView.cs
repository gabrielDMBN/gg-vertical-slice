using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class GameMenuView : MonoBehaviour
{
    [SerializeField] private GameObject panel;
    [SerializeField] private GameObject mainPage;
    [SerializeField] private GameObject optionsPage;
    [SerializeField] private Button resumeButton;
    [SerializeField] private Button optionsButton;
    [SerializeField] private Button quitButton;
    [SerializeField] private Button backButton;
    [SerializeField] private Slider musicVolume;
    [SerializeField] private Slider effectsVolume;
    [SerializeField] private Slider mouseSensitivity;
    [SerializeField] private Slider gamepadSensitivity;

    public Button ResumeButton => resumeButton;
    public Button OptionsButton => optionsButton;
    public Button QuitButton => quitButton;
    public Button BackButton => backButton;
    public Slider MusicVolume => musicVolume;
    public Slider EffectsVolume => effectsVolume;
    public Slider MouseSensitivity => mouseSensitivity;
    public Slider GamepadSensitivity => gamepadSensitivity;
    public bool ShowingOptions => optionsPage.activeSelf;

    public void ShowMain(bool returningFromOptions = false)
    {
        panel.SetActive(true);
        optionsPage.SetActive(false);
        mainPage.SetActive(true);
        (returningFromOptions ? optionsButton : resumeButton).Select();
    }

    public void ShowOptions()
    {
        mainPage.SetActive(false);
        optionsPage.SetActive(true);
        musicVolume.Select();
    }

    public void Hide()
    {
        var events = EventSystem.current;
        var selected = events != null ? events.currentSelectedGameObject : null;
        if (selected != null && selected.transform.IsChildOf(panel.transform))
            events.SetSelectedGameObject(null);

        panel.SetActive(false);
    }
}
