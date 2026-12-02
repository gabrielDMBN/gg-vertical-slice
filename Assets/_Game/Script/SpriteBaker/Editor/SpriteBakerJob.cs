using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Western.SpriteBaking
{
    internal sealed class SpriteBakerJob : IDisposable
    {
        readonly BakerSettings settings;
        readonly GameObject model;
        readonly Camera camera;
        readonly Transform animationRoot;
        readonly AnimationClip[] clips;
        readonly BakerDirection[] directions;
        readonly bool single;
        readonly int selectedFrame;
        readonly SpriteBakerExport output;
        SpriteBakerCapture capture;
        int clipIndex, directionIndex, frame, readyAt;
        bool sampled;

        public bool IsPreview { get; }
        public int Total { get; }
        public int Completed { get; private set; }
        public Color32[] Pixels { get; private set; }
        public Bounds Bounds { get; private set; }
        public string Destination { get; private set; }
        public int Width => settings.width;
        public int Height => settings.height;

        public SpriteBakerJob(BakerSettings settings, GameObject model, Camera camera, Transform animationRoot,
            AnimationClip[] clips, BakerDirection[] directions, bool single, int selectedFrame, bool preview)
        {
            this.settings = settings;
            this.model = model;
            this.camera = camera;
            this.animationRoot = animationRoot;
            this.clips = clips;
            this.directions = directions;
            this.single = single;
            this.selectedFrame = selectedFrame;
            IsPreview = preview;
            Total = checked(clips.Sum(Count) * directions.Length);
            if (!preview) output = new SpriteBakerExport(settings, model.name);
        }

        public static int FrameCount(AnimationClip clip, int fps) => clip ? Mathf.Max(1, Mathf.CeilToInt(clip.length * fps - 0.0001f)) : 1;

        int Count(AnimationClip clip) => single || IsPreview ? 1 : FrameCount(clip, settings.fps);

        public bool Tick()
        {
            bool play = settings.mode == BakerMode.PlayMode;
            if (play && EditorApplication.isPaused) return false;
            AnimationClip clip = clips[clipIndex];
            BakerDirection direction = directions[directionIndex];
            int length = Count(clip);
            float time = clip ? Mathf.Min(clip.length, (single || IsPreview ? selectedFrame : frame) / (float)settings.fps) : 0;
            if (!sampled)
            {
                bool first = capture == null;
                if (first)
                {
                    capture = new SpriteBakerCapture(settings, model, camera, animationRoot);
                    capture.SetClip(clip);
                }
                if (frame == 0) output?.BeginSequence(clip, single, direction, length);
                capture.Sample(time, direction);
                sampled = true;
                if (play)
                {
                    readyAt = Time.frameCount + (first ? Mathf.Max(1, settings.warmupFrames) : 1);
                    EditorApplication.QueuePlayerLoopUpdate();
                    return false;
                }
            }
            if (play && Time.frameCount < readyAt) return false;

            Pixels = capture.Capture(direction);
            if (IsPreview) Bounds = capture.GetBounds();
            output?.WriteFrame(Pixels, frame, time);
            Completed++;
            sampled = false;
            if (++frame < length) return false;
            frame = 0;
            if (++directionIndex < directions.Length) return false;
            directionIndex = 0;
            capture.Dispose();
            capture = null;
            if (++clipIndex < clips.Length) return false;
            if (output != null) Destination = output.Finish();
            return true;
        }

        public void Dispose()
        {
            try { capture?.Dispose(); }
            finally { output?.Dispose(); }
        }
    }
}
