using System;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SpriteBaker.Tests
{
    public sealed class BakePlanTests
    {
        [Test]
        public void FrameScheduleCoversTrimmedRangeAndAvoidsLoopEndpoint()
        {
            var clip = new AnimationClip();
            try
            {
                clip.SetCurve("", typeof(Transform), "localPosition.x", AnimationCurve.Linear(0, 0, 2, 1));
                var o = new BakerOptions { fps = 4, start = .2f, end = 1.3f, useClipEnd = false, loopOverride = true, loop = true };
                var loop = new SampleTimes(clip, o);
                Assert.That(loop.Time, Is.EqualTo(new[] { .2f, .45f, .7f, .95f, 1.2f }).Within(.00001));
                Assert.That(loop.Duration, Is.EqualTo(1.1f).Within(.00001));
                o.loop = false;
                var final = new SampleTimes(clip, o);
                Assert.That(final.Time[^1], Is.EqualTo(1.3f));
                Assert.That(final.Time.Length, Is.EqualTo(6));
                o.sampling = Sampling.Count;
                o.count = 3;
                Assert.That(new SampleTimes(clip, o).Time, Is.EqualTo(new[] { .2f, .75f, 1.3f }).Within(.00001));
                o.sampling = Sampling.Instant;
                Assert.That(new SampleTimes(clip, o).Time, Is.EqualTo(new[] { .2f }));
            }
            finally { Object.DestroyImmediate(clip); }
        }

        [Test]
        public void SheetCellsStartAtTopAndSplitAtTextureLimit()
        {
            var o = new BakerOptions { width = 256, height = 256, columns = 4 };
            var layout = new SheetLayout(o, 12);
            Assert.That((layout.Width, layout.Height, layout.Count), Is.EqualTo((1024, 768, 12)));
            Assert.That(layout.Cell(0), Is.EqualTo(new RectInt(0, 512, 256, 256)));
            Assert.That(layout.Cell(11), Is.EqualTo(new RectInt(768, 0, 256, 256)));
            o.maxTexture = 600;
            o.padding = 4;
            layout = new SheetLayout(o, 12);
            Assert.That((layout.Columns, layout.Width, layout.Height, layout.Count), Is.EqualTo((2, 516, 516, 4)));
        }

        [Test]
        public void DirectionsAcceptFrontAxisAndCustomAngles()
        {
            var o = new BakerOptions { views = Views.Eight, front = FrontAxis.NegativeX, frontOffset = 15 };
            Assert.That(DirectionHandler.FrontCorrection(o), Is.EqualTo(105));
            Assert.That(DirectionHandler.Resolve(o).Select(d => (d.name, d.yaw)), Is.EqualTo(new[]
            {
                ("S", 0f), ("SL", 45f), ("L", 90f), ("NL", 135f),
                ("N", 180f), ("NR", 225f), ("R", 270f), ("SR", 315f)
            }));
            o.views = Views.Four;
            Assert.That(DirectionHandler.Resolve(o).Select(d => d.name), Is.EqualTo(new[] { "N", "E", "S", "W" }));
            o.views = Views.Five;
            Assert.That(DirectionHandler.Resolve(o).Select(d => d.name), Is.EqualTo(new[] { "N", "NE", "E", "SE", "S" }));
            o.views = Views.Custom;
            o.custom.Clear();
            o.custom.Add(new Direction("Perfil", -84.5f));
            Assert.That(DirectionHandler.Resolve(o).Single().yaw, Is.EqualTo(-84.5f));
        }

        [Test]
        public void DualBackgroundKeepsBlackAndSemitransparency()
        {
            var black = new[] { new Color32(0, 0, 0, 255), new Color32(0, 0, 0, 255), new Color32(120, 0, 0, 255) };
            var white = new[] { new Color32(255, 255, 255, 255), new Color32(0, 0, 0, 255), new Color32(247, 127, 127, 255) };
            var result = AlphaCapture.Reconstruct(black, white, false);
            Assert.That(result[0].a, Is.Zero);
            Assert.That(result[1], Is.EqualTo(new Color32(0, 0, 0, 255)));
            Assert.That(result[2].a, Is.EqualTo(128).Within(1));
            Assert.That(result[2].r, Is.EqualTo(239).Within(2));
            Assert.Throws<InvalidOperationException>(() => AlphaCapture.Reconstruct(
                new[] { new Color32(10, 10, 10, 255) }, new[] { new Color32(255, 90, 10, 255) }, false));
        }

        [Test]
        public void EditSamplerEvaluatesBlendShapeOnTheClone()
        {
            var root = new GameObject("Blend fixture");
            var child = new GameObject("Skin");
            child.transform.SetParent(root.transform, false);
            var skin = child.AddComponent<SkinnedMeshRenderer>();
            var mesh = new Mesh
            {
                vertices = new[] { Vector3.zero, Vector3.right, Vector3.up },
                triangles = new[] { 0, 1, 2 }
            };
            mesh.AddBlendShapeFrame("Stretch", 100, new[] { Vector3.zero, Vector3.right, Vector3.zero }, null, null);
            skin.sharedMesh = mesh;
            var clip = new AnimationClip { name = "Stretch" };
            var binding = EditorCurveBinding.FloatCurve("Skin", typeof(SkinnedMeshRenderer), "blendShape.Stretch");
            AnimationUtility.SetEditorCurve(clip, binding, AnimationCurve.Linear(0, 0, 1, 100));
            try
            {
                var selection = new BakeSelection { model = root };
                using var env = new CaptureEnvironment(selection, selection.options, false);
                using var sampler = new AnimationSampler(env, false, true);
                sampler.Begin(clip);
                sampler.Sample(clip, .75f);
                Assert.That(env.Model.GetComponentInChildren<SkinnedMeshRenderer>().GetBlendShapeWeight(0), Is.EqualTo(75).Within(.1));
                Assert.That(skin.GetBlendShapeWeight(0), Is.Zero);
                sampler.End();
                var invalid = EditorCurveBinding.FloatCurve("Skin", typeof(SkinnedMeshRenderer), "blendShape.Missing");
                AnimationUtility.SetEditorCurve(clip, invalid, AnimationCurve.Linear(0, 0, 1, 100));
                Assert.Throws<InvalidOperationException>(() => sampler.Validate(clip));
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(mesh);
                Object.DestroyImmediate(clip);
            }
        }
    }
}
