using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(260)]
[RequireComponent(typeof(Canvas))]
public sealed class LassoCanvasVisual : MonoBehaviour
{
    [SerializeField] private LassoController controller;
    [SerializeField] private Image fill;
    [SerializeField] private bool alwaysVisible = true;

    private Canvas lassoCanvas;
    private Sprite solidFillSprite;

    private void Awake()
    {
        lassoCanvas = GetComponent<Canvas>();
        if (controller == null || fill == null)
        {
            Debug.LogError("LassoCanvasVisual requires a lasso controller and a fill image.", this);
            enabled = false;
            return;
        }

        if (fill.sprite == null)
        {
            Texture2D white = Texture2D.whiteTexture;
            solidFillSprite = Sprite.Create(white, new Rect(0f, 0f, white.width, white.height),
                new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            fill.sprite = solidFillSprite;
        }
    }

    private void OnEnable() => Refresh();

    private void LateUpdate() => Refresh();

    private void Refresh()
    {
        bool isCharging = controller != null && controller.IsCharging;
        float charge = isCharging ? controller.ChargeProgress : 0f;
        fill.fillAmount = charge;
        fill.color = ColorForCharge(charge);

        bool visible = alwaysVisible || isCharging;
        if (lassoCanvas.enabled != visible)
            lassoCanvas.enabled = visible;
    }

    public static Color ColorForCharge(float charge) => charge <= 0.5f
        ? Color.Lerp(Color.red, Color.yellow, charge * 2f)
        : Color.Lerp(Color.yellow, Color.green, charge * 2f - 1f);

    private void OnDisable()
    {
        if (lassoCanvas != null)
            lassoCanvas.enabled = false;
    }

    private void OnDestroy()
    {
        if (solidFillSprite != null)
            Destroy(solidFillSprite);
    }
}
