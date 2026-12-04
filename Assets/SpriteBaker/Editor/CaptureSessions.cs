using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SpriteBaker
{
    internal sealed class CapturedFrame
    {
        internal GameObject Model;
        internal Color32[] Pixels;
        internal Vector2 Pivot;
        internal int Width, Height, Index;
        internal string Sequence, Warning;
    }

    internal abstract class CaptureSession : IDisposable
    {
        internal readonly BakePlan Plan;
        internal event Action<CapturedFrame> Frame;
        internal bool Done { get; private set; }
        internal int Captured { get; private set; }
        internal float Progress => preview ? (Done ? 1 : 0) : (float)Captured / Plan.Total;
        internal string Phase { get; private set; }
        internal string Warning { get; private set; }
        internal bool Paused { get; private set; }
        protected readonly CaptureEnvironment Environment;
        protected readonly AnimationSampler Sampler;
        readonly CaptureCameraController camera;
        readonly SpriteCaptureRenderer renderer;
        readonly SpriteSheetBuilder export;
        readonly Mesh mesh;
        readonly bool preview;
        readonly int previewSequence, previewFrame;
        readonly bool playing;
        readonly float originalDelta;
        readonly LivePoseSnapshot livePose;
        int fitSequence, fitFrame, sequenceIndex, frameIndex, warmup;
        bool ready, sequenceStarted, sampled, gameTimeStarted, disposed, changedDelta;
        Vector2 pivot;

        protected CaptureSession(BakeSelection selection, BakePlan plan, bool playing, int previewSequence, int previewFrame)
        {
            Plan = plan;
            this.playing = playing;
            this.previewSequence = previewSequence;
            this.previewFrame = previewFrame;
            preview = previewSequence >= 0;
            originalDelta = Time.captureDeltaTime;
            var o = Plan.Options;
            try
            {
                Environment = new CaptureEnvironment(selection, o, playing);
                var evaluated = o.camera.automatic ? plan.FitSequences : plan.Sequences;
                if (Environment.Live && evaluated.Exists(s => s.Clip && (s.Clip.legacy || !Environment.AnimationRoot.GetComponent<Animator>())))
                    throw new InvalidOperationException("Para amostrar clipes Legacy ou uma raiz sem Animator no Play Mode, use uma cópia temporária.");
                if (Environment.Live && evaluated.Exists(s => s.Clip)) livePose = new LivePoseSnapshot(Environment.Model);
                Sampler = new AnimationSampler(Environment, playing, o.lockRoot);
                var validated = new System.Collections.Generic.HashSet<AnimationClip>();
                foreach (var sequence in evaluated)
                {
                    if (!validated.Add(sequence.Clip)) continue;
                    var warning = Sampler.Validate(sequence.Clip);
                    Warning ??= warning;
                }
                camera = new CaptureCameraController(Environment, o);
                renderer = new SpriteCaptureRenderer(Environment, camera, o, bakeSkin: !playing);
                if (o.camera.automatic) mesh = new Mesh { hideFlags = HideFlags.HideAndDontSave };
                if (!preview) export = new SpriteSheetBuilder(o);
                Phase = o.camera.automatic ? "Calculando enquadramento" : "Preparando captura";
            }
            catch { Dispose(); throw; }
        }

        internal void SetPaused(bool paused)
        {
            if (Done || paused == Paused) return;
            Paused = paused;
            if (GameTime && gameTimeStarted) Sampler.PausePlayback(paused);
            if (paused) RestoreDelta();
            else ApplyDelta();
        }

        bool GameTime => playing && Plan.Options.playback == PosePlayback.GameTime && Current.Clip;
        BakePlan.Sequence Current => Plan.Sequences[sequenceIndex];

        internal void Prepare()
        {
            if (Paused || Done || disposed || sampled) return;
            if (!ready)
            {
                // Keep preflight cancellable even on long clips.
                for (int budget = 0; mesh && fitSequence < Plan.FitSequences.Count && budget < 8; budget++)
                {
                    var sequence = Plan.FitSequences[fitSequence];
                    if (fitFrame == 0) Sampler.Begin(sequence.Clip);
                    Sampler.Sample(sequence.Clip, sequence.Samples.Time[fitFrame]);
                    camera.AccumulateFit(sequence.Direction, mesh);
                    if (++fitFrame == sequence.Samples.Time.Length)
                    {
                        Sampler.End();
                        fitFrame = 0;
                        fitSequence++;
                    }
                }
                if (mesh && fitSequence < Plan.FitSequences.Count) return;
                livePose?.Restore();
                pivot = camera.Pivot();
                if (pivot.x < 0 || pivot.x > 1 || pivot.y < 0 || pivot.y > 1)
                    throw new ArgumentException("O pivô normalizado deve estar entre 0 e 1.");
                ready = true;
                if (preview) sequenceIndex = previewSequence;
            }

            var sequenceToRender = Current;
            if (!sequenceStarted)
            {
                if (preview && !GameTime) frameIndex = previewFrame;
                Sampler.Begin(sequenceToRender.Clip, GameTime, sequenceToRender.Samples.Time[frameIndex]);
                if (GameTime) Sampler.PausePlayback(true);
                if (!playing)
                    Sampler.Sample(sequenceToRender.Clip, sequenceToRender.Samples.Time[frameIndex]);
                warmup = playing ? Mathf.Max(0, Plan.Options.warmup) : 0;
                sequenceStarted = true;
                if (playing && Plan.Options.controlledStep) ApplyDelta();
                Phase = warmup > 0 ? "Aquecendo câmera e modelo" : "Renderizando";
            }

            if (!GameTime) Sampler.Sample(sequenceToRender.Clip, sequenceToRender.Samples.Time[frameIndex]);
            sampled = true;
        }

        internal void Render()
        {
            if (!sampled || Paused || Done || disposed) return;
            sampled = false;
            var sequence = Current;
            if (sequence.Clip && Plan.Options.lockRoot) Sampler.StabilizeRoot();
            if (warmup > 0)
            {
                renderer.Capture(sequence.Direction, false);
                warmup--;
                return;
            }
            Phase = "Renderizando " + sequence.Name;
            if (GameTime && gameTimeStarted)
            {
                var time = Sampler.PlaybackTime;
                if (time + .0001 < sequence.Samples.Time[frameIndex]) return;
                if (frameIndex + 1 < sequence.Samples.Time.Length && time > sequence.Samples.Time[frameIndex + 1] + .0001)
                    throw new InvalidOperationException("A reprodução real passou por mais de um instante de captura. Reduza o FPS, habilite o passo controlado ou use amostragem.");
            }
            if (GameTime && !gameTimeStarted)
            {
                gameTimeStarted = true;
                Sampler.PausePlayback(false);
            }

            var emit = !preview || frameIndex == previewFrame;
            if (emit)
            {
                var pixels = renderer.Capture(sequence.Direction,
                    prime: !playing && sequence.Clip && (preview || frameIndex == 0));
                var warning = renderer.AlphaWarning;
                if (warning != null && !preview) throw new InvalidOperationException(warning);
                warning ??= AlphaCapture.Inspect(pixels, Plan.Options.width, Plan.Options.height, !preview);
                if (warning != null) Warning ??= sequence.Name + " — " + warning;
                Frame?.Invoke(new CapturedFrame
                {
                    Pixels = pixels, Width = Plan.Options.width, Height = Plan.Options.height,
                    Pivot = pivot, Index = frameIndex, Sequence = sequence.Name, Warning = warning
                });
                if (!preview)
                {
                    if (frameIndex == 0) export.Begin(sequence, pivot);
                    export.Add(pixels);
                }
                Captured++;
            }
            else renderer.Capture(sequence.Direction, false);

            frameIndex++;
            if ((preview && emit) || frameIndex >= sequence.Samples.Time.Length)
            {
                Sampler.End();
                livePose?.Restore();
                frameIndex = 0;
                sequenceStarted = gameTimeStarted = false;
                if (preview || ++sequenceIndex == Plan.Sequences.Count)
                {
                    Done = true;
                    RestoreDelta();
                    Phase = preview ? "Preview pronto" : "Aguardando importação";
                }
            }
        }

        void ApplyDelta()
        {
            if (playing && Plan.Options.controlledStep)
            {
                var interval = 1 / Mathf.Max(Plan.Options.fps, Current.Samples.FrameRate);
                if (Current.Samples.Time.Length > 1)
                {
                    var times = Current.Samples.Time;
                    var tail = times[^1] - times[^2];
                    if (tail > .00001f) interval = Mathf.Min(interval, tail);
                }
                Time.captureDeltaTime = interval;
                changedDelta = true;
            }
        }

        void RestoreDelta()
        {
            if (!changedDelta) return;
            Time.captureDeltaTime = originalDelta;
            changedDelta = false;
        }

        internal bool Commit(Func<int, bool> confirm) => export == null || export.Commit(confirm);

        public virtual void Dispose()
        {
            if (disposed) return;
            disposed = true;
            try
            {
                RestoreDelta();
                Sampler?.Dispose();
                livePose?.Restore();
            }
            finally
            {
                renderer?.Dispose();
                camera?.Dispose();
                if (mesh) Object.DestroyImmediate(mesh);
                try { Environment?.Dispose(); }
                finally { export?.Dispose(); }
            }
        }

        sealed class LivePoseSnapshot
        {
            readonly (Transform t, Vector3 p, Quaternion q, Vector3 s)[] transforms;
            readonly (SkinnedMeshRenderer renderer, float[] weights)[] skins;

            internal LivePoseSnapshot(GameObject model)
            {
                transforms = Array.ConvertAll(model.GetComponentsInChildren<Transform>(true),
                    t => (t, t.localPosition, t.localRotation, t.localScale));
                skins = Array.ConvertAll(model.GetComponentsInChildren<SkinnedMeshRenderer>(true), r =>
                {
                    var weights = new float[r.sharedMesh ? r.sharedMesh.blendShapeCount : 0];
                    for (int i = 0; i < weights.Length; i++) weights[i] = r.GetBlendShapeWeight(i);
                    return (r, weights);
                });
            }

            internal void Restore()
            {
                foreach (var (t, p, q, s) in transforms)
                    if (t) { t.SetLocalPositionAndRotation(p, q); t.localScale = s; }
                foreach (var (r, weights) in skins)
                    if (r && r.sharedMesh)
                        for (int i = 0; i < Mathf.Min(weights.Length, r.sharedMesh.blendShapeCount); i++) r.SetBlendShapeWeight(i, weights[i]);
            }
        }
    }

    internal sealed class EditModeCaptureSession : CaptureSession
    {
        internal EditModeCaptureSession(BakeSelection selection, BakePlan plan, int sequence = -1, int frame = 0)
            : base(selection, plan, false, sequence, frame) { }

        internal void Tick()
        {
            Prepare();
            Render();
        }
    }

    internal sealed class PlayModeCaptureSession : CaptureSession
    {
        readonly GameObject driver;
        internal Action<Action> Dispatch;

        internal PlayModeCaptureSession(BakeSelection selection, BakePlan plan, int sequence = -1, int frame = 0)
            : base(selection, plan, true, sequence, frame)
        {
            try
            {
                driver = new GameObject("Sprite Baker Runtime Driver") { hideFlags = HideFlags.HideAndDontSave };
                driver.AddComponent<RuntimeCaptureDriver>().Prepare = () => Dispatch?.Invoke(Prepare);
                driver.AddComponent<RuntimeCaptureEnd>().Tick = () => Dispatch?.Invoke(Render);
            }
            catch { Dispose(); throw; }
        }

        public override void Dispose()
        {
            if (driver) Object.DestroyImmediate(driver);
            base.Dispose();
        }
    }
}
