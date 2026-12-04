using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SpriteBaker
{
    internal sealed class EditSkinnedMeshes : IDisposable
    {
        readonly List<PoseMesh> meshes = new();
        readonly MaterialPropertyBlock properties = new();

        internal EditSkinnedMeshes(GameObject model)
        {
            try
            {
                foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (skin.sharedMesh) meshes.Add(new PoseMesh(skin));
            }
            catch { Dispose(); throw; }
        }

        internal void Apply()
        {
            foreach (var item in meshes)
            {
                var skin = item.Source;
                if (!skin || !skin.enabled || !skin.gameObject.activeInHierarchy || skin.forceRenderingOff || !skin.sharedMesh)
                    continue;
                var renderer = item.Renderer;
                skin.BakeMesh(item.Mesh, false);
                item.Mesh.RecalculateBounds();
                renderer.localBounds = item.Mesh.bounds;
                renderer.gameObject.layer = skin.gameObject.layer;
                var materials = skin.sharedMaterials;
                renderer.sharedMaterials = materials;
                renderer.shadowCastingMode = skin.shadowCastingMode;
                renderer.receiveShadows = skin.receiveShadows;
                renderer.renderingLayerMask = skin.renderingLayerMask;
                renderer.rendererPriority = skin.rendererPriority;
                renderer.sortingLayerID = skin.sortingLayerID;
                renderer.sortingOrder = skin.sortingOrder;
                renderer.probeAnchor = skin.probeAnchor;
                renderer.lightProbeUsage = skin.lightProbeUsage;
                renderer.reflectionProbeUsage = skin.reflectionProbeUsage;
                renderer.allowOcclusionWhenDynamic = skin.allowOcclusionWhenDynamic;
                skin.GetPropertyBlock(properties);
                renderer.SetPropertyBlock(properties);
                for (int index = 0; index < materials.Length; index++)
                {
                    skin.GetPropertyBlock(properties, index);
                    renderer.SetPropertyBlock(properties, index);
                }
                skin.forceRenderingOff = true;
                renderer.enabled = true;
            }
        }

        internal void Restore()
        {
            foreach (var item in meshes)
            {
                if (!item.Renderer || !item.Renderer.enabled) continue;
                item.Renderer.enabled = false;
                if (item.Source) item.Source.forceRenderingOff = false;
            }
        }

        public void Dispose()
        {
            Restore();
            foreach (var item in meshes)
            {
                if (item.Renderer) Object.DestroyImmediate(item.Renderer.gameObject);
                if (item.Mesh) Object.DestroyImmediate(item.Mesh);
            }
            meshes.Clear();
        }

        sealed class PoseMesh
        {
            internal readonly SkinnedMeshRenderer Source;
            internal readonly MeshRenderer Renderer;
            internal readonly Mesh Mesh;

            internal PoseMesh(SkinnedMeshRenderer source)
            {
                Source = source;
                var item = new GameObject("Sprite Baker Pose") { hideFlags = HideFlags.HideAndDontSave };
                item.transform.SetParent(source.transform, false);
                Renderer = item.AddComponent<MeshRenderer>();
                Renderer.enabled = false;
                Mesh = new Mesh { hideFlags = HideFlags.HideAndDontSave };
                item.AddComponent<MeshFilter>().sharedMesh = Mesh;
            }
        }
    }
}
