using TMPro;
using UnityEngine;

public sealed class DuelHudView : MonoBehaviour
{
    [SerializeField] private GameObject playing;
    [SerializeField] private GameObject victory;
    [SerializeField] private GameObject defeat;
    [SerializeField] private TMP_Text lives;
    [SerializeField] private TMP_Text shots;
    [SerializeField] private TMP_Text score;
    [SerializeField] private TMP_Text finalScore;
    [SerializeField] private TMP_Text record;

    public void ShowPlaying()
    {
        gameObject.SetActive(true);
        playing.SetActive(true);
        victory.SetActive(false);
        defeat.SetActive(false);
    }

    public void UpdateValues(int remainingLives, int remainingShots, int points)
    {
        lives.text = remainingLives.ToString();
        shots.text = remainingShots.ToString();
        score.text = points.ToString();
    }

    public void ShowResult(bool won, int points, int bestScore)
    {
        finalScore.text = points.ToString();
        record.text = bestScore.ToString();
        playing.SetActive(!won);
        victory.SetActive(won);
        defeat.SetActive(!won);
        MissionResultReturn.Show(transform);
    }
}
