using UnityEngine;
using UnityEngine.UI;

public static class MissionResultReturn
{
    public static void Show(Transform hud)
    {
        if (!WorldFlow.CanReturnFromMinigame)
            return;

        Button prefab = Resources.Load<Button>("MissionResultReturn");
        if (prefab == null)
        {
            Debug.LogError("MissionResultReturn is missing from Resources.", hud);
            return;
        }

        Button button = Object.Instantiate(prefab, hud, false);
        button.onClick.AddListener(() =>
        {
            if (!GameMenuController.BlocksGameplay && WorldFlow.TryReturnFromMinigame())
                button.interactable = false;
        });
        button.Select();
    }
}
