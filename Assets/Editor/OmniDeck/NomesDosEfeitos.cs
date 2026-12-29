using System;
using System.IO;
using System.Linq;
using UnityEngine;
using YgomSystem.ElementSystem;

namespace OmniDeck.EditorTools
{
    /// <summary>Lista os prefabs dos pacotes do duelo e os elementos das invocacoes Link. Somente leitura; pasta em OMNIDECK_BUNDLE_ROOT, saida em OMNIDECK_NOMES.</summary>
    public static class NomesDosEfeitos
    {
        public static void Run()
        {
            var raiz = Environment.GetEnvironmentVariable("OMNIDECK_BUNDLE_ROOT");
            var pacotes = new[] { "shaders", "materials", "sprites", "duel" }.Select(n => AssetBundle.LoadFromFile(Path.Combine(raiz, "MasterDuel/Built-in", n))).ToList();
            var duelo = pacotes[3];
            using var saida = new StreamWriter(Environment.GetEnvironmentVariable("OMNIDECK_NOMES"));
            foreach (var nome in duelo.GetAllAssetNames().Where(n => n.EndsWith(".prefab")).OrderBy(n => n))
                saida.WriteLine(nome);
            foreach (var link in new[] { "summonlink01_01", "summonlink02_01", "summonlink03_01" })
            {
                var caminho = duelo.GetAllAssetNames().FirstOrDefault(n => n.EndsWith("/" + link + ".prefab"));
                var prefab = caminho == null ? null : duelo.LoadAsset<GameObject>(caminho);
                saida.WriteLine($"== {link}: {(prefab == null ? "ausente" : string.Join(", ", prefab.GetComponent<ElementObjectManager>().serializedElements.Select(e => e == null ? "(nulo)" : $"{e.label}")))}");
            }
            foreach (var pasta in new[] { "attack/fxp_atkdve", "hit/fxp_hitdve", "summon/fxp_somldg/Fusion_s1" })
            {
                var soltos = Directory.GetFiles(Path.Combine(raiz, "MasterDuel/Effects", pasta)).Select(AssetBundle.LoadFromFile).Where(b => b != null).ToList();
                saida.WriteLine($"== {pasta}: {string.Join(", ", soltos.SelectMany(b => b.LoadAllAssets<GameObject>()).Select(g => g.name))}");
                foreach (var b in soltos)
                    b.Unload(true);
            }
            foreach (var pacote in pacotes)
                pacote.Unload(true);
        }
    }
}
