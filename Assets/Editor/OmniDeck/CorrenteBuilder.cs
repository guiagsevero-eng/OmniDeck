using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using OmniDeck.Decks;
using OmniDeck.Duelo;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace OmniDeck.EditorTools
{
    /// <summary>Junta as imagens da corrente em PecasCorrente.asset e monta AnunciosDuelo.prefab.</summary>
    public static class CorrenteBuilder
    {
        const string Pasta = HomeImporter.CorrentePath, Pecas = Pasta + "PecasCorrente.asset";
        public const string Prefab = "Assets/OmniDeck/Resources/" + AnunciosTela.Recurso + ".prefab";

        [MenuItem("OmniDeck/Montar anuncios do duelo")]
        public static void Build()
        {
            var origem = HomeBuilder.Load<PecasEditor>(EditorDeckBuilder.Pecas);
            var pecas = AssetDatabase.LoadAssetAtPath<PecasEditor>(Pecas);
            if (pecas == null)
                AssetDatabase.CreateAsset(pecas = ScriptableObject.CreateInstance<PecasEditor>(), Pecas);
            EditorUtility.CopySerialized(origem, pecas);
            pecas.name = Path.GetFileNameWithoutExtension(Pecas);
            pecas.folhaPacote = null;
            pecas.tema = null; // no duelo, azul e laranja dizem de quem e a carta: nao seguem o papel de parede
            var itens = new List<PecasEditor.Peca>(origem.itens.Where(i => i.nome.StartsWith("pecas/") || i.nome == "icones/voltar"));
            foreach (var (prefixo, pasta) in new[] { ("corrente/", Pasta), ("corrente/icones/", Pasta + "icones/") })
                foreach (var arquivo in Directory.GetFiles(pasta, "*.png"))
                    itens.Add(new PecasEditor.Peca { nome = prefixo + Path.GetFileNameWithoutExtension(arquivo), sprite = HomeBuilder.Load<Sprite>(arquivo.Replace('\\', '/')) });
            pecas.itens = itens.ToArray();
            EditorUtility.SetDirty(pecas);
            AssetDatabase.SaveAssets();

            var layout = JObject.Parse(File.ReadAllText(HomeImporter.EditorPath + "layout.json"));
            HomeBuilder.Mount(Prefab, Pasta, raiz =>
            {
                HomeBuilder.SetupCanvas(raiz, layout);
                var tela = HomeBuilder.Need<AnunciosTela>(raiz);
                tela.pecas = pecas;
                tela.titulo = HomeBuilder.Load<TMP_FontAsset>("Assets/OmniDeck/UI/Fontes/Saira-ExpandedExtraBoldItalic SDF.asset");
                tela.dados = HomeBuilder.Load<TextAsset>("Assets/OmniDeck/Dados/corrente.json");
                tela.cinza = HomeBuilder.Load<Material>(HomeImporter.ConfrontoPath + "RetratoCinza.mat");
            });
        }
    }
}
