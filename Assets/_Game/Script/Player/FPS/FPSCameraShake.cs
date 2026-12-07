using Unity.Cinemachine;
using UnityEngine;

public sealed class FPSCameraShake : CinemachineExtension
{
    private const int ShakeChannel = 1 << 8;

    [SerializeField] private PlayerFPSController player;
    [SerializeField, Min(0)] private float shotDegrees = 1.5f;
    [SerializeField, Min(0)] private float shotDuration = 0.14f;
    [SerializeField, Min(0)] private float gain = 1f;

    private const float RiseFraction = 0.2f;
    private float lastShotTime = float.NegativeInfinity;
    private float startingPitch;

    public Quaternion ShotRotation => Quaternion.AngleAxis(
        isActiveAndEnabled ? -GetShotPitch() * gain : 0f, Vector3.right);

    protected override void OnEnable()
    {
        base.OnEnable();
        if (player != null)
            player.ShotFired += PlayShot;
    }

    private void OnDisable()
    {
        if (player != null)
            player.ShotFired -= PlayShot;
        lastShotTime = float.NegativeInfinity;
    }

    public void PlayShot()
    {
        startingPitch = GetShotPitch();
        lastShotTime = Time.time;
    }

    private float GetShotPitch()
    {
        if (shotDuration <= 0f || shotDegrees <= 0f)
            return 0f;

        float progress = (Time.time - lastShotTime) / shotDuration;
        if (progress >= 1f)
            return 0f;

        return progress < RiseFraction
            ? Mathf.Lerp(startingPitch, shotDegrees, progress / RiseFraction)
            : Mathf.SmoothStep(shotDegrees, 0f, (progress - RiseFraction) / (1f - RiseFraction));
    }

    public static void EmitExplosion(Vector3 position, float degrees, float duration, float range)
    {
        if (degrees <= 0f || duration <= 0f || range <= 0f)
            return;

        var impulse = new CinemachineImpulseDefinition
        {
            ImpulseChannel = ShakeChannel,
            ImpulseShape = CinemachineImpulseDefinition.ImpulseShapes.Explosion,
            ImpulseType = CinemachineImpulseDefinition.ImpulseTypes.Dissipating,
            ImpulseDuration = duration,
            DissipationDistance = range,
            DissipationRate = 0.5f
        };
        impulse.CreateEvent(position, Vector3.forward * degrees);
    }

    protected override void PostPipelineStageCallback(CinemachineVirtualCameraBase vcam,
        CinemachineCore.Stage stage, ref CameraState state, float deltaTime)
    {
        if (stage != CinemachineCore.Stage.Finalize || gain <= 0f)
            return;

        state.OrientationCorrection *= ShotRotation;
        if (CinemachineImpulseManager.Instance.GetImpulseAt(state.GetFinalPosition(), false,
                ShakeChannel, out Vector3 signal, out _))
        {
            // Use the impulse as roll so the optical axis stays aligned with the aim ray.
            state.OrientationCorrection *= Quaternion.AngleAxis(signal.z * gain, Vector3.forward);
        }
    }
}
