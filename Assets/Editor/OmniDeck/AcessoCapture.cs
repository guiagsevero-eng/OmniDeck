using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using OmniDeck.UI;
using UnityEditor;
using UnityEngine;

namespace OmniDeck.EditorTools
{
    /// <summary>Monta login e carregamento, captura em varias resolucoes e compara com as referencias em OMNIDECK_ACESSO_REF. Saida em OMNIDECK_ACESSO_OUT.</summary>
    public static class AcessoCapture
    {
        /// <summary>Home, login e carregamento em uma so abertura da Unity.</summary>
        public static void Tudo()
        {
            HomeCapture.Run();
            Run();
            foreach (var caminho in new[] { HomeBuilder.PrefabPath, AcessoBuilder.LoginPath, AcessoBuilder.CarregamentoPath })
            {
                // Uma imagem apagada do projeto deixa um quadro branco no lugar.
                var perdidas = new List<string>();
                foreach (var imagem in AssetDatabase.LoadAssetAtPath<GameObject>(caminho).GetComponentsInChildren<UnityEngine.UI.Image>(true))
                {
                    var campo = new SerializedObject(imagem).FindProperty("m_Sprite");
                    if (campo.objectReferenceValue == null && campo.objectReferenceInstanceIDValue != 0)
                        perdidas.Add(imagem.name);
                }
                Debug.Log($"[Home] {Path.GetFileName(caminho)}: imagens perdidas: {(perdidas.Count == 0 ? "nenhuma" : string.Join(", ", perdidas))}");
            }
        }

        public static void Run()
        {
            AcessoBuilder.Build();
            var antes = Contar();
            AcessoBuilder.Build(); // a segunda montagem prova que nada e duplicado
            Debug.Log($"[Home] objetos no acesso: {antes} e, montando de novo, {Contar()}");

            var saida = Environment.GetEnvironmentVariable("OMNIDECK_ACESSO_OUT");
            var referencias = Environment.GetEnvironmentVariable("OMNIDECK_ACESSO_REF");
            var telas = JObject.Parse(File.ReadAllText(AcessoBuilder.LayoutPath))["telas"];
            foreach (var (nome, caminho, itens) in new[] { ("login", AcessoBuilder.LoginPath, Login(telas["login"])), ("carregamento", AcessoBuilder.CarregamentoPath, Carregamento(telas["carregamento"])) })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(caminho);
                foreach (var (w, h) in new[] { (1920, 1080), (1366, 768), (2560, 1440), (3840, 2160), (3440, 1440), (1920, 1200) })
                {
                    var foto = HomeCapture.Shoot(prefab, w, h, Ajustar);
                    File.WriteAllBytes(Path.Combine(saida, $"{nome}_{w}x{h}.png"), foto.EncodeToPNG());
                    if (w == 1920 && h == 1080)
                        HomeCapture.Compare(foto, saida, nome, Path.Combine(referencias ?? string.Empty, $"referencia_{nome}_1920x1080.png"), itens);
                    UnityEngine.Object.DestroyImmediate(foto);
                }
            }
            foreach (var progresso in new[] { 0f, 1f, 58f, 99f, 100f })
            {
                var foto = HomeCapture.Shoot(AssetDatabase.LoadAssetAtPath<GameObject>(AcessoBuilder.CarregamentoPath), 1920, 1080, raiz =>
                {
                    Ajustar(raiz);
                    var tela = raiz.GetComponent<CarregamentoTela>();
                    tela.Mostrar(progresso, tela.etapas[Mathf.Min(tela.EtapaEm(progresso), 3)].mensagem);
                });
                File.WriteAllBytes(Path.Combine(saida, $"barra_{progresso}.png"), foto.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(foto);
            }
        }

        /// <summary>Folhas com as duas telas em varios papeis de parede. Pasta dos papeis em OMNIDECK_WALLPAPER_ROOT; nomes em OMNIDECK_PAPEIS.</summary>
        public static void Papeis()
        {
            AcessoBuilder.Build();
            const int w = 800, h = 450;
            var nomes = Environment.GetEnvironmentVariable("OMNIDECK_PAPEIS").Split(',');
            var raizDosPapeis = Environment.GetEnvironmentVariable("OMNIDECK_WALLPAPER_ROOT");
            foreach (var (tela, caminho) in new[] { ("login", AcessoBuilder.LoginPath), ("carregamento", AcessoBuilder.CarregamentoPath) })
            {
                var linhas = (nomes.Length + 2) / 3;
                var folha = new Texture2D(w * 3, h * linhas, TextureFormat.RGB24, false) { hideFlags = HideFlags.HideAndDontSave }; // trocar de cena apagaria a folha
                for (var i = 0; i < nomes.Length; i++)
                {
                    var pacotes = Directory.GetFiles(Path.Combine(raizDosPapeis, nomes[i])).Select(f => AssetBundle.LoadFromFile(f)).Where(b => b != null).ToList();
                    Tema.Usar(nomes[i]);
                    var foto = HomeCapture.Shoot(AssetDatabase.LoadAssetAtPath<GameObject>(caminho), w, h, raiz =>
                    {
                        Ajustar(raiz);
                        var arte = raiz.GetComponentInChildren<ArteHome>(true);
                        var copia = UnityEngine.Object.Instantiate(pacotes.SelectMany(b => b.LoadAllAssets<GameObject>()).First());
                        ArteHome.Preparar((RectTransform)copia.transform, arte.papel);
                        arte.SemPapel(false);
                        foreach (var texto in raiz.GetComponentsInChildren<TextoHome>(true).Where(t => t.corDoTema))
                            TextoHome.Pintar(texto.GetComponent<TMPro.TextMeshProUGUI>());
                        if (raiz.TryGetComponent<CarregamentoTela>(out var carga))
                            carga.Mostrar(58f, carga.etapas[1].mensagem);
                    });
                    folha.SetPixels(i % 3 * w, (linhas - 1 - i / 3) * h, w, h, foto.GetPixels());
                    UnityEngine.Object.DestroyImmediate(foto);
                    foreach (var pacote in pacotes) pacote.Unload(true);
                }
                File.WriteAllBytes(Path.Combine(Environment.GetEnvironmentVariable("OMNIDECK_ACESSO_OUT"), $"papeis_{tela}.png"), folha.EncodeToPNG());
            }
            Shader.SetGlobalVector("_OmniTema", Vector4.zero);
        }

