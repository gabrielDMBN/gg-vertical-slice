using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SpriteBaker.Tests
{
    public sealed class CaptureIntegrationTests
    {
        const string Horse = "Assets/LPHorse_Version_2_9/Version_2_9/Mesh/LP_Horse_Mesh_2_9.fbx";
        const string HorseIdle = "Assets/LPHorse_Version_2_9/Version_2_9/Animations/Transitions/Rig_Walk_Transition_FromIdleCenter.anim";
        const string Cowboy = "Assets/Cowboy/Cowboy/Prefabs/Cowboy.prefab";
        const string Horse1 = "Assets/_Game/Prefab/Horse/horse1.prefab";
        const string Horse1Idle = "Assets/_Game/Animation/Horse/Horse3D_Opt_Ver4/Idle.anim";

        [Test]
        public void StaticEditPreviewMatchesImportedTransparentPng()
        {
            RequireGpu();
            var model = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var material = Unlit(Color.yellow);
            model.GetComponent<Renderer>().sharedMaterial = material;
            var o = Options();
            o.frames = true;
            o.anchor = Anchor.LocalPoint;
            o.localAnchor = new Vector3(0, -.5f, 0);
            o.camera.angles = new Vector3(18, 37, 7);
            o.camera.automatic = true;
            var selection = new BakeSelection { model = model, options = o, staticPose = true };
            try
            {
                using var preview = new EditModeCaptureSession(selection, new BakePlan(selection, true), 0, 0);
                var expected = Run(preview).Single();
                AssertFrame(expected);
                using var bake = new EditModeCaptureSession(selection, new BakePlan(selection));
                var result = Run(bake).Single();
                Assert.That(result.Pivot, Is.EqualTo(expected.Pivot));
                CollectionAssert.AreEqual(expected.Pixels, result.Pixels);
                Assert.IsTrue(bake.Commit(_ => false));

                var seq = bake.Plan.Sequences.Single();
                var path = seq.Folder + "/" + seq.Name + ".png";
                var tex = new Texture2D(2, 2);
                try
                {
                    Assert.IsTrue(tex.LoadImage(File.ReadAllBytes(path)));
                    Assert.That((tex.width, tex.height), Is.EqualTo((o.width, o.height)));
                    CollectionAssert.AreEqual(expected.Pixels, tex.GetPixels32());
                }
                finally { Object.DestroyImmediate(tex); }
                var sprite = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().Single();
                Assert.That(sprite.pivot.x, Is.EqualTo(o.width * expected.Pivot.x).Within(.01));
                Assert.That(sprite.pivot.y, Is.EqualTo(o.height * expected.Pivot.y).Within(.01));
                Assert.That(sprite.pixelsPerUnit, Is.EqualTo(o.ppu));
                VerifyClip(seq, 1);
            }
            finally
            {
                AssetDatabase.DeleteAsset(o.output);
                Object.DestroyImmediate(model);
                Object.DestroyImmediate(material);
            }
        }

        [Test]
        public void PagedExportKeepsChronologyLoopDurationAndSpriteIds()
        {
            RequireGpu();
            var model = new GameObject("Baker pages");
            var clip = Slide();
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("Body", typeof(Transform), "m_LocalPosition.x"),
                AnimationCurve.Linear(0, 0, 1.1f, .5f));
            var o = Options();
            o.sampling = Sampling.Fps;
            o.loopOverride = o.loop = true;
            o.width = 64;
            o.height = 48;
            o.columns = 2;
            o.padding = 3;
            o.maxTexture = 144;
            try
            {
                var plan = new BakePlan(new BakeSelection { model = model, options = o, clips = { clip } });
                var sequence = plan.Sequences.Single();
                using var export = new SpriteSheetBuilder(o);
                export.Begin(sequence, new Vector2(.4f, .2f));
                for (int i = 0; i < sequence.Samples.Time.Length; i++)
                {
                    var pixels = new Color32[o.width * o.height];
                    pixels[0] = new Color32((byte)i, 0, 0, 255);
                    export.Add(pixels);
                }
                Assert.IsTrue(export.Commit(_ => false));
                var firstPage = $"{sequence.Folder}/{sequence.Name}_p001.png";
                var secondPage = $"{sequence.Folder}/{sequence.Name}_p002.png";
                var first = AssetDatabase.LoadAllAssetsAtPath(firstPage).OfType<Sprite>().OrderBy(s => s.name).ToArray();
                Assert.That(first.Length, Is.EqualTo(4));
                Assert.That(AssetDatabase.LoadAllAssetsAtPath(secondPage).OfType<Sprite>().Count(), Is.EqualTo(1));
                Assert.That(first[0].rect, Is.EqualTo(new Rect(0, 51, 64, 48)));
                Assert.That(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(first[0], out string guid, out long fileId), Is.True);
                var anim = AssetDatabase.LoadAssetAtPath<AnimationClip>($"{sequence.Folder}/{sequence.Name}.anim");
                var keys = AnimationUtility.GetObjectReferenceCurve(anim, AnimationUtility.GetObjectReferenceCurveBindings(anim).Single());
                Assert.That(keys.Take(5).Select(k => k.value.name), Is.EqualTo(Enumerable.Range(0, 5).Select(i => $"Slide_N_{i:0000}")));
                Assert.That(keys.Take(5).Select(k => k.time), Is.EqualTo(new[] { 0, .25f, .5f, .75f, 1 }).Within(.0001));
                VerifyClip(sequence, 5);
                Assert.IsFalse(export.Commit(_ => false));
                Assert.IsTrue(export.Commit(_ => true));
                var overwritten = AssetDatabase.LoadAllAssetsAtPath(firstPage).OfType<Sprite>().OrderBy(s => s.name).First();
                Assert.That(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(overwritten, out string newGuid, out long newFileId), Is.True);
                Assert.That((newGuid, newFileId), Is.EqualTo((guid, fileId)));
            }
            finally
            {
                AssetDatabase.DeleteAsset(o.output);
                Object.DestroyImmediate(model);
                Object.DestroyImmediate(clip);
            }
        }

        [Test]
        public void EditRendererFeatureAddsOutlineOutsideTheMeshAlpha()
        {
            RequireGpu();
            var model = GameObject.CreatePrimitive(PrimitiveType.Quad);
            var fill = Unlit(Color.red);
            model.GetComponent<Renderer>().sharedMaterial = fill;
            var camera = new GameObject("Test camera for screen outline").AddComponent<Camera>();
            camera.enabled = false;
            camera.allowHDR = false;
            camera.transform.position = new Vector3(0, 0, -4);
            camera.orthographic = true;
            camera.orthographicSize = 1;
            camera.aspect = 1.5f;
            var featureShader = Shader.Find("Hidden/Sprite Baker Tests/Screen Outline");
            Assert.That(featureShader, Is.Not.Null);
            var outline = new Material(featureShader);
            var active = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
            var pipeline = Object.Instantiate(active);
            var settings = new SerializedObject(pipeline);
            var list = settings.FindProperty("m_RendererDataList");
            var index = settings.FindProperty("m_DefaultRendererIndex").intValue;
            var renderer = Object.Instantiate((ScriptableRendererData)list.GetArrayElementAtIndex(index).objectReferenceValue);
            var feature = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();
            feature.name = "Sprite Baker test outline";
            feature.passMaterial = outline;
            feature.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.BeforeRenderingPostProcessing;
            renderer.rendererFeatures.Add(feature);
            list.GetArrayElementAtIndex(index).objectReferenceValue = renderer;
            settings.FindProperty("m_AllowPostProcessAlphaOutput").boolValue = true;
            settings.ApplyModifiedPropertiesWithoutUndo();
            var old = QualitySettings.renderPipeline;
            var o = Options();
            o.stage = CaptureStage.CurrentScene;
            o.camera.exact = true;
            var s = new BakeSelection { model = model, camera = camera, options = o, staticPose = true };
            try
            {
                Color32[] baseline;
                using (var plain = new EditModeCaptureSession(s, new BakePlan(s, true), 0, 0))
                    baseline = Run(plain).Single().Pixels;
                QualitySettings.renderPipeline = pipeline;
                using var outlined = new EditModeCaptureSession(s, new BakePlan(s, true), 0, 0);
                var shot = Run(outlined).Single();
                AssertFrame(shot);
                var outlinePixels = shot.Pixels.Where((p, i) => baseline[i].a == 0 && p.a > 240 &&
                    p.r < 8 && p.g < 8 && p.b < 8).Count();
                Assert.That(outlinePixels, Is.GreaterThan(20));
            }
            finally
            {
                QualitySettings.renderPipeline = old;
                Object.DestroyImmediate(pipeline);
                Object.DestroyImmediate(renderer);
                Object.DestroyImmediate(feature);
                Object.DestroyImmediate(outline);
                Object.DestroyImmediate(fill);
                Object.DestroyImmediate(model);
                Object.DestroyImmediate(camera.gameObject);
            }
        }

        [Test]
        public void EditGenericAnimationKeepsExactCameraAndRestoresOnCancel()
        {
            RequireGpu();
            var model = new GameObject("Baker test animation");
            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "Body";
            body.transform.SetParent(model.transform, false);
            var material = Unlit(Color.cyan);
            body.GetComponent<Renderer>().sharedMaterial = material;
            var camera = new GameObject("Baker test source").AddComponent<Camera>();
            camera.enabled = false;
            camera.orthographic = true;
            camera.orthographicSize = 1.4f;
            camera.transform.SetPositionAndRotation(new Vector3(0, 0, -6), Quaternion.Euler(0, 0, 8));
            camera.aspect = 1.5f;
            var clip = Slide();
            var o = Options();
            o.stage = CaptureStage.CurrentScene;
            o.camera.exact = true;
            o.views = Views.Four;
            o.anchor = Anchor.Center;
            var s = new BakeSelection { model = model, camera = camera, options = o, clips = { clip } };
            var before = (camera.transform.position, camera.transform.rotation, camera.orthographicSize, camera.projectionMatrix, body.transform.localPosition);
            var rtBefore = Resources.FindObjectsOfTypeAll<RenderTexture>().Count(t => t.name.StartsWith("Sprite Baker"));
            try
            {
                using (var cancel = new EditModeCaptureSession(s, new BakePlan(s)))
                {
                    cancel.Tick();
                    Assert.That(cancel.Captured, Is.EqualTo(1));
                    Assert.IsFalse(cancel.Done);
                }
                Assert.IsFalse(Directory.Exists(o.output));
                Assert.IsFalse(AnimationMode.InAnimationMode());
                Assert.That(Resources.FindObjectsOfTypeAll<RenderTexture>().Count(t => t.name.StartsWith("Sprite Baker")), Is.EqualTo(rtBefore));

                using var bake = new EditModeCaptureSession(s, new BakePlan(s));
                var frames = Run(bake, () => Assert.That((camera.transform.position, camera.transform.rotation,
                    camera.orthographicSize, camera.projectionMatrix, body.transform.localPosition), Is.EqualTo(before)));
                Assert.That(frames.Select(f => f.Pivot).Distinct().Count(), Is.EqualTo(1));
                Assert.That(frames[0].Pixels, Is.Not.EqualTo(frames[1].Pixels));
                Assert.IsTrue(bake.Commit(_ => false));
                VerifyClip(bake.Plan.Sequences[0], 3);
            }
            finally
            {
                AssetDatabase.DeleteAsset(o.output);
                Object.DestroyImmediate(camera.gameObject);
                Object.DestroyImmediate(model);
                Object.DestroyImmediate(material);
                Object.DestroyImmediate(clip);
            }
        }

        [TestCase(0f, -.6f)]
        [TestCase(.25f, -.3f)]
        public void EditFirstFrameUsesTheRequestedPoseInsteadOfTheInitialModelPose(float start, float expectedX)
        {
            RequireGpu();
            var model = new GameObject("First pose fixture");
            model.AddComponent<Animator>();
            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "Body";
            body.transform.SetParent(model.transform, false);
            body.transform.localPosition = Vector3.right * .6f;
            body.transform.localScale = Vector3.one * .35f;
            var material = Unlit(Color.cyan);
            body.GetComponent<Renderer>().sharedMaterial = material;
            var clip = new AnimationClip { name = "First pose" };
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("Body", typeof(Transform), "m_LocalPosition.x"),
                AnimationCurve.Linear(0, -.6f, .5f, 0f));
            var options = Options();
            options.start = start;
            options.camera.angles = Vector3.zero;
            try
            {
                var selection = new BakeSelection { model = model, options = options, clips = { clip } };
                CapturedFrame first;
                using (var bake = new EditModeCaptureSession(selection, new BakePlan(selection)))
                    first = Run(bake)[0];
                Assert.That(body.transform.localPosition.x, Is.EqualTo(.6f));

                body.transform.localPosition = Vector3.right * expectedX;
                selection.staticPose = true;
                using var preview = new EditModeCaptureSession(selection, new BakePlan(selection, true), 0, 0);
                CollectionAssert.AreEqual(Run(preview).Single().Pixels, first.Pixels);
            }
            finally
            {
                Object.DestroyImmediate(model);
                Object.DestroyImmediate(material);
                Object.DestroyImmediate(clip);
            }
        }

        [Test]
        public void HorseIdleLoopStartsInTheSampledPoseInAllEightDirections()
        {
            RequireGpu();
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Horse1);
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Horse1Idle);
            if (!model || !clip) Assert.Ignore("The horse1 project fixture is optional.");
            var options = Options();
            options.width = options.height = 512;
            options.views = Views.Eight;
            options.front = FrontAxis.PositiveZ;
            options.sampling = Sampling.Fps;
            options.fps = 12;
            options.alpha = AlphaMethod.TwoBackgrounds;
            options.camera.angles = new Vector3(20, 0, 0);
            options.camera.focus = new Vector3(0, .85f, 0);
            options.camera.size = 2f;
            options.anchor = Anchor.Center;
            var selection = new BakeSelection { model = model, options = options, clips = { clip } };
            var plan = new BakePlan(selection);
            try
            {
                ILookup<string, CapturedFrame> frames;
                using (var bake = new EditModeCaptureSession(selection, plan))
                {
                    frames = Run(bake).ToLookup(frame => frame.Sequence);
                    Assert.IsTrue(bake.Commit(_ => false));
                }
                for (int i = 0; i < plan.Sequences.Count; i++)
                {
                    var sequence = plan.Sequences[i];
                    var rendered = frames[sequence.Name].ToArray();
                    Assert.That(rendered.Length, Is.EqualTo(sequence.Samples.Time.Length));
                    Assert.IsTrue(sequence.Samples.Loop);
                    var first = rendered[0];
                    Assert.That(first.Pixels.Any(p => p.a <= 2), Is.True, sequence.Name);
                    Assert.That(first.Pixels.Any(p => p.a > 240), Is.True, sequence.Name);
                    CapturedFrame previewFrame;
                    using (var preview = new EditModeCaptureSession(selection, new BakePlan(selection, true), i, 0))
                        previewFrame = Run(preview).Single();
                    Assert.That(previewFrame.Pixels.Any(p => p.a > 240), Is.True, sequence.Name);
                    Assert.That(SilhouetteDifference(first.Pixels, previewFrame.Pixels), Is.LessThan(.02), sequence.Name);
                    Assert.That(SilhouetteDifference(first.Pixels, rendered[^1].Pixels), Is.LessThan(.12), sequence.Name);
                    using var reference = new CaptureEnvironment(selection, options, false);
                    using var referenceCamera = new CaptureCameraController(reference, options);
                    using var referenceRenderer = new SpriteCaptureRenderer(reference, referenceCamera, options, bakeSkin: true);
                    clip.SampleAnimation(reference.AnimationRoot, 0);
                    var expected = referenceRenderer.Capture(sequence.Direction, prime: true);
                    Assert.That(SilhouetteDifference(first.Pixels, expected), Is.LessThan(.02), sequence.Name);
                    var layout = new SheetLayout(options, rendered.Length);
                    var page = rendered.Length > layout.Count ? "_p001" : "";
                    var texture = new Texture2D(2, 2);
                    try
                    {
                        Assert.IsTrue(texture.LoadImage(File.ReadAllBytes($"{sequence.Folder}/{sequence.Name}{page}.png")));
                        var cell = layout.Cell(0);
                        var atlas = texture.GetPixels32();
                        var exported = new Color32[options.width * options.height];
                        for (int row = 0; row < cell.height; row++)
                            Array.Copy(atlas, (cell.y + row) * texture.width + cell.x, exported, row * cell.width, cell.width);
                        CollectionAssert.AreEqual(first.Pixels, exported, sequence.Name);
                    }
                    finally { Object.DestroyImmediate(texture); }
                    VerifyClip(sequence, rendered.Length);
                }
            }
            finally { AssetDatabase.DeleteAsset(options.output); }
        }

        static double SilhouetteDifference(Color32[] first, Color32[] second)
        {
            int changed = 0, visible = 0;
            for (int i = 0; i < first.Length; i++)
            {
                bool a = first[i].a > 100, b = second[i].a > 100;
                if (a || b) visible++;
                if (a != b) changed++;
            }
            return (double)changed / Math.Max(1, visible);
        }

        [Test]
        public void RealHorseGenericUsesRectangularFramesAndStableGroundPivot()
        {
            RequireGpu();
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Horse);
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(HorseIdle);
            if (!model || !clip) Assert.Ignore("Horse asset is optional when the baker is installed in another project.");
            Assert.That(model.GetComponentInChildren<Animator>().isHuman, Is.False);
            var o = Options();
            o.anchor = Anchor.Ground;
            o.camera.automatic = true;
            o.camera.angles = new Vector3(15, 25, 0);
            o.width = 128;
            o.height = 64;
            o.views = Views.Custom;
            o.front = FrontAxis.PositiveX;
            o.custom = new List<Direction> { new("Front", 0), new("Side", 90) };
            var s = new BakeSelection { model = model, options = o, clips = { clip } };
            using var bake = new EditModeCaptureSession(s, new BakePlan(s, true), 1, 1);
            var result = Run(bake).Single();
            AssertFrame(result);
            Assert.That((result.Width, result.Height), Is.EqualTo((128, 64)));
            Assert.That(result.Pivot.y, Is.InRange(.01f, .65f));
            Assert.That(result.Warning, Is.Null);
        }

        [Test]
        public void RealCowboyHumanoidCapturesEightDirections()
        {
            RequireGpu();
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Cowboy);
            if (!model) Assert.Ignore("Cowboy asset is optional when the baker is installed in another project.");
            var animator = model.GetComponentInChildren<Animator>();
            Assert.That(animator && animator.avatar && animator.avatar.isHuman && animator.avatar.isValid, Is.True);
            var clip = animator.runtimeAnimatorController?.animationClips.FirstOrDefault(c => c.humanMotion) ??
                AssetDatabase.FindAssets("t:AnimationClip", new[] { "Assets/Cowboy" })
                    .SelectMany(g => AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GUIDToAssetPath(g)))
                    .OfType<AnimationClip>().FirstOrDefault(c => c.humanMotion && !c.name.StartsWith("__preview__")) ??
                AssetDatabase.LoadAllAssetsAtPath("Assets/LPHorse_Version_2_9/Version_2_9/ReactiveRider/Animations/ChestTwist.fbx")
                    .OfType<AnimationClip>().FirstOrDefault(c => c.humanMotion && !c.name.StartsWith("__preview__"));
            Assert.That(clip, Is.Not.Null, "The project should expose a Humanoid clip for this integration test.");
            var o = Options();
            o.views = Views.Eight;
            o.camera.automatic = true;
            o.camera.angles = new Vector3(24, -35, 11);
            o.sampling = Sampling.Instant;
            var s = new BakeSelection { model = model, options = o, clips = { clip } };
            using var bake = new EditModeCaptureSession(s, new BakePlan(s));
            var frames = Run(bake);
            Assert.That(frames.Count, Is.EqualTo(8));
            var suffixes = new[] { "S", "SL", "L", "NL", "N", "NR", "R", "SR" };
            Assert.That(frames.Select(f => f.Sequence),
                Is.EqualTo(suffixes.Select(suffix => BakePlan.SafeName(clip.name) + "_" + suffix)));
            Assert.That(frames.Select(f => f.Pivot).Distinct().Count(), Is.EqualTo(1));
            foreach (var result in frames) AssertFrame(result);
            try
            {
                Assert.IsTrue(bake.Commit(_ => false));
                foreach (var seq in bake.Plan.Sequences) VerifyClip(seq, 1);
            }
            finally { AssetDatabase.DeleteAsset(o.output); }
        }

        [UnityTest]
        [Timeout(90000)]
        public IEnumerator PlayModeWaitsForRuntimeOutlineAndPreservesAlphaWithPostProcessing()
        {
            RequireGpu();
            yield return new EnterPlayMode();
            yield return RunRuntimeCapture();
            yield return new ExitPlayMode();
        }

        static IEnumerator RunRuntimeCapture()
        {
            var model = new GameObject("Runtime outline fixture");
            var body = GameObject.CreatePrimitive(PrimitiveType.Quad);
            body.name = "Body";
            body.transform.SetParent(model.transform, false);
            var fill = Unlit(Color.green);
            var ink = Unlit(Color.black);
            body.GetComponent<Renderer>().sharedMaterial = fill;
            model.AddComponent<Animator>();
            var effect = model.AddComponent<RuntimeOutlineFixture>();
            effect.Outline = ink;

            var camera = new GameObject("Runtime test camera").AddComponent<Camera>();
            camera.enabled = false;
            camera.transform.position = new Vector3(0, 0, -5);
            camera.orthographic = true;
            camera.orthographicSize = 1;
            camera.aspect = 1.5f;
            camera.allowHDR = false;
            var data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.volumeLayerMask = 1 << 30;
            var volume = new GameObject("Test post processing").AddComponent<Volume>();
            volume.gameObject.layer = 30;
            volume.isGlobal = true;
            volume.priority = 10000;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var grading = profile.Add<ColorAdjustments>();
            grading.saturation.Override(-30);
            volume.sharedProfile = profile;

            var previousPipeline = QualitySettings.renderPipeline;
            var pipeline = Object.Instantiate((UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline);
            var serialized = new SerializedObject(pipeline);
            serialized.FindProperty("m_AllowPostProcessAlphaOutput").boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            QualitySettings.renderPipeline = pipeline;

            var clip = Slide();
            var o = Options();
            o.playMode = true;
            o.stage = CaptureStage.CurrentScene;
            o.useLiveModel = true;
            o.isolateLayer = true;
            o.camera.exact = true;
            o.warmup = 2;
            o.controlledStep = true;
            var selection = new BakeSelection { model = model, camera = camera, options = o, clips = { clip } };
            var originalDelta = Time.captureDeltaTime;
            var captured = new List<CapturedFrame>();
            Exception error = null;
            try
            {
                using var bake = new PlayModeCaptureSession(selection, new BakePlan(selection));
                bake.Dispatch = action => { if (error == null) try { action(); } catch (Exception e) { error = e; } };
                bake.Frame += captured.Add;
                bake.SetPaused(true);
                yield return null;
                Assert.That(captured, Is.Empty);
                bake.SetPaused(false);
                for (int i = 0; !bake.Done && error == null && i < 90; i++) yield return null;
                Assert.That(error, Is.Null);
                Assert.IsTrue(bake.Done);
                Assert.IsTrue(effect.LateRan);
                Assert.That(captured.Count, Is.EqualTo(3));
                var shot = captured[1];
                AssertFrame(shot);
                Assert.That(shot.Pixels.Where(p => p.a > 245 && p.r < 25 && p.g < 25 && p.b < 25).Count(), Is.GreaterThan(12),
                    "Runtime-only outline must occupy alpha outside the red silhouette.");
                Assert.That(shot.Pixels.Any(p => p.a > 245 && p.g > 10 && p.r > p.g * 1.4f), Is.True,
                    "The runtime red material must also show the desaturation from the camera's volume.");
                Assert.IsTrue(bake.Commit(_ => false));
                VerifyClip(bake.Plan.Sequences[0], 3);
                Assert.That(Time.captureDeltaTime, Is.EqualTo(originalDelta));
                Assert.That(camera.targetTexture, Is.Null);
                Assert.That(body.transform.localPosition, Is.EqualTo(Vector3.zero));

                o.playback = PosePlayback.GameTime;
                captured.Clear();
                using var real = new PlayModeCaptureSession(selection, new BakePlan(selection));
                real.Dispatch = bake.Dispatch;
                real.Frame += captured.Add;
                for (int i = 0; !real.Done && error == null && i < 90; i++) yield return null;
                Assert.That(error, Is.Null);
                Assert.IsTrue(real.Done);
                Assert.That(captured.Count, Is.EqualTo(3));
                Assert.That(captured[0].Pixels, Is.Not.EqualTo(captured[1].Pixels));
                Assert.That(Time.captureDeltaTime, Is.EqualTo(originalDelta));
            }
            finally
            {
                AssetDatabase.DeleteAsset(o.output);
                QualitySettings.renderPipeline = previousPipeline;
                Object.DestroyImmediate(pipeline);
                Object.DestroyImmediate(profile);
                Object.DestroyImmediate(volume.gameObject);
                Object.DestroyImmediate(camera.gameObject);
                Object.DestroyImmediate(model);
                Object.DestroyImmediate(clip);
                Object.DestroyImmediate(fill);
                Object.DestroyImmediate(ink);
            }
        }

        static List<CapturedFrame> Run(EditModeCaptureSession capture, Action after = null)
        {
            var frames = new List<CapturedFrame>();
            capture.Frame += frames.Add;
            for (int i = 0; !capture.Done && i < 150 + capture.Plan.Total; i++) { capture.Tick(); after?.Invoke(); }
            Assert.IsTrue(capture.Done);
            return frames;
        }

        static AnimationClip Slide()
        {
            var clip = new AnimationClip { name = "Slide" };
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("Body", typeof(Transform), "m_LocalPosition.x"),
                AnimationCurve.Linear(0, 0, .5f, .25f));
            return clip;
        }

        static void VerifyClip(BakePlan.Sequence sequence, int frames)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>($"{sequence.Folder}/{sequence.Name}.anim");
            Assert.That(clip, Is.Not.Null);
            var key = AnimationUtility.GetObjectReferenceCurveBindings(clip).Single();
            var curve = AnimationUtility.GetObjectReferenceCurve(clip, key);
            Assert.That(curve.Take(frames).Select(k => k.value.name), Is.EqualTo(
                Enumerable.Range(0, frames).Select(i => sequence.Name + "_" + i.ToString("0000"))));
            Assert.That(clip.isLooping, Is.EqualTo(sequence.Samples.Loop));
            Assert.That(clip.length, Is.EqualTo(sequence.Samples.Duration).Within(.0001));
        }

        static BakerOptions Options() => new()
        {
            output = "Assets/SpriteBaker_Test_" + Guid.NewGuid().ToString("N"),
            fps = 4, width = 96, height = 64, ppu = 48, useSceneLight = false,
            sampling = Sampling.Count, count = 3
        };

        static Material Unlit(Color color)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            Assert.That(shader, Is.Not.Null);
            var material = new Material(shader);
            material.SetColor("_BaseColor", color);
            return material;
        }

        static void AssertFrame(CapturedFrame frame)
        {
            Assert.That(frame.Pixels.Length, Is.EqualTo(frame.Width * frame.Height));
            Assert.That(frame.Pixels[0].a, Is.Zero);
            Assert.That(frame.Pixels.Any(p => p.a > 240), Is.True, frame.Warning);
        }

        static void RequireGpu()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                Assert.Ignore("Execute with an active graphics device to test URP pixels.");
            if (GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset)
                Assert.Ignore("Requires a URP asset in Graphics or Quality settings.");
        }
    }
}
