using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class MissionPanelView : MonoBehaviour
{
    [SerializeField] private TMP_Text title;
    [SerializeField] private TMP_Text description;
    [SerializeField] private MissionDifficultyIcons difficultyIcons;
    [SerializeField] private TMP_Text bestScore;
    [SerializeField] private GameObject completedStamp;
    [SerializeField] private Image artwork;
    [SerializeField] private TMP_Text missionType;
    [SerializeField] private Image typeIcon;
    [SerializeField] private Button closeButton;
    [SerializeField] private Button playButton;
    [SerializeField] private TMP_Text playLabel;

    public Button CloseButton => closeButton;
    public Button PlayButton => playButton;

    public void Show(Mission mission, bool canPlay)
    {
        title.text = mission.MissionName;
        description.text = mission.Description;
        if (difficultyIcons != null)
            difficultyIcons.SetLevel(mission.Difficulty);
        bestScore.text = mission.BestScore.ToString();
        if (completedStamp != null)
            completedStamp.SetActive(mission.HasRecord);
        missionType.text = mission.MissionType;
        artwork.sprite = mission.Image;
        artwork.enabled = mission.Image != null;
        typeIcon.sprite = mission.TypeIcon;
        typeIcon.enabled = mission.TypeIcon != null;
        closeButton.interactable = true;
        SetPlayState(canPlay, canPlay ? "Jogar" : "Cena indisponível");
        gameObject.SetActive(true);
        closeButton.Select();
    }

    public void RestoreFocus()
    {
        EventSystem events = EventSystem.current;
        if (events != null && events.currentSelectedGameObject == null)
            closeButton.Select();
    }

    public void SetPlayState(bool canPlay, string label)
    {
        playButton.interactable = canPlay;
        playLabel.text = label;
        Navigation navigation = closeButton.navigation;
        navigation.selectOnDown = canPlay ? playButton : null;
        closeButton.navigation = navigation;
    }

    public void Hide()
    {
        EventSystem events = EventSystem.current;
        GameObject selected = events != null ? events.currentSelectedGameObject : null;
        if (selected != null && selected.transform.IsChildOf(transform))
            events.SetSelectedGameObject(null);
        gameObject.SetActive(false);
    }
}
