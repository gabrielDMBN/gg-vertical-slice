using System;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class MissionHudController : MonoBehaviour
{
    [SerializeField] private MissionPanelView view;
    [SerializeField] private DialogueManager dialogueManager;
    private PlayerMovement player;
    private Mission mission;
    private bool loading;

    public bool BlocksWorldInteraction => mission != null || loading
        || (dialogueManager != null && dialogueManager.IsPlaying);

    private void OnEnable()
    {
        if (view == null)
            return;
        view.CloseButton.onClick.AddListener(Close);
        view.PlayButton.onClick.AddListener(Play);
        view.Hide();
    }

    private void OnDisable()
    {
        if (view != null)
        {
            view.CloseButton.onClick.RemoveListener(Close);
            view.PlayButton.onClick.RemoveListener(Play);
        }
        Close();
        loading = false;
    }

    public bool TryOpen(Mission data, PlayerMovement target)
    {
        if (GameMenuController.BlocksGameplay || !isActiveAndEnabled || BlocksWorldInteraction || view == null || data == null
            || target == null || target.IsInspectingItem)
            return false;

        mission = data;
        player = target;
        player.SetMissionMovementBlocked(true);
        view.Show(data, CanLoad(data.SceneName));
        return true;
    }

    private void Close()
    {
        mission = null;
        if (player != null)
            player.SetMissionMovementBlocked(false);
        player = null;
        if (view != null)
            view.Hide();
    }

    private void LateUpdate()
    {
        if (mission == null || GameMenuController.BlocksGameplay)
            return;
        if (player == null || view == null || !view.isActiveAndEnabled)
            Close();
        else if (!loading)
            view.RestoreFocus();
    }

    private void Play()
    {
        if (loading || mission == null)
            return;

        string destination = mission.SceneName;
        if (!CanLoad(destination))
        {
            view.SetPlayState(false, "Cena indisponível");
            view.CloseButton.Select();
            return;
        }

        loading = true;
        try
        {
            if (SceneManager.LoadSceneAsync(destination) == null)
                throw new InvalidOperationException($"Não foi possível carregar a cena {destination}.");
            view.CloseButton.interactable = false;
            view.SetPlayState(false, "Carregando…");
        }
        catch (Exception error)
        {
            loading = false;
            Debug.LogException(error, this);
            view.SetPlayState(true, "Tentar novamente");
        }
    }

    private static bool CanLoad(string scene) =>
        !string.IsNullOrWhiteSpace(scene) && Application.CanStreamedLevelBeLoaded(scene);
}
