using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using OmniDeck.Decks;
using UnityEditor;
using UnityEngine;

namespace OmniDeck.EditorTools
{
    /// <summary>
    /// Compara a abertura de pacotes com as 10 referencias e testa o roteiro inteiro, com o relogio da cena no lugar do tempo real.
    /// Pastas em OMNIDECK_EDITOR_PACOTE (cartas de exemplo), OMNIDECK_ABERTURA_PACOTE (referencias) e OMNIDECK_ABERTURA_OUT.
    /// </summary>
    public static class AberturaCapture
    {
        const float Quadro = 1000f / 60f;

        // As 50 cartas da referencia 09: cada linha e um pacote.
        internal static readonly string[] Linhas =
        {
            "arauto-do-amanhecer sentinela-da-aurora-faisca sentinela-da-aurora-belmira muralha-de-luz dragao-de-engrenagens",
            "mensageiro-de-papel sobrecarga-de-vapor portal-da-alvorada automato-de-latao-relojoeiro porta-selada",
            "neblina-matinal aprendiz-do-eclipse golem-de-basalto corsario-abissal-bras sentinela-da-aurora-tercio",
            "sentinela-da-aurora-belmira vento-de-retorno saque-submerso automato-de-latao-mk-i comandante-solar",
            "neblina-matinal forja-continua automato-de-latao-mk-i aprendiz-do-eclipse sobrecarga-de-vapor",
            "sentinela-da-aurora-cassiana juramento-final forja-continua golem-de-basalto porta-selada",
            "saque-submerso automato-de-latao-relojoeiro mercado-noturno neblina-matinal oraculo-de-jade",
            "rito-do-eclipse patio-das-sentinelas sobrecarga-de-vapor guardia-do-crepusculo oraculo-de-jade",
            "mercado-noturno arauto-do-amanhecer sentinela-suprema-auriel oraculo-de-jade reserva-do-arsenal",
            "raposa-de-neve aprendiz-do-eclipse forja-continua guardia-do-crepusculo cavaleiro-do-zenite"
        };
        static readonly string[] Mostruario = { "sentinela-da-aurora-cassiana", "sentinela-da-aurora-belmira", "sentinela-da-aurora-mirra", "sentinela-da-aurora-dalion", "dama-dos-dois-sois",
            "sentinela-suprema-auriel", "comandante-solar", "fonte-proibida", "dragao-de-engrenagens", "leviata-da-fossa" };

        static AberturaPacoteController ultima;
        static string saida, referencias;
        static readonly StringBuilder registro = new StringBuilder();
        static int certos, erros;

        public static void Run()
        {
            EditorDeckBuilder.Build();
            saida = Environment.GetEnvironmentVariable("OMNIDECK_ABERTURA_OUT");
            referencias = Path.Combine(Environment.GetEnvironmentVariable("OMNIDECK_ABERTURA_PACOTE"), "referencias");
            Directory.CreateDirectory(saida);
            registro.Clear();
            certos = erros = 0;
            var t = Time.realtimeSinceStartup;
            if (Environment.GetEnvironmentVariable("OMNIDECK_ABERTURA_PARTE") != "testes")
                Capturas();
            Debug.Log($"[Home] capturas em {Time.realtimeSinceStartup - t:0} s");
            t = Time.realtimeSinceStartup;
            if (Environment.GetEnvironmentVariable("OMNIDECK_ABERTURA_PARTE") != "capturas")
                Testes();
            Debug.Log($"[Home] abertura: {certos} certos, {erros} falhas, testes em {Time.realtimeSinceStartup - t:0} s");
            File.WriteAllText(Path.Combine(saida, "testes.txt"), registro.ToString());
        }

        // ---------------------------------------------------------------- apoio

