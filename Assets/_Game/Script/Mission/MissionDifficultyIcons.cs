using UnityEngine;

[DisallowMultipleComponent]
public sealed class MissionDifficultyIcons : MonoBehaviour
{
    [SerializeField] private GameObject icon1Fill;
    [SerializeField] private GameObject icon2Fill;
    [SerializeField] private GameObject icon3Fill;

    public void SetLevel(int level)
    {
        icon1Fill.SetActive(level >= 1);
        icon2Fill.SetActive(level >= 2);
        icon3Fill.SetActive(level >= 3);
    }
}
