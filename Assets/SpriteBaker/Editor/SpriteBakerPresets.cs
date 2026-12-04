using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SpriteBaker
{
    internal sealed class SpriteBakerPresets : ScriptableObject
    {
        internal const string JsonPath = "ProjectSettings/SpriteBakerPresets.json";
        const string LegacyPath = "ProjectSettings/SpriteBakerPresets.asset";
        static SpriteBakerPresets loaded;
        internal static SpriteBakerPresets instance => loaded ? loaded : loaded = Load();

        [Serializable]
        internal sealed class Preset
        {
            public string name, camera, anchor, anchorPath;
            public BakerOptions options;
        }

        [Serializable]
        sealed class PresetData
        {
            public List<Preset> items;
        }

        [SerializeField] internal List<Preset> items = new();
        internal string Error { get; private set; }
        bool loadFailed;

        static SpriteBakerPresets Load()
        {
            var store = CreateInstance<SpriteBakerPresets>();
            store.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                if (File.Exists(JsonPath))
                    store.items = ReadJson(JsonPath);
                else if (File.Exists(LegacyPath))
                {
                    store.items = store.ReadLegacy();
                    store.Persist(store.items);
                }
            }
            catch (Exception e)
            {
                store.loadFailed = true;
                store.Error = "Não foi possível carregar os presets do Sprite Baker. " + e.Message;
            }
            return store;
        }

        internal static List<Preset> ReadJson(string path)
        {
            var data = JsonUtility.FromJson<PresetData>(File.ReadAllText(path));
            if (data?.items == null || data.items.Any(p => p == null || p.options == null || string.IsNullOrWhiteSpace(p.name)))
                throw new InvalidDataException("Arquivo de presets inválido.");
            return data.items;
        }

        List<Preset> ReadLegacy()
        {
            var path = Path.Combine("Library", "SpriteBaker", Guid.NewGuid().ToString("N") + ".asset");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var script = MonoScript.FromScriptableObject(this);
            if (!script || !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(script, out string guid, out long scriptId))
                throw new InvalidDataException("O script dos presets não está disponível para migração.");

            Object[] objects = Array.Empty<Object>();
            try
            {
                // Older versions wrote a singleton without a stable MonoScript reference.
                var legacy = Regex.Replace(File.ReadAllText(LegacyPath), @"(?m)^  m_Script:.*$",
                    $"  m_Script: {{fileID: {scriptId}, guid: {guid}, type: 3}}");
                File.WriteAllText(path, legacy);
                objects = InternalEditorUtility.LoadSerializedFileAndForget(path);
                var imported = objects.OfType<SpriteBakerPresets>().SingleOrDefault();
                return imported?.items ?? throw new InvalidDataException("Não foi possível importar o arquivo de presets antigo.");
            }
            finally
            {
                foreach (var item in objects) if (item) DestroyImmediate(item);
                if (File.Exists(path)) File.Delete(path);
            }
        }

        internal bool Persist(List<Preset> entries)
        {
            if (loadFailed) return false;
            try
            {
                WriteJson(JsonPath, entries);
                items = entries;
                Error = null;
                return true;
            }
            catch (Exception e)
            {
                Error = "Não foi possível gravar os presets do Sprite Baker. " + e.Message;
                return false;
            }
        }

        internal static void WriteJson(string path, List<Preset> entries)
        {
            var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, JsonUtility.ToJson(new PresetData { items = entries }, true));
                if (File.Exists(path)) File.Replace(temporary, path, null);
                else File.Move(temporary, path);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
    }
}
