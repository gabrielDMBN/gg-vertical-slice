using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace SpriteBaker
{
    internal sealed class CaptureEnvironment : IDisposable
    {
        internal GameObject Model { get; private set; }
        internal Camera Camera { get; private set; }
        internal GameObject AnimationRoot { get; private set; }
        internal Transform AnchorTransform { get; private set; }
        internal bool Live { get; private set; }
        internal bool LiveCamera { get; private set; }
        internal bool UsesLayer { get; private set; }

        readonly List<GameObject> owned = new();
        readonly Dictionary<Object, Object> renderAssets = new();
        readonly BakerOptions options;
        Scene isolatedScene;
        bool previewScene;

        internal CaptureEnvironment(BakeSelection selection, BakerOptions options, bool playing)
        {
            this.options = options;
            try
            {
                var isolated = options.stage == CaptureStage.Isolated;
                Live = playing && options.useLiveModel && !EditorUtility.IsPersistent(selection.model);
                LiveCamera = !isolated && options.useLiveCamera && selection.camera && !EditorUtility.IsPersistent(selection.camera);
                if (Live && !selection.model.activeInHierarchy)
                    throw new InvalidOperationException("Selecione uma instância ativa do modelo no Play Mode.");
                if (isolated)
                {
                    previewScene = !playing;
                    isolatedScene = previewScene ? EditorSceneManager.NewPreviewScene() :
                        SceneManager.CreateScene("Sprite Baker " + Guid.NewGuid().ToString("N"));
                }
                UsesLayer = options.isolateLayer || !previewScene && (isolated || !Live);
                if (UsesLayer && (options.layer < 0 || options.layer > 31)) throw new ArgumentException("A camada deve estar entre 0 e 31.");

                Model = Live ? selection.model : CreateModel(selection.model);
                AnimationRoot = selection.animationRoot ? Map(selection.model.transform, selection.animationRoot.transform).gameObject :
                    Model.GetComponentInChildren<Animator>(true)?.gameObject ??
                    Model.GetComponentInChildren<Animation>(true)?.gameObject ?? Model;
                if (selection.anchor) AnchorTransform = Map(selection.model.transform, selection.anchor);
                if (options.anchor == Anchor.Transform && !AnchorTransform) throw new ArgumentException("Selecione o Transform de referência dentro do modelo.");

                Camera = LiveCamera ? selection.camera : CreateCamera(selection.camera);
                if (Camera.TryGetComponent<UniversalAdditionalCameraData>(out var data) &&
                    data.renderType != CameraRenderType.Base) throw new ArgumentException("Selecione a câmera Base da stack URP.");
                if (!data && options.camera.overrideAA && options.camera.antialiasing != AntialiasingMode.None)
                    throw new ArgumentException("Para ajustar AA do URP, selecione uma câmera com Universal Additional Camera Data ou use a câmera dedicada.");

                if (previewScene && options.useSceneLight)
                {
                    foreach (var source in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                    {
                        if (!source.isActiveAndEnabled || source.gameObject.scene == isolatedScene) continue;
                        var copy = Own(new GameObject("Sprite Baker " + source.name)).AddComponent<Light>();
                        EditorUtility.CopySerialized(source, copy);
                        copy.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
                        if (source.TryGetComponent<UniversalAdditionalLightData>(out var urpLight))
                            EditorUtility.CopySerialized(urpLight, copy.gameObject.AddComponent<UniversalAdditionalLightData>());
                        if (UsesLayer)
                        {
                            // Original scene lights already illuminate the reserved layer in normal URP rendering.
                            copy.enabled = false;
                        }
                    }
                }
                if (!options.useSceneLight)
                {
                    var light = Own(new GameObject("Sprite Baker Key Light")).AddComponent<Light>();
                    light.type = LightType.Directional;
                    light.intensity = 1.25f;
                    light.transform.rotation = Quaternion.Euler(40, -35, 0);
                }
            }
            catch { Dispose(); throw; }
        }

        GameObject Own(GameObject go)
        {
            owned.Add(go);
            if (isolatedScene.IsValid() && go.scene != isolatedScene) SceneManager.MoveGameObjectToScene(go, isolatedScene);
            go.hideFlags = HideFlags.HideAndDontSave;
            return go;
        }

        GameObject CreateModel(GameObject source)
        {
            // Assign private meshes and materials before Awake, including for outline
            // scripts that write UVs or modify sharedMaterials during initialization.
            var staging = Own(new GameObject("Sprite Baker Model Setup"));
            staging.SetActive(false);
            var copy = Object.Instantiate(source, staging.transform, true);
            copy.SetActive(false);
            copy.transform.SetParent(null, true);
            Own(copy);
            Model = copy;
            copy.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
            copy.transform.localScale = source.transform.lossyScale;
            foreach (var filter in copy.GetComponentsInChildren<MeshFilter>(true))
                filter.sharedMesh = PrivateCopy(filter.sharedMesh);
            foreach (var skin in copy.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                skin.sharedMesh = PrivateCopy(skin.sharedMesh);
            foreach (var renderer in copy.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++) materials[i] = PrivateCopy(materials[i]);
                renderer.sharedMaterials = materials;
            }
            if (!EditorUtility.IsPersistent(source)) CopyRendererOverrides(source.transform);
            copy.SetActive(true);
            return copy;
        }

        T PrivateCopy<T>(T original) where T : Object
        {
            if (!original) return null;
            if (renderAssets.TryGetValue(original, out var existing)) return (T)existing;
            var copy = Object.Instantiate(original);
            copy.name = original.name;
            copy.hideFlags = HideFlags.HideAndDontSave;
            renderAssets.Add(original, copy);
            return copy;
        }

        Transform Map(Transform source, Transform child)
        {
            var path = new Stack<int>();
            while (child && child != source) { path.Push(child.GetSiblingIndex()); child = child.parent; }
            if (!child) throw new ArgumentException("A raiz de animação e o pivô de referência devem estar dentro do modelo.");
            var mapped = Model.transform;
            while (path.Count > 0) mapped = mapped.GetChild(path.Pop());
            return mapped;
        }

        void CopyRendererOverrides(Transform source)
        {
            var block = new MaterialPropertyBlock();
            foreach (var original in source.GetComponentsInChildren<Renderer>(true))
            {
                if (!original.HasPropertyBlock()) continue;
                var copy = Map(source, original.transform).GetComponent<Renderer>();
                if (!copy) continue;
                original.GetPropertyBlock(block);
                if (!block.isEmpty) copy.SetPropertyBlock(block);
                for (int i = 0; i < original.sharedMaterials.Length; i++)
                {
                    original.GetPropertyBlock(block, i);
                    if (!block.isEmpty && i < copy.sharedMaterials.Length) copy.SetPropertyBlock(block, i);
                }
            }
        }

        Camera CreateCamera(Camera source)
        {
            var camera = Own(new GameObject("Sprite Baker Camera")).AddComponent<Camera>();
            if (source)
            {
                camera.CopyFrom(source);
                camera.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
            }
            camera.enabled = false;
            if (previewScene) camera.scene = isolatedScene;
            var data = camera.GetUniversalAdditionalCameraData();
            if (source && source.TryGetComponent<UniversalAdditionalCameraData>(out var original))
            {
                EditorUtility.CopySerialized(original, data);
                if (original.renderType == CameraRenderType.Base && original.cameraStack is { } stack &&
                    data.cameraStack is { } target)
                {
                    target.Clear();
                    foreach (var overlay in stack)
                        if (overlay && overlay.isActiveAndEnabled)
                        {
                            var copy = CreateCamera(overlay);
                            copy.enabled = true;
                            target.Add(copy);
                        }
                }
            }
            return camera;
        }

        internal IDisposable FilterRenderers() => new RenderFilter(this, options);

        sealed class RenderFilter : IDisposable
        {
            readonly List<(GameObject item, int layer)> layers = new();
            readonly List<(Renderer renderer, bool off, ShadowCastingMode shadows)> renderers = new();
            readonly List<(Light light, bool enabled)> lights = new();

            internal RenderFilter(CaptureEnvironment env, BakerOptions o)
            {
                try
                {
                    if (env.UsesLayer)
                    {
                        foreach (var t in env.Model.GetComponentsInChildren<Transform>(true))
                        {
                            layers.Add((t.gameObject, t.gameObject.layer));
                            t.gameObject.layer = o.layer;
                        }
                        foreach (var renderer in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                        {
                            if (renderer.gameObject.layer == o.layer && !renderer.transform.IsChildOf(env.Model.transform))
                                Exclude(renderer);
                        }
                        foreach (var canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                        {
                            if (canvas.renderMode != RenderMode.ScreenSpaceOverlay && canvas.gameObject.layer == o.layer &&
                                !canvas.transform.IsChildOf(env.Model.transform))
                            {
                                layers.Add((canvas.gameObject, o.layer));
                                canvas.gameObject.layer = o.layer == 0 ? 1 : 0;
                            }
                        }
                    }
                    if (!o.useSceneLight && !env.previewScene)
                    {
                        foreach (var light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                            if (light.name != "Sprite Baker Key Light" && light.enabled)
                            { lights.Add((light, true)); light.enabled = false; }
                    }
                    foreach (var renderer in env.Model.GetComponentsInChildren<Renderer>(true))
                    {
                        if (!o.includeParticles && renderer is ParticleSystemRenderer) Exclude(renderer);
                        else if (!o.includeShadows)
                        {
                            renderers.Add((renderer, renderer.forceRenderingOff, renderer.shadowCastingMode));
                            renderer.shadowCastingMode = ShadowCastingMode.Off;
                        }
                    }
                }
                catch { Dispose(); throw; }
            }

            void Exclude(Renderer renderer)
            {
                renderers.Add((renderer, renderer.forceRenderingOff, renderer.shadowCastingMode));
                renderer.forceRenderingOff = true;
            }

            public void Dispose()
            {
                foreach (var (renderer, off, shadows) in renderers)
                    if (renderer) { renderer.forceRenderingOff = off; renderer.shadowCastingMode = shadows; }
                foreach (var (item, layer) in layers)
                    if (item) item.layer = layer;
                foreach (var (light, enabled) in lights)
                    if (light) light.enabled = enabled;
            }
        }

        public void Dispose()
        {
            for (int i = owned.Count - 1; i >= 0; i--) if (owned[i]) Object.DestroyImmediate(owned[i]);
            owned.Clear();
            foreach (var asset in renderAssets.Values) if (asset) Object.DestroyImmediate(asset);
            renderAssets.Clear();
            if (!isolatedScene.IsValid()) return;
            if (previewScene) EditorSceneManager.ClosePreviewScene(isolatedScene);
            else if (isolatedScene.isLoaded && Application.isPlaying) SceneManager.UnloadSceneAsync(isolatedScene);
        }
    }
}
