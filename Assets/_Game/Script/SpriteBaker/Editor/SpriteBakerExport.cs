using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Western.SpriteBaking
{
    internal sealed class SpriteBakerExport : IDisposable
    {
        [Serializable]
        sealed class Manifest
        {
            public int width, height, fps;
            public Vector2 pivot;
            public float pixelsPerUnit;
            public List<Sequence> sequences = new List<Sequence>();
        }

        [Serializable]
        sealed class Sequence
        {
            public string animation, direction;
            public Vector3 directionAngles;
            public bool loop;
            public List<Frame> frames = new List<Frame>();
        }

        [Serializable]
        sealed class Frame
        {
            public string name, png, sheet;
            public float time;
            public RectInt rect;
        }

        sealed class ImageImport
        {
            public string path;
            public int size;
            public List<SpriteMetaData> sprites;
        }

        readonly BakerSettings settings;
        readonly Manifest manifest;
        readonly string outputRoot;
        readonly string modelName;
        readonly string staging;
        readonly List<ImageImport> imports = new List<ImageImport>();
        readonly int sheetColumns;
        readonly int pageCapacity;
        Sequence sequence;
        string sequenceFile;
        string pageFile;
        int sequenceLength;
        int pageWidth, pageHeight, pageColumns;
        Color32[] pagePixels;
        List<SpriteMetaData> pageSprites;

        public SpriteBakerExport(BakerSettings settings, string modelName)
        {
            this.settings = settings;
            this.modelName = SafeName(modelName);
            if (string.IsNullOrWhiteSpace(settings.directory)) throw new ArgumentException("Choose an export directory.");
            outputRoot = Path.GetFullPath(settings.directory);
            staging = Path.Combine(Path.GetFullPath("Temp"), "SpriteBaker-" + Guid.NewGuid().ToString("N"));
            int limit = Mathf.Min(SystemInfo.maxTextureSize, 8192);
            int cellLimit = (16 * 1024 * 1024) / (settings.width * settings.height);
            sheetColumns = Mathf.Max(1, Mathf.Min(settings.columns, limit / settings.width, cellLimit));
            int rowLimit = Mathf.Min(limit / settings.height, cellLimit / sheetColumns);
            pageCapacity = sheetColumns * Mathf.Max(1, rowLimit);
            manifest = new Manifest
            {
                fps = settings.fps, width = settings.width, height = settings.height,
                pivot = settings.pivot, pixelsPerUnit = settings.pixelsPerUnit
            };
            Directory.CreateDirectory(staging);
        }

        public void BeginSequence(AnimationClip clip, bool single, BakerDirection direction, int length)
        {
            FlushPage();
            string name = clip ? clip.name : "Pose";
            sequence = new Sequence
            {
                animation = name, direction = direction.name, directionAngles = direction.angles,
                loop = clip && clip.isLooping && !single
            };
            sequenceLength = length;
            manifest.sequences.Add(sequence);
            sequenceFile = $"{manifest.sequences.Count:D2}_{SafeName(name)}_{SafeName(direction.name)}";
        }

        public void WriteFrame(Color32[] pixels, int index, float time)
        {
            var frame = new Frame { name = $"{sequenceFile}_{index:D4}", time = time };
            if (settings.exportFrames)
            {
                frame.png = frame.name + ".png";
                WritePng(frame.png, settings.width, settings.height, pixels, null);
            }
            if (settings.exportSheet)
            {
                int cell = index % pageCapacity;
                if (cell == 0)
                {
                    FlushPage();
                    int count = Mathf.Min(sequenceLength - index, pageCapacity);
                    pageColumns = Mathf.Min(sheetColumns, count);
                    pageWidth = pageColumns * settings.width;
                    pageHeight = ((count + pageColumns - 1) / pageColumns) * settings.height;
                    pageFile = $"{sequenceFile}_Sheet_{index / pageCapacity + 1:D2}.png";
                    pagePixels = new Color32[pageWidth * pageHeight];
                    pageSprites = new List<SpriteMetaData>(count);
                }

                int x = (cell % pageColumns) * settings.width;
                int y = pageHeight - (cell / pageColumns + 1) * settings.height;
                for (int row = 0; row < settings.height; row++)
                    Array.Copy(pixels, row * settings.width, pagePixels, (y + row) * pageWidth + x, settings.width);
                frame.sheet = pageFile;
                frame.rect = new RectInt(x, y, settings.width, settings.height);
                pageSprites.Add(new SpriteMetaData
                {
                    name = frame.name, rect = new Rect(x, y, settings.width, settings.height),
                    alignment = (int)SpriteAlignment.Custom, pivot = settings.pivot
                });
            }
            else frame.rect = new RectInt(0, 0, settings.width, settings.height);
            sequence.frames.Add(frame);
        }

        void FlushPage()
        {
            if (pagePixels == null) return;
            WritePng(pageFile, pageWidth, pageHeight, pagePixels, pageSprites);
            pagePixels = null;
            pageSprites = null;
        }

        void WritePng(string fileName, int width, int height, Color32[] pixels, List<SpriteMetaData> sprites)
        {
            var image = new Texture2D(width, height, TextureFormat.RGBA32, false);
            try
            {
                image.SetPixels32(pixels);
                File.WriteAllBytes(Path.Combine(staging, fileName), image.EncodeToPNG());
            }
            finally { Object.DestroyImmediate(image); }
            imports.Add(new ImageImport { path = fileName, size = Mathf.NextPowerOfTwo(Mathf.Max(32, width, height)), sprites = sprites });
        }

        public string Finish()
        {
            FlushPage();
            File.WriteAllText(Path.Combine(staging, "SpriteBaker.json"), JsonUtility.ToJson(manifest, true));
            Directory.CreateDirectory(outputRoot);
            string destination = Path.Combine(outputRoot, modelName);
            for (int suffix = 2; Directory.Exists(destination) || File.Exists(destination); suffix++)
                destination = Path.Combine(outputRoot, modelName + "_" + suffix);

            // Build beside the destination so the final rename also works across drives.
            string pending = Path.Combine(outputRoot, ".sprite-baker-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(pending);
                foreach (string file in Directory.EnumerateFiles(staging))
                    File.Copy(file, Path.Combine(pending, Path.GetFileName(file)));
                Directory.Move(pending, destination);
            }
            finally
            {
                if (Directory.Exists(pending)) Directory.Delete(pending, true);
            }

            string assets = Path.GetFullPath(Application.dataPath) + Path.DirectorySeparatorChar;
            if (destination.StartsWith(assets, StringComparison.OrdinalIgnoreCase))
            {
                string assetFolder = "Assets/" + destination.Substring(assets.Length).Replace('\\', '/');
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                foreach (ImageImport image in imports) ImportSprite(assetFolder + "/" + image.path, image);
            }
            return destination;
        }

        void ImportSprite(string path, ImageImport image)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
                throw new InvalidOperationException("PNG was exported but Unity could not import " + path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = image.sprites == null ? SpriteImportMode.Single : SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = settings.pixelsPerUnit;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = image.size;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            var textureSettings = new TextureImporterSettings();
            importer.ReadTextureSettings(textureSettings);
            textureSettings.spriteMeshType = SpriteMeshType.FullRect;
            textureSettings.spriteAlignment = (int)SpriteAlignment.Custom;
            textureSettings.spritePivot = settings.pivot;
            importer.SetTextureSettings(textureSettings);
            // Unity 6 retains this setter in the core Editor API, including projects without the 2D Sprite package.
#pragma warning disable CS0618
            if (image.sprites != null) importer.spritesheet = image.sprites.ToArray();
#pragma warning restore CS0618
            importer.SaveAndReimport();
        }

        static string SafeName(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "Unnamed";
            foreach (char invalid in Path.GetInvalidFileNameChars()) value = value.Replace(invalid, '_');
            value = value.Trim().Trim('.');
            if (value.Length == 0) return "Unnamed";
            if (value.Length > 48) value = value.Substring(0, 48).TrimEnd('.', ' ');
            if (Array.IndexOf(new[] { "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
                    "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9" }, value.Split('.')[0].ToUpperInvariant()) >= 0)
                value = "_" + value;
            return value;
        }

        public void Dispose()
        {
            if (Directory.Exists(staging)) Directory.Delete(staging, true);
        }
    }
}
