using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SpriteBaker
{
    internal static class SpriteAssetImporter
    {
        internal readonly struct Cell
        {
            internal readonly string Name;
            internal readonly RectInt Bounds;
            internal Cell(string name, RectInt bounds) { Name = name; Bounds = bounds; }
        }

        internal static void Import(string path, IReadOnlyList<Cell> cells, bool multiple, BakerOptions options, Vector2 pivot)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.textureType = TextureImporterType.Sprite;
            settings.spriteMode = (int)(multiple ? SpriteImportMode.Multiple : SpriteImportMode.Single);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = pivot;
            settings.spritePixelsPerUnit = options.ppu;
            settings.alphaSource = TextureImporterAlphaSource.FromInput;
            settings.alphaIsTransparency = true;
            settings.mipmapEnabled = false;
            settings.npotScale = TextureImporterNPOTScale.None;
            settings.filterMode = options.filter;
            settings.wrapMode = TextureWrapMode.Clamp;
            importer.SetTextureSettings(settings);
            importer.textureCompression = options.compression;
            importer.maxTextureSize = Mathf.NextPowerOfTwo(Mathf.Max(32, importer.GetSourceTextureWidthSafe(cells)));
            foreach (var platform in new[] { "Standalone", "WebGL" })
                if (importer.GetPlatformTextureSettings(platform).overridden) importer.ClearPlatformTextureSettings(platform);

            if (multiple)
            {
                var factory = new SpriteDataProviderFactories();
                factory.Init();
                var provider = factory.GetSpriteEditorDataProviderFromObject(importer);
                if (provider == null) throw new InvalidOperationException("Sprite Editor Data Provider indisponível. Confira o pacote 2D Sprite.");
                provider.InitSpriteEditorDataProvider();
                var previous = provider.GetSpriteRects().ToDictionary(r => r.name, r => r.spriteID);
                var rects = cells.Select(cell => new SpriteRect
                {
                    name = cell.Name,
                    rect = new Rect(cell.Bounds.x, cell.Bounds.y, cell.Bounds.width, cell.Bounds.height),
                    alignment = SpriteAlignment.Custom, pivot = pivot,
                    spriteID = previous.TryGetValue(cell.Name, out var id) ? id : GUID.Generate()
                }).ToArray();
                provider.SetSpriteRects(rects);
                var ids = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
                ids?.SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
                provider.Apply();
            }
            importer.SaveAndReimport();
        }

        static int GetSourceTextureWidthSafe(this TextureImporter importer, IReadOnlyList<Cell> cells)
        {
            importer.GetSourceTextureWidthAndHeight(out var width, out var height);
            return Mathf.Max(Mathf.Max(width, height), cells.Max(c => Mathf.Max(c.Bounds.xMax, c.Bounds.yMax)));
        }
    }

    internal static class AnimationClipGenerator
    {
        internal static void Write(string path, SampleTimes times, IReadOnlyList<Sprite> sprites)
        {
            var clip = new AnimationClip { frameRate = ClipFrameRate(times), name = Path.GetFileNameWithoutExtension(path) };
            try
            {
                // A PPtr curve occupies one additional animation tick after its last key.
                // Reserve that tick for the terminal sprite without extending playback.
                var lastTick = Mathf.Max(0, times.Duration - 1 / clip.frameRate);
                var keys = new List<ObjectReferenceKeyframe>(sprites.Count + 1);
                for (int i = 0; i < sprites.Count; i++)
                    keys.Add(new ObjectReferenceKeyframe { time = Mathf.Min(lastTick, times.KeyTime(i)), value = sprites[i] });
                if (keys[^1].time < lastTick - .000001f)
                    keys.Add(new ObjectReferenceKeyframe { time = lastTick, value = sprites[^1] });
                AnimationUtility.SetObjectReferenceCurve(clip,
                    EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite"), keys.ToArray());
                var settings = AnimationUtility.GetAnimationClipSettings(clip);
                settings.loopTime = times.Loop;
                settings.stopTime = times.Duration;
                AnimationUtility.SetAnimationClipSettings(clip, settings);
                var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                if (existing)
                {
                    EditorUtility.CopySerialized(clip, existing);
                    EditorUtility.SetDirty(existing);
                }
                else
                {
                    AssetDatabase.CreateAsset(clip, path);
                    clip = null;
                }
            }
            finally { if (clip) Object.DestroyImmediate(clip); }
        }

        static float ClipFrameRate(SampleTimes times)
        {
            var frames = times.Duration * times.FrameRate;
            var last = times.KeyTime(times.Time.Length - 1);
            if (Mathf.Abs(frames - Mathf.Round(frames)) < .0001f &&
                last <= times.Duration - 1 / times.FrameRate + .000001f)
                return times.FrameRate;

            var shortest = times.Duration;
            for (int i = 1; i < times.Time.Length; i++)
                shortest = Mathf.Min(shortest, times.Time[i] - times.Time[i - 1]);
            var tickRate = Mathf.Max(240, times.FrameRate, 2 / Mathf.Max(.00001f, shortest));
            return Mathf.Max(1, Mathf.Ceil(times.Duration * tickRate)) / times.Duration;
        }
    }

    internal sealed class SpriteSheetBuilder : IDisposable
    {
        readonly BakerOptions options;
        readonly string tempFolder;
        readonly List<Image> images = new();
        readonly List<ClipOutput> clips = new();
        BakePlan.Sequence sequence;
        Color32[] page;
        SheetLayout layout;
        int frame, pageStart, pageIndex;
        Vector2 pivot;

        sealed class Image
        {
            internal string Source, Destination;
            internal bool Multiple;
            internal List<SpriteAssetImporter.Cell> Cells = new();
        }

        sealed class ClipOutput
        {
            internal string Path;
            internal SampleTimes Times;
            internal readonly List<(string path, string name)> Sprites = new();
        }

        internal SpriteSheetBuilder(BakerOptions options)
        {
            this.options = options;
            tempFolder = Path.Combine("Library", "SpriteBaker", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempFolder);
        }

        internal void Begin(BakePlan.Sequence sequence, Vector2 pivot)
        {
            this.sequence = sequence;
            this.pivot = pivot;
            frame = pageStart = pageIndex = 0;
            if (options.clips2D) clips.Add(new ClipOutput { Path = $"{sequence.Folder}/{sequence.Name}.anim", Times = sequence.Samples });
        }

        internal void Add(Color32[] pixels)
        {
            var name = FrameName(frame);
            if (options.frames)
            {
                var image = new Image { Destination = $"{sequence.Folder}/Frames/{sequence.Name}/{name}.png" };
                image.Cells.Add(new SpriteAssetImporter.Cell(name, new RectInt(0, 0, options.width, options.height)));
                Stage(image, pixels, options.width, options.height);
                if (options.clips2D && !options.sheets) clips[^1].Sprites.Add((image.Destination, name));
            }
            if (options.sheets)
            {
                if (page == null)
                {
                    layout = new SheetLayout(options, sequence.Samples.Time.Length - frame);
                    page = new Color32[layout.Width * layout.Height];
                    pageStart = frame;
                }
                var cell = layout.Cell(frame - pageStart);
                for (int y = 0; y < cell.height; y++)
                    Array.Copy(pixels, y * cell.width, page, (cell.y + y) * layout.Width + cell.x, cell.width);
                if (frame - pageStart + 1 == layout.Count) Flush();
            }
            frame++;
        }

        string FrameName(int i) => $"{sequence.Name}_{i:0000}";

        void Flush()
        {
            var split = pageStart > 0 || layout.Count < sequence.Samples.Time.Length;
            var suffix = split ? $"_p{++pageIndex:000}" : "";
            var image = new Image { Destination = $"{sequence.Folder}/{sequence.Name}{suffix}.png", Multiple = true };
            for (int i = 0; i < layout.Count; i++)
            {
                var name = FrameName(pageStart + i);
                image.Cells.Add(new SpriteAssetImporter.Cell(name, layout.Cell(i)));
                if (options.clips2D) clips[^1].Sprites.Add((image.Destination, name));
            }
            Stage(image, page, layout.Width, layout.Height);
            page = null;
        }

        void Stage(Image image, Color32[] pixels, int width, int height)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            try
            {
                tex.SetPixels32(pixels);
                image.Source = Path.Combine(tempFolder, $"{images.Count}.png");
                File.WriteAllBytes(image.Source, tex.EncodeToPNG());
                images.Add(image);
            }
            finally { Object.DestroyImmediate(tex); }
        }

        internal bool Commit(Func<int, bool> confirmOverwrite)
        {
            var paths = images.Select(i => i.Destination).Concat(clips.Select(c => c.Path)).ToArray();
            var existing = paths.Count(File.Exists);
            if (existing > 0 && !confirmOverwrite(existing)) return false;
            var touched = new List<(string target, string backup)>();
            var createdFolders = new List<string>();
            try
            {
                for (int i = 0; i < paths.Length; i++)
                {
                    Backup(paths[i], i + "-asset", touched);
                    Backup(paths[i] + ".meta", i + "-meta", touched);
                    EnsureFolder(Path.GetDirectoryName(paths[i]).Replace('\\', '/'), createdFolders);
                }
                foreach (var image in images)
                {
                    File.Copy(image.Source, image.Destination, true);
                    SpriteAssetImporter.Import(image.Destination, image.Cells, image.Multiple, options, pivot);
                }
                var imported = new Dictionary<string, Dictionary<string, Sprite>>();
                foreach (var clip in clips)
                {
                    var sprites = new List<Sprite>();
                    foreach (var (path, name) in clip.Sprites)
                    {
                        if (!imported.TryGetValue(path, out var index))
                        {
                            index = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToDictionary(s => s.name);
                            imported.Add(path, index);
                        }
                        if (!index.TryGetValue(name, out var sprite))
                            throw new InvalidOperationException($"Sprite faltando após a importação: {path} / {name}");
                        sprites.Add(sprite);
                    }
                    AnimationClipGenerator.Write(clip.Path, clip.Times, sprites);
                }
                foreach (var clip in clips)
                {
                    var asset = AssetDatabase.LoadAssetAtPath<AnimationClip>(clip.Path);
                    AssetDatabase.SaveAssetIfDirty(asset);
                }
                return true;
            }
            catch
            {
                foreach (var (target, backup) in touched)
                {
                    if (backup != null) File.Copy(backup, target, true);
                    else if (File.Exists(target)) File.Delete(target);
                }
                for (int i = createdFolders.Count - 1; i >= 0; i--)
                {
                    var folder = createdFolders[i];
                    if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any())
                    {
                        Directory.Delete(folder);
                        if (File.Exists(folder + ".meta")) File.Delete(folder + ".meta");
                    }
                }
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                throw;
            }
        }

        void Backup(string destination, string name, ICollection<(string target, string backup)> touched)
        {
            string backup = null;
            if (File.Exists(destination))
            {
                backup = Path.Combine(tempFolder, name);
                File.Copy(destination, backup);
            }
            touched.Add((destination, backup));
        }

        static void EnsureFolder(string folder, ICollection<string> created)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            EnsureFolder(Path.GetDirectoryName(folder).Replace('\\', '/'), created);
            if (string.IsNullOrEmpty(AssetDatabase.CreateFolder(Path.GetDirectoryName(folder).Replace('\\', '/'), Path.GetFileName(folder))))
                throw new IOException($"Não foi possível criar {folder}.");
            created.Add(folder);
        }

        public void Dispose()
        {
            if (Directory.Exists(tempFolder)) Directory.Delete(tempFolder, true);
            page = null;
        }
    }
}
