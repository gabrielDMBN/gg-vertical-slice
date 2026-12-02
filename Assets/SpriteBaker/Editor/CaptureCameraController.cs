using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SpriteBaker
{
    internal sealed class CaptureCameraController : IDisposable
    {
        readonly CaptureEnvironment env;
        readonly BakerOptions o;
        readonly CameraSettings c;
        readonly Camera backup;
        readonly Vector3 basePosition, modelBase, orbitOrigin, anchorWorld;
        readonly Quaternion baseRotation;
        readonly float aspect, exactAspect;
        float fittedSize, fittedDistance, fittedDepth;

        internal CaptureCameraController(CaptureEnvironment env, BakerOptions o)
        {
            this.env = env;
            this.o = o;
            c = o.camera;
            modelBase = env.Model.transform.position;
            var initial = InitialBounds();
            var focus = (c.automatic ? initial.center : modelBase) + c.focus;
            anchorWorld = o.anchor switch
            {
                Anchor.Center => initial.center,
                Anchor.Ground => new Vector3(initial.center.x, initial.min.y, initial.center.z),
                Anchor.Transform => env.AnchorTransform.position,
                Anchor.LocalPoint => env.Model.transform.TransformPoint(o.localAnchor),
                _ => modelBase
            };
            orbitOrigin = o.anchor == Anchor.Normalized ? focus : anchorWorld;
            aspect = c.customAspect ? c.aspect : (float)o.width / o.height;
            exactAspect = env.Camera.aspect;
            baseRotation = c.exact ? env.Camera.transform.rotation : Quaternion.Euler(c.angles);
            basePosition = c.exact ? env.Camera.transform.position : focus - baseRotation * Vector3.forward * c.distance +
                baseRotation * new Vector3(c.pan.x, c.pan.y, 0) + c.positionOffset;
            fittedSize = c.automatic ? .001f : c.size;
            backup = new GameObject("Sprite Baker Camera State") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Camera>();
            backup.enabled = false;
        }

        Bounds InitialBounds()
        {
            var result = new Bounds(env.Model.transform.position, Vector3.zero);
            bool initialized = false;
            foreach (var r in env.Model.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || (!o.includeParticles && r is ParticleSystemRenderer)) continue;
                if (initialized) result.Encapsulate(r.bounds);
                else { result = r.bounds; initialized = true; }
            }
            return result;
        }

        float Yaw(Direction d) => d.yaw - DirectionHandler.FrontCorrection(o);

        internal void View(Direction direction, out Vector3 position, out Quaternion rotation)
        {
            var turn = Quaternion.AngleAxis(o.camera.orbitCamera ? -Yaw(direction) : 0, Vector3.up);
            rotation = turn * baseRotation;
            position = orbitOrigin + turn * (basePosition - orbitOrigin) - rotation * Vector3.forward * fittedDistance;
        }

        internal Vector3 PivotInWorld => anchorWorld;

        void SetCamera(Direction direction)
        {
            var camera = env.Camera;
            View(direction, out var position, out var rotation);
            camera.transform.SetPositionAndRotation(position, rotation);
            camera.rect = new Rect(0, 0, 1, 1);
            camera.allowDynamicResolution = false;
            if (env.UsesLayer) camera.cullingMask = 1 << o.layer;
            if (c.exact)
            {
                camera.aspect = c.customAspect ? aspect : exactAspect;
                return;
            }
            camera.ResetProjectionMatrix();
            camera.usePhysicalProperties = false;
            camera.aspect = aspect;
            camera.orthographic = !c.perspective;
            camera.orthographicSize = fittedSize;
            camera.fieldOfView = c.fov;
            camera.nearClipPlane = c.near;
            camera.farClipPlane = Mathf.Max(c.far, fittedDepth * 1.01f) + fittedDistance;
        }

        internal IDisposable Apply(Direction direction, bool rotateModel = true)
        {
            var camera = env.Camera;
            backup.CopyFrom(camera);
            var pose = new Pose(camera.transform.position, camera.transform.rotation);
            var model = env.Model.transform;
            var modelPosition = model.localPosition;
            var modelRotation = model.localRotation;
            try
            {
                SetCamera(direction);
                if (rotateModel && !c.orbitCamera && !Mathf.Approximately(Yaw(direction), 0))
                {
                    var turn = Quaternion.AngleAxis(Yaw(direction), Vector3.up);
                    model.SetPositionAndRotation(orbitOrigin + turn * (model.position - orbitOrigin), turn * model.rotation);
                }
                return new Restore(() =>
                {
                    if (model) model.SetLocalPositionAndRotation(modelPosition, modelRotation);
                    if (camera)
                    {
                        camera.CopyFrom(backup);
                        camera.transform.SetPositionAndRotation(pose.position, pose.rotation);
                    }
                });
            }
            catch
            {
                model.SetLocalPositionAndRotation(modelPosition, modelRotation);
                camera.CopyFrom(backup);
                camera.transform.SetPositionAndRotation(pose.position, pose.rotation);
                throw;
            }
        }

        internal Vector2 Pivot()
        {
            if (o.anchor == Anchor.Normalized) return o.pivot;
            using var scope = Apply(new Direction("Reference", DirectionHandler.FrontCorrection(o)), false);
            var point = env.Camera.WorldToViewportPoint(anchorWorld);
            if (point.z <= 0 || point.x < 0 || point.x > 1 || point.y < 0 || point.y > 1)
                throw new InvalidOperationException("O ponto de origem está fora da imagem. Ajuste a câmera ou use um pivô normalizado.");
            return point;
        }

        internal void AccumulateFit(Direction direction, Mesh scratch)
        {
            // Fit all samples against the same baseline. Solving against an already fitted
            // distance would make the result depend on clip/direction order.
            var old = fittedDistance;
            fittedDistance = 0;
            try
            {
                using var scope = Apply(direction);
                var camera = env.Camera;
                var inverse = Quaternion.Inverse(camera.transform.rotation);
                var tan = Mathf.Tan(c.fov * Mathf.Deg2Rad * .5f);
                var margin = 1 + c.margin;
                foreach (var world in BoundCorners(scratch))
                {
                    var p = inverse * (world - camera.transform.position);
                    var extent = Mathf.Max(Mathf.Abs(p.x) / aspect, Mathf.Abs(p.y)) * margin;
                    fittedSize = Mathf.Max(fittedSize, extent);
                    fittedDepth = Mathf.Max(fittedDepth, p.z);
                    fittedDistance = Mathf.Max(fittedDistance, Mathf.Max(c.near * 1.01f, c.perspective ? extent / tan : 0) - p.z);
                }
            }
            finally { fittedDistance = Mathf.Max(old, fittedDistance); }
        }

        IEnumerable<Vector3> BoundCorners(Mesh scratch)
        {
            foreach (var r in env.Model.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r.forceRenderingOff || (!o.includeParticles && r is ParticleSystemRenderer)) continue;
                var bounds = r.bounds;
                Transform space = null;
                if (r is SkinnedMeshRenderer skin && skin.sharedMesh)
                {
                    skin.BakeMesh(scratch);
                    scratch.RecalculateBounds();
                    bounds = scratch.bounds;
                    space = skin.transform;
                }
                var min = bounds.min;
                var max = bounds.max;
                for (int i = 0; i < 8; i++)
                {
                    var p = new Vector3((i & 1) == 0 ? min.x : max.x, (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z);
                    yield return space ? space.TransformPoint(p) : p;
                }
            }
        }

        public void Dispose()
        {
            if (backup) Object.DestroyImmediate(backup.gameObject);
        }

        sealed class Restore : IDisposable
        {
            readonly Action action;
            internal Restore(Action action) => this.action = action;
            public void Dispose() => action();
        }
    }
}
