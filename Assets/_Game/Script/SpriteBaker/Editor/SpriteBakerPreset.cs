using System;
using System.Collections.Generic;
using UnityEngine;

namespace Western.SpriteBaking
{
    internal enum BakerMode { EditMode, PlayMode }
    internal enum BakerLighting { Studio, SceneLights, FullScene }
    internal enum BakerDirections { OrbitCamera, RotateModel }
    internal enum BakerAlpha { BlackAndWhite, CameraAlpha }

    [Serializable]
    internal sealed class BakerDirection
    {
        public bool enabled = true;
        public string name = "Base";
        public Vector3 angles;
    }

    [Serializable]
    internal sealed class BakerSettings
    {
        public BakerMode mode;
        public BakerLighting lighting;
        public bool useSceneCamera;
        public bool preserveCameraAspect = true;
        public bool useCameraStack = true;
        public bool orthographic = true;
        public bool explicitPosition;
        public Vector3 position = new Vector3(3, 2, -3);
        public Vector3 angles = new Vector3(25, -45, 0);
        public Vector3 focus = new Vector3(0, 1, 0);
        public Vector2 pan;
        public float distance = 5;
        public float orthographicSize = 1.5f;
        public float fieldOfView = 35;
        public float near = 0.03f;
        public float far = 100;
        public bool customAspect;
        public float aspect = 1;
        public int cullingMask = -1;

        public int width = 256;
        public int height = 256;
        public int supersampling = 1;
        public BakerAlpha alpha;
        public Color previewBackground = new Color(0.22f, 0.24f, 0.28f);
        public int fps = 12;
        public int columns = 8;
        public int warmupFrames = 2;
        public BakerDirections directionMode;
        public List<BakerDirection> directions = new List<BakerDirection> { new BakerDirection() };
        public Vector2 pivot = new Vector2(0.5f, 0.15f);
        public float pixelsPerUnit = 100;
        public string directory = "Assets/SpriteBakes";
        public bool exportSheet = true;
        public bool exportFrames;

        public float CaptureAspect => customAspect ? aspect : (float)width / height;

        public BakerSettings Copy() => JsonUtility.FromJson<BakerSettings>(JsonUtility.ToJson(this));

        public void Clamp()
        {
            width = Mathf.Clamp(width, 1, 4096);
            height = Mathf.Clamp(height, 1, 4096);
            fps = Mathf.Clamp(fps, 1, 240);
            columns = Mathf.Clamp(columns, 1, 4096);
            warmupFrames = Mathf.Clamp(warmupFrames, 0, 120);
            distance = Mathf.Max(0.01f, distance);
            orthographicSize = Mathf.Max(0.001f, orthographicSize);
            fieldOfView = Mathf.Clamp(fieldOfView, 1, 179);
            near = Mathf.Max(0.001f, near);
            far = Mathf.Max(near + 0.001f, far);
            aspect = Mathf.Max(0.01f, aspect);
            pivot = new Vector2(Mathf.Clamp01(pivot.x), Mathf.Clamp01(pivot.y));
            pixelsPerUnit = Mathf.Max(0.01f, pixelsPerUnit);
        }
    }

    /// <summary>Reusable capture configuration stored as an Editor asset.</summary>
    public sealed class SpriteBakerPreset : ScriptableObject
    {
        [SerializeField, HideInInspector] internal GameObject modelAsset;
        [SerializeField, HideInInspector] internal string modelSceneId;
        [SerializeField, HideInInspector] internal string cameraSceneId;
        [SerializeField, HideInInspector] internal BakerSettings settings;
    }
}
