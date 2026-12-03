using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace SpriteBaker
{
    internal enum Sampling { Fps, Count, Instant }
    internal enum Anchor { Normalized, Center, Ground, Transform, LocalPoint }
    internal enum AlphaMethod { Native, TwoBackgrounds }
    internal enum PosePlayback { Sampled, GameTime }
    internal enum CaptureStage { Isolated, CurrentScene }
    internal enum Views { One, Four, Five, Eight, Custom }
    internal enum FrontAxis { PositiveZ, PositiveX, NegativeZ, NegativeX }

    [Serializable]
    internal sealed class CameraSettings
    {
        public bool exact, orbitCamera, perspective, automatic, overrideAA, customAspect;
        public Vector3 angles = new(20, 45, 0);
        public Vector3 focus, positionOffset;
        public Vector2 pan;
        public float distance = 8, size = 2, fov = 35, near = .03f, far = 100, aspect = 1, margin = .12f;
        public AntialiasingMode antialiasing;
        public int msaa = 1;
    }

    [Serializable]
    internal struct Direction
    {
        public string name;
        public float yaw;
        public Direction(string name, float yaw) { this.name = name; this.yaw = yaw; }
    }

    [Serializable]
    internal sealed class BakerOptions
    {
        public CameraSettings camera = new();
        public bool playMode, useLiveModel, useLiveCamera = true, useSceneLight = true, isolateLayer, includeParticles = true, includeShadows = true;
        public bool lockRoot = true, loopOverride, loop, final = true, useClipEnd = true, controlledStep;
        public bool frames, sheets = true, clips2D = true, unpremultiply;
        public int layer = 31, width = 256, height = 256, count = 12, columns = 4, padding, maxTexture = 4096, warmup = 2;
        public float fps = 12, start, end = 1, ppu = 100, frontOffset;
        public CaptureStage stage;
        public PosePlayback playback;
        public Sampling sampling;
        public Anchor anchor;
        public AlphaMethod alpha;
        public Views views;
        public FrontAxis front = FrontAxis.NegativeZ;
        public Vector2 pivot = new(.5f, .15f);
        public Vector3 localAnchor;
        public Direction single = new("N", 0);
        public List<Direction> custom = new() { new("Custom", 0) };
        public string output = "Assets/Sprites";
        public FilterMode filter = FilterMode.Bilinear;
        public TextureImporterCompression compression = TextureImporterCompression.Uncompressed;

        public BakerOptions Copy() => JsonUtility.FromJson<BakerOptions>(JsonUtility.ToJson(this));
    }

    [Serializable]
    internal sealed class BakeSelection
    {
        public GameObject model, animationRoot;
        public Camera camera;
        public Transform anchor;
        public List<AnimationClip> clips = new();
        public BakerOptions options = new();
        public bool staticPose;
        public int exportClipIndex = -1;
    }

    [FilePath("ProjectSettings/SpriteBakerPresets.asset", FilePathAttribute.Location.ProjectFolder)]
    internal sealed class SpriteBakerPresets : ScriptableSingleton<SpriteBakerPresets>
    {
        [Serializable]
        internal sealed class Preset
        {
            public string name, camera, anchor, anchorPath;
            public BakerOptions options;
        }

        [SerializeField] internal List<Preset> items = new();
        internal void Persist() => Save(true);
    }
}
