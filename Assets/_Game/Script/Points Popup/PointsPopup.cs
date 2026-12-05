using TMPro;
using UnityEngine;

public class PointsPopup : MonoBehaviour
{
    [SerializeField] private TMP_Text label;
    [SerializeField, Min(0.01f)] private float lifetime = 1f;

    private float elapsed;

    public PointsPopup Spawn(string message, Vector3 position, Transform parent = null, Color? color = null)
    {
        if (label == null)
        {
            Debug.LogWarning("Assign a TextMeshPro label to the points popup prefab.", this);
            return null;
        }

        PointsPopup popup = Instantiate(this, position, Quaternion.identity, parent);
        popup.label.text = message;
        if (color.HasValue)
            popup.label.color = color.Value;
        popup.FaceCamera();
        return popup;
    }

    private void LateUpdate()
    {
        elapsed += Time.unscaledDeltaTime;
        if (elapsed >= lifetime)
        {
            Destroy(gameObject);
            return;
        }

        FaceCamera();
        Animate(elapsed / lifetime);
    }

    private void FaceCamera()
    {
        Camera camera = Camera.main;
        if (camera != null)
            transform.rotation = camera.transform.rotation;
    }

    protected virtual void Animate(float progress) { }
}
