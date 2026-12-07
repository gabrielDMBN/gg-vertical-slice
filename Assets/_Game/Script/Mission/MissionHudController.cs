using UnityEngine;

public sealed class MissionHudController : MonoBehaviour
{
    [SerializeField] private MissionPanelView view;
    [SerializeField] private DialogueManager dialogueManager;
    private PlayerMovement player;
    private Mission mission;
    private MissionInteraction entrance;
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

    public bool TryOpen(Mission data, PlayerMovement target, MissionInteraction source)
    {
        if (GameMenuController.BlocksGameplay || !isActiveAndEnabled || BlocksWorldInteraction || view == null || data == null
            || target == null || target.IsInspectingItem)
            return false;

        mission = data;
        entrance = source;
        player = target;
        player.SetMissionMovementBlocked(true);
        view.Show(data, WorldFlow.CanLoad(data.SceneName));
        return true;
    }

    private void Close()
    {
        mission = null;
        entrance = null;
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
        if (loading || mission == null || GameMenuController.BlocksGameplay)
            return;

        string destination = mission.SceneName;
        if (!WorldFlow.CanLoad(destination))
        {
            view.SetPlayState(false, "Cena indisponível");
            view.CloseButton.Select();
            return;
        }

        if (WorldFlow.TryStartMission(destination, entrance, player))
        {
            loading = true;
            view.CloseButton.interactable = false;
            view.SetPlayState(false, "Carregando…");
        }
        else
        {
            view.SetPlayState(true, "Tentar novamente");
        }
    }

}
