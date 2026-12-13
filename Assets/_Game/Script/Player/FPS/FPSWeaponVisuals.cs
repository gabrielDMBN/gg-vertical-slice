using UnityEngine;

public sealed class FPSWeaponVisuals : MonoBehaviour
{
    [SerializeField] private PlayerFPSController player;
    [SerializeField] private Transform aim;
    [SerializeField, Min(0)] private float followSpeed = 16f;
    [SerializeField, Tooltip("Optional position and rotation for the weapon while aiming. Place the marker under FPS Aim.")]
    private Transform aimPose;

    [Header("Muzzle Effects")]
    [SerializeField] private Transform muzzlePoint;
    [SerializeField] private GameObject muzzleExplosion;
    [SerializeField] private GameObject muzzleSmoke;
    [SerializeField, Min(0.1f)] private float muzzleEffectLifetime = 4f;

    [Header("Recoil")]
    [SerializeField, Min(0)] private float recoilIntensity = 1f;
    [SerializeField, Min(0)] private float recoilLift = 0.12f;
    [SerializeField, Min(0)] private float recoilBack = 0.09f;
    [SerializeField, Min(0)] private float recoilPitch = 32f;
    [SerializeField, Min(0.001f)] private float kickDuration = 0.045f;
    [SerializeField, Min(0.001f)] private float returnDuration = 0.20f;

    private Vector3 positionOffset;
    private Quaternion rotationOffset;
    private Vector3 followPosition;
    private Quaternion followRotation;
    private float lastShotTime = float.NegativeInfinity;
    private float startingRecoil;

    private void Awake()
    {
        positionOffset = aim.InverseTransformPoint(transform.position);
        rotationOffset = Quaternion.Inverse(aim.rotation) * transform.rotation;
    }

    private void OnEnable()
    {
        followPosition = aim.TransformPoint(positionOffset);
        followRotation = aim.rotation;
        player.ShotFired += OnShot;
    }
    private void OnDisable() => player.ShotFired -= OnShot;

    private void LateUpdate()
    {
        Vector3 targetPosition = aim.TransformPoint(positionOffset);
        Quaternion targetRotationOffset = rotationOffset;
        if (aimPose != null && player.AimBlend > 0f)
        {
            targetPosition = Vector3.Lerp(targetPosition, aimPose.position, player.AimBlend);
            Quaternion aimRotationOffset = Quaternion.Inverse(aim.rotation) * aimPose.rotation;
            targetRotationOffset = Quaternion.Slerp(rotationOffset, aimRotationOffset, player.AimBlend);
        }

        float blend = followSpeed > 0f ? 1f - Mathf.Exp(-followSpeed * Time.deltaTime) : 1f;
        followPosition = Vector3.Lerp(followPosition, targetPosition, blend);
        followRotation = Quaternion.Slerp(followRotation, aim.rotation, blend);

        float recoil = RecoilAmount() * recoilIntensity;
        Vector3 kickOffset = new Vector3(0f, recoilLift, -recoilBack) * recoil;
        Quaternion kickRotation = Quaternion.AngleAxis(-recoilPitch * recoil, Vector3.right);
        transform.SetPositionAndRotation(
            followPosition + followRotation * kickOffset,
            followRotation * kickRotation * targetRotationOffset);
    }

    private void OnShot()
    {
        startingRecoil = RecoilAmount();
        lastShotTime = Time.time;
        SpawnMuzzleEffect(muzzleExplosion);
        SpawnMuzzleEffect(muzzleSmoke);
    }

    private void SpawnMuzzleEffect(GameObject prefab)
    {
        if (muzzlePoint == null || prefab == null)
            return;

        GameObject effect = Instantiate(prefab, muzzlePoint.position, muzzlePoint.rotation, muzzlePoint);
        foreach (ParticleSystem particles in effect.GetComponentsInChildren<ParticleSystem>())
        {
            var main = particles.main;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
        }
        Destroy(effect, muzzleEffectLifetime);
    }

    private float RecoilAmount()
    {
        float elapsed = Time.time - lastShotTime;
        if (elapsed < kickDuration)
            return Mathf.Lerp(startingRecoil, 1f, elapsed / kickDuration);

        return Mathf.SmoothStep(1f, 0f, (elapsed - kickDuration) / returnDuration);
    }
}
