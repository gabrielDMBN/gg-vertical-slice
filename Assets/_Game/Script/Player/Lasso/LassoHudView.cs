using TMPro;
using UnityEngine;

public sealed class LassoHudView : MonoBehaviour
{
    [SerializeField] private GameObject playing;
    [SerializeField] private GameObject victory;
    [SerializeField] private GameObject defeat;
    [SerializeField] private TMP_Text remainingTime;
    [SerializeField] private TMP_Text remainingHorses;
    [SerializeField] private TMP_Text score;
    [SerializeField] private TMP_Text finalScore;
    [SerializeField] private TMP_Text timeBonus;
    [SerializeField] private TMP_Text record;

    public void ShowPlaying()
    {
        gameObject.SetActive(true);
        playing.SetActive(true);
        victory.SetActive(false);
        defeat.SetActive(false);
    }

    public void UpdateValues(int seconds, int horses, int points)
    {
        remainingTime.text = seconds.ToString();
        remainingHorses.text = horses.ToString();
        score.text = points.ToString();
    }

    public void ShowResult(bool won, int points, int bonus, int bestScore)
    {
        finalScore.text = points.ToString();
        timeBonus.text = bonus.ToString();
        record.text = bestScore.ToString();
        playing.SetActive(!won);
        victory.SetActive(won);
        defeat.SetActive(!won);
        MissionResultReturn.Show(transform);
    }
}
