using UnityEngine;
using UnityEditor;

namespace FractureTool.Editors
{
    [CustomEditor(typeof(FractureController))]
    public class FractureControllerEditor : Editor
    {
        private bool showModeOptions = true;
        private bool showMaterialOptions = true;
        private bool showPhysicsOptions = true;
        private bool showActionButtons = true;

        private bool showCustomPhysics = true;

        public override void OnInspectorGUI()
        {
            FractureController controller = (FractureController)target;

            // Record every change made below so it can be undone and is saved with the scene
            Undo.RecordObject(controller, "Modify Fracture Controller");
            EditorGUI.BeginChangeCheck();

            // Header
            EditorGUILayout.Space();
            GUIStyle headerStyle = new GUIStyle(EditorStyles.boldLabel);
            headerStyle.fontSize = 16;
            headerStyle.normal.textColor = Color.white;

            GUI.backgroundColor = new Color(0.2f, 0.4f, 0.8f);
            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.LabelField("FRACTURE TOOL", headerStyle);
            EditorGUILayout.EndVertical();
            GUI.backgroundColor = Color.white;

            EditorGUILayout.Space();
            DrawSetupWarnings(controller);

            // Main Configuration
            showModeOptions = EditorGUILayout.BeginFoldoutHeaderGroup(showModeOptions, "Main Configuration");
            if (showModeOptions)
            {
                EditorGUILayout.BeginVertical("helpbox");

                EditorGUI.BeginChangeCheck();
                FractureController.FractureMode newMode = (FractureController.FractureMode)EditorGUILayout.EnumPopup("Fracture Mode:", controller.mode);

                if (EditorGUI.EndChangeCheck())
                {
                    controller.mode = newMode;
                    // Swap the mode component after the inspector has finished drawing
                    EditorApplication.delayCall += () => { if (controller != null) controller.SetFractureMode(controller.mode); };
                }

                controller.previewMode = EditorGUILayout.Toggle("Preview Mode:", controller.previewMode);

                // Mode info
                DrawModeInfo(controller.mode);

                EditorGUILayout.EndVertical();
            }
            EditorGUILayout.EndFoldoutHeaderGroup();

            // Materials
            showMaterialOptions = EditorGUILayout.BeginFoldoutHeaderGroup(showMaterialOptions, "Materials");
            if (showMaterialOptions)
            {
                EditorGUILayout.BeginVertical("helpbox");

                controller.interiorMaterial = (Material)EditorGUILayout.ObjectField("Interior Material:", controller.interiorMaterial, typeof(Material), false);
                controller.fragmentMaterial = (Material)EditorGUILayout.ObjectField("Fragment Material:", controller.fragmentMaterial, typeof(Material), false);

                if (controller.fragmentMaterial == null)
                {
                    EditorGUILayout.HelpBox("If no fragment material is assigned, the original object's material will be used.", MessageType.Info);
                }

                EditorGUILayout.EndVertical();
            }
            EditorGUILayout.EndFoldoutHeaderGroup();

            // General Physics
            showPhysicsOptions = EditorGUILayout.BeginFoldoutHeaderGroup(showPhysicsOptions, "General Physics");
            if (showPhysicsOptions)
            {
                EditorGUILayout.BeginVertical("helpbox");

                controller.applyPhysics = EditorGUILayout.Toggle("Apply Physics:", controller.applyPhysics);
                controller.destroyOriginal = EditorGUILayout.Toggle("Destroy Original:", controller.destroyOriginal);
                controller.fragmentSeparation = EditorGUILayout.Slider("Fragment Separation:", controller.fragmentSeparation, 0f, 0.1f);

                EditorGUILayout.Space();
                EditorGUILayout.LabelField("Physics Control", EditorStyles.boldLabel);
                controller.useExplosionForce = EditorGUILayout.Toggle("Use Explosion Force:", controller.useExplosionForce);

                if (controller.useExplosionForce)
                {
                    controller.globalExplosionForce = EditorGUILayout.Slider("Global Explosion Force:", controller.globalExplosionForce, 0f, 10f);
                }
                else
                {
                    EditorGUILayout.HelpBox("Fragments will only be affected by gravity (collapse effect)", MessageType.Info);
                }

                EditorGUILayout.Space();
                EditorGUILayout.LabelField("Fragment Lifetime", EditorStyles.boldLabel);
                controller.autoDestroy = EditorGUILayout.Toggle("Auto Destroy Fragments:", controller.autoDestroy);

                if (controller.autoDestroy)
                {
                    controller.destroyAfterSeconds = EditorGUILayout.Slider("Destroy After (seconds):", controller.destroyAfterSeconds, 1f, 30f);
                }

                EditorGUILayout.Space();
                EditorGUILayout.LabelField("Impact", EditorStyles.boldLabel);
                controller.breakOnImpact = EditorGUILayout.Toggle(new GUIContent("Break On Impact:", "Break when something hits the object harder than the threshold."), controller.breakOnImpact);
                if (controller.breakOnImpact)
                {
                    controller.impactThreshold = EditorGUILayout.Slider(new GUIContent("Impact Threshold (m/s):", "Minimum relative speed of the collision."), controller.impactThreshold, 0.5f, 30f);
                    EditorGUILayout.HelpBox("Collisions are only reported when this object or the one hitting it has a Rigidbody.", MessageType.None);
                }

                EditorGUILayout.EndVertical();
            }
            EditorGUILayout.EndFoldoutHeaderGroup();

            // Mode specific options
            EditorGUILayout.Space();
            DrawModeSpecificOptions(controller);

            // Custom Physics Section (only show when Custom is selected)
            if (controller.materialType == FractureController.MaterialType.Custom)
            {
                EditorGUILayout.Space();
                showCustomPhysics = EditorGUILayout.BeginFoldoutHeaderGroup(showCustomPhysics, "Custom Physics Settings");
                if (showCustomPhysics)
                {
                    EditorGUILayout.BeginVertical("helpbox");

                    // Quick preset buttons
                    EditorGUILayout.LabelField("Quick Presets:", EditorStyles.boldLabel);
                    EditorGUILayout.BeginHorizontal();
                    if (GUILayout.Button("Lightweight", GUILayout.Width(80)))
                        controller.SetCustomPhysicsPreset("lightweight");
                    if (GUILayout.Button("Heavy", GUILayout.Width(60)))
                        controller.SetCustomPhysicsPreset("heavy");
                    if (GUILayout.Button("Bouncy", GUILayout.Width(60)))
                        controller.SetCustomPhysicsPreset("bouncy");
                    if (GUILayout.Button("Reset", GUILayout.Width(60)))
                        controller.SetCustomPhysicsPreset("default");

                    EditorGUILayout.EndHorizontal();

                    EditorGUILayout.Space();

                    // Custom physics properties
                    DrawCustomPhysicsProperties(controller);

                    EditorGUILayout.EndVertical();
                }
                EditorGUILayout.EndFoldoutHeaderGroup();
            }

            // Action Buttons
            showActionButtons = EditorGUILayout.BeginFoldoutHeaderGroup(showActionButtons, "Actions");
            if (showActionButtons)
            {
                EditorGUILayout.BeginVertical("helpbox");

                // Preview Button
                GUI.backgroundColor = Color.green;
                if (GUILayout.Button("PREVIEW FRACTURE", GUILayout.Height(35)))
                {
                    controller.Preview();
                    SceneView.RepaintAll();
                }

                EditorGUILayout.Space(5);

                // Fracture Button (fragments are physics objects, so this needs Play Mode)
                GUI.backgroundColor = Color.red;
                using (new EditorGUI.DisabledScope(!Application.isPlaying || controller.HasFractured))
                {
                    if (GUILayout.Button("FRACTURE OBJECT", GUILayout.Height(40)))
                        controller.Fracture();
                }
                GUI.backgroundColor = Color.white;

                if (!Application.isPlaying)
                    EditorGUILayout.HelpBox("Enter Play Mode to fracture. Preview works in both modes.", MessageType.None);

                EditorGUILayout.EndVertical();
            }
            EditorGUILayout.EndFoldoutHeaderGroup();

            // Current Status
            EditorGUILayout.Space();
            EditorGUILayout.BeginVertical("helpbox");
            EditorGUILayout.LabelField("Current Status", EditorStyles.boldLabel);
            EditorGUILayout.LabelField($"Mode: {controller.mode}");
            EditorGUILayout.LabelField($"Preview: {(controller.previewMode ? "Enabled" : "Disabled")}");
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space();
            DrawProFeatures();
            DrawReviewLine();

            if (EditorGUI.EndChangeCheck())
                PrefabUtility.RecordPrefabInstancePropertyModifications(controller);
        }

