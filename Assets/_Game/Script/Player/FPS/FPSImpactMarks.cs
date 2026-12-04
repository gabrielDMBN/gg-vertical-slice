using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public sealed class FPSImpactMarks : MonoBehaviour
{
    [SerializeField] private Material markMaterial;
    [SerializeField, Min(0.001f)] private float diameter = 0.12f;
    [SerializeField, Min(0)] private float surfaceOffset = 0.002f;
    [SerializeField, Min(1)] private int maxMarks = 64;

    private static readonly Vector2[] QuadUvs =
        { Vector2.zero, Vector2.right, Vector2.one, Vector2.up };
    private static readonly int[] QuadIndices = { 0, 1, 2, 0, 2, 3 };
    private static readonly Color32 White = new(255, 255, 255, 255);
    private static readonly Color32[] QuadColors = { White, White, White, White };
    private readonly Queue<(GameObject mark, Mesh mesh)> marks = new();

    public void Place(RaycastHit hit)
    {
        if (markMaterial == null)
            return;

        while (marks.Count >= Mathf.Max(1, maxMarks))
            RemoveOldest();

        Transform surface = hit.collider.transform;
        Vector3 normal = hit.normal;
        Vector3 reference = Mathf.Abs(normal.y) > 0.95f ? Vector3.forward : Vector3.up;
        Vector3 right = Vector3.Cross(reference, normal).normalized * (diameter * 0.5f);
        Vector3 up = Vector3.Cross(normal, right);
        Vector3 center = hit.point + normal * surfaceOffset;

        // Build in world space before converting to the surface's local space.
        // This keeps the mark circular on colliders with non-uniform scale.
        var mesh = new Mesh { name = "Bullet Mark Quad" };
        mesh.vertices = new[]
        {
            surface.InverseTransformPoint(center - right - up),
            surface.InverseTransformPoint(center + right - up),
            surface.InverseTransformPoint(center + right + up),
            surface.InverseTransformPoint(center - right + up)
        };
        mesh.uv = QuadUvs;
        mesh.colors32 = QuadColors;
        mesh.triangles = QuadIndices;

        var mark = new GameObject("Bullet Mark");
        mark.layer = surface.gameObject.layer;
        mark.transform.SetParent(surface, false);
        mark.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = mark.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = markMaterial;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        marks.Enqueue((mark, mesh));
    }

    private void OnDestroy()
    {
        while (marks.Count > 0)
            RemoveOldest();
    }

    private void RemoveOldest()
    {
        var (mark, mesh) = marks.Dequeue();
        if (mark != null)
        {
            mark.SetActive(false);
            Destroy(mark);
        }
        Destroy(mesh);
    }
}
