using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace SpriteBaker
{
    internal sealed class SampleTimes
    {
        internal readonly float[] Time;
        internal readonly float Duration;
        internal readonly float FrameRate;
        internal readonly bool Loop;
        internal float KeyTime(int frame) => Time[frame] - Time[0];

        internal SampleTimes(AnimationClip clip, BakerOptions o)
        {
            Loop = clip && (o.loopOverride ? o.loop : clip.isLooping) && o.sampling != Sampling.Instant;
            var start = clip ? Mathf.Clamp(o.start, 0, clip.length) : 0;
            var end = clip ? Mathf.Clamp(o.useClipEnd ? clip.length : o.end, start, clip.length) : start;
            var span = end - start;
            FrameRate = o.fps;
            if (span <= 0 || o.sampling == Sampling.Instant)
            {
                Time = new[] { start };
                Duration = 1 / o.fps;
                return;
            }

            var includeEnd = !Loop && o.final;
            int count;
            if (o.sampling == Sampling.Count)
            {
                count = o.count;
                FrameRate = (includeEnd ? Mathf.Max(1, count - 1) : count) / span;
            }
            else
            {
                var intervals = Math.Max(1, Mathf.CeilToInt(span * o.fps - .00001f));
                count = intervals + (includeEnd ? 1 : 0);
            }
            if (count < 1 || count > 10000) throw new ArgumentException("A sequência deve ter de 1 a 10.000 frames.");

            Time = new float[count];
            for (int i = 0; i < count; i++)
                Time[i] = includeEnd && i == count - 1 && count > 1 ? end : start + i / FrameRate;
            Duration = span;
        }
    }

    internal static class DirectionHandler
    {
        static readonly string[] Names = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
        static readonly string[] PlayerNames = { "S", "SL", "L", "NL", "N", "NR", "R", "SR" };
        internal static IReadOnlyList<Direction> Resolve(BakerOptions o)
        {
            IEnumerable<Direction> result = o.views switch
            {
                Views.One => new[] { o.single },
                Views.Custom => o.custom,
                Views.Eight => PlayerNames.Select((name, index) => new Direction(name, index * 45)),
                _ => Enumerable.Range(0, 8).Where(i =>
                    (o.views == Views.Four && i % 2 == 0) || (o.views == Views.Five && i <= 4))
                    .Select(i => new Direction(Names[i], i * 45))
            };
            return result.Select(d => new Direction(BakePlan.SafeName(d.name), d.yaw)).ToArray();
        }

        internal static float FrontCorrection(BakerOptions o) => (int)o.front * 90 - 180 + o.frontOffset;
    }

    internal sealed class BakePlan
    {
        internal sealed class Sequence
        {
            internal AnimationClip Clip;
            internal Direction Direction;
            internal SampleTimes Samples;
            internal string Folder, Name;
        }

        internal readonly List<Sequence> Sequences = new();
        internal readonly List<Sequence> FitSequences = new();
        internal readonly BakerOptions Options;
        internal readonly string BaseFolder;
        internal int Total => Sequences.Sum(s => s.Samples.Time.Length);

        internal BakePlan(BakeSelection source, bool preview = false)
        {
            Options = source.options.Copy();
            var o = Options;
            if (!source.model) throw new ArgumentException("Selecione o modelo ou a raiz da hierarquia.");
            if (!float.IsFinite(o.fps) || o.fps <= 0 || o.fps > 1000) throw new ArgumentException("O FPS deve estar entre 0 e 1000.");
            if (o.count < 1 || o.count > 10000) throw new ArgumentException("Quantidade de frames fora do limite (1–10.000).");
            if (!float.IsFinite(o.start) || !float.IsFinite(o.end) || (!o.useClipEnd && o.end < o.start))
                throw new ArgumentException("O intervalo de amostragem é inválido.");
            if (o.width < 1 || o.height < 1 || o.width > SystemInfo.maxTextureSize || o.height > SystemInfo.maxTextureSize)
                throw new ArgumentException("Resolução de frame incompatível com a GPU.");
            if ((long)o.width * o.height > 16 * 1024 * 1024)
                throw new ArgumentException("Cada frame pode ter até 16.777.216 pixels (por exemplo 4096 × 4096).");
            if (o.camera.msaa != 1 && o.camera.msaa != 2 && o.camera.msaa != 4 && o.camera.msaa != 8)
                throw new ArgumentException("MSAA deve ser 1, 2, 4 ou 8.");
            if (o.camera.near <= 0 || o.camera.far <= o.camera.near || o.camera.size <= 0 || o.camera.distance <= 0 ||
                o.camera.fov <= 0 || o.camera.fov >= 179 || o.camera.aspect <= 0 || o.camera.margin < 0)
                throw new ArgumentException("Parâmetros de projeção ou margem inválidos.");
            if (!Finite(o.camera.angles) || !Finite(o.camera.focus) || !Finite(o.camera.positionOffset) ||
                !Finite(o.camera.pan) || !Finite(o.pivot) || !Finite(o.localAnchor) ||
                new[] { o.frontOffset, o.camera.near, o.camera.far, o.camera.size, o.camera.distance,
                    o.camera.fov, o.camera.aspect, o.camera.margin }.Any(v => !float.IsFinite(v)))
                throw new ArgumentException("Informe valores finitos para câmera, direção e pivô.");
            if (o.camera.exact && (!source.camera || o.camera.automatic)) throw new ArgumentException("A câmera exata exige uma câmera existente e enquadramento manual.");
            if (o.useLiveModel && o.stage == CaptureStage.Isolated && o.playMode)
                throw new ArgumentException("Para usar a instância original no Play Mode, escolha Cena atual.");
            if (o.playback == PosePlayback.GameTime && o.playMode && o.camera.automatic)
                throw new ArgumentException("Use enquadramento manual para reprodução real. O pré-cálculo depende de poses amostradas.");
            var dirs = DirectionHandler.Resolve(o);
            if (dirs.Count == 0 || dirs.Any(d => !float.IsFinite(d.yaw)) ||
                dirs.Select(d => d.name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != dirs.Count)
                throw new ArgumentException("Informe direções com ângulos válidos e nomes distintos.");
            if (!preview && (!o.frames && !o.sheets || o.columns < 1 || o.padding < 0 || o.maxTexture < 1 ||
                             o.maxTexture > 16384 || !float.IsFinite(o.ppu) || o.ppu <= 0))
                throw new ArgumentException("Confira os formatos de exportação, colunas, padding, limite e PPU.");

            var root = (o.output ?? "").Replace('\\', '/').TrimEnd('/');
            if (!preview && (root.Split('/')[0] != "Assets" || root.Split('/').Any(p => p is "." or ".." or "" || p != SafeName(p))))
                throw new ArgumentException("Escolha uma pasta dentro de Assets com nomes válidos.");
            BaseFolder = root + "/" + SafeName(source.model.name.Replace("(Clone)", "").Trim());
            var clips = source.staticPose || !source.clips.Any(c => c) ? new AnimationClip[] { null } : source.clips.Where(c => c).Distinct().ToArray();
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < clips.Length; i++)
            {
                var clip = clips[i];
                var name = SafeName(clip ? clip.name : "Pose");
                if (!names.Add(name)) throw new ArgumentException($"Dois clips resultam no mesmo nome de pasta ({name}).");
                var samples = new SampleTimes(clip, o);
                foreach (var dir in dirs)
                {
                    var sequence = new Sequence { Clip = clip, Direction = dir, Samples = samples,
                        Folder = $"{BaseFolder}/{name}", Name = $"{name}_{dir.name}" };
                    FitSequences.Add(sequence);
                    if (preview || source.exportClipIndex < 0 || source.exportClipIndex == i) Sequences.Add(sequence);
                }
            }
            if (Sequences.Count == 0) throw new ArgumentException("Selecione um clip da lista.");
            if (!preview && o.sheets) _ = new SheetLayout(o, 1);
        }

        internal static string SafeName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "SemNome";
            var clean = new string(name.Select(c => c < 32 || "<>:\"/\\|?*".Contains(c) ? '_' : c).ToArray()).Trim().TrimEnd('.');
            if (clean.Length == 0) return "SemNome";
            var stem = clean.Split('.')[0].ToUpperInvariant();
            if (stem is "CON" or "PRN" or "AUX" or "NUL" || stem.Length == 4 &&
                (stem.StartsWith("COM") || stem.StartsWith("LPT")) && char.IsDigit(stem[3])) return "_" + clean;
            return clean;
        }

        static bool Finite(Vector3 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);
    }

    internal readonly struct SheetLayout
    {
        internal readonly int Columns, Rows, Width, Height, Count;
        readonly int width, height, padding;

        internal SheetLayout(BakerOptions o, int remaining)
        {
            width = o.width; height = o.height; padding = o.padding;
            var limit = Mathf.Min(o.maxTexture, SystemInfo.maxTextureSize);
            if (width > limit || height > limit) throw new ArgumentException("O frame excede o limite de textura da spritesheet.");
            if (padding > limit) throw new ArgumentException("Padding maior que o limite da spritesheet.");
            Columns = Math.Min(Math.Min(o.columns, remaining), (limit + padding) / (width + padding));
            var maxRows = (limit + padding) / (height + padding);
            // Limit the uncompressed working page to approximately 64 MiB.
            var rowWidth = Columns * (width + padding) - padding;
            var budgetHeight = (16 * 1024 * 1024) / rowWidth;
            maxRows = Math.Min(maxRows, Math.Max(1, (budgetHeight + padding) / (height + padding)));
            Count = Math.Min(remaining, Columns * maxRows);
            Rows = (Count + Columns - 1) / Columns;
            Width = Columns * (width + padding) - padding;
            Height = Rows * (height + padding) - padding;
        }

        internal RectInt Cell(int i) => new(i % Columns * (width + padding),
            Height - height - i / Columns * (height + padding), width, height);
    }
}
