using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OmniDeck.EditorTools
{
    /// <summary>Verifica se os bundles locais carregam neste editor. Somente leitura; pasta em OMNIDECK_BUNDLE_ROOT.</summary>
    public static class BundleCompatibilityProbe
    {
        static readonly string[] BuiltIn = { "shaders", "materials", "sprites", "duel", "outduel" };

        static readonly string[] Prefabs =
        {
            "summonsynchro01", "summonsynchro01_royalstyle", "summonsynchro01_shinestyle", "chainspot",
            "fxp_bff_active_001", "fxp_cardparm_up_001", "fxp_hl_set_001", "summonlink01_01", "summonxyz01_01"
        };

        public static void Run()
        {
            var root = Environment.GetEnvironmentVariable("OMNIDECK_BUNDLE_ROOT");
            var bundles = BuiltIn.ToDictionary(n => n, n => AssetBundle.LoadFromFile(Path.Combine(root, "MasterDuel/Built-in", n)));
            foreach (var pair in bundles)
                Debug.Log($"[Probe] {pair.Key}: {(pair.Value == null ? "FALHOU" : pair.Value.GetAllAssetNames().Length + " assets")}");

            var duel = bundles["duel"];
            if (duel == null)
                return;

            var names = duel.GetAllAssetNames();
            foreach (var prefab in Prefabs)
            {
                var path = names.FirstOrDefault(n => n.EndsWith("/" + prefab + ".prefab", StringComparison.Ordinal));
                var go = path == null ? null : duel.LoadAsset<GameObject>(path);
                if (go == null)
                {
                    Debug.Log($"[Probe] {prefab}: AUSENTE ({path ?? "sem caminho"})");
                    continue;
                }
                var components = go.GetComponentsInChildren<Component>(true);
                var materials = go.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m != null).ToArray();
                var badShaders = materials.Count(m => m.shader == null || !m.shader.isSupported || m.shader.name.Contains("InternalError"));
                Debug.Log($"[Probe] {prefab}: {components.Length} componentes, {components.Count(c => c == null)} scripts ausentes, " +
                          $"{materials.Length} materiais, {badShaders} shaders invalidos");
            }
        }
    }
}