        internal static List<PacoteAberto> Pacotes(EditorDeckCapture.Exemplo x, IEnumerable<string> linhas)
        {
            var novas = new HashSet<string> { "dragao-de-engrenagens", "porta-selada", "sobrecarga-de-vapor" };
            var tem = new Dictionary<string, int> { ["arauto-do-amanhecer"] = 4, ["sentinela-da-aurora-faisca"] = 4, ["sentinela-da-aurora-belmira"] = 3, ["muralha-de-luz"] = 2 };
            return linhas.Select(l => new PacoteAberto(l.Split(' ').Select(n =>
                new CartaRevelada(x.porNome[n], x.De(x.porNome[n]).Raridade, novas.Remove(n), tem.TryGetValue(n, out var q) ? q : 1)).ToList())).ToList();
        }

        internal static List<CartaRevelada> Dez(EditorDeckCapture.Exemplo x) => Mostruario.Select(n => new CartaRevelada(x.porNome[n], x.De(x.porNome[n]).Raridade, false, 1)).ToList();

        static AberturaPacoteController Tela(GameObject raiz) => raiz.GetComponent<PacotesTela>().abertura;
        static EditorDeckCapture.Exemplo Exemplo() => new EditorDeckCapture.Exemplo(Environment.GetEnvironmentVariable("OMNIDECK_EDITOR_PACOTE"));

        static void Abrir(AberturaPacoteController tela, EditorDeckCapture.Exemplo x, int quantos, int excedentes = 21) =>
            tela.Abrir(tela.pecas.Economia.pacotes[0], Pacotes(x, Linhas.Take(quantos)), x, x, excedentes, 11450);

        /// <summary>Os pacotes de sempre, com a carta mais comum do ultimo marcada como a procurada.</summary>
        static void AbrirQuerida(AberturaPacoteController tela, EditorDeckCapture.Exemplo x, int quantos)
        {
            var linhas = new List<PacoteAberto>();
            Abrir(tela, x, quantos);
            linhas.AddRange(tela.Abertos);
            var ultimo = linhas[linhas.Count - 1].Cartas.ToList();
            var qual = Enumerable.Range(0, ultimo.Count).OrderBy(i => tela.pecas.Economia.De(ultimo[i].RaridadeId).Ordem).First();
            ultimo[qual] = ultimo[qual] with { Procurada = true, Nova = true };
            linhas[linhas.Count - 1] = new PacoteAberto(ultimo);
            tela.Abrir(tela.pecas.Economia.pacotes[0], linhas, x, x, 0, 0);
        }

        static void Andar(AberturaPacoteController tela, float ms, float quadro = Quadro)
        {
            for (; ms > 0f; ms -= quadro)
                tela.Avancar(Mathf.Min(ms, quadro));
        }

        static bool Ate(AberturaPacoteController tela, Func<bool> chegou, float limiteMs = 60000f, float quadro = Quadro)
        {
            for (; limiteMs > 0f && !chegou(); limiteMs -= quadro)
                tela.Avancar(quadro);
            return chegou();
        }

        // Passa o mouse sobre a linha do rasgo, um ponto por quadro.
        static void Mouse(AberturaPacoteController tela, float de, float ate, float passo = 14f, float y = 118f)
        {
            var sentido = Mathf.Sign(ate - de);
            for (var x = de; (ate - x) * sentido >= 0f; x += passo * sentido)
            {
                tela.Entrada.Passar(new Vector2(x, y));
                tela.Avancar(Quadro);
            }
        }

        // ---------------------------------------------------------------- capturas