        const string ProUrl = "https://assetstore.unity.com/packages/tools/physics/fracture-tool-pro-410486";
        const string FreeUrl = "https://assetstore.unity.com/packages/tools/physics/fracture-tool-free-410372";
        const string ProFoldoutKey = "FractureTool.ShowProFeatures";

        readonly (string title, string detail)[] proFeatures =
        {
            ("Radial, Random Planes and Grid modes", "Cracks from a center point, random cuts and uniform blocks."),
            ("Bake", "Cut in the editor, break at runtime with no cutting cost. 30 objects breaking at once: 428 ms without Bake, 27 ms with it."),
            ("Cells Per Frame", "Spreads big Voronoi fractures over several frames to avoid hitches."),
            ("Trigger tags", "Break when an object with one of your tags touches it."),
            ("Events", "onFractured UnityEvent and a C# event with the list of fragments."),
            ("Material presets", "Wood, Stone, Glass and Metal, ready to use."),
            ("UV correction", "Five methods to recompute fragment UVs, with a scale control."),
        };

        GUIStyle proBadge;
        GUIStyle featureTitle;
        GUIStyle featureDetail;
        Texture2D badgeTexture;

        void OnDisable()
        {
            if (badgeTexture != null) DestroyImmediate(badgeTexture);
        }

