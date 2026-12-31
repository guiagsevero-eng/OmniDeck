using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using OmniDeck.Decks;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace OmniDeck.EditorTools
{
    /// <summary>
    /// Desenha o editor e os pacotes com as cartas de exemplo do pacote e compara com as referencias.
    /// Pacote em OMNIDECK_EDITOR_PACOTE, saida em OMNIDECK_EDITOR_OUT. As cartas de exemplo nao entram no jogo.
    /// </summary>
    public static class EditorDeckCapture
    {
        internal sealed class Exemplo : IBancoCartas, IContextoEditor
        {
            public readonly List<Carta> cartas = new List<Carta>();
            public readonly Dictionary<string, int> porNome = new Dictionary<string, int>();
            public readonly Dictionary<string, int> essencias = new Dictionary<string, int>
                { ["comum"] = 240, ["rara"] = 135, ["super"] = 64, ["ultra"] = 40, ["ultimate"] = 20, ["secreta"] = 10 };
            public readonly Dictionary<int, int> copias = new Dictionary<int, int>(), limites = new Dictionary<int, int>(), noDeck = new Dictionary<int, int>();
            public readonly HashSet<int> iniciadoras = new HashSet<int>(), favoritas = new HashSet<int>();
            readonly Dictionary<int, Texture2D> artes = new Dictionary<int, Texture2D>();
            readonly string pasta;

            static readonly Dictionary<string, Subtipo> Subtipos = new Dictionary<string, Subtipo>
            {
                ["efeito"] = Subtipo.Efeito, ["normal"] = Subtipo.Normal, ["regulador"] = Subtipo.Regulador, ["ritual"] = Subtipo.Ritual, ["fusão"] = Subtipo.Fusao, ["sincro"] = Subtipo.Sincro,
                ["xyz"] = Subtipo.Xyz, ["link"] = Subtipo.Link, ["contínua"] = Subtipo.Continua, ["rápida"] = Subtipo.Rapida, ["campo"] = Subtipo.Campo, ["equipamento"] = Subtipo.Equipamento, ["marcador"] = Subtipo.Marcador
            };

            public Exemplo(string pacote)
            {
                pasta = pacote;
                foreach (var j in JArray.Parse(File.ReadAllText(Path.Combine(pacote, "cartas_exemplo.json"))))
                {
                    string Ler(string campo) => (string)j[campo] ?? string.Empty;
                    var id = cartas.Count + 1;
                    var categoria = Ler("cat") == "monstro" ? Categoria.Monstro : Ler("cat") == "magia" ? Categoria.Magia : Categoria.Armadilha;
                    var sub = Ler("sub");
                    cartas.Add(new Carta
                    {
                        SoEm = id % 9 == 4 ? "TCG" : id % 9 == 7 ? "OCG" : null,
                        Id = id, Raiz = id, Nome = Ler("nome"), Texto = Ler("texto"), Tipo = Ler("tipo"), Raridade = Ler("raridade"), Raridades = new[] { Ler("raridade") }, Categoria = categoria, Subtipos = Subtipos[sub],
                        Arquetipos = Ler("arq") == string.Empty ? Array.Empty<string>() : new[] { Ler("arq") },
                        Nivel = (int?)j["nivel"] ?? 0, Atk = (int?)j["atk"] ?? Carta.SemValor, Def = (int?)j["def"] ?? Carta.SemValor,
                        Atributo = Enum.TryParse<Atributo>(Ler("atr"), true, out var a) ? a : Atributo.Nenhum,
                        Descricao = (categoria == Categoria.Monstro ? Ler("tipo") : categoria.ToString()) + " · " + char.ToUpper(sub[0]) + sub.Substring(1)
                    });
                    porNome[Ler("id")] = id;
                    copias[id] = (int)j["tenho"];
                    noDeck[id] = (int)j["deck"];
                    limites[id] = (int)j["limite"];
                    if ((int)j["inicia"] == 1) iniciadoras.Add(id);
                }
                foreach (var nome in new[] { "reserva-do-arsenal", "feiticeira-do-eclipse", "oraculo-de-jade" })
                    favoritas.Add(porNome[nome]);
            }

            public IReadOnlyList<Carta> Todas => cartas;
            public Carta De(int id) => id > 0 && id <= cartas.Count ? cartas[id - 1] : null;
            public int Copias(int raiz) => copias[raiz];
            public int Copias(int raiz, string raridade) => raridade == "comum" ? copias[raiz] : 0;
            public int Artes(int id) => copias[id];
            public string OndeSai(int id) => null;
            public int Essencias(string raridade) => essencias.TryGetValue(raridade, out var n) ? n : 0;
            public bool Favorita(int raiz) => favoritas.Contains(raiz);
            public void AlternarFavorita(int raiz) { }
            public void Vista(int raiz) { }
            public bool Nova(int raiz) => raiz == porNome["feiticeira-do-eclipse"];
            public IReadOnlyDictionary<int, int> NosDecks => noDeck;
            public DadosConsulta Dados => new DadosConsulta { Copias = copias, Favoritas = favoritas, Limite = r => limites[r] };

            public void Arte(RawImage destino, int id)
            {
                if (!artes.TryGetValue(id, out var textura) || textura == null)
                {
                    textura = new Texture2D(2, 2, TextureFormat.RGB24, true) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
                    textura.LoadImage(File.ReadAllBytes(Path.Combine(pasta, "imagens/cartas_exemplo", porNome.First(p => p.Value == id).Key + ".jpg")));
                    artes[id] = textura;
                }
                destino.texture = textura;
            }

            /// <summary>Duelos inventados, so para as capturas da tela de relatorios.</summary>
            public readonly List<DueloJogado> duelos = new List<DueloJogado>();
            public IReadOnlyList<DueloJogado> Duelos(string deck) => duelos;

            public string Traduzir(string frase, params string[] valores)
            {
                foreach (var valor in valores)
                {
                    var i = frase.IndexOf("[?]", StringComparison.Ordinal);
                    frase = frase.Substring(0, i) + valor + frase.Substring(i + 3);
                }
                return frase;
            }
        }

        static string pacote, saida;

        public static void Run()
        {
            EditorDeckBuilder.Build();
            pacote = Environment.GetEnvironmentVariable("OMNIDECK_EDITOR_PACOTE");
            saida = Environment.GetEnvironmentVariable("OMNIDECK_EDITOR_OUT");
            Directory.CreateDirectory(saida);

            Editor("normal", (tela, _) => { }, true);
            Editor("busca", (tela, x) => { tela.Filtro.Busca = "eclipse"; tela.Pintar(); tela.Ver(x.porNome["feiticeira-do-eclipse"], null); });
            Editor("filtros", (tela, _) =>
            {
                tela.ArquetiposExtras = new[] { "Sentinela da Aurora", "Autômato de Latão", "Corsário Abissal" };
                tela.Filtro.Atributos.Add(Atributo.Luz);
                tela.Filtro.Niveis.Add(4);
                tela.Pintar();
                tela.Filtros();
            });
            Editor("avisos", (tela, _) => tela.Avisos());
            Editor("menu", (tela, _) => tela.Abrir("menu"));
            Editor("lista", (tela, _) => tela.Abrir("lista"));
            Editor("nome", (tela, _) => tela.Abrir("nome"));
            Editor("pergunta", (tela, _) => tela.Perguntar("Salvar o deck?", "O deck Aurora: Sentinelas tem mudanças que não foram salvas.", ("Sim", null), ("Não", null)));
            Editor("rolagem", (tela, _) => { tela.Colunas = 4; tela.Pintar(); tela.Grade.Ir(260f, true); });
            Editor("arraste", (tela, x) => tela.MostrarArraste(x.porNome["feiticeira-do-eclipse"], new Vector2(860f, 420f)));
            Editor("mao", (tela, x) => tela.MostrarMao(new[] { "espelho-partido", "sentinela-da-aurora-cassiana", "sentinela-da-aurora-tercio", "sentinela-da-aurora-tercio", "sentinela-da-aurora-dalion" }
                .Select(n => x.porNome[n]).ToList(), true, () => { }, () => { }));
            Editor("relatorio_vazio", (tela, _) => tela.MostrarRelatorio());
            Editor("relatorio_1_duelo", (tela, x) => { x.duelos.AddRange(Inventar(x, 1)); tela.MostrarRelatorio(); });
            Editor("relatorio", (tela, x) => { x.duelos.AddRange(Inventar(x, 24)); tela.MostrarRelatorio(); }, true);
            Editor("60_cartas", Sessenta);
            Editor("importar_lista", (tela, _) => tela.PedirLista("Meu deck\n3 Dragão Branco de Olhos Azuis\n2x Dark Magician\n\nSide:\n1 Mystical Space Typhoon"));
            Editor("novo", (tela, _) => { tela.Novo = true; tela.Editor.Esvaziar(); tela.Editor.Renomear(string.Empty); });

            Pacote("loja", (tela, x) => { });
        }

        static void Editor(string nome, Action<EditorTela, Exemplo> estado, bool tamanhos = false)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EditorDeckBuilder.EditorPrefab);
            void Preparar(GameObject raiz)
            {
                var exemplo = new Exemplo(pacote);
                var tela = raiz.GetComponent<EditorTela>();
                var deck = new DeckAtual { Nome = "Aurora: Sentinelas" };
                foreach (var c in exemplo.cartas)
                    for (var i = 0; i < exemplo.noDeck[c.Id]; i++)
                        deck.Da(c.ZonaPropria).Add(c.Id);
                deck.Iniciadoras.UnionWith(exemplo.iniciadoras);
                var listas = tela.pecas.Layout.listas.Select(l => new ListaLimites(l.id, l.nome, l.id == "livre" ? null : exemplo.limites)).ToList();
                var editor = new EditorDeck(deck, exemplo, tela.pecas.Layout.regras, listas[0], exemplo.Traduzir);
                tela.Abrir(editor, new ColecaoConsulta(exemplo.cartas), exemplo, listas, exemplo, 1);
                estado(tela, exemplo);
            }
            Fotografar("editor_" + nome, prefab, Preparar, tamanhos);
        }

        // Sorteio fixo: a mesma imagem em toda captura.
        static IEnumerable<DueloJogado> Inventar(Exemplo x, int quantos)
        {
            var sorte = new System.Random(7);
            var principal = x.cartas.Where(c => !c.DoAdicional).SelectMany(c => Enumerable.Repeat(c.Id, x.noDeck[c.Id])).ToList();
            var adicional = x.cartas.Where(c => c.DoAdicional && x.noDeck[c.Id] > 0).ToList();
            for (var i = 0; i < quantos; i++)
            {
                var duelo = new DueloJogado { deck = "Aurora: Sentinelas", quando = new DateTime(2026, 12, 1).AddDays(i), venceu = sorte.Next(5) < 3 || quantos == 1, comecou = i % 2 == 0, turnos = 3 + sorte.Next(6) };
                duelo.mao.AddRange(principal.OrderBy(_ => sorte.Next()).Take(5));
                for (var t = duelo.PrimeiroTurno; t <= duelo.turnos; t += 2)
                {
                    foreach (var id in duelo.mao.Where(id => x.iniciadoras.Contains(id)).Take(2).Concat(new[] { x.porNome["sentinela-da-aurora-tercio"], x.porNome["sentinela-da-aurora-dalion"], adicional[sorte.Next(2)].Id }))
                        duelo.jogadas.Add(new Jogada { turno = t, carta = id });
                    var campo = adicional.OrderBy(_ => sorte.Next()).Take(1 + sorte.Next(4)).ToList();
                    duelo.campos.Add(new CampoFinal { turno = t, ataque = campo.Sum(c => Math.Max(0, c.Atk)), cartas = campo.Select(c => c.Id).ToList() });
                }
                yield return duelo;
            }
        }

        static void Sessenta(EditorTela tela, Exemplo x)
        {
            foreach (var (nome, tem) in new[] { ("muralha-de-luz", 2), ("sentinelas-gemeas", 2) })
                x.copias[x.porNome[nome]] = tem;
            (x.essencias["rara"], x.essencias["super"], x.essencias["ultra"]) = (105, 34, 20);
            var deck = tela.Editor.Deck;
            foreach (var zona in new[] { deck.Principal, deck.Adicional, deck.Side })
                zona.Clear();
            var fora = new HashSet<string> { "reserva-do-arsenal", "vento-de-retorno", "espelho-partido" };
            foreach (var c in x.cartas.Where(c => !fora.Contains(x.porNome.First(p => p.Value == c.Id).Key)))
                for (var i = 0; i < 2; i++)
                    tela.Editor.Adicionar(c.Id, c.ZonaPropria);
            foreach (var nome in new[] { "corsaria-abissal-nereu", "corsario-abissal-lanterna", "navio-fantasma-mare-alta", "redemoinho-traicoeiro", "raposa-de-neve", "golem-de-basalto", "feiticeira-do-eclipse", "aprendiz-do-eclipse",
                "falcao-do-planalto", "serpente-do-tufao", "mensageiro-de-papel", "rito-do-eclipse", "rainha-do-eclipse", "mercado-noturno", "neblina-matinal" })
                tela.Editor.Adicionar(x.porNome[nome], Zona.Side);
            tela.Ver(x.porNome["serpente-do-tufao"], Zona.Principal);
            Debug.Log($"[Home] 60 cartas: {deck.Principal.Count}/{deck.Adicional.Count}/{deck.Side.Count}");
        }

        static void Pacote(string nome, Action<PacotesTela, Exemplo> estado)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EditorDeckBuilder.PacotesPrefab);
            Fotografar("pacote_" + nome, prefab, raiz =>
            {
                var exemplo = new Exemplo(pacote);
                var tela = raiz.GetComponent<PacotesTela>();
                tela.Mostrar(tela.pecas.Economia.pacotes[0], exemplo, 12450, 10);
                estado(tela, exemplo);
            }, nome == "loja");
        }

        static void Fotografar(string nome, GameObject prefab, Action<GameObject> preparar, bool tamanhos)
        {
            foreach (var (w, h) in tamanhos && Environment.GetEnvironmentVariable("OMNIDECK_EDITOR_TAMANHOS") == "1" ? new[] { (1920, 1080), (1366, 768), (2560, 1440), (3840, 2160), (3440, 1440), (1920, 1200) } : new[] { (1920, 1080) })
            {
                var elementos = new List<(string, RectInt)>();
                var foto = HomeCapture.Shoot(prefab, w, h, raiz =>
                {
                    preparar(raiz);
                    if (w == 1920 && h == 1080)
                        elementos = Elementos(raiz);
                });
                File.WriteAllBytes(Path.Combine(saida, $"{nome}{(w == 1920 && h == 1080 ? string.Empty : $"_{w}x{h}")}.png"), foto.EncodeToPNG());
                if (elementos.Count > 0 && File.Exists(Path.Combine(pacote, "referencias", nome + ".png")))
                    HomeCapture.Compare(foto, saida, nome, Path.Combine(pacote, "referencias", nome + ".png"), elementos);
                UnityEngine.Object.DestroyImmediate(foto);
            }
        }

        // Textos e imagens visiveis, para medir quanto cada um se afasta da referencia.
        internal static List<(string, RectInt)> Elementos(GameObject raiz)
        {
            Canvas.ForceUpdateCanvases();
            var tela = (RectTransform)raiz.transform;
            // Com uma janela ou a abertura na frente, so ela conta: o que esta atras aparece tapado ou escurecido.
            var frente = raiz.GetComponentsInChildren<RectTransform>().FirstOrDefault(t => (t.name == "cena" || t.name == "janelas") && t.childCount > 0);
            var cantos = new Vector3[4];
            var lista = new List<(string, RectInt)>();
            foreach (var g in raiz.GetComponentsInChildren<Graphic>())
            {
                if (g.color.a < 0.05f || !(g is TMPro.TextMeshProUGUI || g is Image i && i.sprite != null && i.type == Image.Type.Simple))
                    continue;
                var rect = g.rectTransform;
                if (frente != null && !rect.IsChildOf(frente) || rect.IsChildOf(tela) && g.name == "halo")
                    continue;
                rect.GetWorldCorners(cantos);
                Vector2 a = tela.InverseTransformPoint(cantos[1]), b = tela.InverseTransformPoint(cantos[3]);
                float x0 = a.x + 960f, y0 = 540f - a.y, x1 = b.x + 960f, y1 = 540f - b.y;
                if (g is TMPro.TextMeshProUGUI t)
                {
                    t.ForceMeshUpdate();
                    var m = t.textBounds;
                    Vector2 c0 = tela.InverseTransformPoint(rect.TransformPoint(m.min)), c1 = tela.InverseTransformPoint(rect.TransformPoint(m.max));
                    (x0, x1, y0, y1) = (c0.x + 960f, c1.x + 960f, 540f - c1.y, 540f - c0.y);
                }
                var r = new RectInt(Mathf.RoundToInt(x0) - 1, Mathf.RoundToInt(y0) - 1, Mathf.RoundToInt(x1 - x0) + 2, Mathf.RoundToInt(y1 - y0) + 2);
                if (r.xMin >= 8 && r.yMin >= 8 && r.xMax <= 1912 && r.yMax <= 1072 && r.width > 6 && r.height > 6 && r.width < 700)
                    lista.Add(($"{(g is TMPro.TextMeshProUGUI tt ? "\"" + (tt.text.Length > 24 ? tt.text.Substring(0, 24) : tt.text) + "\"" : g.name)} @{r.x},{r.y}", r));
            }
            return lista;
        }
    }
}