        static void Capturas()
        {
            void Tirar(string nome, int quantos, Action<AberturaPacoteController> estado) =>
                UnityEngine.Object.DestroyImmediate(Salvar(nome, 1920, 1080, quantos, (tela, x) => estado(tela)));
            void Tocar(AberturaPacoteController tela) { Ate(tela, () => tela.EsperaToque); tela.Confirmar(); }
            void Chegar(AberturaPacoteController tela, EstadoAbertura etapa, float depois) { Ate(tela, () => tela.Estado == etapa); Andar(tela, depois); }
            Tirar("e01_entrada_girando", 1, tela => Andar(tela, 460f));
            Tirar("e02_esperando_toque", 1, tela => { Ate(tela, () => tela.EsperaToque); Andar(tela, 600f); });
            Tirar("e03_raio", 1, tela => { Tocar(tela); Chegar(tela, EstadoAbertura.PackShaking, 230f); });
            Tirar("e04_promocao", 1, tela => { Tocar(tela); Chegar(tela, EstadoAbertura.PackShaking, 1067f + 917f); });
            Tirar("e05_corte", 1, tela => { Tocar(tela); Chegar(tela, EstadoAbertura.PackOpening, 130f); });
            Tirar("e06_tampa_voando", 1, tela => { Tocar(tela); Chegar(tela, EstadoAbertura.PackOpening, 520f); });
            Tirar("e07_disparo", 1, tela => { Tocar(tela); Chegar(tela, EstadoAbertura.PackBurst, 130f); });
            Tirar("e08_cartas_subindo", 1, tela => { Tocar(tela); Chegar(tela, EstadoAbertura.CardsEmerging, 200f); });
            Tirar("e09_escolha", 1, tela => { Tocar(tela); Chegar(tela, EstadoAbertura.CardReveal, 500f); });
            Tirar("e10_simples_virando", 1, tela => { Rasgar(tela); tela.AbrirTodas(); Chegar(tela, EstadoAbertura.CardFlip, 90f); });
            Tirar("e11_especial_crescendo", 1, tela => { Rasgar(tela); tela.AbrirTodas(); Chegar(tela, EstadoAbertura.CardSpecialEffect, 640f); });
            Tirar("e12_ultima_no_auge", 1, tela => { Rasgar(tela); tela.Escolher(4); Chegar(tela, EstadoAbertura.CardSpecialEffect, 860f); });
            Tirar("e13_dez_girando", 10, tela => Andar(tela, 900f));
            Tirar("e14_dez_saindo", 10, tela => Andar(tela, 1680f));
            Tirar("e15_fim_do_pacote", 10, tela => { Virar(tela); Andar(tela, 700f); });
            // A carta procurada, uma comum de proposito: a cena dela nao depende da raridade.
            void Querida(string nome, int quantos, Action<AberturaPacoteController> estado) => UnityEngine.Object.DestroyImmediate(Salvar(nome, 1920, 1080, 0, (tela, x) => { AbrirQuerida(tela, x, quantos); estado(tela); }));
            Querida("p1_suspense", 1, tela => { Rasgar(tela); tela.AbrirTodas(); Ate(tela, () => tela.Procurando); Andar(tela, 700f); });
            Querida("p2_achou", 1, tela => { Rasgar(tela); tela.AbrirTodas(); Ate(tela, () => tela.Achou); Andar(tela, 700f); });
            Querida("p3_resumo", 1, tela => { Rasgar(tela); tela.AbrirTodas(); Ate(tela, () => tela.Estado == EstadoAbertura.Finished); Andar(tela, 1500f); });
            Querida("p4_dez_achou", 10, tela => { Andar(tela, 900f); tela.Pular(); Ate(tela, () => tela.Achou); Andar(tela, 700f); });
            Querida("p5_dez_resumo", 10, tela => { Andar(tela, 900f); tela.Pular(); Ate(tela, () => tela.Estado == EstadoAbertura.Finished); Andar(tela, 1500f); });
            Tirar("p6_dez_nao_saiu", 10, tela => { tela.NomeProcurada = "Raposa de Neve"; Andar(tela, 900f); tela.Pular(); Ate(tela, () => tela.Estado == EstadoAbertura.Finished); Andar(tela, 1500f); });
            Foto("09_resumo_50_cartas", 10, (tela, x) => { Virar(tela); tela.Pular(); Ate(tela, () => tela.Estado == EstadoAbertura.Finished); Andar(tela, 2500f); }, true);
            Foto("10_brilhos_por_raridade", 0, (tela, x) => { tela.Mostruario(tela.pecas.Economia.pacotes[0], Dez(x), x, x); Andar(tela, 900f); }, true);
            if (Environment.GetEnvironmentVariable("OMNIDECK_EDITOR_TAMANHOS") != "1")
                return;
            foreach (var (w, h) in new[] { (1280, 720), (2560, 1440), (3440, 1440) })
            {
                Salvar($"espera_{w}x{h}", w, h, 10, (tela, x) => { Ate(tela, () => tela.EsperaToque); Andar(tela, 500f); });
                Salvar($"especial_{w}x{h}", w, h, 10, (tela, x) => { Rasgar(tela); tela.Escolher(4); Chegar(tela, EstadoAbertura.CardSpecialEffect, 860f); });
                Salvar($"resumo_{w}x{h}", w, h, 10, (tela, x) => { tela.Pular(); Ate(tela, () => tela.Estado == EstadoAbertura.Finished); Andar(tela, 2500f); });
            }
        }

