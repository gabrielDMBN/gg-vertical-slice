using UnityEngine;

public class PointsPopup : MonoBehaviour
{
    [SerializeField] private PointsPopupAnimation visual;

    private double startedAt;
    private bool playing;

    public PointsPopup Spawn(string message, Vector3 position, Transform parent = null, Color? color = null)
    {
        PointsPopup popup = Instantiate(this, position, Quaternion.identity, parent);
        popup.Play(message, color);
        return popup;
    }

    private void Start()
    {
        if (!playing)
            Play();
    }

    private void Play(string message = null, Color? color = null)
    {
        startedAt = Time.unscaledTimeAsDouble;
        playing = true;
        FaceCamera();
        visual.Begin(message, color);
    }

    private void LateUpdate()
    {
        FaceCamera();
        float elapsed = (float)(Time.unscaledTimeAsDouble - startedAt);
        visual.Sample(elapsed);
        if (elapsed >= visual.Duration)
            Destroy(gameObject);
    }

    private void FaceCamera()
    {
        Camera camera = Camera.main;
        if (camera != null)
            transform.rotation = camera.transform.rotation;
    }
}
