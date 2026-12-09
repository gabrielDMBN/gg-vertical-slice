using Unity.Cinemachine;
using UnityEngine;

public sealed class DuelCameraZoom : CinemachineExtension
{
    [SerializeField, Min(1f)] private float zoomMultiplier = 1.25f;
    [SerializeField, Min(0.01f)] private float transitionDuration = 0.18f;

    private bool reacting;
    private bool startZoomSound;
    private float zoomProgress;

    public void SetReactionZoom(bool active)
    {
        if (reacting == active)
            return;

        reacting = active;
        startZoomSound = active;
    }

    private void Update()
    {
        float target = reacting ? 1f : 0f;
        float step = Time.deltaTime / Mathf.Max(0.01f, transitionDuration);
        float nextProgress = Mathf.MoveTowards(zoomProgress, target, step);
        if (startZoomSound && nextProgress > zoomProgress)
        {
            startZoomSound = false;
            GameSfx.Play(Sfx.DuelZoom);
        }
        zoomProgress = nextProgress;
    }

    protected override void PostPipelineStageCallback(CinemachineVirtualCameraBase vcam,
        CinemachineCore.Stage stage, ref CameraState state, float deltaTime)
    {
        if (stage != CinemachineCore.Stage.Finalize)
            return;

        float scale = Mathf.SmoothStep(1f, Mathf.Max(1f, zoomMultiplier), zoomProgress);
        state.Lens.OrthographicSize /= scale;
    }
}
