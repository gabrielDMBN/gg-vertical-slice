using UnityEngine;
using FractureTool.EzySlice;

namespace FractureTool
{
    public class SimpleFracture : IFractureStrategy
    {
        public Material interiorMaterial;
        public Material fragmentMaterial;
        public bool destroyOriginal = true;
        public bool autoDestroy = true;
        public float destroyAfterSeconds = 10f;
        public FractureController fractureController;

        public void Fracture(GameObject target) => TryFracture(target);

        public bool TryFracture(GameObject target)
        {
            if (!target.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null ||
                !filter.sharedMesh.isReadable)
                return false;

            Vector3 center = target.transform.TransformPoint(filter.sharedMesh.bounds.center);
            Material interior = FractureUtility.ResolveInteriorMaterial(interiorMaterial, target);
            if (!TryCut(target, center, Vector3.up, interior) &&
                !TryCut(target, center, target.transform.right, interior) &&
                !TryCut(target, center, target.transform.forward, interior))
                return false;

            if (destroyOriginal)
                Object.Destroy(target);
            else
                FractureUtility.SetSourceVisible(target, false);
            return true;
        }

        private bool TryCut(GameObject target, Vector3 center, Vector3 normal, Material interior)
        {
            SlicedHull hull = target.Slice(center, normal, interior);
            if (hull == null)
                return false;

            GameObject upper = hull.CreateUpperHull(target, interior);
            GameObject lower = hull.CreateLowerHull(target, interior);
            if (!FractureUtility.HasGeometry(upper, 0.01f, 3) || !FractureUtility.HasGeometry(lower, 0.01f, 3))
            {
                FractureUtility.DestroyFragment(upper);
                FractureUtility.DestroyFragment(lower);
                return false;
            }

            ConfigureFragment(upper, "Upper");
            ConfigureFragment(lower, "Lower");
            return true;
        }

        void ConfigureFragment(GameObject fragment, string suffix)
        {
            if (fragment == null) return;

            fragment.name = $"Fragment_Simple_{suffix}";

            if (fractureController != null)
            {
                fractureController.ConfigureUniversalFragment(fragment);
                return;
            }

            // Configure material
            if (fragmentMaterial != null)
            {
                MeshRenderer mr = fragment.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    Material[] mats = mr.sharedMaterials;
                    mats[0] = fragmentMaterial;
                    mr.sharedMaterials = mats;
                }
            }

            // Configure collider
            FractureUtility.AddFragmentCollider(fragment);

            // Configure physics
            Rigidbody rb = fragment.AddComponent<Rigidbody>();
            rb.mass = 0.3f;

            if (autoDestroy)
            {
                FragmentDestroyer destroyer = fragment.AddComponent<FragmentDestroyer>();
                destroyer.destroyAfter = destroyAfterSeconds;
            }
        }
    }
}