        void InitProStyles()
        {
            if (proBadge != null) return;

            badgeTexture = MakeTexture(new Color(0.91f, 0.38f, 0.05f));
            proBadge = new GUIStyle(EditorStyles.miniBoldLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Color.white, background = badgeTexture }
            };
            featureTitle = new GUIStyle(EditorStyles.boldLabel);
            featureDetail = new GUIStyle(EditorStyles.miniLabel) { wordWrap = true };
        }

        static Texture2D MakeTexture(Color color)
        {
            Texture2D tex = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            tex.SetPixel(0, 0, color);
            tex.Apply();
            return tex;
        }

        void DrawProFeatures()
        {
            InitProStyles();

            bool show = EditorPrefs.GetBool(ProFoldoutKey, true);
            bool newShow = EditorGUILayout.BeginFoldoutHeaderGroup(show, "Fracture Tool Pro");
            if (newShow != show) EditorPrefs.SetBool(ProFoldoutKey, newShow);

            if (newShow)
            {
                EditorGUILayout.BeginVertical("helpbox");

                foreach (var (title, detail) in proFeatures)
                {
                    EditorGUILayout.BeginHorizontal();
                    GUILayout.Label("PRO", proBadge, GUILayout.Width(32), GUILayout.Height(16));
                    // Greyed title: the feature is locked in this edition
                    using (new EditorGUI.DisabledScope(true))
                        GUILayout.Label(title, featureTitle);
                    EditorGUILayout.EndHorizontal();
                    GUILayout.Label(detail, featureDetail);
                    EditorGUILayout.Space(2);
                }

                EditorGUILayout.Space(4);
                GUI.backgroundColor = new Color(0.91f, 0.38f, 0.05f);
                if (GUILayout.Button("Get Fracture Tool Pro", GUILayout.Height(28)))
                    Application.OpenURL(ProUrl);
                GUI.backgroundColor = Color.white;

                EditorGUILayout.LabelField("Same components and settings: importing Pro over this package upgrades it in place.", EditorStyles.centeredGreyMiniLabel);

                EditorGUILayout.EndVertical();
            }
            EditorGUILayout.EndFoldoutHeaderGroup();
        }

        static void DrawReviewLine()
        {
            EditorGUILayout.Space();
            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            GUILayout.Label("Enjoying Fracture Tool?", EditorStyles.miniLabel);
            if (EditorGUILayout.LinkButton("Leave a review"))
                Application.OpenURL(FreeUrl + "#reviews");
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();
        }

        void DrawSetupWarnings(FractureController controller)
        {
            MeshFilter mf = controller.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null || controller.GetComponent<MeshRenderer>() == null)
            {
                EditorGUILayout.HelpBox("This object needs a MeshFilter with a mesh and a MeshRenderer to be fractured.", MessageType.Error);
            }
            else if (!mf.sharedMesh.isReadable)
            {
                EditorGUILayout.HelpBox("Mesh is not readable. Enable Read/Write in the model import settings, otherwise fracturing fails in builds.", MessageType.Warning);
                string path = AssetDatabase.GetAssetPath(mf.sharedMesh);
                if (AssetImporter.GetAtPath(path) is ModelImporter importer && GUILayout.Button("Enable Read/Write"))
                {
                    importer.isReadable = true;
                    importer.SaveAndReimport();
                }
            }