        /// <summary>Rasga com o mouse e para com as cartas de verso, a espera da escolha.</summary>
        static void Rasgar(AberturaPacoteController tela)
        {
            Ate(tela, () => tela.EsperaToque);
            Mouse(tela, -60f, 500f);
            Ate(tela, () => tela.Estado == EstadoAbertura.CardReveal);
        }

        /// <summary>Rasga, vira tudo e para no fim do pacote.</summary>
        static void Virar(AberturaPacoteController tela)
        {
            Rasgar(tela);
            tela.AbrirTodas();
            Ate(tela, () => tela.Estado >= EstadoAbertura.ResultPresentation);
        }

        static Texture2D Salvar(string nome, int w, int h, int quantos, Action<AberturaPacoteController, EditorDeckCapture.Exemplo> estado, Action<GameObject> depois = null)
        {
            var foto = HomeCapture.Shoot(AssetDatabase.LoadAssetAtPath<GameObject>(EditorDeckBuilder.PacotesPrefab), w, h, raiz =>
            {
                var exemplo = Exemplo();
                var tela = ultima = Tela(raiz);
                if (quantos > 0)
                    Abrir(tela, exemplo, quantos);
                estado(tela, exemplo);
                depois?.Invoke(raiz);
            });
            ultima.Interromper(); // um roteiro parado no meio prenderia o fim da Unity
            File.WriteAllBytes(Path.Combine(saida, nome + ".png"), foto.EncodeToPNG());
            return foto;
        }

        // So mede o desvio de cada peca nas cenas paradas; nas outras, o instante exato da referencia nao e conhecido.
        static void Foto(string nome, int quantos, Action<AberturaPacoteController, EditorDeckCapture.Exemplo> estado, bool medir)
        {
            var elementos = new List<(string, RectInt)>();
            var foto = Salvar(nome, 1920, 1080, quantos, estado, raiz =>
            {
                if (medir)
                    elementos = EditorDeckCapture.Elementos(raiz).Where(e => e.Item2.width < 420 && !e.Item1.StartsWith("desenho") && !e.Item1.StartsWith("contorno") && !e.Item1.StartsWith("pelicula")).ToList();
            });
            HomeCapture.Compare(foto, saida, nome, Path.Combine(referencias, nome + ".png"), elementos);
            UnityEngine.Object.DestroyImmediate(foto);
        }

        // ---------------------------------------------------------------- testes

        static void Ver(string nome, bool ok, string extra = "")
        {
            if (ok) certos++; else erros++;
            registro.AppendLine((ok ? "ok    " : "FALHA ") + nome + (extra == "" ? "" : "  " + extra));
            if (!ok) Debug.Log($"[Home] FALHA {nome} {extra}");
        }

        static void Testes()
        {
            var raiz = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(EditorDeckBuilder.PacotesPrefab));
            var tela = Tela(raiz);
            var x = Exemplo();
            var claroes = new List<float>();

