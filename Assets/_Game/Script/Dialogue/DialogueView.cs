using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class DialogueView : MonoBehaviour
{
    [SerializeField] private TMP_Text lineText;
    [SerializeField] private TMP_Text speakerName;
    [SerializeField] private TMP_Text skipLabel;
    [SerializeField] private Image speakerPortrait;

    private const float MaxRevealFraction = 0.8f;
    private int characterCount;
    private float revealDuration;

    public bool IsTyping => revealDuration > 0f && lineText.maxVisibleCharacters < characterCount;

    internal void SetOverlayMaterials(Material imageMaterial, Material lineMaterial, Material speakerMaterial)
    {
        foreach (Image image in GetComponentsInChildren<Image>(includeInactive: true))
            image.material = imageMaterial;
        if (lineMaterial != null)
            lineText.fontSharedMaterial = lineMaterial;
        if (speakerMaterial != null)
        {
            speakerName.fontSharedMaterial = speakerMaterial;
            if (skipLabel != null && skipLabel.font == speakerName.font)
                skipLabel.fontSharedMaterial = speakerMaterial;
        }
    }

    public void Show(DialogueLine line, float charactersPerSecond)
    {
        DialogueSpeaker speaker = line.Speaker;
        lineText.maxVisibleCharacters = 0;
        lineText.text = line.Text;
        speakerName.text = speaker != null ? speaker.DisplayName : "";
        speakerPortrait.sprite = speaker != null ? speaker.Portrait : null;
        speakerPortrait.enabled = speakerPortrait.sprite != null;
        gameObject.SetActive(true);
        lineText.ForceMeshUpdate();
        characterCount = lineText.textInfo.characterCount;
        revealDuration = Mathf.Min(characterCount / charactersPerSecond, line.Duration * MaxRevealFraction);
    }

    public void Reveal(float elapsed)
    {
        if (lineText.maxVisibleCharacters >= characterCount)
            return;

        lineText.maxVisibleCharacters = elapsed >= revealDuration
            ? characterCount
            : Mathf.FloorToInt(characterCount * (elapsed / revealDuration));
    }

    public void Hide() => gameObject.SetActive(false);
}
