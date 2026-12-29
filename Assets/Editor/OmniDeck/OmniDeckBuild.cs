using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace OmniDeck.EditorTools
{
    /// <summary>
    /// Recria a configuracao de Addressables (ausente do repositorio de origem) e gera o executavel.
    /// Uso: Unity -batchmode -executeMethod OmniDeck.EditorTools.OmniDeckBuild.ConfigureAddressables
    /// </summary>
    public static class OmniDeckBuild
    {
        const string OutputVariable = "OMNIDECK_BUILD_DIR";

        // Enderecos cujo nome difere do arquivo, ou que tem mais de um arquivo com o mesmo nome.
        static readonly Dictionary<string, string> Explicit = new Dictionary<string, string>
        {
            { "Assets/Main.unity", "SceneMain" },
            { "Assets/OmniDeck/UI/Home/Home.prefab", "HomeOmniDeck" },
            { "Assets/Model/CardModelWrapper/CardModelSide.mat", "MaterialCardModelSide" },
        };

        static readonly string[] Folders =
        {
            "Assets/Addressables", "Assets/Prefabs", "Assets/Fonts", "Assets/ScriptableObjects"
        };

        static readonly HashSet<string> Extensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".prefab", ".asset", ".ttf", ".otf", ".png", ".jpg", ".ogg", ".wav", ".mp3", ".txt", ".bytes", ".json", ".mat"
        };

        // Prefabs duplicados que NAO devem receber endereco.
        static readonly HashSet<string> Excluded = new HashSet<string>
        {
            "Assets/Prefabs/PopupSearchFilter.prefab",
            "Assets/Prefabs/MasterDuel/DeckEditUI.prefab",
            "Assets/Prefabs/MasterDuel/DeckEditUIMobile.prefab",
        };

        public static void ConfigureAddressables()
        {
            var settings = AddressableAssetSettingsDefaultObject.GetSettings(true);
            var addresses = new Dictionary<string, string>();
            var conflicts = new List<string>();

            foreach (var pair in Explicit)
                Register(settings, pair.Key, pair.Value, "Core", addresses, conflicts);

            foreach (var folder in Folders)
                foreach (var path in Directory.GetFiles(folder, "*", SearchOption.AllDirectories)
                             .Select(p => p.Replace('\\', '/')).OrderBy(p => p, StringComparer.Ordinal))
                    if (Extensions.Contains(Path.GetExtension(path)) && !Excluded.Contains(path) && !Explicit.ContainsKey(path))
                        Register(settings, path, Path.GetFileNameWithoutExtension(path), Path.GetFileName(folder), addresses, conflicts);

            settings.SetDirty(AddressableAssetSettings.ModificationEvent.BatchModification, null, true, true);
            AssetDatabase.SaveAssets();
            Debug.Log($"[OmniDeck] Addressables: {addresses.Count} enderecos, {conflicts.Count} conflitos");
            foreach (var conflict in conflicts)
                Debug.LogWarning("[OmniDeck] Conflito: " + conflict);
        }

        static void Register(AddressableAssetSettings settings, string path, string address, string groupName,
            Dictionary<string, string> addresses, List<string> conflicts)
        {
            var guid = AssetDatabase.AssetPathToGUID(path);
            if (string.IsNullOrEmpty(guid) || AssetDatabase.GetMainAssetTypeAtPath(path) == null)
            {
                conflicts.Add($"{path} nao foi importado");
                return;
            }

            // Fontes usam o mesmo endereco para Font e TMP_FontAsset; o tipo pedido desempata.
            var key = address + "|" + AssetDatabase.GetMainAssetTypeAtPath(path).Name;
            if (addresses.TryGetValue(key, out var existing))
            {
                conflicts.Add($"{address}: {existing} / {path}");
                return;
            }

            var group = settings.FindGroup(groupName) ?? settings.CreateGroup(groupName, false, false, false, null,
                typeof(BundledAssetGroupSchema), typeof(ContentUpdateGroupSchema));
            settings.CreateOrMoveEntry(guid, group, false, false).SetAddress(address, false);
            addresses.Add(key, path);
        }

        public static void BuildWindows()
        {
            var output = Environment.GetEnvironmentVariable(OutputVariable);
            if (string.IsNullOrEmpty(output))
                throw new InvalidOperationException("Defina " + OutputVariable);

            // Os bundles usam componentes que o codigo nao referencia; sem isso eles chegam como "script ausente".
            PlayerSettings.SetManagedStrippingLevel(UnityEditor.Build.NamedBuildTarget.Standalone, ManagedStrippingLevel.Disabled);

            AddressableAssetSettings.CleanPlayerContent();
            AddressableAssetSettings.BuildPlayerContent(out var content);
            if (!string.IsNullOrEmpty(content.Error))
                throw new InvalidOperationException("Addressables: " + content.Error);

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = Path.Combine(output, "OmniDeck.exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException($"Build {report.summary.result}: {report.summary.totalErrors} erros");
            Debug.Log("[OmniDeck] Build concluido: " + report.summary.outputPath);
        }
    }
}
