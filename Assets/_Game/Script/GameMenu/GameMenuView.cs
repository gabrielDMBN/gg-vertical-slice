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
    [SerializeField] private Button missionReturnButton;
    [SerializeField] private Button resetSaveButton;
    [SerializeField] private Slider musicVolume;
    [SerializeField] private Slider effectsVolume;
    [SerializeField] private Slider mouseSensitivity;
    [SerializeField] private Slider gamepadSensitivity;

    public Button ResumeButton => resumeButton;
    public Button OptionsButton => optionsButton;
    public Button QuitButton => quitButton;
    public Button BackButton => backButton;
    public Button MissionReturnButton => missionReturnButton;
    public Button ResetSaveButton => resetSaveButton;
    public Slider MusicVolume => musicVolume;
    public Slider EffectsVolume => effectsVolume;
    public Slider MouseSensitivity => mouseSensitivity;
    public Slider GamepadSensitivity => gamepadSensitivity;
    public bool ShowingOptions => optionsPage.activeSelf;

    public void ShowMain(bool showMissionReturn, bool returningFromOptions = false)
    {
        missionReturnButton.gameObject.SetActive(showMissionReturn);
        var optionsNavigation = optionsButton.navigation;
        optionsNavigation.selectOnDown = showMissionReturn ? missionReturnButton : quitButton;
        optionsButton.navigation = optionsNavigation;
        var quitNavigation = quitButton.navigation;
        quitNavigation.selectOnUp = showMissionReturn ? missionReturnButton : optionsButton;
        quitButton.navigation = quitNavigation;
        panel.SetActive(true);
        optionsPage.SetActive(false);
        mainPage.SetActive(true);
        (returningFromOptions ? optionsButton : resumeButton).Select();
    }

    public void ShowOptions()
    {
        mainPage.SetActive(false);
        optionsPage.SetActive(true);
        panel.SetActive(true);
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