            // Diz o que falta para a cena estar inteira: cartas certas, abertas, no lugar, e nada preso.
            string Conferir(int quantos)
            {
                Andar(tela, 2600f, 33f);
                var certas = Pacotes(x, Linhas.Take(quantos)).SelectMany(p => p.Cartas).Select(c => c.CartaId).ToList();
                var visiveis = tela.Cartas.Where(c => c.Visivel).ToList();
                return (tela.Estado != EstadoAbertura.Finished ? "parou em " + tela.Estado + " " : "")
                    + (visiveis.Select(c => c.Dados.CartaId).SequenceEqual(certas) ? "" : $"cartas erradas ({visiveis.Count}) ")
                    + (visiveis.All(c => c.Aberta && c.Vista && c.FrenteVisivel) ? "" : "carta fechada ") + (tela.ForaDeOrdem == 0 ? "" : tela.ForaDeOrdem + " etapas fora de ordem ") + tela.Sobras();
            }

            // As simples viram juntas e antes; as altas, uma de cada vez, da menor para a maior.
            void Conferir1(AberturaPacoteController cena, EditorDeckCapture.Exemplo exemplo)
            {
                int Grau(CartaAbertura c) => cena.pecas.Economia.De(c.Dados.RaridadeId).Ordem;
                var alta = cena.pecas.Economia.De("super").Ordem;
                var ordem = new List<int>();
                var juntas = 0;
                cena.AbrirTodas();
                Ate(cena, () =>
                {
                    for (var j = 0; j < 5; j++)
                        if (cena.Cartas[j].Aberta && !ordem.Contains(j)) ordem.Add(j);
                    juntas = Mathf.Max(juntas, cena.Cartas.Count(c => c.Aberta && !c.Vista && Grau(c) >= alta));
                    return cena.Estado == EstadoAbertura.Finished;
                });
                var graus = ordem.Select(j => Mathf.Max(alta - 1, Grau(cena.Cartas[j]))).ToList();
                Ver("simples juntas, altas uma a uma", ordem.Count == 5 && juntas <= 1 && graus.SequenceEqual(graus.OrderBy(g => g)), string.Join(" ", graus));
            }

            foreach (var (nome, de, ate) in new[] { ("esquerda para direita", -60f, 520f), ("direita para esquerda", 560f, -20f) })
            {
                Abrir(tela, x, 1);
                Ate(tela, () => tela.EsperaToque);
                Mouse(tela, 180f, 320f);
                var meio = tela.Estado;
                tela.Entrada.Mirar(tela.PacoteAtual);
                var cedo = false;
                for (var i = 0; i < 90 && tela.Estado <= EstadoAbertura.PackShaking; i++)
                {
                    tela.Entrada.Passar(new Vector2(Mathf.Lerp(de, ate, i / 45f), 118f));
                    tela.Avancar(Quadro);
                    cedo |= tela.Estado <= EstadoAbertura.PackShaking && tela.Cartas.Any(c => c.Visivel);
                }
                Ver("rasgo com o mouse, " + nome, tela.Estado == EstadoAbertura.PackOpening, tela.Estado.ToString());
                Ver("comecar pelo meio nao rasga, " + nome, meio == EstadoAbertura.PackIntro, meio.ToString());
                Ver("nenhuma carta antes do fim do rasgo, " + nome, !cedo);
                Ate(tela, () => tela.Estado == EstadoAbertura.CardReveal);
                Ver("5 cartas de verso a espera", tela.Cartas.Count(c => c.Visivel) == 5 && tela.Cartas.All(c => !c.Aberta && !c.FrenteVisivel));
                Andar(tela, 6000f);
                Ver("nenhuma carta vira sozinha", tela.Estado == EstadoAbertura.CardReveal && tela.Cartas.All(c => !c.Aberta), tela.Estado.ToString());
                Conferir1(tela, x);
                var falta = Conferir(1);
                Ver("um pacote ate o fim", falta == "", falta);
            }