            if (controller.GetComponent<Collider>() == null)
                EditorGUILayout.HelpBox("A Collider is required (used for the fracture bounds, clicks and triggers).", MessageType.Warning);
        }

        void DrawModeInfo(FractureController.FractureMode mode)
        {
            string info = mode switch
            {
                FractureController.FractureMode.Voronoi => "Organic fracture based on Voronoi cells",
                FractureController.FractureMode.Simple => "Simple horizontal cut",
                _ => "Unknown fracture mode"
            };

            EditorGUILayout.HelpBox(info, MessageType.Info);
        }

        void DrawModeSpecificOptions(FractureController controller)
        {
            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.LabelField($"Mode Specific Options - {controller.mode}", EditorStyles.boldLabel);

            switch (controller.mode)
            {
                case FractureController.FractureMode.Voronoi:
                    DrawVoronoiOptions(controller);
                    break;
                case FractureController.FractureMode.Simple:
                    EditorGUILayout.HelpBox("Simple fracture: One horizontal cut.\nNo additional configuration required.", MessageType.Info);
                    break;
            }

            EditorGUILayout.EndVertical();
        }

        static void RecordComponent(Component component)
        {
            if (GUI.changed)
                PrefabUtility.RecordPrefabInstancePropertyModifications(component);
        }

        void DrawVoronoiOptions(FractureController controller)
        {
            VoronoiGenerator vg = controller.GetVoronoiComponent();
            if (vg == null) return;
            Undo.RecordObject(vg, "Modify Voronoi Settings");

            vg.pointCount = EditorGUILayout.IntSlider("Number of Points:", vg.pointCount, 3, 200);

            EditorGUILayout.HelpBox($"Estimated fragments: ~{vg.pointCount}", vg.pointCount > 60 ? MessageType.Warning : MessageType.Info);
            RecordComponent(vg);
        }

        void OnSceneGUI()
        {
            FractureController controller = (FractureController)target;

            Handles.BeginGUI();
            GUILayout.BeginArea(new Rect(10, 10, 250, 140));
            GUILayout.BeginVertical("box");
            GUILayout.Label($"Fracture Mode: {controller.mode}");
            GUILayout.Label($"Material: {controller.materialType}");
            GUILayout.Label($"Preview: {(controller.previewMode ? "ON" : "OFF")}");

            if (controller.materialType == FractureController.MaterialType.Custom)
            {
                GUILayout.Label($"Custom Mass: {controller.customPhysics.mass:F2}");
                GUILayout.Label($"Custom Force: {controller.customPhysics.explosionForceMultiplier:F1}x");
            }

            GUILayout.EndVertical();
            GUILayout.EndArea();
            Handles.EndGUI();
        }

        void DrawCustomPhysicsProperties(FractureController controller)
        {
            var physics = controller.customPhysics;

            // Basic Physics
            EditorGUILayout.LabelField("Basic Physics Properties", EditorStyles.boldLabel);
            physics.mass = EditorGUILayout.Slider("Mass:", physics.mass, 0.1f, 3f);
            physics.drag = EditorGUILayout.Slider("Drag:", physics.drag, 0f, 2f);
            physics.angularDrag = EditorGUILayout.Slider("Angular Drag:", physics.angularDrag, 0f, 2f);
            physics.gravityScale = EditorGUILayout.Slider("Gravity Scale:", physics.gravityScale, 0.1f, 2f);

            EditorGUILayout.Space();

            // Material Properties
            EditorGUILayout.LabelField("Material Properties", EditorStyles.boldLabel);
            physics.bounciness = EditorGUILayout.Slider("Bounciness:", physics.bounciness, 0f, 1f);
            physics.friction = EditorGUILayout.Slider("Friction:", physics.friction, 0f, 2f);

            EditorGUILayout.Space();

            // Fracture Behavior
            EditorGUILayout.LabelField("Fracture Behavior", EditorStyles.boldLabel);
            physics.explosionForceMultiplier = EditorGUILayout.Slider("Explosion Force Multiplier:", physics.explosionForceMultiplier, 0.1f, 5f);
            physics.fragmentMultiplier = EditorGUILayout.Slider("Fragment Multiplier:", physics.fragmentMultiplier, 0.1f, 3f);

            // Show effective values
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Calculated Values", EditorStyles.miniBoldLabel);
            EditorGUI.BeginDisabledGroup(true);
            EditorGUILayout.FloatField("Effective Explosion Force:", controller.globalExplosionForce * physics.explosionForceMultiplier);
            EditorGUI.EndDisabledGroup();
        }
    }
}
