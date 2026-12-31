using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OmniDeck.Confronto;
using OmniDeck.Decks;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace OmniDeck.EditorTools
{
    /// <summary>
    /// Desenha a escolha de oponente com os dados do prototipo e compara com as referencias.
    /// Pacote em OMNIDECK_CONFRONTO_PACOTE, saida em OMNIDECK_CONFRONTO_OUT. Historico e decks de exemplo nao entram no jogo.
    /// </summary>
    public static class ConfrontoCapture
    {
        internal sealed class Exemplo : IContextoEscolha
        {
            readonly List<Texture2D> texturas = new List<Texture2D>();
            public Exemplo(string oponentes, string[] botConf) => Oponentes = new ListaDeOponentes(oponentes, botConf, _ => true);
            public ListaDeOponentes Oponentes { get; }
            public ICollection<string> Favoritos { get; } = new HashSet<string>();
            public void AlternarFavorito(string id) { if (!Favoritos.Remove(id)) Favoritos.Add(id); }
            public Dictionary<string, (int, int)> historico = new Dictionary<string, (int, int)>();
            public (int vitorias, int derrotas) Historico(string id) => historico.TryGetValue(id, out var h) ? h : (0, 0);
            public IReadOnlyList<DeckGuardado> Decks { get; } = new[]
            {
                new DeckGuardado { Nome = "Aurora: Sentinelas", Cartas = 40 }, new DeckGuardado { Nome = "Corsários Abissais", Cartas = 42 }, new DeckGuardado { Nome = "Autômatos de Latão", Cartas = 40 },
                new DeckGuardado { Nome = "Eclipse e Névoa", Cartas = 45 }, new DeckGuardado { Nome = "Jade Lento", Cartas = 38, Motivo = "38 cartas. O mínimo é 40" }
            };
            public DeckGuardado MeuDeck { get; set; }
            public void UsarDeck(string nome) => MeuDeck = Decks.First(d => d.Nome == nome);
            public void EditarDeck(string nome, bool pelaJanela) { }
            public RegrasDoDuelo Regras { get; set; } = new RegrasDoDuelo();
            public void GuardarRegras() { }
            public IReadOnlyList<string> Listas { get; } = new[] { "TCG", "OCG", "ALL" };
            public string Lista { get; set; } = "TCG";
            public string DataDaLista => "2026.10";
            public GameObject ItemDaListaDeDecks => HomeBuilder.Load<GameObject>("Assets/Prefabs/ItemDeck.prefab");
            public void Previa(DeckGuardado deck, Image caixa, RawImage[] cartas)
            {
                var pecas = HomeBuilder.Load<PecasEditor>(ConfrontoBuilder.Pecas);
                (caixa.sprite, caixa.enabled) = (pecas["confronto/caixa_dourada"], true);
                foreach (var carta in cartas)
                    carta.texture = pecas["verso_carta"].texture;
            }
            public void Retrato(RawImage destino, string arquivo) =>
                destino.texture = AssetDatabase.LoadAssetAtPath<Texture2D>(HomeImporter.OponentesPath + "Resources/Oponentes/" + arquivo);
            public string Traduzir(string frase, params string[] valores)
            {
                foreach (var valor in valores)
                {
                    var i = frase.IndexOf("[?]", StringComparison.Ordinal);
                    if (i >= 0)
                        frase = frase.Remove(i, 3).Insert(i, valor);
                }
                return frase;
            }
        }

        public static void Run()
        {
            ConfrontoBuilder.Build();
            var pacote = Environment.GetEnvironmentVariable("OMNIDECK_CONFRONTO_PACOTE");
            var saida = Environment.GetEnvironmentVariable("OMNIDECK_CONFRONTO_OUT");
            var prefab = HomeBuilder.Load<GameObject>(ConfrontoBuilder.EscolhaPrefab);
            var json = prefab.GetComponent<EscolhaTela>().oponentes.text;
            var bots = File.ReadAllLines(Environment.GetEnvironmentVariable("OMNIDECK_BOTCONF"));

            void Fotografar(string nome, string referencia, Action<EscolhaTela, Exemplo> preparar, int w = 1920, int h = 1080)
            {
                var foto = HomeCapture.Shoot(prefab, w, h, raiz =>
                {
                    var tela = raiz.GetComponent<EscolhaTela>();
                    var exemplo = new Exemplo(json, bots);
                    exemplo.MeuDeck = exemplo.Decks[0];
                    var area = ((RectTransform)raiz.transform).rect.size;
                    tela.palco.localScale = tela.barra.parent.localScale = Vector3.one * Mathf.Min(area.x / 1920f, area.y / 1080f);
                    tela.Abrir(exemplo);
                    preparar(tela, exemplo);
                });
                File.WriteAllBytes(Path.Combine(saida, nome + ".png"), foto.EncodeToPNG());
                if (w == 1920 && referencia != null)
                    HomeCapture.Compare(foto, saida, nome, Path.Combine(pacote, "referencias", referencia + ".png"), Elementos());
                UnityEngine.Object.DestroyImmediate(foto);
            }

            Fotografar("escolha", "01_escolha", (t, e) => { e.historico["level-viii"] = (0, 1); t.Mostrar("level-viii"); });
            Fotografar("filtro", "02_filtro_antimeta", (t, e) => { t.Categoria("A"); t.Mostrar("qliphort"); });
            Fotografar("regras", "03_regras", (t, e) => { t.Categoria("A"); t.Mostrar("qliphort"); t.AbrirRegras(); });
            Fotografar("trocar_deck", "04_trocar_deck", (t, e) => { t.Categoria("A"); t.Mostrar("qliphort"); t.EscolherDeck(); });
            Fotografar("invalido", null, (t, e) => { e.UsarDeck("Jade Lento"); t.Mostrar("qliphort"); });
            Fotografar("surpresa", null, (t, e) => t.Marcar(EscolhaTela.Surpresa));
            // Cena parada "depois" milissegundos de entrar no estado.
            void Cena(string nome, string referencia, EstadoConfronto parar, float depois, bool euVenco = true, int w = 1920, int h = 1080, bool falha = false)
            {
                Fotografar(nome, referencia, (t, e) =>
                {
                    t.Mostrar("level-viii");
                    var c = ConfrontoTela.Criar(t, (frase, valores) => e.Traduzir(frase, valores.Select(v => v.ToString()).ToArray()));
                    c.Jogar += minha => { c.ChegouResultado(minha, euVenco ? (minha + 1) % 3 + 1 : minha % 3 + 1); c.ChegouOrdem(); };
                    c.Ordenar += c.ChegouInicio;
                    c.Abrir(new DadosDoConfronto { Eu = "UltraMaple", MeuDeck = e.Decks[0], Ele = e.Oponentes.De("level-viii"), Regras = new RegrasDoDuelo() }, t.RetratoDoPainel);
                    if (falha)
                        c.Falhar("O oponente não respondeu.");
                    else
                        c.ChegouMao();
                    var passou = 0f;
                    for (var i = 0; i < 4000 && (c.Estado != parar || passou < depois); i++)
                    {
                        passou = c.Estado == parar ? passou + 10f : 0f;
                        c.Avancar(10f);
                        if (c.Estado == EstadoConfronto.EscolhendoQuemComeca && parar != EstadoConfronto.EscolhendoQuemComeca)
                            c.Escolher(0);
                    }
                    if (c.Estado != parar)
                        throw new InvalidOperationException($"{nome}: parou em {c.Estado}");
                }, w, h);
            }
            Cena("confronto", "05_confronto", EstadoConfronto.Confronto, 1450f);
            Cena("moeda_girando", null, EstadoConfronto.Sorteando, 520f);
            Cena("moeda_minha", null, EstadoConfronto.Vencedor, 420f);
            Cena("moeda_dele", null, EstadoConfronto.Vencedor, 420f, false);
            Cena("quem_comeca", "14_quem_comeca", EstadoConfronto.EscolhendoQuemComeca, 500f);
            Cena("sem_resposta", null, EstadoConfronto.SemResposta, 100f, falha: true);
            Cena("anuncio", null, EstadoConfronto.QuemComeca, 500f);
            foreach (var (w, h) in new[] { (1280, 720), (2560, 1440), (3440, 1440) })
            {
                Cena($"confronto_{w}x{h}", null, EstadoConfronto.Confronto, 1450f, w: w, h: h);
            }
            foreach (var (w, h) in new[] { (1280, 720), (2560, 1440), (3440, 1440), (1920, 1200) })
                Fotografar($"escolha_{w}x{h}", null, (t, e) => t.Mostrar("level-viii"), w, h);
        }

        static IEnumerable<(string, RectInt)> Elementos() => new[]
        {
            ("voltar", new RectInt(16, 14, 62, 62)), ("titulo", new RectInt(92, 24, 170, 42)), ("busca", new RectInt(20, 100, 318, 54)), ("filtros", new RectInt(345, 106, 940, 44)),
            ("cartao_2", new RectInt(208, 160, 186, 220)), ("cartao_3", new RectInt(396, 160, 186, 220)), ("retrato", new RectInt(1445, 122, 350, 380)), ("nome", new RectInt(1370, 476, 250, 44)),
            ("linhas", new RectInt(1370, 665, 506, 250)), ("duelar", new RectInt(1370, 940, 506, 92))
        };
    }
}
