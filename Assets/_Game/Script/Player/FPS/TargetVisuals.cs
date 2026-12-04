using FractureTool;
using UnityEngine;

public sealed class TargetVisuals : MonoBehaviour
{
    private const float FragmentLifetime = 3f;

    [SerializeField] private bool useFractureTool = true;
    [SerializeField] private FractureController.FractureMode fractureMode = FractureController.FractureMode.Simple;
    [SerializeField] private MeshFilter targetMesh;

    public void PlayHit()
    {
        if (!useFractureTool || targetMesh == null || targetMesh.sharedMesh == null ||
            !targetMesh.sharedMesh.isReadable || !targetMesh.TryGetComponent(out MeshRenderer _))
            return;

        GameObject source = targetMesh.gameObject;
        var debris = new GameObject($"{name} fragments");
        source.transform.SetParent(debris.transform, true);

        var controller = source.AddComponent<FractureController>();
        controller.mode = fractureMode;
        controller.destroyOriginal = false;
        controller.destroyAfterSeconds = FragmentLifetime;
        try
        {
            controller.Fracture();
        }
        catch (System.Exception exception)
        {
            Debug.LogException(exception, this);
        }
        finally
        {
            source.SetActive(false);
            Destroy(source);
            int ignoreRaycast = LayerMask.NameToLayer("Ignore Raycast");
            foreach (Transform piece in debris.transform)
                piece.gameObject.layer = ignoreRaycast;
            Destroy(debris, FragmentLifetime + 0.1f);
        }
    }
}
