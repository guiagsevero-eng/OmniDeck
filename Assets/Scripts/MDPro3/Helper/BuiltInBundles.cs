using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MDPro3
{
    /// <summary>
    /// Recursos agrupados em MasterDuel/Built-in. Os bundles ficam carregados porque
    /// shaders e materiais sao dependencias dos demais pacotes.
    /// </summary>
    public static class BuiltInBundles
    {
        const string Folder = "MasterDuel/Built-in/";
        const string PathPrefix = "masterduel/";
        static readonly string[] LoadOrder = { "shaders", "materials", "sprites", "duel", "outduel" };

        // nome do arquivo com extensao -> ocorrencias
        static Dictionary<string, List<(AssetBundle bundle, string path)>> index;

        static void EnsureLoaded()
        {
            if (index != null)
                return;
            index = new Dictionary<string, List<(AssetBundle, string)>>(StringComparer.OrdinalIgnoreCase);
            foreach (var name in LoadOrder)
            {
                var file = Program.root + Folder + name;
                var bundle = File.Exists(file) ? AssetBundle.LoadFromFile(file) : null;
                if (bundle == null)
                {
                    Debug.LogError("[BuiltInBundles] Pacote ausente ou invalido: " + file);
                    continue;
                }
                foreach (var asset in bundle.GetAllAssetNames())
                {
                    var key = Path.GetFileName(asset);
                    if (!index.TryGetValue(key, out var list))
                        index.Add(key, list = new List<(AssetBundle, string)>());
                    list.Add((bundle, asset));
                }
            }
        }

        public static void Initialize() => EnsureLoaded();

        /// <param name="path">Caminho no formato antigo, ex.: MasterDuel/Timeline/summon/x/y</param>
        public static GameObject LoadPrefab(string path)
        {
            var prefab = Load<GameObject>(path, ".prefab");
            if (prefab != null && corrigidos.Add(prefab))
                CorrigirSemMaterial(prefab);
            return prefab;
        }

        static readonly HashSet<GameObject> corrigidos = new HashSet<GameObject>();

        // Materiais do efeito irmao (fxp_hl_active) para o brilho do botao de fase.
        static readonly Dictionary<string, string> doBotaoDeFase = new Dictionary<string, string>
        {
            { "Ring", "fxm_ring_001_b" }, { "IMP_Ring", "fxm_ring_001_b" }, { "Star", "fxm_star_001_b" }, { "Flare", "fxm_llight_001_b" }
        };

        // Algumas particulas vieram sem material nos pacotes e a Unity as desenha como quadrados rosa.
        static void CorrigirSemMaterial(GameObject prefab)
        {
            foreach (var r in prefab.GetComponentsInChildren<ParticleSystemRenderer>(true))
            {
                if (r.renderMode == ParticleSystemRenderMode.None || r.sharedMaterial != null)
                    continue;
                var material = r.transform.parent != null && r.transform.parent.name == "Root_PhaseButton" && doBotaoDeFase.TryGetValue(r.name, out var nome)
                    ? LoadMaterial(nome) : null;
                if (material != null)
                    r.sharedMaterial = material;
                else
                    r.enabled = false;
            }
        }

        public static Material LoadMaterial(string name) => Load<Material>(name, ".mat");

        public static bool Tem(string path) => Achar(path, ".prefab").bundle != null;

        static T Load<T>(string path, string extension) where T : UnityEngine.Object
        {
            var (bundle, asset) = Achar(path, extension);
            if (bundle != null)
                return bundle.LoadAsset<T>(asset);
            Debug.LogError($"[BuiltInBundles] Recurso nao encontrado: {path}{extension}");
            return null;
        }

        static (AssetBundle bundle, string asset) Achar(string path, string extension)
        {
            EnsureLoaded();
            var normalized = path.Replace('\\', '/').TrimEnd('/').ToLowerInvariant();
            if (normalized.StartsWith(PathPrefix, StringComparison.Ordinal))
                normalized = normalized.Substring(PathPrefix.Length);
            var fileName = Path.GetFileName(normalized);

            if (index.TryGetValue(fileName + extension, out var matches))
            {
                foreach (var (bundle, asset) in matches)
                    if (asset.EndsWith("/" + normalized + extension, StringComparison.OrdinalIgnoreCase)
                        || asset.EndsWith("/" + normalized + "/" + fileName + extension, StringComparison.OrdinalIgnoreCase))
                        return (bundle, asset);
                // A pasta mudou entre versoes; so aceita quando o nome nao e ambiguo.
                if (matches.Count == 1)
                    return matches[0];
            }
            return (null, null);
        }
    }
}