        static void Ajustar(GameObject raiz) => raiz.GetComponent<CenaAcesso>().Ajustar();

        static string Contar() => string.Join(" + ", new[] { AcessoBuilder.LoginPath, AcessoBuilder.CarregamentoPath }
            .Select(p => AssetDatabase.LoadAssetAtPath<GameObject>(p).GetComponentsInChildren<Transform>(true).Length));

        static List<(string, RectInt)> Login(JToken tela)
        {
            var itens = Comuns(tela);
            itens.Add(Area("cartao", tela["cartao"]));
            itens.AddRange(tela["divisores"].Select((d, i) => Area("divisor_" + (i + 1), d)));
            itens.AddRange(tela["textos"].Select(t => Texto((string)t["id"], t, (string)t["texto"])));
            foreach (var campo in tela["campos"])
            {
                itens.Add(Area("campo_" + campo["id"], campo["sprite"]));
                itens.Add(Area("icone_" + campo["id"], campo["icone"]));
                itens.Add(Texto("dica_" + campo["id"], campo["texto"], (string)campo["dica"]));
                if (campo["mostrar"] != null) itens.Add(Area("mostrar", campo["mostrar"]));
            }
            itens.Add(Area("caixa_lembrar", tela["lembrar"]));
            itens.Add(Texto("lembrar", tela["lembrar"]["texto"], (string)tela["lembrar"]["texto"]["texto"]));
            itens.AddRange(tela["links"].Select(l => Texto("link_" + l["id"], l["texto"], (string)l["texto"]["texto"])));
            foreach (var botao in tela["botoes"])
            {
                itens.Add(Area("botao_" + botao["id"], botao["sprite"]));
                itens.Add(Texto("texto_" + botao["id"], botao["texto"], (string)botao["texto"]["texto"]));
                foreach (var peca in new[] { "seta", "marca" })
                    if (botao[peca] != null) itens.Add(Area(peca + "_" + botao["id"], botao[peca]));
            }
            itens.AddRange(tela["janela"].Select(j => Area((string)j["id"], j)));
            return itens;
        }

        static List<(string, RectInt)> Carregamento(JToken tela)
        {
            var itens = Comuns(tela);
            itens.Add(Texto("mensagem", tela["mensagem"], (string)tela["mensagem"]["texto"]));
            itens.Add(Texto("porcentagem", tela["porcentagem"], (string)tela["porcentagem"]["texto"]));
            itens.Add(Area("trilho", tela["barra"]["trilho"]));
            // A ponta direita em 58% mostra se a largura esta certa.
            itens.Add(("ponta_da_barra", new RectInt(1040, 818, 60, 46)));
            float lado = (float)tela["circulo"]["tamanhoArquivo"], y = (float)tela["circulo"]["centroY"], anterior = 0f, folga = (float)tela["conector"]["folga"];
            foreach (var etapa in tela["etapas"])
            {
                var x = (float)etapa["centroX"];
                itens.Add(("circulo_" + etapa["id"], Retangulo(x - lado / 2f, y - lado / 2f, lado, lado)));
                itens.Add(("icone_" + etapa["id"], Retangulo(x - 32f, y - 32f, 64f, 64f)));
                if (anterior > 0f)
                    itens.Add(("conector_" + etapa["id"], Retangulo(anterior + folga - 8f, y - 11f, x - anterior - folga * 2f + 16f, 24f)));
                var rotulo = (JObject)tela["rotulo"].DeepClone();
                rotulo["x"] = x;
                itens.Add(Texto("rotulo_" + etapa["id"], rotulo, (string)etapa["rotulo"]));
                anterior = x;
            }
            return itens;
        }

        static List<(string, RectInt)> Comuns(JToken tela)
        {
            var itens = tela["cena"].Where(c => (string)c["ancora"] != "cobrir").Select(c => Area("cena:" + c["id"], c)).ToList();
            itens.Add(Area("logo", tela["logo"]));
            return itens;
        }

        static (string, RectInt) Area(string nome, JToken a) => (nome, Retangulo((float)a["x"], (float)a["y"], (float)a["w"], (float)a["h"]));

        static (string, RectInt) Texto(string nome, JToken t, string conteudo)
        {
            float tamanho = (float)t["tamanho"], largura = tamanho * 0.6f * Mathf.Max(3, conteudo.Length), x = (float)t["x"];
            var alinhamento = (string)t["alinhamento"];
            x -= alinhamento == "centro" ? largura / 2f : alinhamento == "direita" ? largura : 0f;
            return (nome, Retangulo(x - 2f, (float)t["linhaBase"] - tamanho * 0.85f, largura, tamanho * 1.15f));
        }

        static RectInt Retangulo(float x, float y, float w, float h) =>
            new RectInt(Mathf.RoundToInt(x), Mathf.RoundToInt(y), Mathf.RoundToInt(w), Mathf.RoundToInt(h));
    }
}
