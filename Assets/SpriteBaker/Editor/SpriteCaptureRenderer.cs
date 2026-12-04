using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace SpriteBaker
{
    internal static class AlphaCapture
    {
        internal static Color32[] Reconstruct(Color32[] black, Color32[] white, bool linear)
        {
            for (int i = 0; i < black.Length; i++)
            {
                Color b = black[i], w = white[i];
                if (linear) { b = b.linear; w = w.linear; }
                var r = w.r - b.r;
                var g = w.g - b.g;
                var blue = w.b - b.b;
                if (Mathf.Max(r, g, blue) - Mathf.Min(r, g, blue) > .065f || Mathf.Min(r, g, blue) < -.035f)
                    throw new InvalidOperationException("Os fundos preto e branco produziram cores incompatíveis com composição linear. Use alpha nativo ou adapte o efeito.");
                var alpha = Mathf.Clamp01(1 - (r + g + blue) / 3);
                if (alpha <= 1f / 255)
                {
                    black[i] = new Color32(0, 0, 0, 0);
                    continue;
                }
                var straight = new Color(Mathf.Clamp01(b.r / alpha), Mathf.Clamp01(b.g / alpha), Mathf.Clamp01(b.b / alpha), alpha);
                black[i] = linear ? straight.gamma : straight;
            }
            return black;
        }

        internal static string Inspect(Color32[] pixels, int width, int height, bool exporting)
        {
            var clear = false;
            var visible = false;
            var edge = false;
            var colorWithoutCoverage = false;
            for (int i = 0; i < pixels.Length; i++)
            {
                byte a = pixels[i].a;
                clear |= a <= 2;
                visible |= a > 2;
                colorWithoutCoverage |= a <= 2 && (pixels[i].r > 16 || pixels[i].g > 16 || pixels[i].b > 16);
                if (a > 8 && (i < width || i >= width * (height - 1) || i % width == 0 || i % width == width - 1)) edge = true;
            }
            if (!clear)
            {
                const string message = "O frame não tem pixels transparentes. Confira culling, margem, Alpha Processing e shaders/Renderer Features, ou experimente dois fundos.";
                if (exporting) throw new InvalidOperationException(message);
                return message;
            }
            if (!visible) return "Frame vazio. Confira câmera, máscara, clipping e estado do modelo.";
            if (colorWithoutCoverage) return "Há cor em pixels com alpha zero. Um efeito de cor ou contorno pode estar invisível na composição.";
            return edge ? "O alpha toca a borda da imagem. A silhueta ou o outline pode estar cortado." : null;
        }

        internal static void ConvertPremultiplied(Color32[] pixels, bool linear)
        {
            for (int i = 0; i < pixels.Length; i++)
            {
                Color p = pixels[i];
                if (p.a == 0 || p.a == 1) continue;
                if (linear) p = p.linear;
                var straight = new Color(Mathf.Clamp01(p.r / p.a), Mathf.Clamp01(p.g / p.a),
                    Mathf.Clamp01(p.b / p.a), p.a);
                pixels[i] = linear ? straight.gamma : straight;
            }
        }
    }

    internal sealed class SpriteCaptureRenderer : IDisposable
    {
        readonly CaptureEnvironment env;
        readonly CaptureCameraController controller;
        readonly BakerOptions options;
        readonly EditSkinnedMeshes poseMeshes;
        RenderTexture rt, resolved;
        Texture2D readback;
        internal string AlphaWarning { get; private set; }

        internal SpriteCaptureRenderer(CaptureEnvironment env, CaptureCameraController controller, BakerOptions options,
            bool bakeSkin = false)
        {
            this.env = env;
            this.controller = controller;
            this.options = options;
            if (GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset)
                throw new InvalidOperationException("O Sprite Baker requer um URP Asset ativo.");
            try
            {
                var descriptor = new RenderTextureDescriptor(options.width, options.height, RenderTextureFormat.ARGB32, 24)
                {
                    msaaSamples = options.camera.msaa,
                    useMipMap = false,
                    autoGenerateMips = false,
                    sRGB = QualitySettings.activeColorSpace == ColorSpace.Linear
                };
                descriptor.msaaSamples = SystemInfo.GetRenderTextureSupportedMSAASampleCount(descriptor);
                rt = new RenderTexture(descriptor) { name = "Sprite Baker Capture", hideFlags = HideFlags.HideAndDontSave };
                if (!rt.Create()) throw new InvalidOperationException("Não foi possível criar a RenderTexture RGBA.");
                if (descriptor.msaaSamples > 1)
                {
                    descriptor.msaaSamples = 1;
                    resolved = new RenderTexture(descriptor) { name = "Sprite Baker Resolve", hideFlags = HideFlags.HideAndDontSave };
                    if (!resolved.Create()) throw new InvalidOperationException("Falha ao criar o alvo de resolução MSAA.");
                }
                readback = new Texture2D(options.width, options.height, TextureFormat.RGBA32, false)
                    { hideFlags = HideFlags.HideAndDontSave };
                if (bakeSkin) poseMeshes = new EditSkinnedMeshes(env.Model);
            }
            catch { Dispose(); throw; }
        }

        internal Color32[] Capture(Direction direction, bool read = true, bool prime = false)
        {
            using var filter = env.FilterRenderers();
            var camera = env.Camera;
            var hasData = camera.TryGetComponent<UniversalAdditionalCameraData>(out var data);
            var oldAA = hasData ? data.antialiasing : AntialiasingMode.None;
            var overlays = new System.Collections.Generic.List<(Camera camera, int mask)>();
            try
            {
                // Capture deformation in the sampled rig's space, then rotate that snapshot as a whole.
                poseMeshes?.Apply();
                using var scope = controller.Apply(direction);
                camera.clearFlags = CameraClearFlags.SolidColor;
                if (hasData && options.camera.overrideAA) data.antialiasing = options.camera.antialiasing;
                if (hasData && env.UsesLayer && data.cameraStack is { } stack)
                    foreach (var overlay in stack)
                        if (overlay) { overlays.Add((overlay, overlay.cullingMask)); overlay.cullingMask &= 1 << options.layer; }
                AlphaWarning = read && options.alpha == AlphaMethod.Native ? OutlineAlphaWarning() : null;
                // Let URP prepare the temporary renderers before reading their first image.
                if (prime) Pass(options.alpha == AlphaMethod.Native ? Color.clear : Color.black, false);
                if (options.alpha == AlphaMethod.Native)
                {
                    var pixels = Pass(Color.clear, read);
                    if (read && options.unpremultiply)
                        AlphaCapture.ConvertPremultiplied(pixels, QualitySettings.activeColorSpace == ColorSpace.Linear);
                    return pixels;
                }
                var black = Pass(Color.black, read);
                if (!read) return null;
                return AlphaCapture.Reconstruct(black, Pass(Color.white, true), QualitySettings.activeColorSpace == ColorSpace.Linear);
            }
            finally
            {
                poseMeshes?.Restore();
                if (hasData && data) data.antialiasing = oldAA;
                foreach (var (overlay, mask) in overlays) if (overlay) overlay.cullingMask = mask;
            }
        }

        string OutlineAlphaWarning()
        {
            foreach (var renderer in env.Model.GetComponentsInChildren<Renderer>())
            {
                if (!renderer.enabled || renderer.forceRenderingOff) continue;
                foreach (var material in renderer.sharedMaterials)
                    if (material && material.shader && material.shader.name is "Custom/Outline Fill" or
                        "Custom/Advanced Outline Fill" or "Custom/Advanced Outline Fill URP")
                        return $"{material.shader.name} escreve apenas RGB. Use Dois fundos ou um shader de outline que grave alpha.";
            }
            return null;
        }

        Color32[] Pass(Color background, bool read)
        {
            var camera = env.Camera;
            camera.backgroundColor = background;
            var request = new RenderPipeline.StandardRequest { destination = rt };
            if (!RenderPipeline.SupportsRenderRequest(camera, request))
                throw new InvalidOperationException("O pipeline ativo não aceita renderizar a stack da câmera off-screen.");

            // StandardRequest renders the base and its overlays, submits the context, and
            // returns after the final stack output has been scheduled. ReadPixels synchronizes GPU work.
            var old = RenderTexture.active;
            try
            {
                RenderPipeline.SubmitRenderRequest(camera, request);
                if (!read) return null;
                if (resolved) rt.ResolveAntiAliasedSurface(resolved);
                RenderTexture.active = resolved ? resolved : rt;
                readback.ReadPixels(new Rect(0, 0, options.width, options.height), 0, 0, false);
                return readback.GetPixels32();
            }
            finally { RenderTexture.active = old; }
        }

        public void Dispose()
        {
            poseMeshes?.Dispose();
            if (readback) Object.DestroyImmediate(readback);
            if (resolved) { resolved.Release(); Object.DestroyImmediate(resolved); }
            if (rt) { rt.Release(); Object.DestroyImmediate(rt); }
        }
    }
}
