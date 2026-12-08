using TMPro;
using UnityEngine;

public sealed class FPSHudView : MonoBehaviour
{
    [SerializeField] private TMP_Text ammo;
    [SerializeField] private TMP_Text lives;
    [SerializeField] private TMP_Text score;
    [SerializeField] private TMP_Text finalScore;
    [SerializeField] private TMP_Text record;
    [SerializeField] private TMP_Text ammoBonus;
    [SerializeField] private GameObject playing;
    [SerializeField] private GameObject crosshair;
    [SerializeField] private GameObject victory;
    [SerializeField] private GameObject defeat;

    public void ShowPlaying()
    {
        gameObject.SetActive(true);
        playing.SetActive(true);
        crosshair.SetActive(true);
        victory.SetActive(false);
        defeat.SetActive(false);
    }

    public void UpdateValues(int ammoRemaining, int livesRemaining, int currentScore)
    {
        ammo.text = ammoRemaining.ToString();
        lives.text = livesRemaining.ToString();
        score.text = currentScore.ToString();
    }

    public void ShowResult(bool lost, int points, int bonus, int bestScore)
    {
        finalScore.text = points.ToString();
        record.text = bestScore.ToString();
        ammoBonus.text = bonus.ToString();
        playing.SetActive(false);
        crosshair.SetActive(false);
        victory.SetActive(!lost);
        defeat.SetActive(lost);
    }
}