            // Um clique em cada etapa: o corte e automatico
            Abrir(tela, x, 1);
            Ate(tela, () => tela.EsperaToque);
            Andar(tela, 4000f);
            Ver("o pacote espera o toque", tela.EsperaToque);
            var etapas = new List<EstadoAbertura>();
            tela.Confirmar();
            Ate(tela, () => { if (etapas.Count == 0 || etapas[etapas.Count - 1] != tela.Estado) etapas.Add(tela.Estado); return tela.Estado == EstadoAbertura.CardReveal; });
            tela.Escolher(tela.Cartas[2].Pos);
            Ate(tela, () => tela.Cartas[2].Vista);
            Ver("clicar vira so a carta clicada", tela.Cartas.Count(c => c.Aberta) == 1 && tela.Cartas[2].Aberta);
            Ate(tela, () => tela.Estado == EstadoAbertura.CardReveal);
            tela.Confirmar();
            Ate(tela, () => { if (etapas[etapas.Count - 1] != tela.Estado) etapas.Add(tela.Estado); return tela.Estado == EstadoAbertura.Finished; });
            Ver("todas as etapas acontecem", Enum.GetValues(typeof(EstadoAbertura)).Cast<EstadoAbertura>().Where(q => q >= EstadoAbertura.PackShaking).All(etapas.Contains), string.Join(" ", etapas));

            // Passada em um unico quadro
            Abrir(tela, x, 1);
            Ate(tela, () => tela.EsperaToque);
            tela.Entrada.Passar(new Vector2(-70f, 118f));
            tela.Entrada.Passar(new Vector2(560f, 118f));
            Ver("passada muito rapida rasga", Ate(tela, () => tela.Estado == EstadoAbertura.PackOpening, 400f));

            // Dez pacotes com o mouse
            var rasgos = 0;
            void Contar(string momento, float _) { if (momento == "rasgo_fim") rasgos++; }
            tela.Tocar += Contar;
            Abrir(tela, x, 10);
            var parou = true;
            for (var i = 0; i < 10; i++)
            {
                Virar(tela);
                Andar(tela, 3000f);
                parou &= tela.Estado == EstadoAbertura.ResultPresentation && tela.Pacote == i;
                tela.Confirmar();
                Andar(tela, 300f);
            }
            Ate(tela, () => tela.Estado == EstadoAbertura.Finished);
            var fimDez = Conferir(10);
            Ver("dez pacotes pedem dez rasgos", rasgos == 10, rasgos.ToString());
            Ver("nunca passa sozinho para o proximo pacote", parou);
            Ver("dez pacotes ate o fim", fimDez == "", fimDez);
            tela.Tocar -= Contar;

            // So teclado ou controle
            foreach (var quantos in new[] { 1, 10 })
            {
                Abrir(tela, x, quantos);
                for (var i = 0; i < 4000 && tela.Estado != EstadoAbertura.Finished; i++)
                {
                    if (i % 12 == 0) tela.Confirmar();
                    tela.Avancar(33f);
                }
                var falta = Conferir(quantos);
                Ver($"{quantos} so com o botao de confirmar", falta == "", falta);
            }
            string pedido = null;
            void Pediu(string acao, int n) => pedido = acao + n;
            tela.Pediu += Pediu;
            tela.Confirmar();
            var concluir = pedido;
            tela.MoverFoco(1);
            tela.Confirmar();
            Ver("resumo: foco em Concluir, seta leva a Abrir mais", concluir == "concluir0" && pedido == "abrir10", concluir + " " + pedido);
            tela.Pediu -= Pediu;

