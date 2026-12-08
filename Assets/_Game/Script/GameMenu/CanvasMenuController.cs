using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class CanvasMenuController : MonoBehaviour
{
    [SerializeField] private GameObject mainPage;
    [SerializeField] private Button playButton;
    [SerializeField] private TMP_Text playLabel;
    [SerializeField] private Button optionsButton;
    [SerializeField] private Button creditsButton;
    [SerializeField] private Button quitButton;
    [SerializeField] private GameObject creditsPage;
    [SerializeField] private Button creditsBackButton;

    private void Awake()
    {
        playButton.onClick.AddListener(Play);
        optionsButton.onClick.AddListener(OpenOptions);
        creditsButton.onClick.AddListener(OpenCredits);
        creditsBackButton.onClick.AddListener(CloseCredits);
        quitButton.onClick.AddListener(Quit);
    }

    private void Start()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        creditsPage.SetActive(false);
        ShowMain(playButton);
    }

    internal void ReturnFromOptions() => ShowMain(optionsButton);

    private void ShowMain(Button selectedButton)
    {
        playLabel.text = WorldFlow.HasSavedProgress ? "Continuar" : "Jogar";
        mainPage.SetActive(true);
        selectedButton.Select();
    }

    private void Play()
    {
        if (WorldFlow.LoadSavedWorld())
            mainPage.SetActive(false);
    }

    private void OpenOptions()
    {
        if (GameMenuController.TryOpenMainMenuOptions(this))
            mainPage.SetActive(false);
    }

    private void OpenCredits()
    {
        if (WorldFlow.IsLoading)
            return;

        mainPage.SetActive(false);
        creditsPage.SetActive(true);
        creditsBackButton.Select();
    }

    private void CloseCredits()
    {
        creditsPage.SetActive(false);
        ShowMain(creditsButton);
    }

    private void Quit()
    {
        if (WorldFlow.IsLoading)
            return;

        PlayerPrefs.Save();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
