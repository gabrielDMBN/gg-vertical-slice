using UnityEngine;

public class PointsPopup : MonoBehaviour
{
    [SerializeField] private PointsPopupAnimation visual;

    private double lastSampleTime;
    private float elapsed;
    private bool playing;

    public PointsPopup Spawn(string message, Vector3 position, Transform parent = null, Color? color = null,
        int pointsDelta = 0)
    {
        PointsPopup popup = Instantiate(this, position, Quaternion.identity, parent);
        popup.Play(message, color);
        if (pointsDelta != 0)
            GameSfx.Play(pointsDelta > 0 ? Sfx.PointsGained : Sfx.PointsLost);
        return popup;
    }

    private void Start()
    {
        if (!playing)
            Play();
    }

    private void Play(string message = null, Color? color = null)
    {
        lastSampleTime = Time.unscaledTimeAsDouble;
        playing = true;
        FaceCamera();
        visual.Begin(message, color);
    }

    private void LateUpdate()
    {
        double now = Time.unscaledTimeAsDouble;
        float deltaTime = (float)(now - lastSampleTime);
        lastSampleTime = now;
        if (GameMenuController.BlocksGameplay)
            return;

        FaceCamera();
        elapsed += deltaTime;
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
