using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace SpriteBaker
{
    [InitializeOnLoad]
    internal static class CaptureCoordinator
    {
        const string PendingKey = "West.SpriteBaker.Pending";
        const string ResultKey = "West.SpriteBaker.PlayResult";
        const string ResultImage = "Library/SpriteBaker/PlayPreview.png";
        static CaptureSession session;
        static bool enterAutomatically, finishing, asPreview;
        static string playModelId;
        internal static CapturedFrame LastFrame { get; private set; }
        internal static string Status { get; private set; }
        internal static MessageType StatusType { get; private set; } = MessageType.Info;
        internal static bool Busy => session != null || SessionState.GetString(PendingKey, "") != "";
        internal static bool Previewing => session != null && asPreview;
        internal static bool Paused => session?.Paused == true;
        internal static float Progress => session?.Progress ?? 0;
        internal static string Phase => session?.Phase ?? "Aguardando Play Mode";
        internal static event Action Changed;

        static CaptureCoordinator()
        {
            EditorApplication.update += Update;
            EditorApplication.playModeStateChanged += ModeChanged;
            AssemblyReloadEvents.beforeAssemblyReload += StopForReload;
            EditorApplication.quitting += StopForReload;
        }

        internal static void Start(BakeSelection selection, int sequence = -1, int frame = 0)
        {
            if (Busy)
            {
                if (!Previewing) return;
                Close();
            }
            LastFrame = null;
            var preview = sequence >= 0;
            try
            {
                if (!selection.options.playMode && EditorApplication.isPlaying)
                    throw new InvalidOperationException("Saia do Play Mode para usar o fluxo Edit Mode.");
                var plan = new BakePlan(selection, preview);
                if (preview && (sequence >= plan.Sequences.Count || frame < 0 || frame >= plan.Sequences[sequence].Samples.Time.Length))
                    throw new ArgumentException("Frame ou direção fora do intervalo.");
                if (plan.Options.playMode && !EditorApplication.isPlaying)
                {
                    if (EditorApplication.isPlayingOrWillChangePlaymode)
                        throw new InvalidOperationException("Aguarde a transição de Play Mode.");
                    var pending = new PendingSelection(selection, sequence, frame);
                    SessionState.SetString(PendingKey, JsonUtility.ToJson(pending));
                    EditorApplication.isPlaying = true;
                    SetStatus("Entrando em Play Mode para capturar.");
                    return;
                }
                Open(selection, plan, sequence, frame);
            }
            catch (Exception e) { Fail(e); }
        }

        static void Open(BakeSelection selection, BakePlan plan, int sequence, int frame)
        {
            asPreview = sequence >= 0;
            if (plan.Options.playMode)
            {
                var play = new PlayModeCaptureSession(selection, plan, sequence, frame);
                session = play;
                play.Dispatch = Execute;
            }
            else session = new EditModeCaptureSession(selection, plan, sequence, frame);
            session.Frame += result =>
            {
                result.Model = selection.model;
                LastFrame = result;
                Changed?.Invoke();
            };
            SetStatus(null);
        }

        static void Update()
        {
            if (session is EditModeCaptureSession edit && !EditorApplication.isCompiling)
                Execute(edit.Tick);
        }

        static void Execute(Action a)
        {
            try
            {
                if (session == null || finishing) return;
                a();
                if (session.Done)
                {
                    finishing = true;
                    EditorApplication.delayCall += Finish;
                }
                Changed?.Invoke();
            }
            catch (Exception e)
            {
                finishing = true;
                var failed = session;
                EditorApplication.delayCall += () => { if (session == failed) Fail(e); };
            }
        }

        static void Finish()
        {
            if (!finishing || session == null || !session.Done) return;
            try
            {
                var warning = session.Warning;
                var captured = session.Captured;
                var result = session.Commit(n => EditorUtility.DisplayDialog("Sprite Baker", $"Sobrescrever {n} arquivos existentes?", "Sobrescrever", "Cancelar"));
                var text = asPreview ? "Preview atualizado." : result ? $"{captured} frames exportados em {session.Plan.BaseFolder}." : "Exportação cancelada.";
                Close();
                SetStatus(warning == null ? text : text + "\n" + warning, warning == null ? MessageType.Info : MessageType.Warning);
                RestorePlayMode(asPreview);
            }
            catch (Exception e) { Fail(e); }
        }

        internal static void TogglePause()
        {
            if (session == null || finishing) return;
            session.SetPaused(!session.Paused);
            Changed?.Invoke();
        }

        internal static void Cancel()
        {
            var hadPending = SessionState.GetString(PendingKey, "") != "";
            SessionState.EraseString(PendingKey);
            Close();
            SetStatus("Captura cancelada. Os arquivos em Assets foram preservados.");
            if (hadPending) EditorApplication.isPlaying = false;
            RestorePlayMode();
        }

        static void Close()
        {
            var old = session;
            session = null;
            finishing = false;
            old?.Dispose();
        }

        static void Fail(Exception e)
        {
            try { Close(); }
            finally
            {
                SetStatus(e.Message, MessageType.Error);
                RestorePlayMode();
            }
        }

        static void SetStatus(string status, MessageType type = MessageType.Info)
        {
            Status = status;
            StatusType = type;
            Changed?.Invoke();
        }

        static void RestorePlayMode(bool keepPreview = false)
        {
            if (!enterAutomatically) return;
            enterAutomatically = false;
            var result = new PlayResult { status = Status, severity = StatusType, model = playModelId };
            playModelId = null;
            if (keepPreview && LastFrame is { } frame)
            {
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(ResultImage));
                    var png = ImageConversion.EncodeArrayToPNG(frame.Pixels, GraphicsFormat.R8G8B8A8_UNorm,
                        (uint)frame.Width, (uint)frame.Height);
                    File.WriteAllBytes(ResultImage, png);
                    result.hasImage = true;
                    result.pivot = frame.Pivot;
                    result.sequence = frame.Sequence;
                    result.index = frame.Index;
                    result.warning = frame.Warning;
                }
                catch (Exception e)
                {
                    result.status += "\nFalha ao preservar o preview ao sair do Play Mode: " + e.Message;
                    result.severity = MessageType.Warning;
                }
            }
            SessionState.SetString(ResultKey, JsonUtility.ToJson(result));
            EditorApplication.isPlaying = false;
        }

        static void RecoverPlayResult()
        {
            var json = SessionState.GetString(ResultKey, "");
            if (string.IsNullOrEmpty(json)) return;
            SessionState.EraseString(ResultKey);
            var result = JsonUtility.FromJson<PlayResult>(json);
            Texture2D image = null;
            try
            {
                if (result.hasImage)
                {
                    image = new Texture2D(2, 2, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
                    if (!image.LoadImage(File.ReadAllBytes(ResultImage)))
                        throw new IOException("O PNG do preview não pôde ser lido.");
                    LastFrame = new CapturedFrame
                    {
                        Model = GlobalObjectId.TryParse(result.model ?? "", out var modelId)
                            ? GlobalObjectId.GlobalObjectIdentifierToObjectSlow(modelId) as GameObject : null,
                        Width = image.width, Height = image.height, Pixels = image.GetPixels32(),
                        Pivot = result.pivot, Index = result.index, Sequence = result.sequence, Warning = result.warning
                    };
                }
                SetStatus(result.status, result.severity);
            }
            catch (Exception e) { SetStatus(result.status + "\n" + e.Message, MessageType.Warning); }
            finally
            {
                if (image) UnityEngine.Object.DestroyImmediate(image);
                if (File.Exists(ResultImage)) File.Delete(ResultImage);
            }
        }

        static void StopForReload() => Close();

        static void ModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                if (string.IsNullOrEmpty(SessionState.GetString(PendingKey, ""))) return;
                enterAutomatically = true;
                // Add the capture scene and its runtime components after the
                // editor has finished loading and activating the Play Mode scene.
                EditorApplication.delayCall += ResumePending;
            }
            else if (state is PlayModeStateChange.ExitingPlayMode or PlayModeStateChange.ExitingEditMode)
            {
                if (session == null) return;
                Close();
                SetStatus("Captura encerrada durante a troca de modo.");
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                enterAutomatically = false;
                SessionState.EraseString(PendingKey);
                RecoverPlayResult();
                Changed?.Invoke();
            }
        }

        static void ResumePending()
        {
            var json = SessionState.GetString(PendingKey, "");
            if (!EditorApplication.isPlaying || string.IsNullOrEmpty(json)) return;
            SessionState.EraseString(PendingKey);
            try
            {
                var pending = JsonUtility.FromJson<PendingSelection>(json);
                var selection = pending.Resolve();
                playModelId = pending.model;
                Open(selection, new BakePlan(selection, pending.sequence >= 0), pending.sequence, pending.frame);
            }
            catch (Exception e) { Fail(e); }
        }

        [Serializable]
        sealed class PlayResult
        {
            public string status, sequence, warning, model;
            public MessageType severity;
            public bool hasImage;
            public int index;
            public Vector2 pivot;
        }

        [Serializable]
        sealed class PendingSelection
        {
            public string model, root, camera, anchor;
            public string[] clips;
            public BakerOptions options;
            public bool staticPose;
            public int sequence, frame, exportClipIndex;

            internal PendingSelection(BakeSelection s, int sequence, int frame)
            {
                model = Id(s.model); root = Id(s.animationRoot); camera = Id(s.camera); anchor = Id(s.anchor);
                clips = s.clips.Where(c => c).Select(Id).ToArray();
                options = s.options.Copy();
                staticPose = s.staticPose;
                exportClipIndex = s.exportClipIndex;
                this.sequence = sequence;
                this.frame = frame;
            }

            static string Id(UnityEngine.Object asset)
            {
                if (!asset) return "";
                var go = asset is Component c ? c.gameObject : asset as GameObject;
                if (go && !EditorUtility.IsPersistent(asset) && (string.IsNullOrEmpty(go.scene.path) || go.scene.isDirty))
                    throw new InvalidOperationException("Salve a cena das referências selecionadas antes de iniciar o Play Mode automaticamente.");
                var id = GlobalObjectId.GetGlobalObjectIdSlow(asset);
                if (id.identifierType == 0) throw new InvalidOperationException($"Salve a referência {asset.name} antes de entrar no Play Mode.");
                return id.ToString();
            }

            static T Get<T>(string id) where T : UnityEngine.Object
            {
                if (string.IsNullOrEmpty(id)) return null;
                if (GlobalObjectId.TryParse(id, out var key) && GlobalObjectId.GlobalObjectIdentifierToObjectSlow(key) is T item && item)
                    return item;
                throw new InvalidOperationException($"Não foi possível recuperar uma referência da sessão ({typeof(T).Name}).");
            }

            internal BakeSelection Resolve() => new()
            {
                model = Get<GameObject>(model), animationRoot = Get<GameObject>(root), camera = Get<Camera>(camera),
                anchor = Get<Transform>(anchor), clips = clips.Select(Get<AnimationClip>).ToList(),
                options = options, staticPose = staticPose, exportClipIndex = exportClipIndex
            };
        }
    }
}
