using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Western.SpriteBaking
{
    internal sealed class SpriteBakerCapture : IDisposable
    {
        readonly BakerSettings settings;
        readonly GameObject source;
        readonly bool play;
        readonly Vector3 origin;
        readonly List<GameObject> temporaryObjects = new List<GameObject>();
        readonly List<Light> studioLights = new List<Light>();
        Scene stage;
        GameObject pivot;
        GameObject model;
        Camera camera;
        Camera cameraBackup;
        Animator animator;
        Transform sampleRoot;
        AnimationClip clip;
        PlayableGraph graph;
        AnimationClipPlayable playable;
        BakeAnimationDriver driver;
        RenderTexture target;
        readonly Vector3 cameraPosition;
        readonly Quaternion cameraRotation;
        readonly float cameraAspect;

        public SpriteBakerCapture(BakerSettings settings, GameObject source, Camera sceneCamera, Transform animationRoot)
        {
            this.settings = settings;
            this.source = source;
            play = settings.mode == BakerMode.PlayMode;
            origin = source.transform.position;
            try
            {
                stage = play
                    ? (source.scene.IsValid() ? source.scene : sceneCamera ? sceneCamera.gameObject.scene : SceneManager.GetActiveScene())
                    : EditorSceneManager.NewPreviewScene();
                pivot = CreateObject("Sprite Baker Model");
                pivot.SetActive(false);
                pivot.transform.position = origin;
                model = Object.Instantiate(source, pivot.transform, false);
                model.transform.SetPositionAndRotation(origin, source.transform.rotation);
                model.transform.localScale = source.transform.lossyScale;
                model.SetActive(true);
                foreach (Camera child in model.GetComponentsInChildren<Camera>(true)) child.enabled = false;
                foreach (AudioListener listener in model.GetComponentsInChildren<AudioListener>(true)) listener.enabled = false;
                foreach (SkinnedMeshRenderer skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    skin.updateWhenOffscreen = true;

                sampleRoot = animationRoot ? FindCloneTransform(source.transform, model.transform, animationRoot) : model.transform;
                animator = sampleRoot.GetComponent<Animator>();
                pivot.SetActive(true);

                if (settings.useSceneCamera)
                {
                    camera = sceneCamera;
                    cameraPosition = camera.transform.position;
                    cameraRotation = camera.transform.rotation;
                    cameraAspect = camera.aspect;
                    cameraBackup = CreateObject("Sprite Baker Camera Settings").AddComponent<Camera>();
                    cameraBackup.enabled = false;
                }
                else
                {
                    camera = CreateObject("Sprite Baker Camera").AddComponent<Camera>();
                    camera.enabled = false;
                }

                if (settings.lighting == BakerLighting.Studio)
                {
                    CreateLight(new Vector3(48, -35, 0), 1.1f, new Color(1, 0.94f, 0.86f));
                    CreateLight(new Vector3(20, 145, 0), 0.55f, new Color(0.77f, 0.86f, 1));
                }
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        GameObject CreateObject(string name)
        {
            var item = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
            temporaryObjects.Add(item);
            SceneManager.MoveGameObjectToScene(item, stage);
            return item;
        }

        void CreateLight(Vector3 angles, float intensity, Color color)
        {
            GameObject item = CreateObject("Sprite Baker Studio Light");
            item.transform.eulerAngles = angles;
            Light light = item.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = intensity;
            light.color = color;
            light.enabled = false;
            studioLights.Add(light);
        }

        static Transform FindCloneTransform(Transform root, Transform clone, Transform child)
        {
            if (root == child) return clone;
            if (!child.parent) throw new InvalidOperationException("Animation Root must belong to the selected model.");
            return FindCloneTransform(root, clone, child.parent).GetChild(child.GetSiblingIndex());
        }

        public void SetClip(AnimationClip next)
        {
            if (clip == next) return;
            ReleaseAnimation();
            clip = next;
            if (!clip) return;
            if (clip.humanMotion && (!animator || !animator.avatar || !animator.avatar.isValid || !animator.isHuman))
                throw new InvalidOperationException($"{clip.name} requires an Animator with a valid Humanoid Avatar at Animation Root.");

            if (animator && !clip.legacy)
            {
                animator.runtimeAnimatorController = null;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.fireEvents = false;
                graph = PlayableGraph.Create("Sprite Baker");
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                playable = AnimationClipPlayable.Create(graph, clip);
                playable.SetSpeed(0);
                AnimationPlayableOutput.Create(graph, "Sprite Baker", animator).SetSourcePlayable(playable);
                graph.Play();
            }

            if (!play)
            {
                driver = ScriptableObject.CreateInstance<BakeAnimationDriver>();
                driver.hideFlags = HideFlags.HideAndDontSave;
                AnimationMode.StartAnimationMode(driver);
            }
        }

        public void Sample(float time, BakerDirection direction)
        {
            if (!pivot || !model) throw new InvalidOperationException("A script destroyed the capture instance.");
            pivot.transform.SetPositionAndRotation(origin, settings.directionMode == BakerDirections.RotateModel
                ? Quaternion.Euler(direction.angles) : Quaternion.identity);
            if (!clip) return;

            if (!play) AnimationMode.BeginSampling();
            try
            {
                if (graph.IsValid())
                {
                    playable.SetTime(time);
                    if (play) graph.Evaluate(0);
                    else AnimationMode.SamplePlayableGraph(graph, 0, time);
                }
                else if (play) clip.SampleAnimation(sampleRoot.gameObject, time);
                else AnimationMode.SampleAnimationClip(sampleRoot.gameObject, clip, time);
            }
            finally
            {
                if (!play) AnimationMode.EndSampling();
            }
        }

        public Bounds GetBounds()
        {
            Bounds bounds = new Bounds(origin, Vector3.one);
            bool found = false;
            foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>())
            {
                if (!renderer.enabled) continue;
                if (found) bounds.Encapsulate(renderer.bounds);
                else bounds = renderer.bounds;
                found = true;
            }
            bounds.center -= origin;
            return bounds;
        }

        void ConfigureCamera(BakerDirection direction)
        {
            Vector3 focus = origin + settings.focus;
            Quaternion offset = settings.directionMode == BakerDirections.OrbitCamera
                ? Quaternion.Euler(direction.angles) : Quaternion.identity;
            if (settings.useSceneCamera)
            {
                Vector3 position = focus + offset * (cameraPosition - focus);
                Quaternion rotation = offset * cameraRotation;
                if (camera.transform.position != position || camera.transform.rotation != rotation)
                    camera.transform.SetPositionAndRotation(position, rotation);
            }
            else
            {
                Quaternion rotation = Quaternion.Euler(settings.angles);
                Vector3 position = settings.explicitPosition ? origin + settings.position : focus - rotation * Vector3.forward * settings.distance;
                position += rotation * new Vector3(settings.pan.x, settings.pan.y, 0);
                camera.transform.SetPositionAndRotation(focus + offset * (position - focus), offset * rotation);
                camera.orthographic = settings.orthographic;
                camera.orthographicSize = settings.orthographicSize;
                camera.fieldOfView = settings.fieldOfView;
                camera.nearClipPlane = settings.near;
                camera.farClipPlane = settings.far;
                camera.cullingMask = settings.cullingMask;
            }

            camera.rect = new Rect(0, 0, 1, 1);
            camera.aspect = settings.useSceneCamera && settings.preserveCameraAspect ? cameraAspect : settings.CaptureAspect;
            camera.clearFlags = CameraClearFlags.SolidColor;
            if (!play)
            {
                ulong previewMask = EditorSceneManager.GetSceneCullingMask(stage);
                ulong existingMask = camera.overrideSceneCullingMask;
                if (existingMask == 0) existingMask = UnityEditor.SceneManagement.SceneCullingMasks.DefaultSceneCullingMask;
                camera.overrideSceneCullingMask = settings.lighting == BakerLighting.Studio ? previewMask : previewMask | existingMask;
            }
        }

        public Color32[] Capture(BakerDirection direction)
        {
            if (!camera) throw new InvalidOperationException("The capture camera is no longer available.");
            var hidden = new List<Renderer>();
            var terrains = new List<Terrain>();
            var terrainTrees = new List<bool>();
            var terrainHeights = new List<bool>();
            var hiddenLights = new List<Light>();
            var canvases = new List<Canvas>();
            Transform cameraTransform = camera.transform;
            Vector3 savedPosition = cameraTransform.localPosition;
            Quaternion savedRotation = cameraTransform.localRotation;
            ulong savedMask = camera.overrideSceneCullingMask;
            RenderTexture savedTarget = camera.targetTexture;
            RenderTexture activeTarget = RenderTexture.active;
            if (cameraBackup) cameraBackup.CopyFrom(camera);
            try
            {
                // Mask ordinary scene geometry synchronously. Keep its lighting and volumes available when requested.
                if (settings.lighting != BakerLighting.Studio || play)
                {
                    foreach (Renderer renderer in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                    {
                        if (renderer.forceRenderingOff || renderer.transform.IsChildOf(model.transform)) continue;
                        if (settings.lighting == BakerLighting.FullScene && !renderer.transform.IsChildOf(source.transform)) continue;
                        hidden.Add(renderer);
                        renderer.forceRenderingOff = true;
                    }
                    if (settings.lighting != BakerLighting.FullScene)
                    {
                        foreach (Terrain terrain in Terrain.activeTerrains)
                        {
                            if (terrain.transform.IsChildOf(model.transform)) continue;
                            terrains.Add(terrain);
                            terrainHeights.Add(terrain.drawHeightmap);
                            terrainTrees.Add(terrain.drawTreesAndFoliage);
                            terrain.drawHeightmap = terrain.drawTreesAndFoliage = false;
                        }
                        foreach (Canvas canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                        {
                            if (!canvas.enabled || canvas.transform.IsChildOf(model.transform)) continue;
                            canvases.Add(canvas);
                            canvas.enabled = false;
                        }
                    }
                }
                if (play && settings.lighting == BakerLighting.Studio)
                {
                    foreach (Light light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                    {
                        if (!light.enabled || light.transform.IsChildOf(model.transform)) continue;
                        hiddenLights.Add(light);
                        light.enabled = false;
                    }
                }
                foreach (Light light in studioLights) light.enabled = true;
                ConfigureCamera(direction);

                if (!target)
                {
                    target = new RenderTexture(settings.width * settings.supersampling, settings.height * settings.supersampling,
                        24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default)
                    {
                        hideFlags = HideFlags.HideAndDontSave,
                        filterMode = FilterMode.Bilinear
                    };
                    if (!target.Create()) throw new InvalidOperationException("Could not allocate the capture RenderTexture.");
                }

                Color32[] black = Render(Color.clear);
                Color32[] white = settings.alpha == BakerAlpha.BlackAndWhite ? Render(Color.white) : null;
                RestoreAlpha(black, white, QualitySettings.activeColorSpace == ColorSpace.Linear);
                return black;
            }
            finally
            {
                RenderTexture.active = activeTarget;
                if (cameraBackup && camera)
                {
                    camera.CopyFrom(cameraBackup);
                    camera.overrideSceneCullingMask = savedMask;
                    camera.targetTexture = savedTarget;
                    if (cameraTransform.localPosition != savedPosition || cameraTransform.localRotation != savedRotation)
                    {
                        cameraTransform.localPosition = savedPosition;
                        cameraTransform.localRotation = savedRotation;
                    }
                }
                foreach (Renderer renderer in hidden) if (renderer) renderer.forceRenderingOff = false;
                foreach (Light light in hiddenLights) if (light) light.enabled = true;
                foreach (Light light in studioLights) if (light) light.enabled = false;
                foreach (Canvas canvas in canvases) if (canvas) canvas.enabled = true;
                for (int i = 0; i < terrains.Count; i++)
                {
                    if (!terrains[i]) continue;
                    terrains[i].drawHeightmap = terrainHeights[i];
                    terrains[i].drawTreesAndFoliage = terrainTrees[i];
                }
            }
        }

        Color32[] Render(Color background)
        {
            camera.backgroundColor = background;
            // Initialize transparent black even when a Renderer Feature chooses not to draw.
            RenderTexture.active = target;
            GL.Clear(true, true, background);
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset)
            {
                bool isOverlay = camera.TryGetComponent(out UniversalAdditionalCameraData urp) && urp.renderType == CameraRenderType.Overlay;
                if (isOverlay) throw new InvalidOperationException("Select the URP Base Camera of the stack, or use a dedicated camera.");
                if (settings.useCameraStack)
                    RenderPipeline.SubmitRenderRequest(camera, new RenderPipeline.StandardRequest { destination = target });
                else
                    RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
            }
            else if (GraphicsSettings.currentRenderPipeline)
            {
                var request = new RenderPipeline.StandardRequest { destination = target };
                if (!RenderPipeline.SupportsRenderRequest(camera, request))
                    throw new InvalidOperationException("The active render pipeline does not support camera render requests.");
                RenderPipeline.SubmitRenderRequest(camera, request);
            }
            else
            {
                RenderTexture previous = camera.targetTexture;
                try { camera.targetTexture = target; camera.Render(); }
                finally { camera.targetTexture = previous; }
            }

            RenderTexture half = null;
            RenderTexture downsampled = null;
            Texture2D image = null;
            try
            {
                if (settings.supersampling > 1)
                {
                    RenderTexture input = target;
                    if (settings.supersampling == 4)
                    {
                        half = Downsample(input, settings.width * 2, settings.height * 2);
                        input = half;
                    }
                    downsampled = Downsample(input, settings.width, settings.height);
                }
                RenderTexture.active = downsampled ? downsampled : target;
                image = new Texture2D(settings.width, settings.height, TextureFormat.RGBA32, false);
                image.ReadPixels(new Rect(0, 0, settings.width, settings.height), 0, 0, false);
                return image.GetPixels32();
            }
            finally
            {
                if (image) Object.DestroyImmediate(image);
                RenderTexture.active = target;
                if (downsampled) RenderTexture.ReleaseTemporary(downsampled);
                if (half) RenderTexture.ReleaseTemporary(half);
            }
        }

        static RenderTexture Downsample(RenderTexture input, int width, int height)
        {
            RenderTexture output = RenderTexture.GetTemporary(width, height, 0, input.graphicsFormat);
            bool savedSrgb = GL.sRGBWrite;
            try
            {
                output.filterMode = FilterMode.Bilinear;
                GL.sRGBWrite = output.sRGB && QualitySettings.activeColorSpace == ColorSpace.Linear;
                Graphics.Blit(input, output);
                return output;
            }
            catch
            {
                RenderTexture.ReleaseTemporary(output);
                throw;
            }
            finally { GL.sRGBWrite = savedSrgb; }
        }

        static readonly float[] Linear = MakeLinearTable();

        static float[] MakeLinearTable()
        {
            var table = new float[256];
            for (int i = 0; i < table.Length; i++) table[i] = Mathf.GammaToLinearSpace(i / 255f);
            return table;
        }

        internal static void RestoreAlpha(Color32[] black, Color32[] white, bool linear)
        {
            for (int i = 0; i < black.Length; i++)
            {
                Color32 b = black[i];
                if (white == null && b.a == 255) continue;
                Color32 w = white == null ? default : white[i];
                if (white != null && b.r == w.r && b.g == w.g && b.b == w.b)
                {
                    b.a = 255;
                    black[i] = b;
                    continue;
                }
                float r = linear ? Linear[b.r] : b.r / 255f;
                float g = linear ? Linear[b.g] : b.g / 255f;
                float blue = linear ? Linear[b.b] : b.b / 255f;
                float alpha = white == null ? b.a / 255f : Mathf.Clamp01(1 -
                    ((linear ? Linear[w.r] + Linear[w.g] + Linear[w.b] : (w.r + w.g + w.b) / 255f) - r - g - blue) / 3);
                black[i] = alpha < 0.5f / 255 ? default : new Color32(
                    Encode(r / alpha, linear), Encode(g / alpha, linear), Encode(blue / alpha, linear), (byte)Mathf.RoundToInt(alpha * 255));
            }
        }

        static byte Encode(float value, bool linear) => (byte)Mathf.RoundToInt(255 * Mathf.Clamp01(linear ? Mathf.LinearToGammaSpace(value) : value));

        void ReleaseAnimation()
        {
            if (driver)
            {
                AnimationMode.StopAnimationMode(driver);
                Object.DestroyImmediate(driver);
                driver = null;
            }
            if (graph.IsValid()) graph.Destroy();
        }

        public void Dispose()
        {
            ReleaseAnimation();
            if (target)
            {
                target.Release();
                Object.DestroyImmediate(target);
            }
            for (int i = temporaryObjects.Count - 1; i >= 0; i--)
                if (temporaryObjects[i]) Object.DestroyImmediate(temporaryObjects[i]);
            temporaryObjects.Clear();
            if (!play && stage.IsValid()) EditorSceneManager.ClosePreviewScene(stage);
        }

        sealed class BakeAnimationDriver : AnimationModeDriver { }
    }
}
