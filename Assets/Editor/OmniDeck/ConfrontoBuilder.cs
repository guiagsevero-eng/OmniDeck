using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using OmniDeck.Confronto;
using OmniDeck.Decks;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace OmniDeck.EditorTools
{
    /// <summary>Junta as imagens do confronto em PecasConfronto.asset e monta EscolhaIA.prefab.</summary>
    public static class ConfrontoBuilder
    {
        const string Pasta = HomeImporter.ConfrontoPath, Minis = HomeImporter.OponentesPath + "mini/";
        public const string EscolhaPrefab = "Assets/OmniDeck/Resources/" + EscolhaTela.Recurso + ".prefab", Pecas = Pasta + "PecasConfronto.asset";

        [MenuItem("OmniDeck/Montar Contra a IA")]
        public static void Build()
        {
            Reimportar();
            HomeBuilder.BuildAtlas(HomeImporter.OponentesPath + "Miniaturas.spriteatlas", Minis, "*.png");
            HomeBuilder.BuildAtlas(Pasta + "Confronto.spriteatlas", Pasta, "cartao_*.png", "nivel_*.png", "caixa_*.png", "icones/*.png");
            var pecas = JuntarPecas();
            var layout = JObject.Parse(File.ReadAllText(HomeImporter.EditorPath + "layout.json"));
            HomeBuilder.Mount(EscolhaPrefab, Pasta, raiz =>
            {
                var tela = HomeBuilder.Need<EscolhaTela>(raiz);
                tela.pecas = pecas;
                tela.titulo = HomeBuilder.Load<TMP_FontAsset>("Assets/OmniDeck/UI/Fontes/Saira-ExpandedExtraBoldItalic SDF.asset");
                tela.oponentes = HomeBuilder.Load<TextAsset>("Assets/OmniDeck/Dados/oponentes.json");
                tela.confronto = HomeBuilder.Load<TextAsset>("Assets/OmniDeck/Dados/confronto.json");
                tela.cinza = Cinza();
                (tela.fundo, tela.barra, tela.palco) = EditorDeckBuilder.Base(raiz, layout, HomeImporter.EditorPath + "fundo_editor.png");
            });
        }

        static Material Cinza()
        {
            const string caminho = Pasta + "RetratoCinza.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(caminho);
            if (material == null)
                AssetDatabase.CreateAsset(material = new Material(Shader.Find("OmniDeck/UI Cinza")), caminho);
            return material;
        }

        // Imagens que entraram no projeto antes de o importador conhecer as pastas.
        static void Reimportar()
        {
            foreach (var pasta in new[] { HomeImporter.ConfrontoPath, HomeImporter.OponentesPath })
                foreach (var arquivo in Directory.GetFiles(pasta, "*.png", SearchOption.AllDirectories).Select(a => a.Replace('\\', '/')))
                    if (AssetImporter.GetAtPath(arquivo) is TextureImporter t && (t.textureType != TextureImporterType.Sprite || !t.GetPlatformTextureSettings("Standalone").overridden))
                        AssetDatabase.ImportAsset(arquivo, ImportAssetOptions.ForceUpdate);
        }

        // As mesmas pecas, fontes e cores do editor de deck, sem as artes que so ele usa.
        static PecasEditor JuntarPecas()
        {
            var origem = HomeBuilder.Load<PecasEditor>(EditorDeckBuilder.Pecas);
            var pecas = AssetDatabase.LoadAssetAtPath<PecasEditor>(Pecas);
            if (pecas == null)
                AssetDatabase.CreateAsset(pecas = ScriptableObject.CreateInstance<PecasEditor>(), Pecas);
            EditorUtility.CopySerialized(origem, pecas);
            pecas.name = Path.GetFileNameWithoutExtension(Pecas);
            pecas.folhaPacote = null;
            var itens = new List<PecasEditor.Peca>(origem.itens.Where(i => i.nome.StartsWith("pecas/") || i.nome.StartsWith("icones/") || !i.nome.Contains("/") && LayoutTem(origem, i.nome)));
            void Somar(string nome, string arquivo) => itens.Add(new PecasEditor.Peca { nome = nome, sprite = HomeBuilder.Load<Sprite>(arquivo.Replace('\\', '/')) });
            foreach (var arquivo in Directory.GetFiles(Pasta, "*.png"))
                Somar("confronto/" + Path.GetFileNameWithoutExtension(arquivo), arquivo);
            foreach (var arquivo in Directory.GetFiles(Pasta + "icones", "*.png"))
                Somar("confronto/icones/" + Path.GetFileNameWithoutExtension(arquivo), arquivo);
            foreach (var arquivo in Directory.GetFiles(Minis, "*.png"))
                Somar("mini/" + Path.GetFileNameWithoutExtension(arquivo), arquivo);
            foreach (var nome in new[] { "papel", "cristal", "estrela" })
                Somar("abertura/particula_" + nome, HomeImporter.AberturaPath + "particula_" + nome + ".png");
            itens.Add(origem.itens.First(i => i.nome == "verso_carta"));
            pecas.itens = itens.ToArray();
            EditorUtility.SetDirty(pecas);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Home] contra a IA: {itens.Count} imagens");
            return pecas;
        }

        static bool LayoutTem(PecasEditor pecas, string nome) => pecas.Layout.pecas.ContainsKey(nome);
    }
}
