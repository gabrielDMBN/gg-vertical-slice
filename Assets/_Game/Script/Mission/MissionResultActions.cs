using UnityEngine;
using UnityEngine.UI;

public sealed class MissionResultActions : MonoBehaviour
{
    [SerializeField] private Button retryButton;
    [SerializeField] private Button exitButton;

    private void Awake()
    {
        retryButton.onClick.AddListener(Retry);
        exitButton.onClick.AddListener(Exit);

        Navigation exitNavigation = exitButton.navigation;
        exitNavigation.selectOnUp = retryButton;
        exitButton.navigation = exitNavigation;
    }

    private void OnEnable()
    {
        retryButton.interactable = true;
        exitButton.interactable = WorldFlow.CanReturnFromMinigame;

        Navigation retryNavigation = retryButton.navigation;
        retryNavigation.selectOnDown = exitButton.interactable ? exitButton : null;
        retryButton.navigation = retryNavigation;
        retryButton.Select();
    }

    private void Retry()
    {
        if (!GameMenuController.BlocksGameplay && WorldFlow.TryRestartMinigame(gameObject.scene.path))
            DisableButtons();
    }

    private void Exit()
    {
        if (!GameMenuController.BlocksGameplay && WorldFlow.TryReturnFromMinigame())
            DisableButtons();
    }

    private void DisableButtons()
    {
        retryButton.interactable = false;
        exitButton.interactable = false;
    }
}
