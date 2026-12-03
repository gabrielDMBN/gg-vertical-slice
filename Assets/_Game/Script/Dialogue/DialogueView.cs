using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class DialogueView : MonoBehaviour
{
    [SerializeField] private TMP_Text lineText;
    [SerializeField] private TMP_Text speakerName;
    [SerializeField] private Image speakerPortrait;

    public void Show(DialogueLine line)
    {
        DialogueSpeaker speaker = line.Speaker;
        lineText.text = line.Text;
        speakerName.text = speaker != null ? speaker.DisplayName : "";
        speakerPortrait.sprite = speaker != null ? speaker.Portrait : null;
        speakerPortrait.enabled = speakerPortrait.sprite != null;
        gameObject.SetActive(true);
    }

    public void Hide() => gameObject.SetActive(false);
}