            // Pular em cada momento; na metade das vezes, "Mostrar tudo" logo depois
            foreach (var (quantos, ateMs, passo) in new[] { (1, 9000f, 130f), (10, 19000f, 330f) })
            {
                var estados = new HashSet<EstadoAbertura>();
                var falhas = new List<string>();
                var vezes = 0;
                for (var quando = 0f; quando < ateMs; quando += passo, vezes++)
                {
                    Abrir(tela, x, quantos);
                    for (var t = 0f; t < quando; t += 33f)
                    {
                        // Depois de 700 ms o primeiro pacote e rasgado; no fim de cada um, passa para o proximo.
                        if (t > 700f && (tela.EsperaToque || tela.Estado == EstadoAbertura.CardReveal || tela.Estado == EstadoAbertura.ResultPresentation)) tela.Confirmar();
                        tela.Avancar(33f);
                    }
                    if (tela.Estado == EstadoAbertura.Finished)
                        break;
                    estados.Add(tela.Estado);
                    var antes = tela.Estado;
                    tela.Pular();
                    if (vezes % 2 == 1)
                    {
                        Andar(tela, vezes * 97f % 2400f, 33f);
                        if (tela.Estado != EstadoAbertura.Finished)
                        {
                            estados.Add(tela.Estado);
                            tela.Pular();
                            if (tela.Estado != EstadoAbertura.Finished) falhas.Add($"{quando:0} ms ({antes}): Mostrar tudo nao terminou na hora");
                        }
                    }
                    Ate(tela, () => tela.Estado == EstadoAbertura.Finished, 15000f, 33f);
                    var falta = Conferir(quantos);
                    if (falta != "") falhas.Add($"{quando:0} ms ({antes}): {falta}");
                }
                Ver($"pular {quantos} em {vezes} momentos", falhas.Count == 0, string.Join(" | ", falhas.Take(4)));
                registro.AppendLine("      estados: " + string.Join(" ", estados.OrderBy(e => e)));
            }

            // Pular depois de ver o primeiro pacote: nenhuma carta aparece aberta antes de todas chegarem ao lugar.
            Abrir(tela, x, 10);
            Ate(tela, () => { if (tela.EsperaToque || tela.Estado == EstadoAbertura.CardReveal) tela.Confirmar(); return tela.Estado == EstadoAbertura.ResultPresentation; }, 20000f, 33f);
            tela.Pular();
            int adiantadas = 0, fechadas = 0;
            Ate(tela, () =>
            {
                var naGrade = tela.Cartas.Where(c => c.Visivel).ToList();
                if (tela.Estado == EstadoAbertura.PackOpening || tela.Estado == EstadoAbertura.CardsEmerging)
                {
                    adiantadas += naGrade.Count(c => c.FrenteVisivel);
                    fechadas = Mathf.Max(fechadas, naGrade.Count);
                }
                return tela.Estado == EstadoAbertura.Finished;
            }, 20000f, 33f);
            Ver("pular mostra as 50 fechadas antes de virar", adiantadas == 0 && fechadas == 50, $"{adiantadas} abertas antes da hora, {fechadas} fechadas");

            // Fechar no meio nunca prende, e da para abrir de novo
            var presos = 0;
            for (var quando = 0f; quando < 7000f; quando += 260f)
            {
                Abrir(tela, x, 10);
                for (var t = 0f; t < quando; t += 33f)
                {
                    if (tela.EsperaToque || tela.Estado == EstadoAbertura.CardReveal) tela.Confirmar();
                    if (t > 3500f && t < 3534f) tela.Pular();
                    tela.Avancar(33f);
                }
                tela.Fechar();
                if (tela.gameObject.activeSelf || tela.Estado != EstadoAbertura.Idle || tela.Sobras() != "" || tela.Cartas.Any(c => c.Visivel)) presos++;
            }
            Ver("fechar em 27 momentos nao deixa nada preso", presos == 0, presos.ToString());

            // A carta procurada: em todo caminho a cena acontece, a carta volta ao lugar e nada fica preso.
            foreach (var (nome, quantos, pular) in new[] { ("1 pacote", 1, 0), ("1 pacote pulando", 1, 1), ("10 pacotes pulando", 10, 1), ("10 pacotes, mostrar tudo", 10, 2) })
            {
                AbrirQuerida(tela, x, quantos);
                Andar(tela, 600f);
                for (var i = 0; i < pular; i++) { tela.Pular(); Andar(tela, 100f); }
                bool viu = false, falou = false;
                for (var t = 0f; tela.Estado != EstadoAbertura.Finished && t < 90000f; t += Quadro)
                {
                    if (tela.EsperaToque || tela.Estado == EstadoAbertura.CardReveal) tela.Confirmar();
                    viu |= tela.Procurando;
                    falou |= tela.Achou;
                    tela.Avancar(Quadro);
                }
                Andar(tela, 1200f);
                var falta = Conferir(quantos);
                Ver("carta procurada, " + nome, falta == "" && tela.Evidenciada && tela.ForaDeOrdem == 0 && !tela.Achou && (pular == 2 || viu && falou), falta + $" cena {viu}, texto {falou}, fora de ordem {tela.ForaDeOrdem}");
            }

