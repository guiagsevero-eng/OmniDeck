using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using OmniDeck.Decks;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace OmniDeck.EditorTools
{
    /// <summary>Junta as pecas do editor em PecasEditor.asset e monta EditorDeck.prefab e Pacotes.prefab.</summary>
    public static class EditorDeckBuilder
    {
        const string Pasta = HomeImporter.EditorPath, Fontes = "Assets/OmniDeck/UI/Fontes/";
        public const string EditorPrefab = Pasta + "EditorDeck.prefab", PacotesPrefab = HomeImporter.PacotesPath + "Pacotes.prefab", AberturaPrefab = HomeImporter.PacotesPath + "Abertura.prefab", Pecas = Pasta + "PecasEditor.asset";

        const string Telas = "Assets/OmniDeck/Resources/" + TelasOmni.Nome + ".asset";

        [MenuItem("OmniDeck/Montar Editor de deck")]
        public static void Build()
        {
            CompletarFontes();
            EstiloBuilder.Build();
            HomeBuilder.BuildAtlas(Pasta + "Pecas.spriteatlas", Pasta, "pecas/*.png", "icones/*.png", "atributos/*.png", "tipos/*.png", "selos/*.png");
            HomeBuilder.BuildAtlas(HomeImporter.EssenciasPath + "Essencias.spriteatlas", HomeImporter.EssenciasPath, "*.png");
            HomeBuilder.BuildAtlas(HomeImporter.AberturaPath + "Abertura.spriteatlas", HomeImporter.AberturaPath, false, "brilho_*.png", "particula_*.png", "pelicula_*.png", "contorno_*.png", "guia_*.png", "icone_*.png", "luz_*.png", "ponta_*.png");
            var pecas = JuntarPecas();
            var layout = JObject.Parse(File.ReadAllText(Pasta + "layout.json"));
            HomeBuilder.Mount(EditorPrefab, Pasta, raiz =>
            {
                var tela = HomeBuilder.Need<EditorTela>(raiz);
                tela.pecas = pecas;
                (tela.fundo, tela.barra, tela.palco) = Base(raiz, layout, Pasta + "fundo_editor.png");
            });
            var telas = AssetDatabase.LoadAssetAtPath<TelasOmni>(Telas);
            if (telas == null)
                AssetDatabase.CreateAsset(telas = ScriptableObject.CreateInstance<TelasOmni>(), Telas);
            HomeBuilder.Mount(AberturaPrefab, HomeImporter.PacotesPath, raiz => Abertura(raiz, pecas));
            telas.editorDeck = HomeBuilder.Load<GameObject>(EditorPrefab);
            telas.abertura = HomeBuilder.Load<GameObject>(AberturaPrefab);
            EditorUtility.SetDirty(telas);
            AssetDatabase.SaveAssets();
            HomeBuilder.Mount(PacotesPrefab, HomeImporter.PacotesPath, raiz =>
            {
                var tela = HomeBuilder.Need<PacotesTela>(raiz);
                tela.pecas = pecas;
                (tela.fundo, tela.barra, tela.palco) = Base(raiz, layout, HomeImporter.PacotesPath + "fundo_pacote.png");
                tela.abertura = Abertura(raiz, pecas);
            });
        }

        // Sinais que o editor usa e que nao estavam na lista das telas anteriores.
        static void CompletarFontes()
        {
            foreach (var nome in new[] { "NotoSans-Regular", "NotoSans-SemiBold" })
            {
                var fonte = HomeBuilder.Load<TMP_FontAsset>(Fontes + nome + " SDF.asset");
                const string sinais = "−×·";
                if (sinais.All(c => fonte.HasCharacter(c)))
                    continue;
                fonte.atlasPopulationMode = AtlasPopulationMode.Dynamic;
                if (!fonte.TryAddCharacters(sinais, out var faltam))
                    Debug.LogWarning($"[Home] {nome}: sem {faltam}");
                fonte.atlasPopulationMode = AtlasPopulationMode.Static;
                EditorUtility.SetDirty(fonte);
                AssetDatabase.SaveAssets();
            }
        }

        static PecasEditor JuntarPecas()
        {
            var pecas = AssetDatabase.LoadAssetAtPath<PecasEditor>(Pecas);
            if (pecas == null)
                AssetDatabase.CreateAsset(pecas = ScriptableObject.CreateInstance<PecasEditor>(), Pecas);
            pecas.layoutJson = HomeBuilder.Load<TextAsset>(Pasta + "layout.json");
            pecas.economiaJson = HomeBuilder.Load<TextAsset>(Pasta + "economia.json");
            pecas.aberturaJson = HomeBuilder.Load<TextAsset>("Assets/OmniDeck/Dados/abertura.json");
            pecas.folhaPacote = HomeBuilder.Load<Texture2D>(HomeImporter.AberturaPath + "pacote_aurora_folha.png");
            pecas.soma = MaterialDeLuz("Soma", 0f);
            pecas.somaPelicula = MaterialDeLuz("SomaPelicula", 0.045f);
            pecas.regular = HomeBuilder.Load<TMP_FontAsset>(Fontes + "NotoSans-Regular SDF.asset");
            pecas.semibold = HomeBuilder.Load<TMP_FontAsset>(Fontes + "NotoSans-SemiBold SDF.asset");
            pecas.tema = HomeBuilder.Load<Material>("Assets/OmniDeck/Resources/TemaTudo.mat");
            pecas.carta = MaterialDeCarta("Carta", 1f, 1f);
            pecas.cartaApagada = MaterialDeCarta("CartaApagada", 0.25f, 0.62f);

            var itens = new List<PecasEditor.Peca>();
            void Somar(string nome, string caminho) => itens.Add(new PecasEditor.Peca { nome = nome, sprite = HomeBuilder.Load<Sprite>(caminho) });
            foreach (var pasta in new[] { "pecas", "icones", "atributos", "tipos", "selos" })
                foreach (var arquivo in Directory.GetFiles(Pasta + pasta, "*.png"))
                    Somar(pasta + "/" + Path.GetFileNameWithoutExtension(arquivo), arquivo.Replace('\\', '/'));
            Somar("verso_carta", "Assets/Texture/Texture_Other/DefaultProtector.png"); // o mesmo verso da partida
            Somar("moeda", HomeImporter.MoedasPath + "moeda_padrao.png");
            var economia = JObject.Parse(pecas.economiaJson.text);
            foreach (var r in economia["raridades"])
                Somar("essencias/" + r["id"], HomeImporter.EssenciasPath + r["icone"]);
            foreach (var pacote in economia["pacotes"])
                Somar("pacote/" + pacote["id"], HomeImporter.PacotesPath + Path.GetFileName((string)pacote["arte"]));
            foreach (var parte in new[] { "pacote_aurora_corpo", "pacote_aurora_tira", "raios_abertura" })
                Somar(parte, HomeImporter.PacotesPath + parte + ".png");
            foreach (var arquivo in Directory.GetFiles(HomeImporter.AberturaPath, "*.png").Where(a => !a.Contains("pacote_aurora")))
                Somar("abertura/" + Path.GetFileNameWithoutExtension(arquivo), arquivo.Replace('\\', '/'));
            Somar("icones/pular", HomeImporter.AberturaPath + "icone_pular.png");
            pecas.itens = itens.ToArray();
            EditorUtility.SetDirty(pecas);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Home] editor de deck: {itens.Count} imagens");
            return pecas;
        }

        static Material MaterialDeCarta(string nome, float saturacao, float brilho)
        {
            var caminho = Pasta + nome + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(caminho);
            if (material == null)
                AssetDatabase.CreateAsset(material = new Material(HomeBuilder.Load<Shader>("Assets/OmniDeck/Shaders/OmniCartaEditor.shader")), caminho);
            material.SetFloat("_Saturacao", saturacao);
            material.SetFloat("_Brilho", brilho);
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material MaterialDeLuz(string nome, float cantos)
        {
            var caminho = HomeImporter.AberturaPath + nome + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(caminho);
            if (material == null)
                AssetDatabase.CreateAsset(material = new Material(HomeBuilder.Load<Shader>("Assets/OmniDeck/Shaders/OmniSoma.shader")), caminho);
            material.SetFloat("_Cantos", cantos);
            EditorUtility.SetDirty(material);
            return material;
        }

        // Canvas proprio: a animacao nao refaz a malha da vitrine.
        static AberturaPacoteController Abertura(GameObject raiz, PecasEditor pecas)
        {
            var cena = HomeBuilder.Child(raiz.transform, "Abertura");
            (cena.anchorMin, cena.anchorMax, cena.offsetMin, cena.offsetMax) = (Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            HomeBuilder.Need<Canvas>(cena.gameObject);
            HomeBuilder.Need<GraphicRaycaster>(cena.gameObject);
            var abertura = HomeBuilder.Need<AberturaPacoteController>(cena.gameObject);
            var tamanho = new Vector2(1920f, 1080f);
            abertura.pecas = pecas;
            HomeBuilder.Center(abertura.fundo = HomeBuilder.Child(cena, "Fundo"), tamanho);
            HomeBuilder.Center(abertura.palco = HomeBuilder.Child(cena, "Palco"), tamanho);
            foreach (var momento in AberturaPacoteController.Momentos(pecas.Abertura).Where(m => abertura.sons.All(s => s.evento != m)).ToList())
                abertura.sons.Add(new AberturaPacoteController.Som { evento = momento });
            cena.gameObject.SetActive(false);
            return abertura;
        }

        // Fundo cobre a tela; a barra acompanha o topo; o palco fica inteiro no meio.
        internal static (RectTransform, RectTransform, RectTransform) Base(GameObject raiz, JToken layout, string imagemDeFundo)
        {
            var tamanho = HomeBuilder.SetupCanvas(raiz, layout);
            var tema = HomeBuilder.Load<Material>("Assets/OmniDeck/Resources/TemaTudo.mat");
            var fundo = HomeBuilder.Need<Image>(HomeBuilder.Child(raiz.transform, "Fundo").gameObject);
            fundo.sprite = HomeBuilder.Load<Sprite>(imagemDeFundo);
            fundo.material = tema;
            fundo.raycastTarget = true; // nada atras do editor recebe clique
            HomeBuilder.Center(fundo.rectTransform, tamanho);
            var encaixe = HomeBuilder.Need<AspectRatioFitter>(fundo.gameObject);
            encaixe.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            encaixe.aspectRatio = tamanho.x / tamanho.y;

            var topo = HomeBuilder.Child(raiz.transform, "Topo");
            topo.anchorMin = topo.anchorMax = topo.pivot = new Vector2(0.5f, 1f);
            topo.anchoredPosition = Vector2.zero;
            topo.sizeDelta = new Vector2(tamanho.x, 96f);
            HomeBuilder.origins[topo] = Vector2.zero;
            var barra = HomeBuilder.Need<Image>(HomeBuilder.Child(topo, "barra_topo").gameObject);
            barra.sprite = HomeBuilder.Load<Sprite>(Pasta + "barra_topo.png");
            barra.material = tema;
            barra.raycastTarget = false;
            HomeBuilder.Place(barra.rectTransform, 0f, 0f, tamanho.x, 96f);
            var textura = HomeBuilder.Load<Texture2D>(Pasta + "barra_topo.png");
            foreach (var (nome, x, coluna) in new[] { ("barra_esquerda", -4000f, 0.5f), ("barra_direita", tamanho.x, textura.width - 0.5f) })
            {
                var lado = HomeBuilder.Need<RawImage>(HomeBuilder.Child(topo, nome).gameObject);
                HomeBuilder.Place(lado.rectTransform, x, 0f, 4000f, 96f);
                lado.texture = textura;
                lado.uvRect = new Rect(coluna / textura.width, 0f, 0f, 1f);
                lado.material = tema;
                lado.raycastTarget = false;
            }
            var conteudo = HomeBuilder.Child(topo, "Conteudo");
            HomeBuilder.Place(conteudo, 0f, 0f, tamanho.x, 96f);
            var palco = HomeBuilder.Child(raiz.transform, "Palco");
            HomeBuilder.Center(palco, tamanho);
            return (fundo.rectTransform, conteudo, palco);
        }
    }
}
