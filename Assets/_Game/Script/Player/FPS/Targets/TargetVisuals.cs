using FractureTool;
using UnityEngine;

public sealed class TargetVisuals : MonoBehaviour
{
    private const float FragmentLifetime = 3f;
    private static readonly int SpawnTrigger = Animator.StringToHash("spawn");
    private static readonly int DespawnTrigger = Animator.StringToHash("despawn");

    [SerializeField] private AnimationClip despawnClip;
    [SerializeField] private bool useFractureTool = true;
    [SerializeField] private FractureController.FractureMode fractureMode = FractureController.FractureMode.Simple;
    [SerializeField] private MeshFilter targetMesh;
    [SerializeField] private MeshFilter fractureMesh;
    [Tooltip("Optional material for the cut faces. Leave empty to use the fracture mesh's material.")]
    [SerializeField] private Material interiorMaterial;

    private Animator animator;
    private bool isWoodenTarget;

    public Vector3 PopupAnchor
    {
        get
        {
            if (targetMesh == null || !targetMesh.TryGetComponent(out MeshRenderer renderer))
                return transform.position;

            Bounds bounds = renderer.bounds;
            return new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
        }
    }

    public float DespawnDuration => animator != null && animator.isActiveAndEnabled && despawnClip != null
        ? despawnClip.length
        : 0f;

    private void Awake()
    {
        isWoodenTarget = GetComponent<Target>() is BanditTarget or HostageTarget;
        foreach (Animator child in GetComponentsInChildren<Animator>(true))
        {
            if (child.gameObject != gameObject && child.runtimeAnimatorController != null)
            {
                animator = child;
                break;
            }
        }
    }

    private void OnEnable()
    {
        if (animator == null)
            return;

        animator.ResetTrigger(DespawnTrigger);
        animator.SetTrigger(SpawnTrigger);
        if (isWoodenTarget && animator.isActiveAndEnabled)
            GameSfx.Play(Sfx.WoodMove);
    }

    public void PlayDespawn()
    {
        animator.ResetTrigger(SpawnTrigger);
        animator.SetTrigger(DespawnTrigger);
        if (isWoodenTarget)
            GameSfx.Play(Sfx.WoodMove);
    }

    public void PlayHit()
    {
        if (isWoodenTarget)
            GameSfx.Play(Sfx.WoodBreak);

        if (!useFractureTool)
            return;

        MeshRenderer originalRenderer = targetMesh != null ? targetMesh.GetComponent<MeshRenderer>() : null;
        if (originalRenderer != null)
            originalRenderer.enabled = false;

        var debris = new GameObject($"{name} fragments");
        MeshRenderer renderer = fractureMesh != null ? fractureMesh.GetComponent<MeshRenderer>() : null;
        bool fractured = false;
        if (renderer != null && fractureMesh != targetMesh && fractureMesh.sharedMesh != null)
        {
            if (fractureMesh.sharedMesh.isReadable)
            {
                fractureMesh.gameObject.SetActive(true);
                fractured = TryFracture(debris.transform, renderer.gameObject);
            }
            else
                Debug.LogWarning($"Fracture needs Read/Write enabled on '{fractureMesh.sharedMesh.name}'. Using debris instead.", this);
        }

        if (!fractured)
            SpawnDebris(debris.transform, renderer != null ? renderer : originalRenderer);

        int ignoreRaycast = LayerMask.NameToLayer("Ignore Raycast");
        foreach (Transform piece in debris.transform)
            piece.gameObject.layer = ignoreRaycast;
        Destroy(debris, FragmentLifetime + 0.1f);
    }

    private bool TryFracture(Transform debris, GameObject source)
    {
        source.transform.SetParent(debris, true);
        var controller = source.AddComponent<FractureController>();
        controller.mode = fractureMode;
        controller.interiorMaterial = interiorMaterial;
        controller.destroyOriginal = false;
        controller.destroyAfterSeconds = FragmentLifetime;
        try
        {
            if (controller.TryFracture())
                return true;

            if (fractureMode == FractureController.FractureMode.Voronoi)
            {
                controller.mode = FractureController.FractureMode.Simple;
                return controller.TryFracture();
            }
            return false;
        }
        catch (System.Exception exception)
        {
            Debug.LogException(exception, this);
            foreach (Transform piece in debris)
            {
                if (piece.gameObject == source)
                    continue;

                piece.gameObject.SetActive(false);
                if (piece.TryGetComponent(out FragmentDestroyer _))
                    Destroy(piece.gameObject);
                else
                    FractureUtility.DestroyFragment(piece.gameObject);
            }
            return false;
        }
        finally
        {
            source.SetActive(false);
            Destroy(source);
        }
    }

    private void SpawnDebris(Transform parent, MeshRenderer sourceRenderer)
    {
        Bounds bounds = sourceRenderer != null ? sourceRenderer.bounds : new Bounds(transform.position, Vector3.one * 0.3f);
        Material[] materials = sourceRenderer != null ? sourceRenderer.sharedMaterials : System.Array.Empty<Material>();
        float size = Mathf.Clamp(bounds.size.magnitude * 0.12f, 0.015f, 0.25f);

        for (int i = 0; i < 6; i++)
        {
            Vector3 direction = Random.onUnitSphere;
            direction.y = Mathf.Abs(direction.y);
            GameObject piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
            piece.name = "Fallback debris";
            piece.transform.SetParent(parent, false);
            piece.transform.SetPositionAndRotation(bounds.center + direction * size, Random.rotation);
            piece.transform.localScale = Vector3.one * (size * Random.Range(0.5f, 1f));
            if (materials.Length > 0 && materials[i % materials.Length] != null)
                piece.GetComponent<MeshRenderer>().sharedMaterial = materials[i % materials.Length];

            Rigidbody body = piece.AddComponent<Rigidbody>();
            body.AddForce(direction * Random.Range(1.5f, 3f), ForceMode.VelocityChange);
            body.AddTorque(Random.insideUnitSphere * 5f, ForceMode.VelocityChange);
            Destroy(piece, FragmentLifetime);
        }
    }
}
