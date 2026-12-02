using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace Western.SpriteBaking
{
    internal sealed class SpriteBakerWindow : EditorWindow
    {
        enum Action { None, Preview, One, All }

        static readonly string[] Tabs = { "Capture", "Camera", "Directions", "Export" };
        static readonly string[] Views = { "Front", "Back", "Left", "Right", "¾", "Top" };
        static readonly Vector3[] ViewAngles =
        {
            new Vector3(0, 180, 0), Vector3.zero, new Vector3(0, 90, 0), new Vector3(0, -90, 0),
            new Vector3(25, -135, 0), new Vector3(90, 180, 0)
        };

        [SerializeField] BakerSettings settings = new BakerSettings();
        [SerializeField] GameObject model;
        [SerializeField] Transform animationRoot;
        [SerializeField] Camera sceneCamera;
        [SerializeField] SpriteBakerPreset preset;
        [SerializeField] List<AnimationClip> clips = new List<AnimationClip>();
        [SerializeField] int activeClip, directionIndex, frame, tab;
        [SerializeField] bool single;
        [SerializeField] bool livePreview = true;
        [SerializeField] Action pending;
        [SerializeField] string modelId, cameraId, rootId;

        Vector2 scroll;
        Texture2D preview;
        SpriteBakerJob job;
        string status, destination;
        bool error;
        double previewAt = double.PositiveInfinity;
        bool hasBounds;
        Bounds previewBounds;

        [MenuItem("Tools/Sprite Baker (Legacy)")]
        static void Open() => GetWindow<SpriteBakerWindow>("Sprite Baker");

        void OnEnable()
        {
            minSize = new Vector2(405, 555);
            EditorApplication.update += UpdateJob;
            EditorApplication.playModeStateChanged += PlayModeChanged;
            AssemblyReloadEvents.beforeAssemblyReload += ReleaseJob;
            QueuePreview();
        }

        void OnDisable()
        {
            EditorApplication.update -= UpdateJob;
            EditorApplication.playModeStateChanged -= PlayModeChanged;
            AssemblyReloadEvents.beforeAssemblyReload -= ReleaseJob;
            ReleaseJob();
            if (preview) DestroyImmediate(preview);
        }

        void OnSelectionChange() => Repaint();

        void OnGUI()
        {
            tab = GUILayout.Toolbar(tab, Tabs, GUILayout.Height(28));
            bool busy = pending != Action.None || (job != null && !job.IsPreview);
            bool wide = position.width >= 720;
            if (wide) EditorGUILayout.BeginHorizontal();
            using (new EditorGUI.DisabledScope(busy))
            {
                EditorGUILayout.BeginVertical(GUILayout.Width(wide ? 365 : position.width));
                scroll = EditorGUILayout.BeginScrollView(scroll, GUILayout.MinHeight(155));
                EditorGUI.BeginChangeCheck();
                switch (tab)
                {
                    case 0: DrawCapture(); break;
                    case 1: DrawCamera(); break;
                    case 2: DrawDirections(); break;
                    case 3: DrawExport(); break;
                }
                if (EditorGUI.EndChangeCheck())
                {
                    settings.Clamp();
                    QueuePreview();
                }
                EditorGUILayout.EndScrollView();
                EditorGUILayout.EndVertical();
            }
            EditorGUILayout.BeginVertical(GUILayout.ExpandWidth(true));
            DrawPreview(wide, busy);
            EditorGUILayout.EndVertical();
            if (wide) EditorGUILayout.EndHorizontal();
            DrawActions(busy);
        }

        void DrawCapture()
        {
            GameObject selected = (GameObject)EditorGUILayout.ObjectField("Model / hierarchy", model, typeof(GameObject), true);
            using (new EditorGUI.DisabledScope(!Selection.activeGameObject))
                if (GUILayout.Button("Use selected GameObject")) selected = Selection.activeGameObject;
            if (model != selected)
            {
                model = selected;
                animationRoot = null;
                hasBounds = false;
                QueuePreview();
            }
            settings.mode = (BakerMode)EditorGUILayout.EnumPopup("Capture mode", settings.mode);
            if (settings.mode == BakerMode.PlayMode)
            {
                settings.warmupFrames = EditorGUILayout.IntField(new GUIContent("Warm-up frames", "Game frames before the first capture of each clip."), settings.warmupFrames);
                if (!EditorApplication.isPlaying)
                    EditorGUILayout.HelpBox("Preview and bake enter Play Mode and run the model's scripts in the open scene.", MessageType.Info);
            }
            animationRoot = (Transform)EditorGUILayout.ObjectField(new GUIContent("Animation root", "Optional. Defaults to the model, or its single Animator child."), animationRoot, typeof(Transform), true);
            single = EditorGUILayout.Toggle("Single frame", single);
            settings.fps = EditorGUILayout.IntField("Capture FPS", settings.fps);
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Animation clips", EditorStyles.boldLabel);
            for (int i = 0; i < clips.Count; i++)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Toggle(activeClip == i, GUIContent.none, GUILayout.Width(18))) activeClip = i;
                    clips[i] = (AnimationClip)EditorGUILayout.ObjectField(clips[i], typeof(AnimationClip), false);
                    if (GUILayout.Button("−", GUILayout.Width(26))) { clips.RemoveAt(i); break; }
                }
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Add clip")) clips.Add(null);
                using (new EditorGUI.DisabledScope(!model))
                    if (GUILayout.Button("Find model clips"))
                    {
                        foreach (AnimationClip clip in model.GetComponentsInChildren<Animator>(true)
                                     .Where(anim => anim.runtimeAnimatorController).SelectMany(anim => anim.runtimeAnimatorController.animationClips)
                                     .Concat(AnimationUtility.GetAnimationClips(model))
                                     .Concat(AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(model)).OfType<AnimationClip>())
                                     .Where(item => item && !item.name.StartsWith("__preview__", StringComparison.Ordinal)).Distinct())
                            if (!clips.Contains(clip)) clips.Add(clip);
                    }
            }
            activeClip = Mathf.Clamp(activeClip, 0, Mathf.Max(0, clips.Count - 1));
            if (!ActiveClip) EditorGUILayout.LabelField("Preview and Bake Selected use the current pose.", EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.Space();
            preset = (SpriteBakerPreset)EditorGUILayout.ObjectField("Capture preset", preset, typeof(SpriteBakerPreset), false);
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(!preset)) if (GUILayout.Button("Load preset")) LoadPreset();
                using (new EditorGUI.DisabledScope(!model)) if (GUILayout.Button("Save as preset…")) SavePreset();
            }
        }

        void DrawCamera()
        {
            settings.useSceneCamera = EditorGUILayout.Popup("Camera source", settings.useSceneCamera ? 1 : 0,
                new[] { "Dedicated camera", "Existing camera" }) == 1;
            if (settings.useSceneCamera)
            {
                sceneCamera = (Camera)EditorGUILayout.ObjectField("Scene camera", sceneCamera, typeof(Camera), true);
                settings.preserveCameraAspect = EditorGUILayout.Toggle("Preserve camera aspect", settings.preserveCameraAspect);
                settings.useCameraStack = EditorGUILayout.Toggle("URP camera stack", settings.useCameraStack);
                EditorGUILayout.HelpBox("Uses the selected camera's renderer, volumes, projection and mask. Capture fills the output and clears with the selected alpha method. Direction offsets can orbit the camera around Focus.", MessageType.Info);
                using (new EditorGUI.DisabledScope(!sceneCamera || !model))
                    if (GUILayout.Button("Copy framing to dedicated camera")) CopyCameraFraming();
            }
            settings.focus = EditorGUILayout.Vector3Field(new GUIContent("Focus relative to model"), settings.focus);
            if (!settings.useSceneCamera)
            {
                EditorGUILayout.LabelField("View presets", EditorStyles.boldLabel);
                using (new EditorGUILayout.HorizontalScope())
                    for (int i = 0; i < Views.Length; i++)
                        if (GUILayout.Button(Views[i]))
                        {
                            settings.angles = ViewAngles[i];
                            settings.explicitPosition = false;
                            QueuePreview();
                        }
                settings.angles = EditorGUILayout.Vector3Field("Angles (pitch, yaw, roll)", settings.angles);
                settings.explicitPosition = EditorGUILayout.Toggle("Use custom position", settings.explicitPosition);
                if (settings.explicitPosition) settings.position = EditorGUILayout.Vector3Field("Position relative to model", settings.position);
                else settings.distance = EditorGUILayout.FloatField("Orbit distance", settings.distance);
                settings.pan = EditorGUILayout.Vector2Field("Pan (X, Y)", settings.pan);
                settings.orthographic = EditorGUILayout.Popup("Projection", settings.orthographic ? 0 : 1, new[] { "Orthographic", "Perspective" }) == 0;
                if (settings.orthographic) settings.orthographicSize = EditorGUILayout.FloatField("Orthographic size", settings.orthographicSize);
                else settings.fieldOfView = EditorGUILayout.FloatField("Field of view", settings.fieldOfView);
                settings.near = EditorGUILayout.FloatField("Near clip", settings.near);
                settings.far = EditorGUILayout.FloatField("Far clip", settings.far);
                string[] layers = InternalEditorUtility.layers;
                int compact = 0;
                for (int i = 0; i < layers.Length; i++)
                    if ((settings.cullingMask & (1 << LayerMask.NameToLayer(layers[i]))) != 0) compact |= 1 << i;
                EditorGUI.BeginChangeCheck();
                compact = EditorGUILayout.MaskField("Culling mask", compact, layers);
                if (EditorGUI.EndChangeCheck())
                {
                    settings.cullingMask = compact == -1 ? -1 : 0;
                    for (int i = 0; compact != -1 && i < layers.Length; i++)
                        if ((compact & (1 << i)) != 0) settings.cullingMask |= 1 << LayerMask.NameToLayer(layers[i]);
                }
                using (new EditorGUI.DisabledScope(!model)) if (GUILayout.Button("Frame model")) FrameModel();
            }
            if (!settings.useSceneCamera || !settings.preserveCameraAspect)
            {
                settings.customAspect = EditorGUILayout.Toggle("Override output aspect", settings.customAspect);
                if (settings.customAspect) settings.aspect = EditorGUILayout.FloatField("Camera aspect (W / H)", settings.aspect);
            }
            settings.lighting = (BakerLighting)EditorGUILayout.EnumPopup("Lighting / scene", settings.lighting);
            if (settings.lighting == BakerLighting.FullScene)
                EditorGUILayout.HelpBox("Visible scene geometry will be included in the PNG. Use Scene Lights to isolate the model and retain scene lighting.", MessageType.Info);
        }

        void DrawDirections()
        {
            settings.directionMode = (BakerDirections)EditorGUILayout.EnumPopup("Direction method", settings.directionMode);
            EditorGUILayout.HelpBox("Angles are offsets from the base view. Orbit Camera keeps the model fixed. Rotate Model turns it under the lights, which can change its shading.", MessageType.Info);
            for (int i = 0; i < settings.directions.Count; i++)
            {
                BakerDirection direction = settings.directions[i];
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        direction.enabled = EditorGUILayout.Toggle(direction.enabled, GUILayout.Width(18));
                        direction.name = EditorGUILayout.TextField(direction.name);
                        if (GUILayout.Button("−", GUILayout.Width(26))) { settings.directions.RemoveAt(i); break; }
                    }
                    direction.angles = EditorGUILayout.Vector3Field("Pitch / yaw / roll offset", direction.angles);
                }
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Add direction")) settings.directions.Add(new BakerDirection { name = "Direction " + (settings.directions.Count + 1) });
                if (GUILayout.Button("Add 8-way yaw"))
                    for (int i = 0; i < 8; i++)
                        settings.directions.Add(new BakerDirection { name = $"Yaw {i * 45}°", angles = new Vector3(0, i * 45, 0) });
            }
        }

        void DrawExport()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PrefixLabel("Square presets");
                foreach (int size in new[] { 128, 256, 512 })
                    if (GUILayout.Button(size.ToString())) { settings.width = settings.height = size; QueuePreview(); }
            }
            settings.width = EditorGUILayout.IntField("Frame width", settings.width);
            settings.height = EditorGUILayout.IntField("Frame height", settings.height);
            settings.supersampling = EditorGUILayout.IntPopup("Antialiasing", settings.supersampling, new[] { "Camera settings", "2× supersampling", "4× supersampling" }, new[] { 1, 2, 4 });
            settings.alpha = (BakerAlpha)EditorGUILayout.EnumPopup("PNG alpha", settings.alpha);
            EditorGUILayout.LabelField(settings.alpha == BakerAlpha.BlackAndWhite
                ? "Two opaque backdrops recover alpha when the renderer discards it. Nonlinear post-processing can affect the matte."
                : "Uses the alpha channel written by the camera. For URP post-processing enable Alpha Processing in the URP asset.", EditorStyles.wordWrappedMiniLabel);
            settings.previewBackground = EditorGUILayout.ColorField("Preview background", settings.previewBackground);
            settings.pivot = EditorGUILayout.Vector2Field("Pivot (bottom-left = 0, 0)", settings.pivot);
            settings.pixelsPerUnit = EditorGUILayout.FloatField("Pixels per unit", settings.pixelsPerUnit);
            settings.exportSheet = EditorGUILayout.Toggle("Export spritesheets", settings.exportSheet);
            if (settings.exportSheet) settings.columns = EditorGUILayout.IntField("Sheet columns", settings.columns);
            settings.exportFrames = EditorGUILayout.Toggle("Export individual frames", settings.exportFrames);
            using (new EditorGUILayout.HorizontalScope())
            {
                settings.directory = EditorGUILayout.TextField("Output folder", settings.directory);
                if (GUILayout.Button("Browse…", GUILayout.Width(77)))
                {
                    string selected = EditorUtility.OpenFolderPanel("Sprite Baker output", settings.directory, "");
                    if (!string.IsNullOrEmpty(selected)) settings.directory = selected;
                }
            }
        }

        void DrawPreview(bool wide, bool busy)
        {
            using (new EditorGUI.DisabledScope(busy))
            {
                using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
                {
                    bool live = GUILayout.Toggle(livePreview, "Auto preview", EditorStyles.toolbarButton);
                    if (live != livePreview) { livePreview = live; QueuePreview(); }
                    if (GUILayout.Button("Render preview", EditorStyles.toolbarButton)) Request(Action.Preview);
                    GUILayout.FlexibleSpace();
                }
                BakerDirection[] enabled = EnabledDirections();
                directionIndex = Mathf.Clamp(directionIndex, 0, Mathf.Max(0, enabled.Length - 1));
                EditorGUI.BeginChangeCheck();
                if (enabled.Length > 0)
                    directionIndex = EditorGUILayout.Popup("View", directionIndex, enabled.Select(d => d.name).ToArray());
                AnimationClip clip = ActiveClip;
                if (clip)
                {
                    frame = EditorGUILayout.IntSlider("Frame", frame, 0, SpriteBakerJob.FrameCount(clip, settings.fps) - 1);
                    EditorGUILayout.LabelField(clip.name, $"{frame / (float)settings.fps:F3} s", EditorStyles.miniLabel);
                }
                if (EditorGUI.EndChangeCheck()) QueuePreview();
            }

            Rect area = GUILayoutUtility.GetRect(1, wide ? 180 : 155, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(wide));
            EditorGUI.DrawRect(area, new Color(0.14f, 0.14f, 0.14f));
            float aspect = preview ? (float)preview.width / preview.height : (float)settings.width / settings.height;
            float width = Mathf.Min(area.width, area.height * aspect);
            var image = new Rect(area.center.x - width / 2, area.center.y - width / aspect / 2, width, width / aspect);
            EditorGUI.DrawRect(image, settings.previewBackground);
            if (preview) GUI.DrawTexture(image, preview, ScaleMode.StretchToFill, true);
            else GUI.Label(image, model ? "Render preview to inspect the capture" : "Select a model", EditorStyles.centeredGreyMiniLabel);
            if (preview)
            {
                var point = new Vector2(Mathf.Lerp(image.xMin, image.xMax, settings.pivot.x), Mathf.Lerp(image.yMax, image.yMin, settings.pivot.y));
                EditorGUI.DrawRect(new Rect(point.x - 5, point.y - 1, 11, 2), Color.cyan);
                EditorGUI.DrawRect(new Rect(point.x - 1, point.y - 5, 2, 11), Color.cyan);
            }
            if (!busy && !settings.useSceneCamera) PreviewInput(area, image.height);
            if (!settings.useSceneCamera)
                EditorGUILayout.LabelField("Drag to orbit · Shift-drag or middle-drag to pan · Scroll to zoom", EditorStyles.wordWrappedMiniLabel);
        }

        void PreviewInput(Rect area, float height)
        {
            Event e = Event.current;
            if (!area.Contains(e.mousePosition)) return;
            if (e.type == EventType.ScrollWheel)
            {
                float factor = Mathf.Exp(e.delta.y * 0.04f);
                if (settings.orthographic) settings.orthographicSize *= factor;
                else if (settings.explicitPosition) settings.position = settings.focus + (settings.position - settings.focus) * factor;
                else settings.distance *= factor;
            }
            else if (e.type == EventType.MouseDrag && (e.button == 0 || e.button == 2))
            {
                if (e.shift || e.button == 2)
                {
                    float distance = settings.explicitPosition ? Vector3.Distance(settings.position, settings.focus) : settings.distance;
                    float vertical = settings.orthographic ? settings.orthographicSize : distance * Mathf.Tan(settings.fieldOfView * Mathf.Deg2Rad / 2);
                    settings.pan += new Vector2(-e.delta.x, e.delta.y) * (vertical * 2 / Mathf.Max(height, 1));
                }
                else
                {
                    Quaternion old = Quaternion.Euler(settings.angles);
                    settings.angles += new Vector3(-e.delta.y, e.delta.x, 0) * 0.45f;
                    if (settings.explicitPosition)
                        settings.position = settings.focus + Quaternion.Euler(settings.angles) * Quaternion.Inverse(old) * (settings.position - settings.focus);
                }
            }
            else return;
            settings.Clamp();
            QueuePreview();
            e.Use();
            Repaint();
        }

        void DrawActions(bool busy)
        {
            if (job != null && !job.IsPreview)
            {
                Rect bar = GUILayoutUtility.GetRect(1, 19, GUILayout.ExpandWidth(true));
                string label = EditorApplication.isPaused && settings.mode == BakerMode.PlayMode
                    ? "Play Mode paused" : $"{job.Completed} / {job.Total} frames";
                EditorGUI.ProgressBar(bar, (float)job.Completed / job.Total, label);
            }
            if (!string.IsNullOrEmpty(status)) EditorGUILayout.HelpBox(status, error ? MessageType.Error : MessageType.Info);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (busy || job != null)
                {
                    if (GUILayout.Button("Cancel", GUILayout.Height(26)))
                    {
                        bool entering = pending != Action.None && !EditorApplication.isPlaying;
                        pending = Action.None;
                        previewAt = double.PositiveInfinity;
                        ReleaseJob();
                        if (entering) EditorApplication.isPlaying = false;
                        SetStatus("Capture cancelled.");
                    }
                }
                using (new EditorGUI.DisabledScope(busy || !model))
                {
                    if (GUILayout.Button("Bake selected", GUILayout.Height(26))) Request(Action.One);
                    if (GUILayout.Button("Bake all", GUILayout.Height(26))) Request(Action.All);
                }
                if (!string.IsNullOrEmpty(destination) && GUILayout.Button("Show files", GUILayout.Height(26)))
                    EditorUtility.RevealInFinder(destination);
            }
        }

        AnimationClip ActiveClip => activeClip >= 0 && activeClip < clips.Count ? clips[activeClip] : null;
        BakerDirection[] EnabledDirections() => settings.directions.Where(direction => direction.enabled).ToArray();

        Transform ResolveAnimationRoot()
        {
            if (animationRoot)
            {
                if (!animationRoot.IsChildOf(model.transform)) throw new InvalidOperationException("Animation Root must be part of the selected model.");
                return animationRoot;
            }
            if (model.TryGetComponent<Animator>(out _)) return model.transform;
            Animator[] animators = model.GetComponentsInChildren<Animator>(true);
            return animators.Length == 1 ? animators[0].transform : model.transform;
        }

        void FrameModel()
        {
            Bounds bounds = previewBounds;
            if (!hasBounds)
            {
                Renderer[] renderers = model.GetComponentsInChildren<Renderer>();
                bounds = new Bounds(model.transform.position, Vector3.one);
                if (renderers.Length > 0)
                {
                    bounds = renderers[0].bounds;
                    foreach (Renderer renderer in renderers) bounds.Encapsulate(renderer.bounds);
                }
                bounds.center -= model.transform.position;
            }
            float radius = Mathf.Max(0.05f, bounds.extents.magnitude) * 1.1f;
            float halfFov = settings.fieldOfView * Mathf.Deg2Rad / 2;
            float halfHorizontal = Mathf.Atan(Mathf.Tan(halfFov) * settings.CaptureAspect);
            settings.focus = bounds.center;
            settings.pan = Vector2.zero;
            settings.explicitPosition = false;
            settings.orthographicSize = radius / Mathf.Min(1, settings.CaptureAspect);
            settings.distance = Mathf.Max(radius + settings.near, radius / Mathf.Sin(Mathf.Min(halfFov, halfHorizontal)));
            settings.far = Mathf.Max(settings.far, settings.distance + radius);
            QueuePreview();
        }

        void CopyCameraFraming()
        {
            settings.position = sceneCamera.transform.position - model.transform.position;
            settings.angles = sceneCamera.transform.eulerAngles;
            settings.pan = Vector2.zero;
            settings.explicitPosition = true;
            settings.orthographic = sceneCamera.orthographic;
            settings.orthographicSize = sceneCamera.orthographicSize;
            settings.fieldOfView = sceneCamera.fieldOfView;
            settings.near = sceneCamera.nearClipPlane;
            settings.far = sceneCamera.farClipPlane;
            settings.cullingMask = sceneCamera.cullingMask;
            settings.aspect = sceneCamera.aspect;
            settings.customAspect = settings.preserveCameraAspect;
            settings.useSceneCamera = false;
            QueuePreview();
        }

        void SavePreset()
        {
            string path = EditorUtility.SaveFilePanelInProject("Save Sprite Baker preset", model.name + " Capture", "asset", "Choose an asset path.");
            if (string.IsNullOrEmpty(path)) return;
            var asset = AssetDatabase.LoadAssetAtPath<SpriteBakerPreset>(path);
            bool isNew = !asset;
            if (isNew && File.Exists(path)) { SetStatus("Choose an empty path or an existing Sprite Baker preset.", true); return; }
            if (isNew) asset = CreateInstance<SpriteBakerPreset>();
            else Undo.RecordObject(asset, "Update Sprite Baker Preset");
            asset.modelAsset = EditorUtility.IsPersistent(model) ? model : null;
            asset.modelSceneId = Id(model);
            asset.cameraSceneId = Id(sceneCamera);
            asset.settings = settings.Copy();
            if (isNew) AssetDatabase.CreateAsset(asset, path);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            preset = asset;
            SetStatus("Capture preset saved.");
        }

        void LoadPreset()
        {
            if (preset.settings == null) return;
            settings = preset.settings.Copy();
            GameObject saved = preset.modelAsset ? preset.modelAsset : Resolve<GameObject>(preset.modelSceneId);
            if (saved && model != saved) { model = saved; animationRoot = null; hasBounds = false; }
            sceneCamera = Resolve<Camera>(preset.cameraSceneId);
            QueuePreview();
        }

        static string Id(UnityEngine.Object value) => value ? GlobalObjectId.GetGlobalObjectIdSlow(value).ToString() : "";
        static T Resolve<T>(string id) where T : UnityEngine.Object => GlobalObjectId.TryParse(id, out GlobalObjectId parsed)
            ? GlobalObjectId.GlobalObjectIdentifierToObjectSlow(parsed) as T : null;

        void QueuePreview()
        {
            previewAt = livePreview ? EditorApplication.timeSinceStartup + 0.10 : double.PositiveInfinity;
        }

        void Request(Action action)
        {
            try
            {
                Validate(action);
                if (settings.mode == BakerMode.PlayMode && !EditorApplication.isPlaying)
                {
                    if ((model.scene.IsValid() && string.IsNullOrEmpty(model.scene.path)) ||
                        (settings.useSceneCamera && string.IsNullOrEmpty(sceneCamera.gameObject.scene.path)))
                        throw new InvalidOperationException("Save the scene containing the selected model or camera before entering Play Mode.");
                    modelId = Id(model);
                    cameraId = Id(sceneCamera);
                    rootId = Id(animationRoot);
                    pending = action;
                    SetStatus("Entering Play Mode…");
                    EditorApplication.isPlaying = true;
                    return;
                }
                StartJob(action);
            }
            catch (Exception ex) { SetStatus(ex.Message, true); }
        }

        void Validate(Action action)
        {
            if (!model) throw new InvalidOperationException("Select a model, prefab or scene hierarchy.");
            if (settings.useSceneCamera && (!sceneCamera || EditorUtility.IsPersistent(sceneCamera)))
                throw new InvalidOperationException("Select a camera from an open scene.");
            if (settings.mode == BakerMode.EditMode && EditorApplication.isPlaying)
                throw new InvalidOperationException("Exit Play Mode to capture in Edit Mode.");
            if (action != Action.Preview && (!settings.exportFrames && !settings.exportSheet))
                throw new InvalidOperationException("Enable spritesheet or individual PNG export.");
            if (action != Action.Preview && EnabledDirections().Length == 0)
                throw new InvalidOperationException("Enable at least one direction.");
            int max = Mathf.Min(SystemInfo.maxTextureSize, 8192);
            if (settings.width * settings.supersampling > max || settings.height * settings.supersampling > max ||
                (long)settings.width * settings.height * settings.supersampling * settings.supersampling > 16 * 1024 * 1024)
                throw new InvalidOperationException("The render target is too large. Reduce resolution or supersampling.");
        }

        void StartJob(Action action)
        {
            Validate(action);
            ReleaseJob();
            previewAt = double.PositiveInfinity;
            BakerSettings snapshot = settings.Copy();
            BakerDirection[] directions = snapshot.directions.Where(direction => direction.enabled).ToArray();
            if (action == Action.Preview)
                directions = new[] { directions.Length == 0 ? new BakerDirection() : directions[Mathf.Clamp(directionIndex, 0, directions.Length - 1)] };
            AnimationClip[] selection = action == Action.All ? clips.Where(clip => clip).Distinct().ToArray() : new[] { ActiveClip };
            if (selection.Length == 0) selection = new AnimationClip[] { null };
            job = new SpriteBakerJob(snapshot, model, sceneCamera, ResolveAnimationRoot(), selection, directions, single, frame, action == Action.Preview);
            SetStatus("");
        }

        void PlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode || state == PlayModeStateChange.ExitingPlayMode) ReleaseJob();
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                pending = Action.None;
                if (!model) model = Resolve<GameObject>(modelId);
                if (!sceneCamera) sceneCamera = Resolve<Camera>(cameraId);
                if (!animationRoot) animationRoot = Resolve<Transform>(rootId);
                QueuePreview();
            }
            Repaint();
        }

        void UpdateJob()
        {
            try
            {
                if (pending != Action.None && EditorApplication.isPlaying)
                {
                    Action action = pending;
                    pending = Action.None;
                    if (!model) model = Resolve<GameObject>(modelId);
                    if (!sceneCamera) sceneCamera = Resolve<Camera>(cameraId);
                    if (!animationRoot) animationRoot = Resolve<Transform>(rootId);
                    StartJob(action);
                }
                if (EditorApplication.timeSinceStartup >= previewAt)
                {
                    previewAt = double.PositiveInfinity;
                    if (model && pending == Action.None && (job == null || job.IsPreview) &&
                        EditorApplication.isPlaying == (settings.mode == BakerMode.PlayMode)) StartJob(Action.Preview);
                }
                if (job == null) return;
                int previous = job.Completed;
                bool done = job.Tick();
                if (previous != job.Completed)
                {
                    if (!preview || preview.width != job.Width || preview.height != job.Height)
                    {
                        if (preview) DestroyImmediate(preview);
                        preview = new Texture2D(job.Width, job.Height, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
                    }
                    preview.SetPixels32(job.Pixels);
                    preview.Apply(false);
                    Repaint();
                }
                if (!done) return;
                if (job.IsPreview)
                {
                    previewBounds = job.Bounds;
                    hasBounds = true;
                }
                else
                {
                    destination = job.Destination;
                    SetStatus($"Exported {job.Completed} frames to {destination}");
                }
                ReleaseJob();
            }
            catch (Exception ex)
            {
                ReleaseJob();
                SetStatus(ex.Message, true);
                Debug.LogException(ex);
            }
        }

        void ReleaseJob()
        {
            SpriteBakerJob previous = job;
            job = null;
            previous?.Dispose();
        }

        void SetStatus(string message, bool isError = false)
        {
            status = message;
            error = isError;
            Repaint();
        }
    }
}
