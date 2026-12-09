using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class MissionTutorialDialogue : MonoBehaviour
{
    [SerializeField] private DialogueLine line;

    private IEnumerator Start()
    {
        if (line == null || line.Mode != DialogueMode.ActiveTutorial)
        {
            Debug.LogWarning("Selecione uma fala no modo Active Tutorial para esta missão.", this);
            yield break;
        }

        DialogueManager manager = null;
        foreach (GameObject root in gameObject.scene.GetRootGameObjects())
        {
            manager = root.GetComponentInChildren<DialogueManager>();
            if (manager != null)
                break;
        }

        if (manager == null || !manager.isActiveAndEnabled)
        {
            Debug.LogWarning("A cena da missão precisa de um Dialogue Manager ativo.", this);
            yield break;
        }

        while (GameMenuController.BlocksGameplay || WorldFlow.IsLoading)
            yield return null;

        if (manager != null && !manager.TryPlayTutorial(line, typingOnly: true))
            Debug.LogWarning("Não foi possível iniciar a fala de tutorial da missão.", this);
    }
}