            Abrir(tela, x, 10);
            Ver("depois da carta procurada, a abertura seguinte comeca limpa", !tela.Sobras().Contains("destaque"), tela.Sobras());

            // Claroes, no pior caso: tudo Grand Master, adiantando sem parar
            var gm = new CartaRevelada(x.porNome["leviata-da-fossa"], "grand_master", false, 1);
            tela.Abrir(tela.pecas.Economia.pacotes[0], new[] { new PacoteAberto(Enumerable.Repeat(gm, 5).ToList()) }, x, x, 0, 0);
            float agora = 0f, ultimo = 0f, forte = 0f;
            for (; tela.Estado != EstadoAbertura.Finished && agora < 60000f; agora += Quadro)
            {
                if ((int)(agora / Quadro) % 3 == 0) tela.Confirmar();
                tela.Avancar(Quadro);
                var a = tela.Brilho.Clareando;
                if (a > 0.003f && ultimo <= 0.003f) claroes.Add(agora);
                (ultimo, forte) = (a, Mathf.Max(forte, a));
            }
            var intervalo = claroes.Zip(claroes.Skip(1), (a, b) => b - a).DefaultIfEmpty(9999f).Min();
            Ver("clarao ate 35% e 500 ms entre dois", forte <= 0.3501f && intervalo >= 500f && claroes.Count > 0, $"{forte:0.00}, {intervalo:0} ms, {claroes.Count} claroes");

            // Movimento reduzido
            tela.Calmo = true;
            Abrir(tela, x, 1);
            Rasgar(tela);
            tela.AbrirTodas();
            var quieta = true;
            Ate(tela, () => { quieta &= tela.Brilho.Clareando < 0.003f && !tela.Brilho.Tremendo; return tela.Estado == EstadoAbertura.Finished; });
            var calma = Conferir(1);
            Ver("movimento reduzido: sem clarao nem tremor, e termina", quieta && calma == "", calma);
            tela.Calmo = false;

            // Mostruario: clicar repete a virada
            tela.Mostruario(tela.pecas.Economia.pacotes[0], Dez(x), x, x);
            Andar(tela, 500f);
            tela.Repetir(new Vector2(1660f, 710f));
            var virouDeNovo = !tela.Cartas[9].Aberta;
            virouDeNovo &= Ate(tela, () => tela.Cartas[9].Vista, 5000f);
            Andar(tela, 4000f);
            Ver("mostruario: clicar em uma carta repete a virada", virouDeNovo && tela.Cartas[9].FrenteVisivel && Vector2.Distance(tela.Cartas[9].Pos, tela.Cartas[9].Casa) < 0.5f && tela.Brilho.Sombra < 0.003f);

            // Compra de verdade no servico local: pular nao cobra de novo nem muda as cartas
            var arquivo = Path.Combine(saida, "colecao_teste.json");
            File.Delete(arquivo);
            var servico = new ServicoColecaoLocal(arquivo, tela.pecas.Economia, x, 1000);
            var pacote = tela.pecas.Economia.pacotes[0];
            var operacao = Guid.NewGuid();
            var pacotes = servico.AbrirAsync(pacote.id, 10, operacao).Result;
            tela.Abrir(pacote, pacotes, x, x, 0, servico.Moedas);
            tela.Pular();
            Ate(tela, () => tela.Estado == EstadoAbertura.Finished);
            var cartas = pacotes.SelectMany(p => p.Cartas).ToList();
            Ver("cena com o servico: 50 cartas, uma cobranca", servico.Moedas == 0 && tela.Cartas.Select(c => c.Dados).SequenceEqual(cartas) && cartas.All(c => servico.Copias(c.CartaId) > 0));
            File.Delete(arquivo);
            tela.Interromper();
            UnityEngine.Object.DestroyImmediate(raiz);
        }
    }
}
