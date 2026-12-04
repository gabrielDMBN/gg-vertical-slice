using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SpriteBaker
{
    internal sealed class SpriteBakerWindow : EditorWindow
    {
        [SerializeField] BakeSelection selection = new();
        [SerializeField] int clipIndex, directionIndex, frameIndex, background;
        [SerializeField] bool autoPreview = true, playback, showCamera = true, showOutput = true;
        [SerializeField] string presetName = "";
        [SerializeField] Vector2 scroll;
        SpriteBakerPresets.Preset selectedPreset;
        Texture2D previewTexture;
        CapturedFrame previewFrame;
        double previewAt = double.PositiveInfinity, advanceAt;
        string uiError;
        BakerOptions O => selection.options;

        [MenuItem("Tools/Sprite Baker")]
        static void Open() => GetWindow<SpriteBakerWindow>("Sprite Baker");

        void OnEnable()
        {
            minSize = new Vector2(570, 450);
            CaptureCoordinator.Changed += SessionChanged;
            EditorApplication.update += UpdatePreview;
        }

        void OnDisable()
        {
            CaptureCoordinator.Changed -= SessionChanged;
            EditorApplication.update -= UpdatePreview;
            ClearPreview();
        }

        void SessionChanged() => Repaint();

        void ClearPreview()
        {
            if (previewTexture) DestroyImmediate(previewTexture);
            previewTexture = null;
            previewFrame = null;
        }

        void SyncPreview()
        {
            if (!selection.model)
            {
                playback = false;
                previewAt = double.PositiveInfinity;
                ClearPreview();
                return;
            }
            if (previewFrame != null && previewFrame.Model != selection.model)
                ClearPreview();

            var last = CaptureCoordinator.LastFrame;
            if (last != null && last.Model == selection.model && last != previewFrame)
            {
                if (previewTexture && (previewTexture.width != last.Width || previewTexture.height != last.Height))
                    DestroyImmediate(previewTexture);
                if (!previewTexture)
                    previewTexture = new Texture2D(last.Width, last.Height, TextureFormat.RGBA32, false)
                        { hideFlags = HideFlags.HideAndDontSave };
                previewTexture.filterMode = O.filter;
                previewTexture.SetPixels32(last.Pixels);
                previewTexture.Apply(false);
                previewFrame = last;
            }
        }

        void OnGUI()
        {
            EditorGUILayout.Space(5);
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(Mathf.Clamp(position.width * .52f, 300, 500))))
                {
                    scroll = EditorGUILayout.BeginScrollView(scroll);
                    var locked = CaptureCoordinator.Busy && !CaptureCoordinator.Previewing;
                    using (new EditorGUI.DisabledScope(locked))
                    {
                        EditorGUI.BeginChangeCheck();
                        SourcePanel();
                        SamplingPanel();
                        showCamera = EditorGUILayout.Foldout(showCamera, "Câmera, ângulos e pivô", true, EditorStyles.foldoutHeader);
                        if (showCamera) CameraPanel();
                        showOutput = EditorGUILayout.Foldout(showOutput, "Exportação e importação", true, EditorStyles.foldoutHeader);
                        if (showOutput) OutputPanel();
                        if (EditorGUI.EndChangeCheck()) RequestPreview();
                        PresetPanel();
                    }
                    EditorGUILayout.EndScrollView();
                }

                using (new EditorGUILayout.VerticalScope())
                {
                    SyncPreview();
                    PreviewPanel();
                    Actions();
                }
            }
        }

        void SourcePanel()
        {
            Heading("Modelo e sessão");
            EditorGUILayout.BeginHorizontal();
            var previousModel = selection.model;
            selection.model = ObjectField("Modelo", selection.model);
            if (GUILayout.Button("Seleção", GUILayout.Width(68)) && Selection.activeGameObject)
            {
                selection.model = Selection.activeGameObject;
                selection.animationRoot = null;
                selection.anchor = null;
                GUI.changed = true;
            }
            EditorGUILayout.EndHorizontal();
            if (selection.model != previousModel)
            {
                playback = false;
                selectedPreset = null;
                selection.animationRoot = null;
                selection.anchor = null;
            }
            selection.animationRoot = ObjectField("Raiz da animação", selection.animationRoot, "Animator, Animation ou raiz com os bindings do clip. Vazio procura Animator ou Animation.");
            O.playMode = EditorGUILayout.Popup("Modo", O.playMode ? 1 : 0, new[] { "Edit Mode", "Play Mode" }) == 1;
            O.stage = EnumField("Cena", O.stage, "Isolated usa uma cena de preparação temporária. CurrentScene usa o contexto da cena aberta.");
            O.useSceneLight = EditorGUILayout.Toggle("Iluminação da cena", O.useSceneLight);
            O.isolateLayer = EditorGUILayout.Toggle("Isolar por camada", O.isolateLayer);
            if (O.isolateLayer || O.playMode || O.stage == CaptureStage.CurrentScene)
                O.layer = EditorGUILayout.LayerField(new GUIContent("Camada de captura", "Uma camada reservada evita interferência de cenário e UI."), O.layer);
            O.includeParticles = EditorGUILayout.Toggle("Capturar partículas", O.includeParticles);
            O.includeShadows = EditorGUILayout.Toggle("Modelo projeta sombras", O.includeShadows);
            if (!O.playMode) return;
            if (O.stage == CaptureStage.CurrentScene)
                O.useLiveModel = EditorGUILayout.Toggle("Usar instância ativa", O.useLiveModel);
            O.playback = EnumField("Avaliação no Play Mode", O.playback);
            O.warmup = Mathf.Max(0, EditorGUILayout.IntField("Frames de warm-up", O.warmup));
            O.controlledStep = EditorGUILayout.Toggle(new GUIContent("Passo de tempo controlado", "Ajusta Time.captureDeltaTime durante a sessão. O jogo e os efeitos continuam rodando."), O.controlledStep);
            EditorGUILayout.HelpBox(O.playback == PosePlayback.GameTime
                ? "GameTime reproduz o clip durante o jogo. Física, efeitos temporais e scripts podem variar entre execuções."
                : "Sampled fixa os tempos da pose. Scripts, partículas e efeitos temporais acompanham o jogo.", MessageType.Info);
        }

        void SamplingPanel()
        {
            Heading("Amostragem");
            selection.staticPose = EditorGUILayout.Toggle("Pose estática", selection.staticPose);
            if (selection.staticPose) return;
            for (int i = 0; i < selection.clips.Count; i++)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    selection.clips[i] = (AnimationClip)EditorGUILayout.ObjectField("Clip " + (i + 1), selection.clips[i], typeof(AnimationClip), false);
                    if (GUILayout.Button("−", GUILayout.Width(24)))
                    {
                        selection.clips.RemoveAt(i--);
                        GUI.changed = true;
                    }
                }
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Adicionar clip")) { selection.clips.Add(null); GUI.changed = true; }
                if (GUILayout.Button("Clips do modelo")) AddModelClips();
            }
            O.sampling = EnumField("Amostragem", O.sampling);
            O.start = EditorGUILayout.FloatField(O.sampling == Sampling.Instant ? "Instante (s)" : "Início (s)", O.start);
            O.fps = EditorGUILayout.FloatField(O.sampling == Sampling.Fps ? "FPS de captura" : "FPS para pose única", O.fps);
            if (O.sampling == Sampling.Count) O.count = EditorGUILayout.IntField("Quantidade de frames", O.count);
            if (O.sampling == Sampling.Instant) return;
            O.useClipEnd = EditorGUILayout.Toggle("Usar duração do clip", O.useClipEnd);
            if (!O.useClipEnd) O.end = EditorGUILayout.FloatField("Fim (s)", O.end);
            O.loopOverride = EditorGUILayout.Toggle("Definir loop manualmente", O.loopOverride);
            if (O.loopOverride) O.loop = EditorGUILayout.Toggle("Loop", O.loop);
            O.final = EditorGUILayout.Toggle("Incluir frame final (sem loop)", O.final);
            O.lockRoot = EditorGUILayout.Toggle("Fixar transform da raiz", O.lockRoot);
        }

        void AddModelClips()
        {
            if (!selection.model) return;
            var root = selection.animationRoot ? selection.animationRoot : selection.model;
            var all = root.GetComponentsInChildren<Animator>(true)
                .Where(a => a.runtimeAnimatorController).SelectMany(a => a.runtimeAnimatorController.animationClips)
                .Concat(root.GetComponentsInChildren<Animation>(true).SelectMany(a => a.Cast<AnimationState>()).Select(s => s.clip));
            var path = AssetDatabase.GetAssetPath(selection.model);
            if (string.IsNullOrEmpty(path)) path = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(selection.model);
            if (!string.IsNullOrEmpty(path)) all = all.Concat(AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>());
            selection.clips = selection.clips.Concat(all).Where(c => c && !c.name.StartsWith("__preview__")).Distinct().ToList();
            GUI.changed = true;
        }

        void CameraPanel()
        {
            selection.camera = ObjectField("Câmera de origem", selection.camera, "Selecione uma câmera Base URP para copiar renderer, volume e camera stack. Vazio cria uma câmera dedicada.");
            if (selection.camera && O.stage == CaptureStage.CurrentScene)
                O.useLiveCamera = EditorGUILayout.Toggle("Renderizar na câmera original", O.useLiveCamera);
            O.camera.exact = EditorGUILayout.Toggle("Transform e projeção exatos", O.camera.exact);
            if (!O.camera.exact)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Frente")) SetAngle(new Vector3(0, 0, 0));
                    if (GUILayout.Button("Costas")) SetAngle(new Vector3(0, 180, 0));
                    if (GUILayout.Button("Lateral")) SetAngle(new Vector3(0, 90, 0));
                    if (GUILayout.Button("3/4")) SetAngle(new Vector3(20, 45, 0));
                    if (GUILayout.Button("Topo")) SetAngle(new Vector3(90, 0, 0));
                }
                var angles = O.camera.angles;
                angles.x = EditorGUILayout.FloatField("Pitch (°)", angles.x);
                angles.y = EditorGUILayout.FloatField("Yaw (°)", angles.y);
                angles.z = EditorGUILayout.FloatField("Roll (°)", angles.z);
                O.camera.angles = angles;
                O.camera.focus = EditorGUILayout.Vector3Field("Offset do alvo (mundo)", O.camera.focus);
                O.camera.positionOffset = EditorGUILayout.Vector3Field("Offset da posição (mundo)", O.camera.positionOffset);
                O.camera.distance = EditorGUILayout.FloatField("Distância", O.camera.distance);
                O.camera.pan = EditorGUILayout.Vector2Field("Pan horizontal / vertical", O.camera.pan);
                O.camera.perspective = EditorGUILayout.Popup("Projeção", O.camera.perspective ? 1 : 0,
                    new[] { "Ortográfica", "Perspectiva" }) == 1;
                if (O.camera.perspective)
                {
                    O.camera.fov = EditorGUILayout.FloatField("Field of View", O.camera.fov);
                    EditorGUILayout.HelpBox("Em perspectiva, a profundidade e a rotação podem variar o tamanho aparente.", MessageType.Info);
                }
                else O.camera.size = EditorGUILayout.FloatField("Orthographic Size", O.camera.size);
                O.camera.near = EditorGUILayout.FloatField("Near clipping", O.camera.near);
                O.camera.far = EditorGUILayout.FloatField("Far clipping", O.camera.far);
                O.camera.automatic = EditorGUILayout.Toggle("Enquadrar todos os clips", O.camera.automatic);
                if (O.camera.automatic) O.camera.margin = EditorGUILayout.Slider("Margem proporcional", O.camera.margin, 0, 1);
            }
            if (O.camera.exact && O.camera.automatic) O.camera.automatic = false;
            O.camera.customAspect = EditorGUILayout.Toggle("Proporção personalizada", O.camera.customAspect);
            if (O.camera.customAspect) O.camera.aspect = EditorGUILayout.FloatField("Proporção (L/A)", O.camera.aspect);
            O.camera.msaa = EditorGUILayout.IntPopup("MSAA do alvo", O.camera.msaa, new[] { "1×", "2×", "4×", "8×" }, new[] { 1, 2, 4, 8 });
            O.camera.overrideAA = EditorGUILayout.Toggle("Ajustar AA da câmera URP", O.camera.overrideAA);
            if (O.camera.overrideAA) O.camera.antialiasing = EnumField("Antialiasing URP", O.camera.antialiasing);
            O.alpha = EnumField("Transparência", O.alpha);
            if (O.alpha == AlphaMethod.Native)
            {
                O.unpremultiply = EditorGUILayout.Toggle("Converter alpha premultiplicado", O.unpremultiply);
                if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp && !urp.allowPostProcessAlphaOutput)
                    EditorGUILayout.HelpBox("Alpha Processing está desativado no URP Asset ativo. Pós-processamento pode descartar alpha.", MessageType.Warning);
            }
            else EditorGUILayout.HelpBox("Dois fundos requerem composição linear e a mesma imagem de primeiro plano em ambos os renders.", MessageType.Info);

            Heading("Direções e origem");
            O.camera.orbitCamera = EditorGUILayout.Popup("Gerar direções", O.camera.orbitCamera ? 1 : 0,
                new[] { "Rotacionar modelo", "Orbitar câmera" }) == 1;
            EditorGUILayout.LabelField("As duas opções podem produzir iluminação diferente.", EditorStyles.wordWrappedMiniLabel);
            O.front = EnumField("Eixo frontal do modelo", O.front);
            O.frontOffset = EditorGUILayout.FloatField("Offset frontal (°)", O.frontOffset);
            O.views = EnumField("Direções", O.views);
            if (O.views == Views.One) O.single = DirectionField(O.single);
            if (O.views == Views.Five)
                EditorGUILayout.LabelField("Capture N, NE, E, SE e S. Espelhe NE, E e SE para NW, W e SW com SpriteRenderer.flipX.", EditorStyles.wordWrappedMiniLabel);
            if (O.views == Views.Custom)
            {
                for (int i = 0; i < O.custom.Count; i++)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        O.custom[i] = DirectionField(O.custom[i]);
                        if (GUILayout.Button("−", GUILayout.Width(24))) { O.custom.RemoveAt(i--); GUI.changed = true; }
                    }
                }
                if (GUILayout.Button("Adicionar ângulo")) { O.custom.Add(new Direction("Vista" + (O.custom.Count + 1), 0)); GUI.changed = true; }
            }
            O.anchor = EnumField("Referência do pivô", O.anchor);
            if (O.anchor == Anchor.Normalized) O.pivot = EditorGUILayout.Vector2Field("Pivô normalizado", O.pivot);
            if (O.anchor == Anchor.LocalPoint) O.localAnchor = EditorGUILayout.Vector3Field("Ponto local do modelo", O.localAnchor);
            if (O.anchor == Anchor.Transform) selection.anchor = ObjectField("Transform de referência", selection.anchor);
        }

        void SetAngle(Vector3 angle) { O.camera.angles = angle; GUI.changed = true; }

        static Direction DirectionField(Direction d)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                d.name = EditorGUILayout.TextField(d.name);
                d.yaw = EditorGUILayout.FloatField(d.yaw, GUILayout.Width(70));
            }
            return d;
        }

        void OutputPanel()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label("Resolução");
                foreach (var n in new[] { 128, 256, 512 })
                    if (GUILayout.Button(n.ToString())) { O.width = n; O.height = n; GUI.changed = true; }
            }
            O.width = EditorGUILayout.IntField("Largura", O.width);
            O.height = EditorGUILayout.IntField("Altura", O.height);
            O.frames = EditorGUILayout.Toggle("Frames individuais", O.frames);
            O.sheets = EditorGUILayout.Toggle("Spritesheets", O.sheets);
            if (O.sheets)
            {
                O.columns = EditorGUILayout.IntField("Colunas", O.columns);
                O.padding = EditorGUILayout.IntField("Padding (px)", O.padding);
                O.maxTexture = EditorGUILayout.IntPopup("Limite por textura", O.maxTexture,
                    new[] { "1024", "2048", "4096", "8192", "16384" }, new[] { 1024, 2048, 4096, 8192, 16384 });
            }
            O.clips2D = EditorGUILayout.Toggle("Gerar Animation Clips 2D", O.clips2D);
            O.ppu = EditorGUILayout.FloatField("Pixels Per Unit", O.ppu);
            O.filter = EnumField("Filtro", O.filter);
            O.compression = EnumField("Compressão", O.compression);
            using (new EditorGUILayout.HorizontalScope())
            {
                O.output = EditorGUILayout.TextField("Pasta em Assets", O.output);
                if (GUILayout.Button("…", GUILayout.Width(24)))
                {
                    var absolute = EditorUtility.OpenFolderPanel("Pasta de exportação", Application.dataPath, "");
                    if (!string.IsNullOrEmpty(absolute))
                    {
                        var path = FileUtil.GetProjectRelativePath(absolute);
                        if (path == "Assets" || path.StartsWith("Assets/", StringComparison.Ordinal)) O.output = path;
                        else uiError = "Escolha uma pasta dentro de Assets.";
                    }
                }
            }
        }

        void PresetPanel()
        {
            if (!selection.model) return;
            Heading("Presets do projeto");
            var store = SpriteBakerPresets.instance;
            if (store.Error != null) EditorGUILayout.HelpBox(store.Error, MessageType.Error);
            var entries = store.items;
            var root = selection.model.transform;
            var selectedIndex = entries.IndexOf(selectedPreset) + 1;
            var index = EditorGUILayout.Popup("Carregar preset", selectedIndex,
                new[] { "Selecione…" }.Concat(entries.Select(p => p.name)).ToArray());
            if (index != selectedIndex)
            {
                selectedPreset = index > 0 ? entries[index - 1] : null;
                if (selectedPreset != null)
                {
                    var entry = selectedPreset;
                    selection.options = entry.options.Copy();
                    selection.camera = Resolve<Camera>(entry.camera);
                    var legacyAnchor = Resolve<Transform>(entry.anchor);
                    selection.anchor = entry.anchorPath switch
                    {
                        "." => root,
                        null or "" => legacyAnchor && legacyAnchor.IsChildOf(root) ? legacyAnchor : null,
                        _ => root.Find(entry.anchorPath)
                    };
                    presetName = entry.name;
                    RequestPreview();
                }
            }
            using (new EditorGUI.DisabledScope(index == 0))
            {
                if (GUILayout.Button("Excluir preset"))
                {
                    var updated = new List<SpriteBakerPresets.Preset>(entries);
                    updated.RemoveAt(index - 1);
                    if (store.Persist(updated))
                    {
                        if (presetName == selectedPreset.name) presetName = "";
                        selectedPreset = null;
                    }
                }
            }
            presetName = EditorGUILayout.TextField("Nome do preset", presetName);
            if (!GUILayout.Button("Salvar / atualizar preset") || string.IsNullOrWhiteSpace(presetName)) return;
            presetName = presetName.Trim();
            var preset = new SpriteBakerPresets.Preset { name = presetName };
            preset.camera = selection.camera ? GlobalObjectId.GetGlobalObjectIdSlow(selection.camera).ToString() : "";
            preset.anchor = "";
            preset.anchorPath = selection.anchor && selection.anchor.IsChildOf(root)
                ? selection.anchor == root ? "." : AnimationUtility.CalculateTransformPath(selection.anchor, root)
                : "";
            preset.options = O.Copy();
            var saved = new List<SpriteBakerPresets.Preset>(store.items);
            var existing = saved.FindIndex(p => p.name == presetName);
            if (existing < 0) saved.Add(preset);
            else saved[existing] = preset;
            if (store.Persist(saved)) selectedPreset = preset;
        }

        static T Resolve<T>(string id) where T : UnityEngine.Object =>
            GlobalObjectId.TryParse(id ?? "", out var key) ? GlobalObjectId.GlobalObjectIdentifierToObjectSlow(key) as T : null;

        void PreviewPanel()
        {
            Heading("Preview");
            var clips = SelectedClips();
            var dirs = DirectionHandler.Resolve(O);
            clipIndex = Mathf.Clamp(clipIndex, 0, clips.Length - 1);
            directionIndex = Mathf.Clamp(directionIndex, 0, Mathf.Max(0, dirs.Count - 1));
            int count = 1;
            using (new EditorGUI.DisabledScope(CaptureCoordinator.Busy && !CaptureCoordinator.Previewing))
            {
                EditorGUI.BeginChangeCheck();
                clipIndex = EditorGUILayout.Popup(clipIndex, clips.Select(c => c ? c.name : "Pose estática").ToArray());
                if (dirs.Count > 0)
                    directionIndex = EditorGUILayout.Popup(directionIndex, dirs.Select(d => d.name + "  " + d.yaw.ToString("0.##") + "°").ToArray());
                try { count = new SampleTimes(clips[clipIndex], O).Time.Length; }
                catch (ArgumentException) { }
                frameIndex = Mathf.Clamp(frameIndex, 0, count - 1);
                if (count > 1) frameIndex = EditorGUILayout.IntSlider("Frame", frameIndex + 1, 1, count) - 1;
                if (EditorGUI.EndChangeCheck()) RequestPreview();
                using (new EditorGUILayout.HorizontalScope())
                {
                    autoPreview = GUILayout.Toggle(autoPreview, "Atualizar", "Button");
                    using (new EditorGUI.DisabledScope(count < 2 || !CanPreviewHere()))
                        playback = GUILayout.Toggle(playback, "Reproduzir", "Button");
                    using (new EditorGUI.DisabledScope(!selection.model))
                        if (GUILayout.Button(O.playMode && !EditorApplication.isPlaying ? "Preview em Play" : "Renderizar"))
                            RenderPreview();
                }
            }
            background = EditorGUILayout.Popup(background, new[] { "Quadriculado", "Fundo claro", "Fundo escuro", "Canal alpha" });

            var available = GUILayoutUtility.GetRect(100, 100, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            var aspect = previewFrame != null ? (float)previewFrame.Width / previewFrame.Height : (float)Mathf.Max(1, O.width) / Mathf.Max(1, O.height);
            var w = Mathf.Min(available.width, available.height * aspect);
            var h = w / aspect;
            var area = new Rect(available.center.x - w / 2, available.center.y - h / 2, w, h);
            if (Event.current.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(area, background == 1 ? new Color(.89f, .89f, .89f) : new Color(.16f, .16f, .16f));
                if (background == 0) Checkerboard(area);
                if (previewTexture)
                {
                    if (background == 3) EditorGUI.DrawTextureAlpha(area, previewTexture, ScaleMode.StretchToFill);
                    else GUI.DrawTexture(area, previewTexture, ScaleMode.StretchToFill, true);
                    var p = previewFrame.Pivot;
                    var origin = new Vector2(area.x + area.width * p.x, area.yMax - area.height * p.y);
                    var marker = new Color(1, .66f, .17f);
                    EditorGUI.DrawRect(new Rect(origin.x - 6, origin.y, 13, 1), marker);
                    EditorGUI.DrawRect(new Rect(origin.x, origin.y - 6, 1, 13), marker);
                }
                var border = new Color(.6f, .6f, .6f);
                EditorGUI.DrawRect(new Rect(area.x, area.y, area.width, 1), border);
                EditorGUI.DrawRect(new Rect(area.x, area.yMax - 1, area.width, 1), border);
                EditorGUI.DrawRect(new Rect(area.x, area.y, 1, area.height), border);
                EditorGUI.DrawRect(new Rect(area.xMax - 1, area.y, 1, area.height), border);
            }
            PreviewInput(area);
            if (!O.camera.exact) EditorGUILayout.LabelField("Arraste para orbitar • Alt + arraste para roll • Botão do meio para pan • Roda para zoom", EditorStyles.wordWrappedMiniLabel);
            if (previewFrame != null)
                EditorGUILayout.LabelField($"{previewFrame.Sequence} · frame {previewFrame.Index + 1} · {previewFrame.Width} × {previewFrame.Height} · pivô {previewFrame.Pivot:F3}", EditorStyles.wordWrappedMiniLabel);
            if (previewFrame?.Warning != null) EditorGUILayout.HelpBox(previewFrame.Warning, MessageType.Warning);
        }

        void PreviewInput(Rect area)
        {
            var e = Event.current;
            if (!selection.model || O.camera.exact || !area.Contains(e.mousePosition) ||
                (CaptureCoordinator.Busy && !CaptureCoordinator.Previewing)) return;
            if (e.type == EventType.MouseDrag)
            {
                if (e.button == 0 && e.alt) O.camera.angles.z += e.delta.x * .5f;
                else if (e.button == 0 || e.button == 1)
                {
                    O.camera.angles.x += e.delta.y * .5f;
                    O.camera.angles.y += e.delta.x * .5f;
                }
                else if (e.button == 2)
                {
                    var height = O.camera.perspective
                        ? 2 * O.camera.distance * Mathf.Tan(O.camera.fov * Mathf.Deg2Rad * .5f) : 2 * O.camera.size;
                    O.camera.pan -= new Vector2(e.delta.x, -e.delta.y) * (height / Mathf.Max(1, area.height));
                }
                else return;
            }
            else if (e.type == EventType.ScrollWheel)
            {
                O.camera.automatic = false;
                var factor = Mathf.Exp(e.delta.y * .045f);
                if (O.camera.perspective) O.camera.distance = Mathf.Max(.001f, O.camera.distance * factor);
                else O.camera.size = Mathf.Max(.001f, O.camera.size * factor);
            }
            else return;
            e.Use();
            RequestPreview();
        }

        static void Checkerboard(Rect area)
        {
            const int tile = 12;
            for (int y = 0; y < Mathf.CeilToInt(area.height / tile); y++)
                for (int x = 0; x < Mathf.CeilToInt(area.width / tile); x++)
                    if ((x + y) % 2 == 0)
                        EditorGUI.DrawRect(new Rect(area.x + x * tile, area.y + y * tile,
                            Mathf.Min(tile, area.width - x * tile), Mathf.Min(tile, area.height - y * tile)), new Color(.29f, .29f, .29f));
        }

        void Actions()
        {
            if (CaptureCoordinator.Busy)
            {
                var r = GUILayoutUtility.GetRect(40, 21, GUILayout.ExpandWidth(true));
                EditorGUI.ProgressBar(r, CaptureCoordinator.Progress, CaptureCoordinator.Phase);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button(CaptureCoordinator.Paused ? "Retomar" : "Pausar")) CaptureCoordinator.TogglePause();
                    if (GUILayout.Button("Cancelar")) { playback = false; previewAt = double.PositiveInfinity; CaptureCoordinator.Cancel(); }
                }
            }
            else
            {
                using (new EditorGUI.DisabledScope(!selection.model))
                {
                    if (GUILayout.Button("Gerar animação / pose selecionada")) Bake(false);
                    if (GUILayout.Button("Processar todos os clips")) Bake(true);
                }
            }
            if (!string.IsNullOrEmpty(uiError)) EditorGUILayout.HelpBox(uiError, MessageType.Error);
            if (!string.IsNullOrEmpty(CaptureCoordinator.Status))
                EditorGUILayout.HelpBox(CaptureCoordinator.Status, CaptureCoordinator.StatusType);
        }

        void Bake(bool all)
        {
            playback = false;
            previewAt = double.PositiveInfinity;
            uiError = null;
            var clips = SelectedClips();
            var s = CopySelection();
            if (!all) s.exportClipIndex = Mathf.Clamp(clipIndex, 0, clips.Length - 1);
            CaptureCoordinator.Start(s);
        }

        BakeSelection CopySelection() => new()
        {
            model = selection.model, animationRoot = selection.animationRoot, anchor = selection.anchor, camera = selection.camera,
            staticPose = selection.staticPose, clips = new List<AnimationClip>(selection.clips), options = O.Copy()
        };

        AnimationClip[] SelectedClips()
        {
            var clips = selection.clips.Where(c => c).Distinct().ToArray();
            return selection.staticPose || clips.Length == 0 ? new AnimationClip[] { null } : clips;
        }

        bool CanPreviewHere() => selection.model && O.playMode == EditorApplication.isPlaying;

        void RequestPreview()
        {
            uiError = null;
            if (autoPreview && CanPreviewHere()) previewAt = EditorApplication.timeSinceStartup + .15;
            Repaint();
        }

        void RenderPreview()
        {
            if (!selection.model || CaptureCoordinator.Busy && !CaptureCoordinator.Previewing) return;
            if (!O.playMode && EditorApplication.isPlaying) { uiError = "Saia do Play Mode para usar o fluxo Edit Mode."; return; }
            var dirs = DirectionHandler.Resolve(O);
            if (dirs.Count == 0) return;
            var sequence = Mathf.Clamp(clipIndex, 0, SelectedClips().Length - 1) * dirs.Count + Mathf.Clamp(directionIndex, 0, dirs.Count - 1);
            CaptureCoordinator.Start(CopySelection(), sequence, frameIndex);
        }

        void UpdatePreview()
        {
            if (!CanPreviewHere() || EditorApplication.isCompiling) return;
            var now = EditorApplication.timeSinceStartup;
            if (now >= previewAt)
            {
                previewAt = double.PositiveInfinity;
                RenderPreview();
            }
            if (!playback || CaptureCoordinator.Busy || now < advanceAt || previewFrame == null) return;
            try
            {
                var clips = SelectedClips();
                var samples = new SampleTimes(clips[Mathf.Clamp(clipIndex, 0, clips.Length - 1)], O);
                var next = (frameIndex + 1) % samples.Time.Length;
                if (next == 0 && !samples.Loop) { playback = false; Repaint(); return; }
                advanceAt = now + Mathf.Max(.001f, next == 0 ? samples.Duration - samples.KeyTime(frameIndex) :
                    samples.KeyTime(next) - samples.KeyTime(frameIndex));
                frameIndex = next;
                RenderPreview();
            }
            catch (ArgumentException) { playback = false; }
        }

        static void Heading(string title)
        {
            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
        }

        static T ObjectField<T>(string label, T value, string tooltip = null) where T : UnityEngine.Object =>
            (T)EditorGUILayout.ObjectField(new GUIContent(label, tooltip), value, typeof(T), true);

        static T EnumField<T>(string label, T value, string tooltip = null) where T : Enum =>
            (T)EditorGUILayout.EnumPopup(new GUIContent(label, tooltip), value);
    }
}
