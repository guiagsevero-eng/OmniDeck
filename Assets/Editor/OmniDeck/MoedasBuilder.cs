using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using OmniDeck.Economia;
using OmniDeck.UI;
using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;
using UnityEngine.UI;

namespace OmniDeck.EditorTools
{
    /// <summary>Monta ContadorMoeda.prefab e coloca os contadores do moedas.json na camada Topo da home.</summary>
    public static class MoedasBuilder
    {
        public const string Pasta = "Assets/OmniDeck/UI/Moedas/", Dados = "Assets/OmniDeck/Resources/moedas.json";
        const string Prefab = Pasta + "ContadorMoeda.prefab";

        /// <summary>Precisa rodar antes de abrir o prefab da home: os dois usam o mesmo controle de ordem.</summary>
        public static void Preparar(string atlas)
        {
            Juntar(atlas);
            var item = Contadores()[0];
            HomeBuilder.Mount(Prefab, HomeImporter.SpritesPath, root => Montar((RectTransform)root.transform, item));
        }

        static List<JToken> Contadores() => JObject.Parse(File.ReadAllText(Dados))["contadores"].ToList();

        public static void Colocar(RectTransform topo)
        {
            var modelo = HomeBuilder.Load<GameObject>(Prefab);
            foreach (var item in Contadores())
            {
                var nome = (string)item["id"];
                var rect = topo.Find(nome) as RectTransform;
                if (rect == null)
                {
                    rect = (RectTransform)((GameObject)PrefabUtility.InstantiatePrefab(modelo, topo)).transform;
                    rect.name = nome;
                }
                rect.SetAsLastSibling();
                Montar(rect, item);
            }
        }

        static void Montar(RectTransform raiz, JToken item)
        {
            var f = item["fundo"];
            if (raiz.parent != null)
                HomeBuilder.Place(raiz, (float)f["x"], (float)f["y"], (float)f["w"], (float)f["h"]);
            else
            {
                raiz.sizeDelta = new Vector2((float)f["w"], (float)f["h"]);
                raiz.pivot = new Vector2(0f, 1f);
                HomeBuilder.origins[raiz] = new Vector2((float)f["x"], (float)f["y"]);
            }

            var contador = HomeBuilder.Need<ContadorMoeda>(raiz.gameObject);
            contador.moeda = (string)item["moeda"] == "padrao" ? Moeda.Padrao : Moeda.Premium;

            // Ordem de desenho: fundo, texto, icone, "+".
            var fundo = Peca(raiz, "fundo", "Contador/contador_normal.png", f, true);
            var fundoHover = Peca(raiz, "fundo_hover", "Contador/contador_hover.png", f, true);
            contador.texto = HomeBuilder.Label(raiz, item["texto"], "–");
            var icone = Peca(raiz, "icone", (string)item["icone"]["arquivo"], item["icone"], false, true);
            contador.icone = icone.rectTransform;
            contador.clique = Clique(raiz, "clique", item["clique"], (string)item["clique"]["acao"], "Contador/contador", fundo, fundoHover);

            var mais = item["mais"];
            var lugar = mais ?? f;
            var botao = Peca(raiz, "mais", "Contador/mais_normal.png", lugar, true);
            var botaoHover = Peca(raiz, "mais_hover", "Contador/mais_hover.png", lugar, true);
            var cliqueMais = Clique(raiz, "mais_clique", lugar, mais == null ? string.Empty : (string)mais["acao"], "Contador/mais", botao, botaoHover);
            foreach (var parte in new Component[] { botao, botaoHover, cliqueMais })
                parte.gameObject.SetActive(mais != null);

            // Valor exato, logo abaixo do contador.
            var dica = HomeBuilder.Child(raiz, "dica");
            HomeBuilder.Place(dica, (float)f["x"], (float)f["y"] + 46f, (float)f["w"], (float)f["h"]);
            var caixa = new JObject { ["x"] = f["x"], ["y"] = (float)f["y"] + 46f, ["w"] = f["w"], ["h"] = f["h"] };
            Peca(dica, "fundo", "Contador/contador_normal.png", caixa, true);
            var texto = (JObject)item["texto"].DeepClone();
            texto["id"] = "valor";
            texto["alinhamento"] = "centro";
            texto["x"] = (float)f["x"] + (float)f["w"] / 2f;
            texto["linhaBase"] = (float)texto["linhaBase"] + 46f;
            contador.dicaTexto = HomeBuilder.Label(dica, texto, "0");
            contador.dica = dica.gameObject;
            dica.gameObject.SetActive(false);

            foreach (var parte in raiz.GetComponentsInChildren<Component>(true))
                if (PrefabUtility.IsPartOfPrefabInstance(parte))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(parte);
        }

        static Image Peca(RectTransform pai, string nome, string arquivo, JToken lugar, bool tema, bool centro = false)
        {
            var image = HomeBuilder.Need<Image>(HomeBuilder.Child(pai, nome).gameObject);
            image.sprite = HomeBuilder.Load<Sprite>(Pasta + arquivo);
            image.raycastTarget = false;
            image.material = tema ? HomeBuilder.Load<Material>("Assets/OmniDeck/Resources/TemaTudo.mat") : null;
            HomeBuilder.Place(image.rectTransform, (float)lugar["x"], (float)lugar["y"], (float)lugar["w"], (float)lugar["h"], centro);
            return image;
        }

        static ElementoHome Clique(RectTransform pai, string nome, JToken lugar, string acao, string peca, Image normal, Image hover)
        {
            var area = HomeBuilder.Child(pai, nome);
            HomeBuilder.Place(area, (float)lugar["x"], (float)lugar["y"], (float)lugar["w"], (float)lugar["h"]);
            HomeBuilder.Need<AreaClique>(area.gameObject).raycastTarget = true;
            var elemento = HomeBuilder.Element(area, ElementoHome.Tipo.Troca, acao);
            elemento.normal = elemento.desativado = HomeBuilder.Load<Sprite>(Pasta + peca + "_normal.png");
            elemento.hover = elemento.pressionado = HomeBuilder.Load<Sprite>(Pasta + peca + "_hover.png");
            elemento.estado = normal;
            elemento.estadoDestino = hover;
            hover.color = new Color(1f, 1f, 1f, 0f);
            return elemento;
        }

        // Icones de 128 e pecas do contador no mesmo atlas da barra; os de 512 ficam fora.
        static void Juntar(string caminho)
        {
            var atlas = HomeBuilder.Load<SpriteAtlas>(caminho);
            var ja = new HashSet<Object>(atlas.GetPackables());
            var novos = Directory.GetFiles(Pasta, "*.png").Concat(Directory.GetFiles(Pasta + "Contador", "*.png"))
                .Select(p => (Object)HomeBuilder.Load<Sprite>(p.Replace('\\', '/'))).Where(s => !ja.Contains(s)).ToArray();
            if (novos.Length == 0)
                return;
            atlas.Add(novos);
            EditorUtility.SetDirty(atlas);
            AssetDatabase.SaveAssets();
        }
    }
}
