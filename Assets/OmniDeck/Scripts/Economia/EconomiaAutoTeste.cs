using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using MDPro3;
using MDPro3.UI;
using MDPro3.YGOSharp;
using MDPro3.YGOSharp.OCGWrapper.Enums;
using MDPro3.Net;
using OmniDeck.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OmniDeck.Economia
{
    /// <summary>
    /// Prova da economia sem mouse. So existe com -testeeconomia &lt;pasta&gt; -parte &lt;logica|inicio|telas|colecao|itens|duelo&gt; e exige -economia:
    /// nunca encosta no progresso de verdade.
    /// </summary>
    public partial class EconomiaAutoTeste : MonoBehaviour
    {
        const string DeckDeTeste = "_TesteEconomia";

        string pasta, parte;
        readonly StringBuilder relatorio = new StringBuilder();
        int erros;

        static string Argumento(string nome)
        {
            var args = Environment.GetCommandLineArgs();
            var i = Array.IndexOf(args, nome);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        public static void IniciarSePedido()
        {
            if (Argumento("-testeeconomia") == null || !Conta.EmTeste)
                return;
            var teste = Program.instance.gameObject.AddComponent<EconomiaAutoTeste>();
            teste.pasta = Argumento("-testeeconomia");
            teste.parte = Argumento("-parte") ?? "logica";
        }

        IEnumerator Start()
        {
            Directory.CreateDirectory(pasta);
            Application.logMessageReceived += Registrar;
            yield return new WaitForSecondsRealtime(2f);
            switch (parte)
            {
                case "logica": Logica(); break;
                case "telas": yield return Telas(); break;
                case "inicio": yield return Inicio(); break;
                case "voltar": yield return BotaoVoltar(); break;
                case "editor": yield return Editor(); break;
                case "exportar": yield return Exportar(); break;
                case "cartas": yield return CartasDesenhadas(); break;
                case "estendidas": yield return Estendidas(); break;
                case "decks": yield return Decks_(); break;
                case "colecao": yield return SoColecao(); break;
                case "itens": yield return Itens(); break;
                case "tela": yield return ModosDeTela(); break;
                case "loja": yield return SoLoja(); break;
                case "duelo": yield return Duelo(); break;
                case "janelas": yield return Duelo(false, true); break;
                case "nitidez": yield return Duelo(true); break;
                case "opcoes": yield return Duelo(false, false, true); break;
                case "corrente": yield return Corrente(); break;
                case "confronto": yield return Confrontos(); break;
                case "robos": yield return Robos(); break;
                case "online": yield return OnlineNaNuvem(); break;
            }
            Verificar("sem erros no console", erros == 0, erros + " erro(s)");
            Linha("FIM");
            Application.Quit();
        }

        #region Logica

        // O pacote de pre-lancamento nao pode trocar por chines o texto de cartas ja traduzidas.
        void Idioma()
        {
            bool Chines(Card c) => c.Name.Any(l => l >= 0x4E00 && l <= 0x9FFF);
            var menu = CardsManager.Get(24094653);
            var rosto = CardsManager.GetRenderCard(24094653);
            Verificar("Polimerização em portugues", menu.Name == "Polimerização" && rosto.Name == "Polimerização" && !menu.isPre, $"{menu.Name}; na carta {rosto.Name}");
            var antigas = CardsManager._cards.Values.Where(c => !c.isPre).ToList();
            Verificar("nenhuma carta lancada em chines", !antigas.Any(Chines), $"{antigas.Count(Chines)} de {antigas.Count}");
            var novas = CardsManager._cards.Values.Concat(CardsManager._cardsForRender.Values).Where(c => c.isPre).ToList();
            var semTraducao = novas.Where(c => Chines(c) || c.Desc.Concat(string.Concat(c.Str)).Any(l => l >= 0x4E00 && l <= 0x9FFF)).ToList();
            Verificar("pre-lancamento em portugues", novas.Count > 0 && semTraducao.Count == 0, $"{semTraducao.Count} de {novas.Count} em chines {string.Join(",", semTraducao.Take(5).Select(c => c.Id))}");
            var arquetipos = StringHelper.setNames.Where(s => s.content.Any(l => l >= 0x3040 && l <= 0x9FFF)).Select(s => s.content).ToList();
            Verificar("arquetipos em portugues, com Pinya", arquetipos.Count == 0 && StringHelper.GetSetName(0x2f5, true) == "Pinya" && !novas.Any(c => c.Name.Contains("Pina") || c.Desc.Contains("Pina")), string.Join(", ", arquetipos.Take(5)));
        }

        void Adversarios()
        {
            int antes = 0, total = 0;
            var ruins = new List<string>();
            foreach (var arquivo in Directory.GetFiles("Data/Windbot/Decks", "*.ydk"))
            {
                var deck = new Deck(arquivo);
                total++;
                if (DeckNaLista.ForaDaLista(deck.Main.Concat(deck.Extra).Concat(deck.Side)).Count > 0)
                    antes++;
                int m = deck.Main.Count, e = deck.Extra.Count;
                DeckNaLista.Ajustar(deck.Main, deck.Extra, deck.Side);
                if (DeckNaLista.ForaDaLista(deck.Main.Concat(deck.Extra).Concat(deck.Side)).Count > 0 || deck.Main.Count < Math.Min(m, 40))
                    ruins.Add($"{Path.GetFileNameWithoutExtension(arquivo)} {m}+{e} > {deck.Main.Count}+{deck.Extra.Count}");
            }
            Verificar("adversarios seguem a lista " + BanlistManager.Banlists[0].Name, total > 0 && ruins.Count == 0, $"{total} decks, {antes} tinham cartas fora dela; {string.Join(" | ", ruins)}");
            Verificar("presentes seguem a lista", Recompensas.Lista.Where(x => x.deck != null).Select(x => Recompensas.Criar(x.deck)).All(x => DeckNaLista.ForaDaLista(x.Main.Concat(x.Extra)).Count == 0), null);
        }

        void Nomes()
        {
            const string arquivo = "../firebase/casos.json";
            if (!File.Exists(arquivo))
                return;
            var casos = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(arquivo));
            var bons = casos["bons"].Select(n => (string)n).Where(n => Perfil.NomeDeJogador.Recusar(n) != null).ToList();
            var maus = casos["maus"].Select(n => (string)n).Where(n => Perfil.NomeDeJogador.Recusar(n) == null).ToList();
            Verificar("nomes bons aceitos", bons.Count == 0, string.Join(" | ", bons));
            Verificar("nomes ruins recusados", maus.Count == 0, string.Join(" | ", maus));
            Verificar("nome de adversario do jogo recusado", Perfil.NomeDeJogador.Recusar("Mago Negro") != null, Perfil.NomeDeJogador.Recusar("Mago Negro"));
            Verificar("nomes parecidos sao o mesmo", new[] { "KAIBA", "K.a.i.b.a", "Káiba", "Ka1ba" }.All(n => Perfil.NomeDeJogador.Chave(n) == Perfil.NomeDeJogador.Chave("Kaiba")), null);
            Verificar("sugestoes validas", Enumerable.Range(0, 200).All(_ => Perfil.NomeDeJogador.Recusar(Perfil.NomeDeJogador.Sugerir()) == null), Perfil.NomeDeJogador.Sugerir());
        }

        void Logica()
        {
            Idioma();
            Nomes();
            Adversarios();
            var d = Conta.Atual;
            Verificar("saldo inicial", d.moedas == Conta.MoedasIniciais, d.moedas.ToString());
            var total = Cosmeticos.Tipos.Sum(t => Cosmeticos.Lista(t).Count);
            Linha($"itens livres no inicio {d.itens.Count} de {total}");
            Verificar("aparencia em uso continua livre", new[] { "DuelFace0", "DuelFrame0", "DuelProtector0", "DuelField0", "DuelGrave0", "DuelStand0", "DuelMate0" }
                .All(c => !int.TryParse(Config.Get(c, "0"), out var id) || Cosmeticos.Possui(id)), null);
            Verificar("conta nova vazia", d.cartas.Count == 0 && d.bilhetes == 0 && Directory.GetFiles(Program.deckPath).Length == 0 && Path.GetFullPath(Program.deckPath).StartsWith(Path.GetFullPath(pasta)), Program.deckPath);
            var padrao = new Deck();
            Verificar("so o basico para duelar", d.itens.Count <= 2 * Cosmeticos.Tipos.Count() && new[] { padrao.Protector, padrao.Case, padrao.Field, padrao.Grave, padrao.Stand, padrao.Mate }.All(Cosmeticos.Possui), d.itens.Count + " itens");
            SeteDias();

            // Compra.
            var caro = Cosmeticos.Compraveis(Items.ItemType.Mat).First(i => !Cosmeticos.Possui(i.id)).id;
            Verificar("compra sem saldo recusada", !Cosmeticos.Comprar(caro) && d.moedas == 0 && !Cosmeticos.Possui(caro), null);
            d.moedas = 1300;
            Verificar("compra desconta o preco", Cosmeticos.Comprar(caro) && d.moedas == 100 && Cosmeticos.Possui(caro), d.moedas.ToString());
            d.moedas = 5000;
            Verificar("compra repetida recusada", !Cosmeticos.Comprar(caro) && d.moedas == 5000, null);

            // Sorteios e decks importados.
            Verificar("aleatorio so usa itens seus", Enumerable.Range(0, 2000).All(_ => Cosmeticos.Possui(Program.items.GetRandomItem(Items.ItemType.Protector).id)
                && Cosmeticos.Possui(Program.items.GetRandomItem(Items.ItemType.Mat).id)), null);
            var alheio = Cosmeticos.Compraveis(Items.ItemType.Protector).First(i => !Cosmeticos.Possui(i.id)).id;
            var deck = new Deck { Protector = alheio, Field = caro };
            Cosmeticos.Ajustar(deck);
            Verificar("deck importado troca so o que nao e seu", deck.Protector == 1070001 && deck.Field == caro, null);

            // Missoes ao longo do tempo. 2027-03-29 e segunda-feira.
            var agora = new DateTime(2027, 3, 29, 10, 0, 0);
            Missoes.Agora = () => agora;
            Missoes.Renovar();
            d.moedas = 0;
            Missoes.Registrar(Evento.Duelo, 1, true);
            var duelos = Missoes.Lista(Ciclo.Diaria)[0];
            Verificar("missao incompleta nao paga", !Missoes.Resgatar(duelos) && d.moedas == 0, null);
            Missoes.Registrar(Evento.Duelo, 1, true);
            Verificar("missao completa paga uma vez", Missoes.Resgatar(duelos) && !Missoes.Resgatar(duelos) && d.moedas == duelos.moedas && d.passePontos == duelos.pontos, $"{d.moedas} moedas, {d.passePontos} pontos");
            var semana = Missoes.Lista(Ciclo.Semanal).First(m => m.evento == Evento.Duelo);
            Verificar("mesmo evento soma na semana e no mes", semana.Progresso == 2 && Missoes.Lista(Ciclo.Mensal).First(m => m.evento == Evento.Duelo).Progresso == 2, null);
            foreach (Evento evento in Enum.GetValues(typeof(Evento)))
                if (evento != Evento.Booster && evento != Evento.Duelo)
                    Missoes.Registrar(evento, 8000, true);
            var devido = Missoes.Lista(Ciclo.Diaria).Where(m => m.Pronta).Sum(m => m.moedas);
            var antes = d.moedas;
            agora = agora.AddDays(1);
            Missoes.Renovar();
            Verificar("virada do dia paga o que ficou pronto e zera", devido == 150 && d.moedas == antes + devido && Missoes.Lista(Ciclo.Diaria).All(m => m.Progresso == 0 && !m.Resgatada), $"+{d.moedas - antes}");
            Verificar("semana continua no meio dela", semana.Progresso == 2, null);
            var conjuntos = Enumerable.Range(0, 14).Select(n => { agora = new DateTime(2027, 5, 3).AddDays(n); Missoes.Renovar(); return string.Join(",", Missoes.Lista(Ciclo.Diaria).Select(m => m.id)); }).Distinct().Count();
            Verificar("diarias variam de um dia para o outro", conjuntos > 4, conjuntos + " conjuntos em 14 dias");
            agora = new DateTime(2027, 5, 9, 23, 59, 0);
            Missoes.Renovar();
            Missoes.Registrar(Evento.Duelo, 3, true);
            Verificar("domingo ainda e a mesma semana", semana.Progresso == 3 && Missoes.Virada(Ciclo.Semanal) == new DateTime(2027, 5, 10), Missoes.Virada(Ciclo.Semanal).ToString("yyyy-MM-dd"));
            agora = agora.AddMinutes(2);
            Missoes.Renovar();
            Verificar("segunda-feira zera a semana", semana.Progresso == 0, null);

            // Passe.
            d.passePontos = Passe.PontosPorEtapa * 5;
            Verificar("etapa nao alcancada recusada", !Passe.Resgatar(6), null);
            d.moedas = 0;
            Verificar("etapa de moedas", Passe.Resgatar(1) && !Passe.Resgatar(1) && d.moedas == 100, d.moedas.ToString());
            var bilhetes = d.bilhetes;
            Verificar("etapa de booster", Passe.Resgatar(3) && d.bilhetes == bilhetes + 1, null);
            var item = Passe.PremioDa(5).valor;
            d.itens.Remove(item);
            Verificar("etapa de item", Passe.Resgatar(5) && Cosmeticos.Possui(item), Cosmeticos.Nome(item));
            d.moedas = 0;
            Conta.Entregar(new Premio(Premio.Tipo.Item, item), "teste");
            Verificar("item repetido vira moedas", d.moedas == Cosmeticos.Preco(item), d.moedas.ToString());
            d.moedas = 0;
            agora = new DateTime(2027, 6, 1, 0, 1, 0);
            Missoes.Renovar();
            Verificar("dia 1 troca o passe e entrega o pendente", d.passeMes == "2027-06" && d.passePontos == 0 && d.passeResgatadas.Count == 0 && d.moedas == 200, d.moedas.ToString());

            // Boosters.
            var lista = Boosters.Todos;
            var alcance = new HashSet<int>(lista.SelectMany(b => b.cartas).Select(c => Colecao.Raiz(c.id)));
            var semOrigem = CardsManager._cards.Values.Where(c => !c.HasType(CardType.Token) && !alcance.Contains(Colecao.Raiz(c.Id))).ToList();
            Verificar("todo card do jogo sai em algum booster", semOrigem.Count == 0, $"{alcance.Count} cards; faltam {semOrigem.Count}");
            var nomes = new[] { "Zumbi", "águia", "Deck 10", "Deck 2", "10 Mil", "9 Vidas", "#1 Deck", "@Fogo", "Bruxo" };
            var prontos = new HashSet<string> { "Zumbi", "9 Vidas", "@Fogo", "águia" };
            var emOrdem = Decks.OrdemDosDecks.Ordenar(nomes, n => n, prontos.Contains).ToList();
            Verificar("decks: prontos primeiro; especial, numero e letra", emOrdem.SequenceEqual(new[] { "@Fogo", "9 Vidas", "águia", "Zumbi", "#1 Deck", "10 Mil", "Bruxo", "Deck 2", "Deck 10" }), string.Join(" | ", emOrdem));
            var artes = CardsManager._cards.Values.Where(c => !c.HasType(CardType.Token) && Colecao.Raiz(c.Id) != c.Id).Select(c => c.Id).ToList();
            var perdidas = artes.Where(id => Colecao.Onde(id).Count == 0 || Colecao.Onde(id).Any(b => b.cartas.All(c => c.id != id))).ToList();
            Verificar("toda arte alternativa tem o booster dela", artes.Count > 1000 && perdidas.Count == 0, $"{artes.Count} artes; faltam {perdidas.Count}; no maximo {lista.Max(b => b.cartas.Count(c => Colecao.Raiz(c.id) != c.id))} em um booster");
            const int Coelho = 59438930, CoelhoDois = 59438931;
            Conta.Atual.cartas[Coelho] = 1;
            Colecao.Esquecer();
            Verificar("ganhar a carta nao da a outra arte", Colecao.TenhoArte(Coelho) == 1 && Colecao.TenhoArte(CoelhoDois) == 0 && Colecao.Onde(CoelhoDois).Count > 0, Colecao.Onde(CoelhoDois)[0].nome);
            Conta.Atual.cartas.Remove(Coelho);
            Colecao.Esquecer();
            var antiga = new Conta.Dados();
            (antiga.cartas[Coelho], antiga.cartas[CoelhoDois]) = (1, 2);
            antiga.raridades[Coelho] = new Dictionary<string, int> { ["super"] = 1, ["prismatica"] = 1 };
            Verificar("conta antiga separa a raridade de cada arte", Oficina.SepararArtes(antiga) && antiga.raridades[Coelho].Values.Sum() == 1 && antiga.raridades[CoelhoDois].Values.Sum() == 1 && !Oficina.SepararArtes(antiga), null);
            Verificar("todo booster enche um pacote", lista.All(b => Boosters.Ultimas.All(u => Boosters.Vagas(u.faixa).GroupBy(b.Fonte).All(g => b.Quantas(g.Key) >= g.Count()))), null);
            Verificar("ids unicos e filtro por regiao", lista.Select(b => b.id).Distinct().Count() == lista.Count && lista.All(b => b.regiao == "TCG" || b.regiao == "OCG"), string.Join(" ", lista.GroupBy(b => b.regiao).Select(g => g.Key + " " + g.Count())));
            Verificar("busca acha pelo nome e pelo codigo", new FiltroBoosters { texto = "blue-eyes" }.Aplicar(null).Any() && new FiltroBoosters { texto = lista[5].codigo.ToLower() }.Aplicar(null).Contains(lista[5]) && new FiltroBoosters { texto = "zzqx" }.Aplicar(null).Count == 0, null);
            var semCapa = lista.Where(b => Boosters.Capa(b) == null).Select(b => b.id).ToList();
            Verificar("todo booster tem capa", semCapa.Count == 0, string.Join(" ", semCapa.Take(5)));
            Verificar("boosters reais", lista.Count >= 600 && lista.All(b => b.cartas.Count >= 20), $"{lista.Count}, do {lista.Last().nome} ao {lista[0].nome}");
            Verificar("todas as cartas existem no jogo", lista.SelectMany(b => b.cartas).All(c => CardsManager.GetCardRaw(c.id) != null), null);
            d.moedas = 99;
            Verificar("booster sem saldo recusado", !Boosters.Comprar(lista[0], 1, out _) && d.moedas == 99, null);
            var ultimas = new int[4];
            var certos = true;
            for (var n = 0; n < 300; n++)
            {
                d.moedas = 900;
                d.cartas.Clear();
                d.raridades.Clear();
                d.essencias.Clear();
                var este = lista[n * 7 % lista.Count];
                var completo = Enumerable.Range(0, 4).All(r => este.Quantas((Raridade)r) > 0);
                certos &= Boosters.Comprar(este, 10, out var cartas) && cartas.Count == 90 && d.moedas == 0
                    && d.essencias.Values.Sum() == cartas.Count(c => c.virouEssencia != null) * Boosters.EssenciasPorRepetida && cartas.Count == d.cartas.Values.Sum() + cartas.Count(c => c.virouEssencia != null)
                    && d.cartas.Values.All(v => v <= Boosters.MaximoDeCopias) && cartas.Count(c => c.nova) == d.cartas.Count;
                for (var p = 0; p < 10; p++)
                {
                    var pacote = cartas.Skip(p * 9).Take(9).ToList();
                    certos &= pacote.Take(7).All(c => c.raridade == este.Fonte(Raridade.N)) && pacote[7].raridade == este.Fonte(Raridade.R) && pacote.Select(c => c.id).Distinct().Count() == 9;
                    if (completo)
                        ultimas[(int)pacote[8].raridade]++;
                }
            }
            Verificar("300 compras de 10 boosters corretas", certos, null);
            // A quarta copia vira essencia, sempre pela menor raridade, e nunca Omnis.
            d.cartas.Clear();
            d.raridades.Clear();
            d.essencias.Clear();
            (d.moedas, d.cartas[Coelho]) = (0, 3);
            d.raridades[Coelho] = new Dictionary<string, int> { ["ultra"] = 2 };
            var sobrou = Oficina.TrocarMenor(Coelho, "super");
            Verificar("quarta copia melhor: sobra a comum", sobrou == "comum" && d.cartas[Coelho] == 3 && Oficina.Copias(Coelho, "super") == 1 && Oficina.Copias(Coelho, "ultra") == 2, sobrou);
            sobrou = Oficina.TrocarMenor(Coelho, "rara");
            Verificar("quarta copia pior: sobra ela mesma", sobrou == "rara" && Oficina.Copias(Coelho, "super") == 1 && Oficina.Copias(Coelho, "rara") == 0, sobrou);
            Colecao.Entregar(Coelho, 2);
            Verificar("presente acima de 3 vira essencia comum", d.cartas[Coelho] == 3 && Oficina.Essencias("comum") == 20 && d.moedas == 0, Oficina.Essencias("comum").ToString());
            d.cartas.Clear();
            d.raridades.Clear();
            d.essencias.Clear();
            var abertos = ultimas.Sum() / 100f;
            Verificar("chances conferem nos boosters completos", abertos > 5f && ultimas[1] == 0 && Mathf.Abs(ultimas[2] / abertos - Boosters.ChanceSR) < 6f && Mathf.Abs(ultimas[3] / abertos - Boosters.ChanceUR) < 6f,
                $"{ultimas.Sum()} boosters: R {ultimas[1] / abertos:0.0}% SR {ultimas[2] / abertos:0.0}% UR {ultimas[3] / abertos:0.0}%");
            // Garantia: Ultra ou melhor em ate 10 boosters do mesmo pacote, e a ultima carta nunca abaixo de Super.
            var maiorSeca = 0;
            var ultimaBaixa = 0;
            foreach (var este in lista.Where(b => Boosters.TemUltra(b) && b.Quantas(Raridade.SR) > 0).Take(12))
            {
                var seca = 0;
                d.semUltra.Clear();
                for (var n = 0; n < 60; n++)
                {
                    d.moedas = 900;
                    d.cartas.Clear();
                    Boosters.Comprar(este, 10, out var cartas);
                    for (var p = 0; p < 10; p++)
                    {
                        seca = cartas.Skip(p * 9).Take(9).Any(c => Decks.RaridadeReal.UltraOuMelhor(c.impressa)) ? 0 : seca + 1;
                        maiorSeca = Math.Max(maiorSeca, seca);
                        ultimaBaixa += cartas[p * 9 + 8].raridade < Raridade.SR ? 1 : 0;
                    }
                }
                certos &= Boosters.SemUltra(este) == seca;
            }
            Verificar("nunca 10 boosters seguidos sem Ultra ou melhor", maiorSeca == Boosters.Garantia - 1 && certos, "maior sequencia sem Ultra: " + maiorSeca + " em 7200 boosters");
            Verificar("a ultima carta e sempre Super ou melhor", ultimaBaixa == 0, ultimaBaixa.ToString());
            d.moedas = 0;
            d.extrato.Clear();
            Conta.Creditar(500, "ganho");
            Verificar("extrato guarda ganho e gasto com o saldo", Conta.Gastar(120, "gasto") && !Conta.Gastar(9999, "recusado") && d.extrato.Count == 2 && d.extrato.Sum(l => l.valor) == d.moedas && d.extrato[1].valor == -120 && d.extrato[1].saldo == 380 && d.extrato[0].id != d.extrato[1].id, d.extrato.Count + " lancamentos");
            for (var n = 0; n < 400; n++)
                Conta.Creditar(1, "teste");
            Verificar("extrato guarda os ultimos " + Conta.MaximoDeLancamentos, d.extrato.Count == Conta.MaximoDeLancamentos && d.extrato[^1].saldo == d.moedas, d.extrato.Count.ToString());
            Verificar("missao de abrir boosters", Missoes.Lista(Ciclo.Mensal).First(m => m.evento == Evento.Booster).Pronta, null);

            // Gravacao.
            d.moedas = 4321;
            Conta.Alterar();
            Conta.Carregar();
            var regiaoAntes = DeckNaLista.Regiao;
            int[] potes = { 55144522, 55144522, 55144522 }; // Pote da Ganancia: proibido nas duas listas
            DeckNaLista.Regiao = "TCG";
            var proibidas = DeckNaLista.ForaDaLista(potes).Count;
            DeckNaLista.Regiao = DeckNaLista.Todas;
            Verificar("ALL libera tudo, ate 3 copias", proibidas == 1 && DeckNaLista.ForaDaLista(potes).Count == 0 && DeckNaLista.ForaDaLista(potes.Append(55144522)).Count == 1 && DeckNaLista.Regiao == "ALL", null);
            DeckNaLista.Regiao = regiaoAntes;
            Verificar("grava e le de volta", Conta.Atual != d && Conta.Atual.moedas == 4321 && Conta.Atual.itens.SetEquals(d.itens) && Conta.Atual.cartas.Count == d.cartas.Count, null);
            Conta.Alterar();
            File.WriteAllText(Conta.Caminho, "{ estragado");
            Conta.Carregar();
            Verificar("arquivo estragado volta pela copia", Conta.Atual.moedas == 4321, Conta.Atual.moedas.ToString());
            File.WriteAllText(Conta.Caminho, "{ estragado");
            File.WriteAllText(Conta.Caminho + ".bak", "{ estragado");
            Conta.Carregar();
            Verificar("sem copia boa comeca de novo e guarda o estragado", Conta.Atual.moedas == Conta.MoedasIniciais && Directory.GetFiles(Path.GetDirectoryName(Conta.Caminho), "*.ilegivel").Length == 1, null);

            foreach (var versao in new[] { 3, 4 })
            {
                File.WriteAllText(Conta.Caminho, "{\"versao\":" + versao + ",\"moedas\":40,\"loginDias\":2}");
                Conta.Carregar();
                Conta.Carregar();
                Verificar("quem recebeu o valor antigo ganha a diferenca, uma vez, versao " + versao, Conta.Atual.moedas == 40 + Recompensas.BoasVindas - (versao == 3 ? 13500 : 54000), Conta.Atual.moedas.ToString());
            }

            // Conta de antes das boas-vindas: ganha uma vez se ja tinha o deck, e nada se ainda vai receber.
            foreach (var dias in new[] { 1, 0 })
            {
                File.WriteAllText(Conta.Caminho, "{\"versao\":2,\"moedas\":40,\"loginDias\":" + dias + "}");
                Conta.Carregar();
                Conta.Carregar();
                Verificar("boas-vindas para conta antiga, dia " + dias, Conta.Atual.moedas == 40 + dias * Recompensas.BoasVindas, Conta.Atual.moedas.ToString());
            }

            Verificar("jogo parado nao conta missao", !Contou(() => RegistroDuelo.Registrar(Evento.Dano, true, 500)), null);
        }

        // Um presente por dia, sem perder a sequencia, sem repetir e sem ganhar voltando o relogio.
        void SeteDias()
        {
            var d = Conta.Atual;
            var hoje = new DateTime(2027, 3, 1, 12, 0, 0);
            Missoes.Agora = () => hoje;
            var bilhetes = d.bilhetes;
            Verificar("dia 1 pronto", Recompensas.Pronta, null);
            Verificar("dia 1 entrega o Destiny HERO", Recompensas.Receber(out var dia, out _) && dia.deck.nome == "Destiny HERO" && d.cartas.Values.Sum() == 50 && d.moedas == Recompensas.BoasVindas, d.moedas + " moedas, " + d.cartas.Values.Sum() + " cards");
            var arquivo = Program.deckPath + "Destiny HERO" + Program.ydkExpansion;
            var deck = File.Exists(arquivo) ? new Deck(arquivo) : new Deck();
            Verificar("deck montado e pronto para duelar", deck.Main.Count == 40 && deck.Extra.Count == 10 && Colecao.Faltam(deck).Count == 0 && Config.Get("DeckInUse", "") == "Destiny HERO", $"{deck.Main.Count}+{deck.Extra.Count}, {Config.Get("DeckInUse", "")}");
            Verificar("so um presente por dia", !Recompensas.Receber(out _, out _), null);
            hoje = hoje.AddDays(-5);
            Verificar("voltar o relogio nao da outro", !Recompensas.Receber(out _, out _), null);
            hoje = new DateTime(2027, 3, 9);
            Verificar("faltar dias nao perde a sequencia", Recompensas.Receber(out dia, out _) && d.loginDias == 2 && d.moedas == Recompensas.BoasVindas + 5000 && d.bilhetes == bilhetes + 5, d.moedas.ToString());
            hoje = hoje.AddDays(1);
            Verificar("dia 3 da um protetor novo", Recompensas.Receber(out _, out var protetor) && Cosmeticos.TipoDe(protetor.item) == Items.ItemType.Protector && Cosmeticos.Possui(protetor.item) && d.moedas == Recompensas.BoasVindas + 10000, Cosmeticos.Nome(protetor.item));
            hoje = hoje.AddDays(1);
            Verificar("dia 4 da um campo novo", Recompensas.Receber(out _, out var campo) && Cosmeticos.TipoDe(campo.item) == Items.ItemType.Mat && Cosmeticos.Possui(campo.item) && d.bilhetes == bilhetes + 10, Cosmeticos.Nome(campo.item));
            hoje = hoje.AddDays(1);
            Verificar("dia 5 da um personagem novo", Recompensas.Receber(out _, out var quem) && Perfil.Personagens.De(quem.personagem) != null && d.personagens.Contains(quem.personagem) && d.moedas == Recompensas.BoasVindas + 17500, quem.personagem);
            hoje = hoje.AddDays(1);
            var essencias = d.essencias.Values.Sum();
            Verificar("dia 6 da essencias", Recompensas.Receber(out _, out _) && d.essencias.Values.Sum() == essencias + 450 && d.bilhetes == bilhetes + 20 && d.loginDias == 6, d.essencias.Values.Sum().ToString());
            hoje = hoje.AddDays(1);
            Verificar("dia 7 entrega o Olhos Azuis", Recompensas.Receber(out dia, out _) && Colecao.Tenho(89631139) == 3 && Colecao.Tenho(89631140) == 3 && d.bilhetes == bilhetes + 30, null);
            var azul = Recompensas.Criar(dia.deck);
            Verificar("Olhos Azuis completo", azul.Main.Count == 40 && azul.Extra.Count == 15 && Colecao.Faltam(azul).Count == 0, $"{azul.Main.Count}+{azul.Extra.Count}");
            var lista = BanlistManager.Banlists[0];
            Verificar("os dois decks seguem a lista " + lista.Name, new[] { deck, azul }.All(k => k.Main.Concat(k.Extra).GroupBy(c => c).All(g => g.Count() <= lista.GetQuantity(g.Key))),
                string.Join(",", deck.Main.Concat(azul.Main).Concat(deck.Extra).Concat(azul.Extra).Distinct().Where(c => lista.GetQuantity(c) < 3).Select(c => CardsManager.Get(c).Name + " " + lista.GetQuantity(c))));
            hoje = hoje.AddDays(30);
            Verificar("acaba depois do dia 7", Recompensas.Completo && !Recompensas.Pronta && !Recompensas.Receber(out _, out _), null);
            azul.Main.Add(55144522);
            Verificar("card que falta impede o duelo", Colecao.Faltam(azul).Count == 1, null);
            d.moedas = 0;
            d.cartas.Clear();
            foreach (var arq in Directory.GetFiles(Program.deckPath)) File.Delete(arq);
        }

        static bool Contou(Action acao)
        {
            var antes = Missoes.Lista(Ciclo.Semanal).Sum(m => m.Progresso);
            acao();
            return Missoes.Lista(Ciclo.Semanal).Sum(m => m.Progresso) != antes;
        }

        #endregion

        #region Telas

        IEnumerator Telas()
        {
            var home = Program.instance.menu.Home;
            Conta.Atual.moedas = 12345;
            Conta.Atual.passePontos = 1600;
            Missoes.Registrar(Evento.Duelo, 2, true);
            Missoes.Registrar(Evento.Vitoria, 5, true);
            Missoes.Registrar(Evento.Dano, 5200, true);
            home.Mostrar();
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Foto("home");

            // Missoes e passe.
            var missoes = Program.instance.missoes;
            yield return Abrir(home, "abrir_missoes", missoes);
            yield return Conferir(missoes, "missoes_diarias");
            var pronta = missoes.Botoes.First(b => b.name == "Resgatar_d_duelo");
            yield return Clicar(pronta);
            Verificar("resgatar pela tela", Conta.Atual.moedas == 12395 && missoes.Botoes.All(b => b.name != "Resgatar_d_duelo"), Conta.Atual.moedas.ToString());
            yield return Aba(missoes, 1, "missoes_semanais");
            yield return Aba(missoes, 2, "missoes_mensais");
            yield return Aba(missoes, 3, "passe");
            yield return Clicar(missoes.Botoes.First(b => b.name == "ResgatarTudo"));
            Verificar("resgatar tudo do passe", Passe.Prontas() == 0 && Conta.Atual.bilhetes == 2, $"{Conta.Atual.bilhetes} bilhetes");
            yield return Imagens(missoes);
            yield return Foto("passe_resgatado");
            yield return Voltar();
            yield return Abrir(home, "abrir_presentes", missoes);
            Verificar("presente abre o que esta pronto", missoes.Aba == TelaMissoes.AbaLogin, null);
            yield return Voltar();

            // Loja.
            var loja = Program.instance.loja;
            yield return Abrir(home, "abrir_loja", loja);
            yield return Conferir(loja, "loja_boosters");
            var pagina = loja.Folha;
            yield return Clicar(loja.Botoes.First(b => b.name == "Proxima"));
            Verificar("proxima pagina", loja.Folha == pagina + 1, loja.Folha.ToString());
            yield return Clicar(loja.Botoes.First(b => b.name == "Anterior"));
            yield return Clicar(loja.Botoes.First(b => b.name.StartsWith("Booster_")));
            yield return Conferir(loja, "loja_booster_aberto");
            var antes = Conta.Atual.moedas;
            yield return Clicar(loja.Botoes.First(b => b.name == "Abrir1"));
            Verificar("abrir 1 booster", Conta.Atual.moedas == antes - 100 && Conta.Atual.cartas.Values.Sum() == 9, null);
            yield return Encenar(loja, "abertura_1", false);
            yield return Clicar(loja.Botoes.First(b => b.name == "Abrir10"));
            yield return Encenar(loja, "abertura_10", true);
            yield return Clicar(loja.Botoes.First(b => b.name == "Bilhete"));
            Verificar("usar bilhete", Conta.Atual.bilhetes == 1, null);
            yield return Encenar(loja, "abertura_bilhete", true);
            Program.instance.ExitCurrentServant();
            yield return new WaitForSecondsRealtime(0.5f);
            Verificar("camada fecha", !loja.CamadaAberta, null);

            // Sem saldo: diz quanto falta e leva as missoes; a volta cai na loja.
            var guardadas = Conta.Atual.moedas;
            Conta.Atual.moedas = 30;
            yield return Clicar(loja.Botoes.First(b => b.name.StartsWith("Booster_")));
            yield return Clicar(loja.Botoes.First(b => b.name == "Abrir1"));
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Foto("loja_sem_saldo");
            Confirmar();
            yield return new WaitForSecondsRealtime(2f);
            Verificar("sem saldo leva as missoes", missoes.showing && missoes.Aba == 0 && Conta.Atual.moedas == 30, null);
            Program.instance.ExitCurrentServant();
            yield return new WaitForSecondsRealtime(2f);
            Verificar("das missoes volta para a loja", loja.showing && !missoes.showing, null);
            Conta.Atual.moedas = guardadas;
            if (loja.CamadaAberta)
                Program.instance.ExitCurrentServant();
            yield return new WaitForSecondsRealtime(0.5f);
            for (var aba = 1; aba <= 8; aba++)
                yield return Aba(loja, aba, "loja_aba" + aba);
            yield return Aba(loja, 1, "loja_antes_da_compra");
            var oferta = loja.Botoes.First(b => b.name.StartsWith("Item_"));
            var id = int.Parse(oferta.name.Substring(5));
            antes = Conta.Atual.moedas;
            yield return Clicar(oferta);
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Foto("loja_confirmar");
            Verificar("nada comprado antes de confirmar", !Cosmeticos.Possui(id), null);
            Confirmar();
            yield return new WaitForSecondsRealtime(0.8f);
            Verificar("comprar pela tela", Cosmeticos.Possui(id) && Conta.Atual.moedas == antes - 300, Cosmeticos.Nome(id));
            yield return Voltar();

            // Colecao.
            var colecao = Program.instance.colecao;
            yield return Abrir(home, "abrir_colecao", colecao);
            yield return Conferir(colecao, "colecao_boosters");
            yield return Clicar(colecao.Botoes.First(b => b.name.StartsWith("Booster_")));
            yield return Conferir(colecao, "colecao_cartas");
            Program.instance.ExitCurrentServant();
            yield return new WaitForSecondsRealtime(0.5f);
            Verificar("voltar das cartas mostra os boosters", colecao.showing && colecao.Botoes.Any(b => b.name.StartsWith("Booster_")), null);
            yield return Aba(colecao, 1, "colecao_minhas");
            yield return Clicar(colecao.Botoes.First(b => b.name.StartsWith("Carta_")));
            yield return new WaitForSecondsRealtime(1f);
            yield return Foto("colecao_detalhe");
            Program.instance.ui_.cardDetail.Hide();
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Voltar();

            yield return Aparencia(home);
        }

        /// <summary>Abre o deck no editor e espera a lista e as imagens. Devolve quando esta tudo na tela.</summary>
        IEnumerator AbrirEditor(string nome)
        {
            var editor = Program.instance.editorOmni;
            Config.Set("DeckInUse", nome);
            var inicio = Time.realtimeSinceStartup;
            editor.Abrir();
            yield return null;
            while (!editor.Pronta && Time.realtimeSinceStartup < inicio + 60f)
                yield return null;
            var pronta = Time.realtimeSinceStartup - inicio;
            if (nome == "Ordenar")
            {
                // As cartas do deck e da colecao que ainda carregam mostram o verso do jogo, o mesmo do booster e do duelo.
                var verso = editor.Tela.pecas["verso_carta"].texture;
                var esperando = editor.Tela.GetComponentsInChildren<RawImage>(false).Count(i => i.texture == verso);
                Verificar("carregando, aparece o verso padrao", esperando > 10 && editor.Artes.Verso == verso, $"{esperando} cartas, {verso.name}");
            }
            yield return Assentar();
            if (nome == "Ordenar")
            {
                // A foto sai com a tela ja aberta: um salto na colecao traz cartas que ainda nao carregaram.
                editor.Tela.Grade.Ir(60000f, true);
                yield return null;
                yield return Foto("editor_carregando");
                editor.Tela.Grade.Ir(0f, true);
                yield return Assentar();
            }
            Verificar("editor abre " + nome, editor.showing && editor.Pronta && editor.Tela.Editor.Deck.Nome == nome, $"deck em {pronta:0.0} s, imagens em {Time.realtimeSinceStartup - inicio:0.0} s");
        }

        IEnumerator Assentar()
        {
            var editor = Program.instance.editorOmni;
            var limite = Time.realtimeSinceStartup + 30f;
            yield return new WaitForSecondsRealtime(0.3f);
            while (Time.realtimeSinceStartup < limite && (editor.Tela == null || editor.inTransition || editor.Tela.Buscando || editor.Artes.Pendentes > 0))
                yield return null;
            yield return new WaitForSecondsRealtime(0.3f);
        }

        // No centro exato o Unity as vezes diz que o ponto esta fora do retangulo (medido na build 76: a 1 pixel dali ja acerta).
        static Vector2 PontoDeClique(RectTransform rect, Camera camera) =>
            RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center)) + new Vector2(2.3f, 1.4f);

        /// <summary>Todo botao da barra e dos paineis tem de receber o clique.</summary>
        void Alcance(string momento)
        {
            var tela = Program.instance.editorOmni.Tela;
            var perdidos = 0;
            foreach (var botao in tela.GetComponentsInChildren<Decks.BotaoEditor>(false).Where(b => b.Carta == null))
            {
                var rect = (RectTransform)botao.transform;
                var imagem = botao.GetComponent<Image>();
                var camera = imagem.canvas.rootCanvas.worldCamera;
                var ponteiro = Ponteiro();
                ponteiro.position = PontoDeClique(rect, camera);
                var alvos = new List<RaycastResult>();
                EventSystem.current.RaycastAll(ponteiro, alvos);
                if (alvos.Any(a => a.gameObject == botao.gameObject))
                    continue;
                if (botao.GetComponentInParent<Decks.RolagemEditor>() != null)
                    continue; // fora da parte visivel da lista
                perdidos++;
                var lista = GraphicRegistry.GetRaycastableGraphicsForCanvas(imagem.canvas);
                var todos = GraphicRegistry.GetGraphicsForCanvas(imagem.canvas);
                Linha($"      {botao.name}: alvo {imagem.raycastTarget}, ligada {imagem.isActiveAndEnabled}, no registro {Enumerable.Range(0, lista.Count).Any(i => lista[i] == imagem)} de {lista.Count}, "
                    + $"desenhada {Enumerable.Range(0, todos.Count).Any(i => todos[i] == imagem)} de {todos.Count}, cortada {imagem.canvasRenderer.cull}, profundidade {imagem.depth}, "
                    + $"area {rect.rect}, medida {rect.sizeDelta.ToString("R")}, posicao {rect.anchoredPosition.ToString("R")} {rect.localPosition.ToString("R")}, giro {rect.localEulerAngles}, escala {rect.lossyScale.ToString("R")}, folga {imagem.raycastPadding}, "
                    + $"no ponto {(RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, ponteiro.position, camera, out var local) ? local.ToString("R") : "nao acha")}, vizinhos {string.Join(" ", new[] { -20f, -5f, -1f, 1f, 5f, 20f }.Select(d => RectTransformUtility.RectangleContainsScreenPoint(rect, ponteiro.position + new Vector2(d, 0f), camera)))}, "
                    + $"dentro {RectTransformUtility.RectangleContainsScreenPoint(rect, ponteiro.position, camera)}, aceita {imagem.Raycast(ponteiro.position, camera)}, por cima {string.Join(" > ", alvos.Take(3).Select(a => a.gameObject.name))}");
            }
            Verificar("todos os botoes recebem clique, " + momento, perdidos == 0, perdidos.ToString());
        }

        // Clique que so vale se chegar no botao: o que estiver por cima recebe no lugar dele.
        IEnumerator Apertar(string nome, bool direito = false)
        {
            // Uma peca redesenhada neste quadro so recebe clique depois de aparecer.
            yield return null;
            yield return null;
            var tela = Program.instance.editorOmni.Tela;
            var botao = tela.GetComponentsInChildren<Decks.BotaoEditor>(false).LastOrDefault(b => b.name == nome);
            yield return Apertar(botao, nome, direito);
        }

        IEnumerator Apertar(Decks.BotaoEditor botao, string nome, bool direito = false)
        {
            if (botao == null)
            {
                Verificar("botao " + nome, false, "nao existe");
                yield break;
            }
            var rect = (RectTransform)botao.transform;
            var camera = botao.GetComponentInParent<Canvas>().rootCanvas.worldCamera;
            var ponteiro = Ponteiro();
            ponteiro.position = PontoDeClique(rect, camera);
            if (direito)
                ponteiro.button = PointerEventData.InputButton.Right;
            var alvos = new List<RaycastResult>();
            EventSystem.current.RaycastAll(ponteiro, alvos);
            var alvo = alvos.Count == 0 ? null : ExecuteEvents.GetEventHandler<IPointerClickHandler>(alvos[0].gameObject);
            if (alvo != botao.gameObject)
            {
                string Caminho(Transform t) => t.parent == null ? t.name : Caminho(t.parent) + "/" + t.name;
                var imagem = botao.GetComponent<Image>();
                Verificar("clique chega em " + nome, false, alvo == null ? "nada" : alvo.name);
                Linha($"      em {ponteiro.position} de {Screen.width}x{Screen.height}, foco {Application.isFocused}, profundidade {imagem.depth}, cortado {imagem.canvasRenderer.cull}, tela {imagem.canvas.name}");
                foreach (var r in alvos.Take(6))
                    Linha($"      {Caminho(r.gameObject.transform)} (ordem {r.sortingOrder}, profundidade {r.depth})");
                yield return new WaitForSecondsRealtime(1f);
                ponteiro.position = PontoDeClique(rect, camera);
                EventSystem.current.RaycastAll(ponteiro, alvos);
                alvo = alvos.Count == 0 ? null : ExecuteEvents.GetEventHandler<IPointerClickHandler>(alvos[0].gameObject);
                Linha($"      um segundo depois: {(alvo == null ? "nada" : alvo.name)}, profundidade {imagem.depth}");
            }
            if (alvo == botao.gameObject)
                ExecuteEvents.Execute(alvo, ponteiro, ExecuteEvents.pointerClickHandler);
            yield return new WaitForSecondsRealtime(0.15f);
        }

        /// <summary>O editor com as cartas de verdade: lista, busca, cliques, arquivos, oficina, relatorio e quadros por segundo.</summary>
        IEnumerator Editor()
        {
            var editor = Program.instance.editorOmni;
            var pasta2 = Program.deckPath;
            string Caminho(string nome) => pasta2 + nome + Program.ydkExpansion;
            var deck = Recompensas.Criar(Recompensas.Lista[0].deck);
            deck.Main.Reverse();
            deck.Save("Ordenar", DateTime.Now, false);
            foreach (var (id, copias) in Recompensas.Lista[0].deck.principal.Concat(Recompensas.Lista[0].deck.extra))
                Colecao.Entregar(id, copias);
            Conta.Alterar();
            Program.instance.menu.OnEditDeck();
            yield return new WaitForSecondsRealtime(2f);
            yield return AbrirEditor("Ordenar");
            var tela = editor.Tela;
            var todos = CardsManager.GetAllCards().Count(c => !c.HasType(CardType.Token));
            Verificar("lista com todos os cards", tela.Achadas.Count > 13000 && tela.Achadas.Select(c => c.Id).Distinct().Count() <= todos, $"{tela.Achadas.Count} na lista, {todos} no banco com artes alternativas");
            Verificar("imagens carregadas", editor.Artes.Pendentes == 0 && editor.Artes.Prontas > 30, editor.Artes.Prontas.ToString());
            yield return Foto("editor_abre");

            Linha($"     desenho de cada carta: media {editor.Artes.Tempos.Average():0.0} ms, pior {editor.Artes.Tempos.Max():0.0} ms");

            // Rolagem calma, de quem esta lendo: as cartas aparecem no caminho.
            var calmos = new List<float>();
            var ate = Time.realtimeSinceStartup + 4f;
            while (Time.realtimeSinceStartup < ate)
            {
                tela.Grade.Ir(tela.Grade.Valor + 300f * Time.unscaledDeltaTime, true);
                yield return null;
                calmos.Add(Time.unscaledDeltaTime * 1000f);
            }
            calmos.Sort();
            Linha($"     rolagem calma: media {1000f / calmos.Average():0} quadros/s, 95% ate {calmos[(int)(calmos.Count * 0.95f)]:0.0} ms, pior {calmos[^1]:0.0} ms");

            // Quadros por segundo com a lista rolando sem parar.
            var quadros = new List<float>();
            ate = Time.realtimeSinceStartup + 4f;
            while (Time.realtimeSinceStartup < ate)
            {
                tela.Grade.Ir(tela.Grade.Valor + 2600f * Time.unscaledDeltaTime, true);
                yield return null;
                quadros.Add(Time.unscaledDeltaTime * 1000f);
            }
            quadros.Sort();
            Verificar("rolagem fluida", quadros[(int)(quadros.Count * 0.95f)] <= 1000f / 58f, $"media {1000f / quadros.Average():0} quadros/s, 95% ate {quadros[(int)(quadros.Count * 0.95f)]:0.0} ms, pior {quadros[^1]:0.0} ms");
            yield return Assentar();
            yield return Foto("editor_meio");
            tela.Grade.Ir(tela.Grade.Maximo, true);
            yield return Assentar();
            Verificar("chega ao ultimo card", tela.NaGrade.Any(c => c.Id == tela.Achadas[^1].Id), null);
            yield return Foto("editor_fim");

            IEnumerator Procurar(string texto)
            {
                tela.CampoBusca.text = texto;
                yield return Assentar();
            }
            yield return Procurar("Destino");
            Verificar("busca volta ao topo", tela.Grade.Valor < 1f && tela.Achadas.Count > 0 && tela.Achadas.Count < 2000, tela.Achadas.Count.ToString());
            yield return Foto("editor_busca");
            yield return Procurar("(");
            Verificar("busca com parentese nao quebra", !tela.Buscando, tela.Achadas.Count.ToString());
            yield return Procurar("nv:8 atk>2900 dragao");
            Verificar("busca com numeros", tela.Achadas.Count > 0 && tela.Achadas.All(c => c.Nivel == 8 && c.Atk > 2900), tela.Achadas.Count.ToString());
            var abaDaBusca = tela.Filtro.Aba;
            (tela.Filtro.Busca, tela.Filtro.Aba, tela.Filtro.SoTenho) = ("9603253", Decks.AbaColecao.Recentes, true);
            tela.Pintar();
            yield return new WaitForSecondsRealtime(1.5f);
            Verificar("codigo da carta acha em qualquer aba e com filtro", tela.Achadas.Count > 1 && tela.Achadas[0].Id == 9603253 && tela.Achadas.All(c => c.Raiz == 9603252), string.Join(",", tela.Achadas.Select(c => c.Id)));
            yield return Foto("editor_busca_codigo");
            (tela.Filtro.Aba, tela.Filtro.SoTenho) = (abaDaBusca, false);
            Verificar("codigo da carta acha o booster na loja", new FiltroBoosters { texto = "9603253" }.Aplicar(null) is var comEla && comEla.Count > 0 && comEla.All(b => b.cartas.Any(c => c.id == 9603253)), comEla.FirstOrDefault()?.nome);
            yield return Procurar("Dragão Branco de Olhos Azuis");
            Verificar("busca pelo nome", tela.Achadas.Any(c => c.Id == 89631139), tela.Achadas.Count.ToString());

            // Cliques nas cartas da colecao e do deck.
            Decks.BotaoEditor NaLista(int id) => tela.NaGrade.FirstOrDefault(c => c.Id == id)?.Botao;
            var antes = tela.Editor.Deck.Principal.Count;
            yield return Apertar(NaLista(89631139), "carta na lista");
            yield return new WaitForSecondsRealtime(0.6f);
            Verificar("um clique so mostra", tela.Editor.Deck.Principal.Count == antes && tela.Selecionada == 89631139, null);
            yield return Apertar(NaLista(89631139), "carta na lista");
            yield return Apertar(NaLista(89631139), "carta na lista");
            Verificar("dois cliques adicionam", tela.Editor.Deck.Principal.Count == antes + 1 && tela.Editor.Contar(89631139) == 1, null);
            yield return Apertar(NaLista(89631139), "carta na lista", true);
            Verificar("botao direito adiciona", tela.Editor.Contar(89631139) == 2, null);
            var segurada = NaLista(89631139).gameObject;
            var direito = Ponteiro();
            (direito.button, direito.position) = (PointerEventData.InputButton.Right, PontoDeClique((RectTransform)segurada.transform, segurada.GetComponentInParent<Canvas>().rootCanvas.worldCamera));
            ExecuteEvents.Execute(segurada, direito, ExecuteEvents.pointerDownHandler);
            yield return new WaitForSecondsRealtime(0.6f);
            ExecuteEvents.Execute(segurada, direito, ExecuteEvents.pointerClickHandler);
            Verificar("segurar o botao direito poe uma copia so", tela.Editor.Contar(89631139) == 3, tela.Editor.Contar(89631139).ToString());
            IEnumerator Segurar(Decks.BotaoEditor botao, PointerEventData.InputButton qual)
            {
                var dedo = Ponteiro();
                (dedo.button, dedo.position) = (qual, direito.position);
                ExecuteEvents.Execute(botao.gameObject, dedo, ExecuteEvents.pointerDownHandler);
                yield return new WaitForSecondsRealtime(0.7f);
                ExecuteEvents.Execute(botao.gameObject, dedo, ExecuteEvents.pointerUpHandler);
                ExecuteEvents.Execute(botao.gameObject, dedo, ExecuteEvents.pointerClickHandler);
            }
            yield return Segurar(NaLista(89631139), PointerEventData.InputButton.Left);
            Verificar("segurar para em 3 copias", tela.Editor.Contar(89631139) == 3, tela.Editor.Contar(89631139).ToString());
            tela.Editor.Desfazer();
            yield return null;
            yield return Segurar(tela.GetComponentsInChildren<Decks.BotaoEditor>(false).First(b => b.Carta?.Zona == Decks.Zona.Principal && b.Carta.Id == 89631139), PointerEventData.InputButton.Left);
            Verificar("segurar com o esquerdo uma carta do deck poe outra", tela.Editor.Contar(89631139) == 3, tela.Editor.Contar(89631139).ToString());
            tela.Editor.Desfazer();
            foreach (var quantas in new[] { 1, 2 })
            {
                var limitada = CardsManager._cards.Values.FirstOrDefault(c => c.Alias == 0 && !c.HasType(CardType.Token) && tela.Editor.Limite(c.Id) == quantas && tela.Editor.Contar(c.Id) == 0);
                if (limitada == null)
                {
                    Verificar("ha carta limitada a " + quantas, false, null);
                    continue;
                }
                yield return Procurar(limitada.Id.ToString());
                for (var vez = 0; vez <= quantas; vez++)
                {
                    yield return Segurar(NaLista(limitada.Id), vez % 2 == 0 ? PointerEventData.InputButton.Left : PointerEventData.InputButton.Right);
                    yield return null;
                }
                var ficaram = tela.Editor.Contar(limitada.Id);
                Verificar("segurar respeita o limite de " + quantas, ficaram == quantas, $"{limitada.Id}: {ficaram}");
                for (var vez = 0; vez < ficaram; vez++)
                    tela.Editor.Desfazer();
            }
            yield return Procurar("Dragão Branco de Olhos Azuis");
            segurada = NaLista(89631139).gameObject;
            ExecuteEvents.Execute(segurada, direito, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(segurada, direito, ExecuteEvents.pointerClickHandler);
            Verificar("toque rapido continua pondo", tela.Editor.Contar(89631139) == 3, tela.Editor.Contar(89631139).ToString());
            tela.Editor.Desfazer();
            // Direito apertado no meio de um arraste com o esquerdo.
            yield return null;
            segurada = NaLista(89631139).gameObject;
            var esquerdo = Ponteiro();
            (esquerdo.button, esquerdo.pressPosition, esquerdo.position) = (PointerEventData.InputButton.Left, direito.position, direito.position + new Vector2(0f, 30f));
            ExecuteEvents.Execute(segurada, esquerdo, ExecuteEvents.initializePotentialDrag);
            ExecuteEvents.Execute(segurada, esquerdo, ExecuteEvents.dragHandler);
            var arrastou = tela.Arrastando;
            ExecuteEvents.Execute(segurada, direito, ExecuteEvents.initializePotentialDrag);
            ExecuteEvents.Execute(segurada, direito, ExecuteEvents.endDragHandler);
            ExecuteEvents.Execute(segurada, esquerdo, ExecuteEvents.endDragHandler);
            Verificar("os dois botoes juntos nao deixam carta presa na tela", arrastou && !tela.Arrastando, $"{arrastou} {tela.Arrastando}");
            yield return Assentar();
            yield return Foto("editor_adicionou");
            // Um tamanho so nas tres partes, com o deck pequeno ou cheio.
            var partes = new[] { Decks.Zona.Principal, Decks.Zona.Adicional, Decks.Zona.Side };
            List<Decks.EditorTela.CartaNaTela> NoDeck() => tela.GetComponentsInChildren<Decks.BotaoEditor>(false).Select(b => b.Carta).Where(c => c?.Zona != null).ToList();
            var deckDeAntes = partes.Select(z => tela.Editor.Deck.Da(z).ToList()).ToArray();
            var larguras = new HashSet<float>();
            var cabem = true;
            foreach (var (quantas, extras) in new[] { (1, 1), (40, 10), (41, 11), (60, 15) })
            {
                foreach (var z in partes)
                {
                    var ids = tela.Editor.Deck.Da(z);
                    var modelo = deckDeAntes[z == Decks.Zona.Adicional ? 1 : 0];
                    ids.Clear();
                    ids.AddRange(Enumerable.Range(0, z == Decks.Zona.Principal ? quantas : extras).Select(i => modelo[i % modelo.Count]));
                }
                tela.Pintar();
                yield return Assentar();
                var postas = NoDeck();
                larguras.UnionWith(postas.Select(c => c.Rect.sizeDelta.x));
                cabem &= postas.Count == quantas + 2 * extras && postas.All(c => c.Rect.anchoredPosition.x + c.W <= ((RectTransform)c.Rect.parent).sizeDelta.x + 0.5f && c.Rect.sizeDelta.y - c.Rect.anchoredPosition.y <= ((RectTransform)c.Rect.parent).sizeDelta.y + 0.5f);
                yield return Foto("editor_tamanho_" + quantas);
            }
            Verificar("cartas do deck tem um tamanho so", larguras.Count == 1, string.Join(" ", larguras));
            Verificar("deck cheio cabe na tela", cabem, null);
            for (var i = 0; i < partes.Length; i++)
            {
                tela.Editor.Deck.Da(partes[i]).Clear();
                tela.Editor.Deck.Da(partes[i]).AddRange(deckDeAntes[i]);
            }
            tela.Pintar();
            yield return Assentar();
            var noDeck = tela.GetComponentsInChildren<Decks.BotaoEditor>(false).FirstOrDefault(b => b.Carta != null && b.Carta.Zona == Decks.Zona.Principal && b.Carta.Id == 89631139);
            yield return Apertar(noDeck, "carta no deck", true);
            Verificar("botao direito tira do deck", tela.Editor.Contar(89631139) == 1, null);
            yield return Apertar("desfazer");
            Verificar("desfazer", tela.Editor.Contar(89631139) == 2, null);

            // Artes que saem da moldura: na lista e na ficha grande.
            foreach (var id in new[] { 1186448, 54577951, 30397787, 91461781, 47910941, 72664876, 63928794, 53038956, 53334642, 59128242 })
            {
                yield return Procurar(id.ToString());
                var estendida = tela.NaGrade.FirstOrDefault(c => c.Id == id)?.Botao;
                Verificar("acha a arte estendida " + id, estendida != null, null);
                if (estendida == null)
                    continue;
                yield return Apertar(estendida, "arte estendida");
                yield return Assentar();
                yield return Foto("editor_estendida_" + id);
                if (!ParaOlhar.Contains(id))
                    continue;
                yield return Apertar("imagem");
                yield return new WaitForSecondsRealtime(1f);
                yield return Foto("ficha_estendida_" + id);
                Program.instance.ui_.cardDetail.Hide();
                yield return new WaitForSecondsRealtime(0.5f);
            }
            yield return Procurar("");

            // Sair com mudancas pergunta antes; Esc fecha a pergunta.
            yield return Apertar("voltar");
            Verificar("sair com mudancas pergunta", tela.JanelaAberta && editor.showing, null);
            yield return Foto("editor_sair");
            tela.Cancelar();
            Verificar("continuar editando", !tela.JanelaAberta && editor.showing && tela.Editor.Contar(89631139) == 2, null);

            // Salvar guarda o resto do arquivo.
            string Resto(string texto) => string.Join("\n", texto.Replace("\r", "").Split('\n').SkipWhile(l => l != "!side").Skip(1).SkipWhile(l => !l.StartsWith("#") && !l.StartsWith("!")));
            var resto = Resto(File.ReadAllText(Caminho("Ordenar")));
            tela.Editor.AlternarIniciadora(89631139);
            yield return Apertar("salvar");
            var salvo = new Deck(Caminho("Ordenar"));
            Verificar("salvar grava as cartas", salvo.Main.SequenceEqual(tela.Editor.Deck.Principal) && salvo.Extra.SequenceEqual(tela.Editor.Deck.Adicional) && !tela.Editor.TemAlteracoes, null);
            Verificar("iniciadora volta do arquivo", salvo.Iniciadoras.Contains(89631139), string.Join(",", salvo.Iniciadoras));
            Verificar("salvar preserva acessorios e capa", salvo.Case == deck.Case && salvo.Protector == deck.Protector && salvo.Pickup.SequenceEqual(deck.Pickup) && resto.Length > 0, null);

            // Trocar o nome leva o arquivo e os duelos.
            File.AppendAllText(RegistroDuelo.ArquivoDosDuelos, Newtonsoft.Json.JsonConvert.SerializeObject(new Decks.DueloJogado { deck = "Ordenar", venceu = true, comecou = true, turnos = 4 }) + "\n");
            tela.Editor.Renomear("Ordenado");
            Verificar("troca de nome", editor.Salvar() && File.Exists(Caminho("Ordenado")) && !File.Exists(Caminho("Ordenar")) && Config.Get("DeckInUse", "") == "Ordenado"
                && Decks.DiarioDuelos.Ler(RegistroDuelo.ArquivoDosDuelos, "Ordenado").Count == 1, null);

            // Arquivos .ydk: ida e volta, codigo desconhecido e carta na parte errada.
            var ydk = Path.Combine(pasta, "ida_e_volta.ydk");
            editor.Exportar(ydk);
            var original = tela.Editor.Deck.Todas.ToList();
            tela.Editor.Esvaziar();
            Verificar("esvaziar", !tela.Editor.Deck.Todas.Any(), null);
            editor.Importar(ydk);
            Verificar("exportar e importar devolve o mesmo deck", tela.Editor.Deck.Todas.SequenceEqual(original) && !tela.JanelaAberta, null);
            File.WriteAllText(ydk, "#main\n89631139\n999999999\n63813056\n#extra\n!side\n55144522\n");
            editor.Importar(ydk);
            Verificar("importar avisa o que nao serve", tela.JanelaAberta && tela.Editor.Deck.Principal.SequenceEqual(new[] { 89631139 }) && tela.Editor.Deck.Adicional.SequenceEqual(new[] { 63813056 }), null);
            yield return Foto("editor_importou");
            yield return Apertar("botao0");
            tela.Editor.Desfazer();
            Verificar("desfazer a importacao", tela.Editor.Deck.Todas.SequenceEqual(original), null);

            // Oficina: desmontar avisa, fabricar gasta.
            Conta.Atual.essencias.Clear();
            Conta.Alterar();
            tela.Ver(tela.Editor.Deck.Principal.First(id => Colecao.Tenho(id) > 0), null);
            yield return Assentar();
            var alvo = tela.Selecionada;
            var tinha = Colecao.Tenho(alvo);
            yield return Apertar("desmontar");
            Verificar("desmontar pergunta", tela.JanelaAberta && Colecao.Tenho(alvo) == tinha, null);
            yield return Foto("editor_desmontar");
            Verificar("a pergunta chegou pelo mouse", !tela.PorTeclado, null);
            yield return TeclaEnter();
            Verificar("desmontar comum da 10 comuns", Colecao.Tenho(alvo) == tinha - 1 && Oficina.Essencias("comum") == 10 && Conta.Atual.essencias.Values.Sum() == 10, Conta.Atual.essencias.Values.Sum().ToString());
            Conta.Atual.essencias["comum"] = 30;
            Conta.Alterar();
            var raizAlvo = Colecao.Raiz(alvo);
            tela.Ver(alvo, null);
            yield return Assentar();
            yield return Apertar("fabricar");
            Linha("raridades do alvo: " + string.Join(", ", ((Decks.IBancoCartas)Decks.BancoDoJogo.Obter().Result).De(alvo).Raridades));
            if (tela.GetComponentsInChildren<Decks.BotaoEditor>(false).Any(b => b.name == "fabricar_comum"))
            {
                yield return Foto("editor_fabricar_raridades");
                yield return Apertar("fabricar_comum");
            }
            if (tela.JanelaAberta)
                yield return Apertar("botao0");
            Verificar("fabricar comum gasta 30", Colecao.Tenho(alvo) == tinha && Oficina.Essencias("comum") == 0 && Oficina.Copias(raizAlvo, "comum") == tinha, Oficina.Essencias("comum").ToString());

            // Raridades: melhorar troca uma comum, fabricar cria outra, e cada copia desmonta na essencia dela.
            const int Varias = 89631139; // Dragao Branco: saiu em quase todas as raridades
            var guardadas = Conta.Atual.cartas.TryGetValue(Varias, out var quantasVarias) ? quantasVarias : 0;
            Conta.Atual.cartas[Varias] = 1;
            Conta.Atual.raridades.Remove(Varias);
            Conta.Atual.essencias.Clear();
            Conta.Atual.essencias["ultra"] = 100;
            Conta.Alterar();
            tela.Ver(Varias, null);
            yield return Assentar();
            yield return Foto("editor_ficha_comum");
            yield return Apertar("fabricar");
            yield return Foto("editor_melhorar");
            yield return Apertar("melhorar_ultra");
            yield return Assentar();
            Verificar("melhorar troca a comum pela ultra por 50", Colecao.Tenho(Varias) == 1 && Oficina.Copias(Varias, "ultra") == 1 && Oficina.Copias(Varias, "comum") == 0 && Oficina.Essencias("ultra") == 50, null);
            yield return Foto("editor_ficha_ultra");
            yield return Apertar("fabricar");
            yield return Apertar("fabricar_ultra");
            yield return Assentar();
            Verificar("fabricar ultra custa 50", Colecao.Tenho(Varias) == 2 && Oficina.Copias(Varias, "ultra") == 2 && Oficina.Essencias("ultra") == 0, null);
            Conta.Atual.cartas[Varias] = 3;
            Conta.Alterar();
            yield return Assentar();
            yield return Foto("editor_ficha_duas");

            // Cada raridade em um quadro, com as copias dela.
            var (buscaAntes, abaAntes) = (tela.Filtro.Busca, tela.Filtro.Aba);
            (tela.Filtro.Busca, tela.Filtro.Aba) = (Varias.ToString(), Decks.AbaColecao.Colecao);
            tela.Pintar();
            yield return new WaitForSecondsRealtime(1.5f);
            var separadas = tela.Achadas.Select((c, i) => (c.Id, raridade: tela.RaridadesAchadas[i])).Where(x => x.Id == Varias).Select(x => x.raridade).ToList();
            Verificar("cada raridade aparece sozinha", separadas.SequenceEqual(new[] { "ultra", "comum" }), string.Join(",", separadas));
            yield return Apertar(tela.NaGrade.First(c => c.Id == Varias && c.Raridade == "ultra").Botao, "quadro da ultra");
            yield return Assentar();
            Verificar("a ficha mostra so a raridade clicada", tela.RaridadeVista == "ultra", tela.RaridadeVista);
            yield return Foto("editor_raridades_separadas");
            (tela.Filtro.Busca, tela.Filtro.Aba) = (buscaAntes, abaAntes);
            tela.Ver(Varias, null);
            tela.Pintar();
            yield return new WaitForSecondsRealtime(1f);
            yield return Apertar("desmontar");
            yield return Foto("editor_desmontar_qual");
            yield return Apertar("desmontar_ultra");
            yield return TeclaEnter();
            yield return Assentar();
            Verificar("desmontar ultra da 10 de ultra", Oficina.Copias(Varias, "ultra") == 1 && Oficina.Copias(Varias, "comum") == 1 && Oficina.Essencias("ultra") == 10 && Oficina.Essencias("comum") == 0, null);
            Conta.Atual.cartas[Varias] = 5;
            Conta.Alterar();
            var sobra = Oficina.Excedentes(_ => false).Where(x => x.id == Varias).ToList();
            Verificar("excedentes saem pela menor raridade", sobra.Count == 1 && sobra[0].raridade == "comum" && sobra[0].quantas == 2, string.Join(" ", sobra));
            Conta.Atual.raridades.Remove(Varias);
            if (guardadas > 0)
                Conta.Atual.cartas[Varias] = guardadas;
            else
                Conta.Atual.cartas.Remove(Varias);
            Conta.Alterar();
            tela.Ver(alvo, null);
            yield return Assentar();
            Conta.Atual.loginDias = 1;
            var presente = Recompensas.Lista[0].deck.principal[0].id;
            var tinhaPresente = Conta.Atual.cartas.TryGetValue(presente, out var quantosPresentes);
            Conta.Atual.cartas[presente] = 1;
            Verificar("card de deck de presente pode ser desmontado", Oficina.Desmontar(new[] { (presente, 1, tela.pecas.Economia.De(Oficina.Comum)) }) && Colecao.TenhoArte(presente) == 0, CardsManager.Get(presente).Name);
            if (tinhaPresente)
                Conta.Atual.cartas[presente] = quantosPresentes;
            Conta.Atual.cartas[89631139] = 5;
            Conta.Alterar();
            Verificar("repetida vale o mesmo que desmontar", tela.pecas.Economia.raridades.All(r => r.desmontar == Boosters.EssenciasPorRepetida), null);
            Verificar("excedentes", Oficina.Excedentes(_ => false).Any(x => x.id == 89631139 && x.quantas == 2) && Oficina.Excedentes(_ => true).Count == 0, null);

            // Ampliar, relatorio, janelas.
            yield return Apertar("imagem");
            yield return new WaitForSecondsRealtime(1f);
            Verificar("ampliar", Program.instance.ui_.cardDetail.showing, null);
            yield return Foto("editor_ampliar");
            Program.instance.ui_.cardDetail.Hide();
            yield return new WaitForSecondsRealtime(0.5f);
            foreach (var janela in new[] { "menu", "lista", "ordem", "filtros" })
            {
                tela.Abrir(janela);
                yield return Assentar();
                Verificar("janela " + janela, tela.JanelaAberta, null);
                yield return Foto("editor_" + janela);
                tela.Cancelar();
            }
            tela.TestarMao();
            yield return Assentar();
            yield return Foto("editor_mao");
            tela.Cancelar();
            yield return Apertar("relatorios");
            yield return Assentar();
            yield return Foto("editor_relatorios");
            tela.Cancelar();

            // Queda do jogo com mudancas: o rascunho e oferecido na proxima vez.
            if (tela.Editor.TemAlteracoes)
                editor.Salvar();
            tela.Editor.Adicionar(89631139, Decks.Zona.Side);
            editor.GuardarRascunho();
            Program.instance.ShiftToServant(Program.instance.selectDeck);
            yield return new WaitForSecondsRealtime(2f);
            yield return AbrirEditor("Ordenado");
            Verificar("oferece o rascunho", tela.JanelaAberta && !tela.Editor.Deck.Side.Contains(89631139), null);
            yield return Foto("editor_rascunho");
            yield return Apertar("botao0");
            Verificar("recupera o rascunho", tela.Editor.Deck.Side.Contains(89631139) && tela.Editor.TemAlteracoes, null);
            yield return Apertar("voltar");
            yield return Apertar("botao1");
            yield return new WaitForSecondsRealtime(2f);
            Verificar("sair sem salvar", Program.instance.selectDeck.showing && !new Deck(Caminho("Ordenado")).Side.Contains(89631139), null);
            yield return AbrirEditor("Ordenado");
            Verificar("rascunho descartado nao volta", !tela.JanelaAberta, null);
        }

        /// <summary>Lista de decks: novo, importar, exportar e excluir; aparencia e lista de limites no editor.</summary>
        IEnumerator Decks_()
        {
            var editor = Program.instance.editorOmni;
            var lista = Program.instance.selectDeck;
            string Caminho(string nome) => Program.deckPath + nome + Program.ydkExpansion;
            int Arquivos() => Directory.GetFiles(Program.deckPath, "*.ydk").Length;
            Recompensas.Criar(Recompensas.Lista[0].deck).Save("Primeiro", DateTime.Now, false);
            DeckNaLista.Regiao = "OCG";
            Program.instance.menu.OnEditDeck();
            yield return new WaitForSecondsRealtime(3f);
            yield return Foto("decks_lista");
            var havia = Arquivos();

            // Com pendencia a caixa fica apagada; com todas as cartas ela volta ao normal.
            for (var i = 0; i < 100 && !lista.superScrollView.items.Any(x => x.args[0] == "Primeiro" && x.gameObject != null); i++)
                yield return new WaitForSecondsRealtime(0.1f);
            Image Caixa() => lista.superScrollView.items.First(i => i.args[0] == "Primeiro").gameObject.GetComponentsInChildren<Image>(true).First(i => i.name == "DeckImage");
            Verificar("deck com pendencia fica apagado", lista.Pendencia("Primeiro") != null && Caixa().material.name.StartsWith("DeckApagado"), lista.Pendencia("Primeiro"));
            var tinha = new Dictionary<int, int>(Conta.Atual.cartas);
            var primeiro = new Deck(Caminho("Primeiro"));
            foreach (var g in primeiro.Main.Concat(primeiro.Extra).Concat(primeiro.Side).GroupBy(id => id))
                Conta.Atual.cartas[g.Key] = g.Count();
            Colecao.Esquecer();
            lista.RefreshList();
            yield return new WaitForSecondsRealtime(1.5f);
            Verificar("deck pronto fica normal", lista.Pendencia("Primeiro") == null && !Caixa().material.name.StartsWith("DeckApagado"), lista.Pendencia("Primeiro"));
            yield return Foto("decks_lista_pronto");
            Conta.Atual.cartas.Clear();
            foreach (var par in tinha)
                Conta.Atual.cartas[par.Key] = par.Value;
            Colecao.Esquecer();
            lista.RefreshList();
            yield return new WaitForSecondsRealtime(1.5f);
            var largura = Screen.width;
            foreach (var botao in new[] { "ButtonOnline", "ButtonImportar", "ButtonExportar", "ButtonExcluir" }.Select(n => lista.GetComponentsInChildren<SelectionButton>(false).FirstOrDefault(b => b.name == n)))
            {
                var cantos = new Vector3[4];
                ((RectTransform)botao.transform).GetWorldCorners(cantos);
                var camera = botao.GetComponentInParent<Canvas>().rootCanvas.worldCamera;
                float de = RectTransformUtility.WorldToScreenPoint(camera, cantos[0]).x, ate = RectTransformUtility.WorldToScreenPoint(camera, cantos[2]).x;
                Verificar(botao.name + " inteiro na tela", de >= 0f && ate <= largura, $"{de:0} a {ate:0} de {largura}, {botao.GetButtonText()}");
            }

            IEnumerator NoCabecalho(string nome)
            {
                var botao = lista.GetComponentsInChildren<SelectionButton>(false).FirstOrDefault(b => b.name == nome);
                if (botao == null)
                {
                    Verificar("botao " + nome, false, "nao existe");
                    yield break;
                }
                var rect = (RectTransform)botao.transform;
                var ponteiro = Ponteiro();
                ponteiro.position = RectTransformUtility.WorldToScreenPoint(botao.GetComponentInParent<Canvas>().rootCanvas.worldCamera, rect.TransformPoint(rect.rect.center));
                var alvos = new List<RaycastResult>();
                EventSystem.current.RaycastAll(ponteiro, alvos);
                var alvo = alvos.Count == 0 ? null : ExecuteEvents.GetEventHandler<IPointerClickHandler>(alvos[0].gameObject);
                Verificar("clique chega em " + nome, alvo == botao.gameObject, alvo == null ? "nada" : alvo.name);
                ExecuteEvents.Execute(botao.gameObject, ponteiro, ExecuteEvents.pointerClickHandler);
                yield return new WaitForSecondsRealtime(1f);
            }

            IEnumerator Novo()
            {
                var mais = lista.superScrollView.items[0].gameObject;
                ExecuteEvents.Execute(mais, Ponteiro(), ExecuteEvents.pointerClickHandler);
                var limite = Time.realtimeSinceStartup + 60f;
                yield return new WaitForSecondsRealtime(0.5f);
                while (!editor.Pronta && Time.realtimeSinceStartup < limite)
                    yield return null;
                yield return Assentar();
            }

            // O + abre o editor vazio e nada e criado.
            yield return Novo();
            var tela = editor.Tela;
            Verificar("+ abre o editor vazio e sem nome", editor.showing && editor.Pronta && tela.Editor.Deck.Nome == "" && !tela.Editor.Deck.Todas.Any() && !tela.JanelaAberta, null);
            Verificar("+ nao cria arquivo", Arquivos() == havia, null);
            yield return Foto("decks_novo");
            yield return Apertar("voltar");
            yield return new WaitForSecondsRealtime(2f);
            Verificar("voltar vazio sai sem perguntar e sem criar", lista.showing && Arquivos() == havia, null);

            // Com carta, pergunta; Nao descarta.
            yield return Novo();
            tela.Editor.Adicionar(89631139, Decks.Zona.Principal);
            yield return Apertar("voltar");
            Verificar("voltar com carta pergunta", tela.JanelaAberta && editor.showing, null);
            yield return Foto("decks_pergunta");
            yield return Apertar("botao1");
            yield return new WaitForSecondsRealtime(2f);
            Verificar("Nao sai sem criar o deck", lista.showing && Arquivos() == havia, null);

            // Sim exige nome.
            yield return Novo();
            Verificar("deck descartado nao volta", !tela.JanelaAberta && !tela.Editor.Deck.Todas.Any(), null);
            tela.Editor.Adicionar(89631139, Decks.Zona.Principal);
            yield return Apertar("voltar");
            yield return Apertar("botao0");
            Verificar("Sim pede o nome", tela.JanelaAberta && editor.showing && Arquivos() == havia, null);
            yield return Foto("decks_nome");
            yield return Apertar("trocar");
            Verificar("sem nome nao salva", tela.JanelaAberta && editor.showing && Arquivos() == havia, null);
            var campo = tela.GetComponentsInChildren<TMPro.TMP_InputField>(false).First(c => c.name == "campo");
            campo.text = "Primeiro";
            yield return Apertar("trocar");
            Verificar("nome repetido nao salva", tela.JanelaAberta && Arquivos() == havia, null);
            campo.text = "Deck Novo";
            yield return Apertar("trocar");
            yield return new WaitForSecondsRealtime(2f);
            Verificar("com nome salva e sai", lista.showing && File.Exists(Caminho("Deck Novo")) && new Deck(Caminho("Deck Novo")).Main.Contains(89631139) && Arquivos() == havia + 1, null);
            Verificar("deck novo aparece na lista", lista.decks.ContainsKey("Deck Novo"), null);

            // Aparencia: ida, escolha e volta com o deck como estava.
            yield return AbrirEditor("Deck Novo");
            Alcance("ao abrir");
            Verificar("so os tipos que o deck tem", tela.GetComponentsInChildren<Decks.BotaoEditor>(false).Count(b => new[] { "monstro", "ritual", "magia", "armadilha", "fusao", "sincro", "xyz", "link" }.Contains(b.name)) == 1, null);
            tela.Editor.Adicionar(89631139, Decks.Zona.Principal);
            yield return Apertar("aparencia");
            yield return new WaitForSecondsRealtime(3f);
            var aparencia = Program.instance.appearance;
            Verificar("abre a aparencia", aparencia.showing && Appearance.currentContent == "Case", Appearance.currentContent);
            yield return Foto("decks_aparencia");
            var caixa = Cosmeticos.Lista(Items.ItemType.Case)[1].id;
            Conta.Atual.itens.Add(caixa);
            aparencia.GetComponentsInChildren<SelectionToggle_AppearanceItem>(false).First(i => i.itemID == caixa).SetToggleOn();
            yield return new WaitForSecondsRealtime(0.5f);
            foreach (var pagina in new[] { "Protector", "Mate" })
            {
                aparencia.ShowItems(pagina);
                yield return new WaitForSecondsRealtime(2f);
                yield return Foto("decks_aparencia_" + pagina);
            }
            Program.instance.ExitCurrentServant();
            yield return new WaitForSecondsRealtime(2f);
            Verificar("volta ao editor com o deck", editor.showing && editor.Pronta && tela.Editor.Contar(89631139) == 2 && tela.Editor.TemAlteracoes, null);
            yield return Apertar("salvar");
            var salvo = new Deck(Caminho("Deck Novo"));
            Verificar("caixa escolhida fica no arquivo", salvo.Case == caixa && salvo.Protector == new Deck().Protector && salvo.Mate == new Deck().Mate, $"{salvo.Case} {salvo.Protector} {salvo.Mate}");

            // Botao direito no nome e no texto copia.
            var copiado = GUIUtility.systemCopyBuffer;
            foreach (var id in new[] { 89631139, 10000010 }) // texto que cabe e texto que rola
            {
                tela.Ver(id, null);
                yield return null;
                var ficha = CardsManager.Get(id);
                yield return Apertar("copiar_nome", true);
                Verificar("botao direito copia o nome", GUIUtility.systemCopyBuffer == ficha.Name, GUIUtility.systemCopyBuffer);
                yield return Apertar(tela.GetComponentsInChildren<Decks.BotaoEditor>(false).FirstOrDefault(b => b.name == "copiar_texto" || b.name == "texto" && b.GetComponent<Decks.RolagemEditor>() != null), "texto da carta", true);
                Verificar("botao direito copia o texto", GUIUtility.systemCopyBuffer.Length > 40 && GUIUtility.systemCopyBuffer != ficha.Name, GUIUtility.systemCopyBuffer.Length + " letras");
                yield return Foto("decks_copiado_" + id);
            }
            GUIUtility.systemCopyBuffer = copiado;

            Alcance("depois de copiar");

            // TCG e OCG, sempre a mais nova.
            Verificar("lista OCG", tela.Editor.Lista.Id == "OCG" && DeckNaLista.Atual.Name == "2026.10", DeckNaLista.Atual.Name);
            yield return Apertar("lista");
            yield return Foto("decks_limites");
            yield return Apertar(tela.GetComponentsInChildren<Decks.BotaoEditor>(false).FirstOrDefault(b => b.name.StartsWith("TCG")), "opcao TCG");
            Verificar("lista TCG", tela.Editor.Lista.Id == "TCG" && DeckNaLista.Atual.Name == "2026.10 TCG", DeckNaLista.Atual.Name);
            yield return Assentar();
            yield return Foto("decks_tcg");
            Alcance("depois da lista");

            // Excluir pelo editor.
            yield return Apertar("excluir");
            Verificar("excluir pergunta", tela.JanelaAberta && File.Exists(Caminho("Deck Novo")), null);
            yield return Foto("decks_excluir");
            yield return Apertar("botao0");
            yield return new WaitForSecondsRealtime(2f);
            Verificar("excluir apaga e volta para a lista", lista.showing && !File.Exists(Caminho("Deck Novo")) && !lista.decks.ContainsKey("Deck Novo") && Config.Get("DeckInUse", "") == "Primeiro", Config.Get("DeckInUse", ""));

            // Importar por nomes, em portugues e em ingles.
            GUIUtility.systemCopyBuffer = string.Empty;
            yield return NoCabecalho("ButtonImportar");
            yield return Foto("decks_importar");
            var opcao = Program.instance.ui_.popup.GetComponentsInChildren<SelectionButton>(false).FirstOrDefault(b => b.GetButtonText() == InterString.Get("Lista de nomes ou código"));
            Verificar("importar oferece lista de nomes", opcao != null, null);
            if (opcao != null)
            {
                EventSystem.current.SetSelectedGameObject(opcao.gameObject);
                ExecuteEvents.Execute(opcao.gameObject, Ponteiro(), ExecuteEvents.pointerClickHandler);
            }
            yield return new WaitForSecondsRealtime(3f);
            yield return Assentar();
            Verificar("abre a janela da lista", editor.showing && editor.Pronta && tela.JanelaAberta, null);
            yield return Foto("decks_colar");
            campo = tela.GetComponentsInChildren<TMPro.TMP_InputField>(false).FirstOrDefault(c => c.name == "campo");
            if (campo != null)
                campo.text = "Meu Deck\n3 Dragão Branco de Olhos Azuis\n2x Dark Magician\nPolymerization x3\n1 Blue-Eyes Ultimate Dragon\n1 Carta Que Não Existe\nSide:\n1 Mystical Space Typhoon";
            yield return Foto("decks_colado");
            yield return Apertar("importar");
            yield return new WaitForSecondsRealtime(3f);
            var d = tela.Editor.Deck;
            Verificar("importa pelos nomes", d.Principal.Count == 8 && d.Adicional.Count == 1 && d.Side.Count == 1 && d.Nome == "Meu Deck", $"{d.Principal.Count}/{d.Adicional.Count}/{d.Side.Count} {d.Nome}");
            Verificar("avisa o nome que nao existe", tela.JanelaAberta, null);
            var noDeck = tela.GetComponentsInChildren<Decks.BotaoEditor>(false).Where(b => b.Carta != null && b.Carta.Zona.HasValue).Select(b => b.Carta).ToList();
            Verificar("cada copia aparece separada", noDeck.Count == d.Todas.Count(), $"{noDeck.Count} de {d.Todas.Count()}");
            var faltam = d.Todas.GroupBy(Colecao.Raiz).Sum(g => Math.Max(0, g.Count() - Colecao.Tenho(g.Key)));
            Verificar("as que faltam ficam apagadas", faltam > 0 && noDeck.Count(c => c.Falta) == faltam, $"{noDeck.Count(c => c.Falta)} de {faltam}");
            yield return Foto("decks_avisos");
            tela.Cancelar();
            Verificar("importar nao grava sozinho", !File.Exists(Caminho("Meu Deck")), null);
            Verificar("salva o importado", editor.Salvar() && File.Exists(Caminho("Meu Deck")), null);
            yield return Assentar();
            yield return Foto("decks_importado");
            yield return Apertar("voltar");
            yield return new WaitForSecondsRealtime(2f);

            // Importar arquivo: o nome vem do arquivo, sem repetir um que ja existe.
            var ydk = Path.Combine(pasta, "Meu Deck.ydk");
            Decks.PastaDeDecks.Exportar("Meu Deck", ydk);
            editor.AbrirNovo(() => editor.Importar(ydk));
            yield return new WaitForSecondsRealtime(3f);
            Verificar("importa o .ydk", tela.Editor.Deck.Nome == "Meu Deck (2)" && tela.Editor.Deck.Principal.Count == 8 && tela.Editor.TemAlteracoes, tela.Editor.Deck.Nome);
            yield return Apertar("voltar");
            yield return Apertar("botao1");
            yield return new WaitForSecondsRealtime(2f);

            // Varios arquivos de uma vez: um bom, um com nome repetido e codigo provisorio, um que nao e deck.
            var varios = new[] { "Varios A.ydk", "Meu Deck.ydk", "nada.ydk" }.Select(n => Path.Combine(pasta, n)).ToArray();
            File.Copy(ydk, varios[0], true);
            File.WriteAllText(varios[1], "#main\n89631139\n101402041\n#extra\n89913287\n78135091\n!side\n999999999\n");
            File.WriteAllText(varios[2], "isto nao e um deck");
            yield return lista.ImportarVarios(varios);
            yield return new WaitForSecondsRealtime(1.5f);
            Verificar("importa varios de uma vez", File.Exists(Caminho("Varios A")) && File.Exists(Caminho("Meu Deck (2)")) && !File.Exists(Caminho("nada")), null);
            var provisorio = new Deck(Caminho("Meu Deck (2)"));
            Verificar("codigos antigos viram os atuais", provisorio.Main.Count == 1 && provisorio.Extra.Count == 3 && provisorio.Extra.Count(c => c == 89813287) == 2 && provisorio.Extra.Contains(78135071), string.Join(",", provisorio.Main.Concat(provisorio.Extra)));
            Verificar("os importados aparecem na lista", lista.superScrollView.items.Any(i => i.args[0] == "Varios A") && lista.superScrollView.items.Any(i => i.args[0] == "Meu Deck (2)"), null);
            yield return Foto("decks_varios");

            // Duplicar: escolhe na lista e confirma, com os botoes de verdade.
            lista.OnDuplicar();
            yield return new WaitForSecondsRealtime(1.5f);
            lista.superScrollView.items.First(i => i.args[0] == "Varios A").args[6] = "1";
            yield return Foto("decks_duplicar");
            lista.OnDeleteConfirm();
            yield return new WaitForSecondsRealtime(1.5f);
            Verificar("duplica o deck com as mesmas cartas", File.Exists(Caminho("Varios A (2)")) && new Deck(Caminho("Varios A (2)")).GetYDK() == new Deck(Caminho("Varios A")).GetYDK() && File.Exists(Caminho("Varios A"))
                && lista.superScrollView.items.Any(i => i.args[0] == "Varios A (2)"), null);
            File.Delete(Caminho("Varios A (2)"));
            lista.RefreshList();
            yield return new WaitForSecondsRealtime(0.5f);
            Verificar("resumo fecha no OK", Program.instance.ui_.popup.GetComponentsInChildren<SelectionButton>(false).All(b => b.GetButtonText() == "OK"), null);
            for (var i = Program.instance.ui_.popup.childCount - 1; i >= 0; i--)
                UnityEngine.Object.Destroy(Program.instance.ui_.popup.GetChild(i).gameObject);
            yield return new WaitForSecondsRealtime(0.5f);

            // As cartas novas, os nomes oficiais e onde cada uma saiu.
            var bancoNovo = Decks.BancoDoJogo.Obter().Result;
            foreach (var (id, nome, so) in new[] { (12845564, "Problema Final de Anjoléquia", "TCG"), (50284408, "Castelão de Anjoléquia", "TCG"), (31439641, "Ashtrata Tamayori", "OCG"), (89813287, "Ressurgido Adamancipador - Tiamita", null), (89631139, "Dragão Branco de Olhos Azuis", null) })
                Verificar("carta " + id, bancoNovo.De(id)?.Nome == nome && bancoNovo.De(id).SoEm == so, bancoNovo.De(id)?.Nome + " " + bancoNovo.De(id)?.SoEm);
            Verificar("busca pelo codigo de outro site", bancoNovo.Consulta.Buscar(new Decks.FiltroColecao { Busca = "89913287" }, new Decks.DadosConsulta()).Any(c => c.Id == 89813287), null);

            // Exportar e excluir na lista: escolher e confirmar.
            yield return NoCabecalho("ButtonExportar");
            yield return Foto("decks_exportar");
            Verificar("exportar deixa escolher", lista.superScrollView.items.Skip(1).All(i => i.gameObject == null || i.gameObject.GetComponent<SelectionToggle_Deck>().toggleMode), null);
            lista.OnDeleteCancel();
            yield return new WaitForSecondsRealtime(1f);
            yield return NoCabecalho("ButtonExcluir");
            var item = lista.superScrollView.items.First(i => i.args[0] == "Meu Deck");
            ExecuteEvents.Execute(item.gameObject, Ponteiro(), ExecuteEvents.pointerClickHandler);
            yield return Foto("decks_escolhido");
            lista.OnDeleteConfirm();
            yield return new WaitForSecondsRealtime(1f);
            Verificar("excluir da lista pergunta antes", File.Exists(Caminho("Meu Deck")) && Program.instance.ui_.popup.childCount > 0, null);
            yield return Foto("decks_excluir_lista");
            lista.Excluir(new List<string> { "Meu Deck" });
            yield return new WaitForSecondsRealtime(1f);
            Verificar("excluir da lista apaga", !File.Exists(Caminho("Meu Deck")) && !lista.decks.ContainsKey("Meu Deck") && File.Exists(Caminho("Primeiro")), null);
            DeckNaLista.Regiao = "OCG";
        }

        /// <summary>Voltar funciona ao abrir, em outro deck e reabrindo no meio da animacao de saida.</summary>
        IEnumerator BotaoVoltar()
        {
            var editor = Program.instance.editorOmni;
            foreach (var nome in new[] { "Primeiro", "Segundo" })
                Recompensas.Criar(Recompensas.Lista[0].deck).Save(nome, DateTime.Now, false);
            Program.instance.menu.OnEditDeck();
            yield return new WaitForSecondsRealtime(2f);
            foreach (var nome in new[] { "Primeiro", "Segundo" })
            {
                yield return AbrirEditor(nome);
                yield return Foto("voltar_" + nome);
                yield return Apertar("voltar");
                yield return new WaitForSecondsRealtime(1.5f);
                Verificar("voltou para a lista", Program.instance.selectDeck.showing && !editor.showing, null);
            }
            yield return AbrirEditor("Primeiro");
            Program.instance.ShiftToServant(Program.instance.selectDeck);
            yield return new WaitForSecondsRealtime(0.2f);
            yield return AbrirEditor("Segundo");
            yield return new WaitForSecondsRealtime(1f);
            Verificar("reabre rapido com as cartas", editor.showing && editor.Pronta && editor.Tela.gameObject.activeInHierarchy && editor.Tela.Editor.Deck.Principal.Count == 40, null);
            yield return Foto("voltar_rapido");
            yield return Apertar("voltar");
            yield return new WaitForSecondsRealtime(1.5f);
            Verificar("volta depois de reabrir rapido", Program.instance.selectDeck.showing && !editor.showing, null);
        }

        /// <summary>Primeiro dia de um jogador: presente, deck, editor com card que falta, atalho para a loja e trava do duelo.</summary>
        IEnumerator Inicio()
        {
            var home = Program.instance.menu.Home;
            var missoes = Program.instance.missoes;
            home.Mostrar();
            yield return Abrir(home, "abrir_presentes", missoes);
            Verificar("presentes abre os 7 dias", missoes.Aba == TelaMissoes.AbaLogin, null);
            yield return Conferir(missoes, "inicio_7dias");
            yield return Clicar(missoes.Botoes.First(b => b.name == "Dia_2"));
            Verificar("dia 2 ainda fechado", Conta.Atual.loginDias == 0, null);
            yield return Clicar(missoes.Botoes.First(b => b.name == "Dia_1"));
            yield return Imagens(missoes);
            yield return Foto("inicio_recebido");
            Verificar("recebeu o deck", Conta.Atual.cartas.Values.Sum() == 50 && Conta.Atual.moedas == Recompensas.BoasVindas, Conta.Atual.moedas.ToString());
            yield return Clicar(missoes.Botoes.First(b => b.name == "Continuar"));
            yield return Imagens(missoes);
            yield return Foto("inicio_7dias_depois");
            // Os outros dias, so para as fotos: o relogio anda e o progresso e guardado e devolvido.
            {
                var guardado = Newtonsoft.Json.JsonConvert.SerializeObject(Conta.Atual);
                var agora = Missoes.Agora;
                var abertura = Program.instance.loja;
                var espera = TelaMissoes.EsperaDosBoosters;
                for (var n = 2; n <= 7; n++)
                {
                    // No dia 2 os boosters abrem sozinhos; nos outros, pelo botao.
                    TelaMissoes.EsperaDosBoosters = n == 2 ? espera : 999f;
                    var gratis = Recompensas.Lista[n - 1].bilhetes;
                    var (bilhetes, tinha) = (Conta.Atual.bilhetes, Conta.Atual.novas.Count);
                    var frente = DateTime.Now.Date.AddDays(n).AddHours(12);
                    Missoes.Agora = () => frente;
                    missoes.IrPara(TelaMissoes.AbaLogin);
                    yield return Clicar(missoes.Botoes.First(b => b.name == "Dia_" + n));
                    if (n != 2)
                    {
                        yield return Imagens(missoes);
                        yield return new WaitForSecondsRealtime(1f);
                    }
                    Verificar("recebeu o dia " + n, Conta.Atual.loginDias == n && missoes.CamadaAberta && missoes.Botoes.Single().name == "Continuar" && missoes.Botoes.Single().transform.parent.parent.GetSiblingIndex() == missoes.Botoes.Single().transform.parent.parent.parent.childCount - 1, null);
                    yield return Foto("inicio_dia" + n);
                    if (n != 2)
                        yield return Clicar(missoes.Botoes.First(b => b.name == "Continuar"));
                    if (gratis == 0)
                        continue;
                    yield return Ate(() => abertura.Cena != null, 25f);
                    Verificar($"dia {n}: os {gratis} boosters abrem sozinhos", abertura.Cena != null, null);
                    if (abertura.Cena == null)
                        yield break;
                    yield return new WaitForSecondsRealtime(1.2f);
                    yield return Foto($"inicio_dia{n}_abertura");
                    var fim = Time.realtimeSinceStartup + 60f;
                    while (abertura.Cena.Estado != OmniDeck.Decks.EstadoAbertura.Finished && Time.realtimeSinceStartup < fim)
                    {
                        abertura.OnReturn();
                        yield return new WaitForSecondsRealtime(0.5f);
                    }
                    yield return new WaitForSecondsRealtime(2f);
                    yield return Foto($"inicio_dia{n}_cartas");
                    Verificar($"dia {n}: saem todas as cartas e nenhum bilhete sobra", abertura.Cena.Viradas.Count() == gratis * Boosters.CartasPorBooster && Conta.Atual.bilhetes == bilhetes && Conta.Atual.novas.Count > tinha, $"{abertura.Cena.Viradas.Count()} cartas, {Conta.Atual.bilhetes} bilhetes");
                    abertura.OnReturn();
                    yield return Ate(() => missoes.showing && !missoes.inTransition && !abertura.showing, 10f);
                    Verificar($"dia {n}: depois volta para os presentes", missoes.showing && abertura.Cena == null && !missoes.CamadaAberta, null);
                }
                TelaMissoes.EsperaDosBoosters = espera;
                Verificar("recebidos os 7 dias, a aba some", missoes.Aba == 0 && missoes.Botoes.All(b => b.name != "Aba" + TelaMissoes.AbaLogin), "aba " + missoes.Aba);
                yield return Foto("inicio_sem_7dias");
                missoes.IrPara(TelaMissoes.AbaLogin);
                Verificar("nada volta a abrir os 7 dias", missoes.Aba == 0, "aba " + missoes.Aba);
                missoes.IrPara(TelaMissoes.AbaExtrato);
                yield return new WaitForSecondsRealtime(0.5f);
                yield return Foto("inicio_extrato");
                Missoes.Agora = agora;
                File.WriteAllText(Conta.Caminho, guardado);
                Conta.Carregar();
                foreach (var arquivo in Directory.GetFiles(Program.deckPath, "Dragão Branco de Olhos Azuis*"))
                    File.Delete(arquivo);
            }
            yield return Voltar();

            // Um segundo deck, com cards que o jogador nao tem.
            var falso = Recompensas.Criar(Recompensas.Lista[0].deck);
            falso.Main[0] = 55144522;
            falso.Main[1] = 89631139;
            Decks.TelaEditorDeck.ApagarRascunho("Incompleto"); // sobra de um teste interrompido
            falso.Save("Incompleto", DateTime.Now, false);
            Program.instance.menu.OnEditDeck();
            yield return new WaitForSecondsRealtime(3f);
            yield return Foto("inicio_decks");
            Verificar("lista mostra o que falta", Program.instance.selectDeck.Pendencia("Incompleto") != null && Program.instance.selectDeck.Pendencia("Destiny HERO") == null, Program.instance.selectDeck.Pendencia("Incompleto") + " | " + Program.instance.selectDeck.Pendencia("Destiny HERO"));

            var ladrilho = FindObjectsByType<MDPro3.UI.SelectionToggle_Deck>(FindObjectsSortMode.None).First(d => d.deckName == "Destiny HERO");
            ladrilho.ShowPickup(true);
            var capa = Decks.BancoDoJogo.Capa(Program.instance.selectDeck.decks["Destiny HERO"]);
            var cartasDaPrevia = Enumerable.Range(0, 3).Select(i => ladrilho.GetComponent<YgomSystem.ElementSystem.ElementObjectManager>().GetElement<UnityEngine.UI.RawImage>("CardImage" + i)).ToList();
            var esperar = Time.realtimeSinceStartup + 20f;
            while ((!capa.IsCompleted || cartasDaPrevia.Any(c => c.texture == null)) && Time.realtimeSinceStartup < esperar)
                yield return null;
            var fichas = Decks.BancoDoJogo.Obter().Result;
            Verificar("previa automatica: 3 monstros do adicional, todos do tema", capa.Result.Distinct().Count() == 3 && capa.Result.All(id => fichas.De(id).DoAdicional && fichas.De(id).Arquetipos.Any(a => a.Contains("Destino"))) && cartasDaPrevia.All(c => c.texture != null),
                string.Join(", ", capa.Result.Select(id => fichas.De(id)?.Nome)));
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Foto("inicio_previa");

            Config.Set("DeckInUse", "Incompleto");
            yield return AbrirEditor("Incompleto");
            var editor = Program.instance.editorOmni;
            var tela = editor.Tela;
            Verificar("avisa so os cards que faltam", tela.Editor.Validar(tela.Editor.Lista, new Decks.ContextoDoJogo(editor.Artes)).Where(p => p.Tipo == Decks.TipoProblema.FaltaNaColecao).Sum(p => p.Quantidade) == 2, null);
            tela.Ver(89631139, null);
            yield return new WaitForSecondsRealtime(1f);
            yield return Foto("inicio_editor");
            var (carta, zona) = (tela.Selecionada, tela.ZonaSelecionada);
            tela.Editor.Adicionar(ComArteNossa, Decks.Zona.Principal);
            tela.Ver(ComArteNossa, Decks.Zona.Principal);
            yield return null;
            // A carta pode ter outras artes antes da nossa.
            for (var vez = 0; vez < 5 && !Decks.Codigos.ArteNossa(tela.Selecionada); vez++)
            {
                yield return Apertar("trocar_arte");
                yield return null;
            }
            yield return new WaitForSecondsRealtime(1.5f);
            var nossa = tela.Selecionada;
            Verificar("sem ter a arte, ela so e mostrada", Decks.Codigos.ArteNossa(nossa) && Colecao.TenhoArte(nossa) == 0 && tela.Editor.Deck.Principal.Contains(ComArteNossa) && !tela.Editor.Deck.Principal.Contains(nossa), nossa.ToString());
            // Sem ter a carta nem a arte, ela entra: pelos dois cliques e segurando, ate o limite, e fica apagada. Vale tambem para a OverFrame.
            foreach (var semTer in new[] { nossa, SemTerOverFrame })
            {
                var (parte, antes, avisos) = (tela.Editor.Ficha(semTer).ZonaPropria, tela.Editor.Contar(semTer), Faltas());
                var maximo = tela.Editor.Limite(semTer);
                tela.PorOuTirar(semTer, null);
                var umClique = tela.Editor.Contar(semTer) - antes;
                for (var vez = 0; vez < 4; vez++)
                    tela.PorMaisUma(semTer, null);
                yield return null;
                var ficou = tela.Editor.Deck.Da(parte).Count(x => x == semTer);
                Verificar("arte que nao tem entra no deck: " + semTer, Colecao.TenhoArte(semTer) == 0 && umClique == 1 && tela.Editor.Contar(semTer) == maximo && ficou == maximo - antes, $"{ficou} copias, limite {maximo}, ja havia {antes}");
                Verificar("e conta como falta: " + semTer, Faltas() - avisos == Math.Max(0, maximo - Colecao.Tenho(semTer)) - Math.Max(0, antes - Colecao.Tenho(semTer)), $"{Faltas()} faltas, antes {avisos}, tenho {Colecao.Tenho(semTer)}");
                yield return new WaitForSecondsRealtime(1f);
                yield return Foto("inicio_sem_ter_" + semTer);
                for (var vez = 0; vez < ficou; vez++)
                    tela.Editor.Desfazer();
            }
            int Faltas() => tela.Editor.Validar(tela.Editor.Lista, new Decks.ContextoDoJogo(editor.Artes)).Where(p => p.Tipo == Decks.TipoProblema.FaltaNaColecao).Sum(p => p.Quantidade);
            yield return new WaitForSecondsRealtime(1.5f); // desfazer redesenha a ficha, e a foto parou depois do desenho deste quadro
            var ondeSai = tela.GetComponentsInChildren<TMPro.TMP_Text>(false).FirstOrDefault(x => x.name == "saldo" && x.transform.parent.name == "raridade");
            Verificar("a ficha diz o booster da arte", ondeSai != null && ondeSai.text.Contains(Colecao.Onde(nossa)[0].nome) && ondeSai.textInfo.characterInfo.Take(ondeSai.textInfo.characterCount).Any(x => x.isVisible), $"{ondeSai?.text} (esperado {Colecao.Onde(nossa)[0].nome}, {ondeSai?.textInfo.characterCount} letras)");
            yield return Foto("inicio_arte_falta");
            yield return Apertar("pacote");
            yield return new WaitForSecondsRealtime(2.5f);
            Verificar("a arte leva ao booster dela", Program.instance.loja.showing && Colecao.Onde(nossa).Count > 0, Colecao.Onde(nossa).FirstOrDefault()?.nome);
            yield return Foto("inicio_arte_booster");
            Program.instance.ExitCurrentServant();
            yield return new WaitForSecondsRealtime(2.5f);
            Conta.Atual.cartas[nossa] = 1;
            Conta.Alterar();
            tela.Ver(ComArteNossa, Decks.Zona.Principal);
            for (var vez = 0; vez < 5 && !Decks.Codigos.ArteNossa(tela.Selecionada); vez++)
            {
                yield return Apertar("trocar_arte");
                yield return null;
            }
            yield return new WaitForSecondsRealtime(1.5f);
            Verificar("troca para a arte internacional", nossa != ComArteNossa && Decks.Codigos.ArteNossa(nossa) && Decks.Codigos.Oficial(nossa) == ComArteNossa && tela.Editor.Deck.Principal.Contains(nossa) && !tela.Editor.Deck.Principal.Contains(ComArteNossa)
                && File.Exists(Program.artPath + nossa + Program.jpgExpansion), nossa.ToString());
            Verificar("quem recebe o deck ve o codigo comum", Decks.ArquivoDeck.Ydk(tela.Editor.Deck).Contains(ComArteNossa.ToString()) && !Decks.ArquivoDeck.Ydk(tela.Editor.Deck).Contains(nossa.ToString()), null);
            yield return Foto("inicio_arte");
            Conta.Atual.cartas.Remove(nossa);
            Conta.Alterar();
            while (tela.Editor.PodeDesfazer)
                tela.Editor.Desfazer();
            tela.Ver(carta, zona);
            yield return Apertar("decks_faltam");
            yield return new WaitForSecondsRealtime(1f);
            Verificar("filtro mostra so o que falta para os decks", !tela.Buscando && tela.Achadas.Select(c => c.Raiz).OrderBy(r => r).SequenceEqual(new[] { 55144522, 89631139 }), string.Join(",", tela.Achadas.Select(c => c.Id)));
            yield return Foto("inicio_faltam");
            yield return Apertar("decks_usadas");
            yield return new WaitForSecondsRealtime(1f);
            Verificar("e todas as usadas neles", !tela.Buscando && tela.Achadas.Count > 20 && tela.Achadas.Any(c => c.Raiz == 89631139), tela.Achadas.Count.ToString());
            yield return Apertar("decks_usadas");
            yield return new WaitForSecondsRealtime(1f);
            var estendidas = OmniDeck.Cartas.CartasEstendidas.Codigos();
            yield return Apertar("overframe");
            yield return new WaitForSecondsRealtime(1.5f);
            var semCarta = estendidas.Where(id => tela.Achadas.All(c => c.Id != id)).ToList();
            Verificar("filtro OverFrame mostra todas as artes estendidas", !tela.Buscando && estendidas.Count > 100 && semCarta.Count == 0 && tela.Achadas.All(c => estendidas.Contains(c.Id)),
                $"{tela.Achadas.Count} de {estendidas.Count}, sem carta: {string.Join(" ", semCarta)}");
            var sobra = tela.GetComponentsInChildren<Decks.BotaoEditor>(false).Where(b => b.name == "overframe").Select(b => (RectTransform)b.transform).Max(r => r.anchoredPosition.x + r.sizeDelta.x - ((RectTransform)r.parent).sizeDelta.x);
            Verificar("botao OverFrame cabe no painel", sobra <= 0.5f, sobra.ToString("0.0"));
            yield return Assentar();
            var naoDesenhou = new List<int>();
            foreach (var id in estendidas)
            {
                var desenho = TextureManager.LoadCardAsync(id);
                while (!desenho.IsCompleted)
                    yield return null;
                if (desenho.IsFaulted || desenho.Result == null || !TextureManager.lastCardRenderSucceed)
                    naoDesenhou.Add(id);
                if (!desenho.IsFaulted && desenho.Result != null && !TextureManager.EhCompartilhada(desenho.Result))
                    UnityEngine.Object.Destroy(desenho.Result);
            }
            Verificar("toda arte OverFrame e desenhada", naoDesenhou.Count == 0, string.Join(" ", naoDesenhou));
            yield return Assentar();
            yield return Foto("inicio_overframe");
            yield return Apertar("overframe");
            yield return new WaitForSecondsRealtime(1f);
            Verificar("e desligar volta a lista inteira", !tela.Buscando && tela.Achadas.Count > 10000, tela.Achadas.Count.ToString());
            Verificar("da para por card que nao tem", tela.Editor.Adicionar(70095154, Decks.Zona.Principal), tela.Editor.MotivoRecusa(70095154, Decks.Zona.Principal));
            yield return Apertar("fabricar");
            Verificar("sem essencia mostra onde conseguir", tela.JanelaAberta, null);
            yield return Foto("inicio_onde");
            yield return Apertar(tela.GetComponentsInChildren<Decks.BotaoEditor>(false).Any(b => b.name == "ver_boosters") ? "ver_boosters" : "botao0");
            yield return new WaitForSecondsRealtime(2f);
            var loja = Program.instance.loja;
            Verificar("abre a loja no booster", loja.showing && loja.CamadaAberta, null);
            yield return Imagens(loja);
            string Primeira() => loja.Botoes.First(b => b.name.StartsWith("Carta_")).name;
            Verificar("a carta procurada vem primeiro", Primeira() == "Carta_89631139", Primeira());
            yield return Conferir(loja, "inicio_loja");
            // O sugerido pode ser pequeno: vai para outro que tenha mais de uma pagina.
            if (loja.Botoes.All(b => b.name != "Proxima"))
            {
                yield return Clicar(loja.Botoes.First(b => b.name.StartsWith("Outro_") && Boosters.Todos.First(x => "Outro_" + x.id == b.name).cartas.Count >= 42));
                yield return Imagens(loja);
            }
            yield return Clicar(loja.Botoes.First(b => b.name == "Proxima"));
            yield return Imagens(loja);
            Verificar("outras cartas do booster na pagina seguinte", Primeira() != "Carta_89631139" && loja.Botoes.Count(b => b.name.StartsWith("Carta_")) == 21, Primeira());
            yield return Foto("inicio_loja_2");
            Program.instance.ExitCurrentServant();
            yield return new WaitForSecondsRealtime(2f);
            Verificar("fechar o booster volta para o deck", editor.showing && !loja.showing, null);
            yield return Apertar("boosters");
            yield return new WaitForSecondsRealtime(2f);
            Verificar("botao da carta leva aos boosters", loja.showing && loja.CamadaAberta, null);
            Program.instance.ExitCurrentServant();
            yield return new WaitForSecondsRealtime(2f);
            Verificar("volta para o editor como estava", editor.showing && editor.Pronta && tela.Editor.TemAlteracoes && tela.Editor.Deck.Principal.Contains(70095154), null);
            yield return Foto("inicio_de_volta");

            // Abre os pacotes atras de uma carta: ela ganha a cena dela, e na volta as novas vem na frente de todas.
            var facil = Boosters.Todos.Where(b => b.cartas.Count < 60).SelectMany(b => b.cartas.Select(c => (id: Colecao.Raiz(c.id), chance: Boosters.Chance(b, Colecao.Raiz(c.id))))).Where(x => Colecao.Tenho(x.id) == 0)
                .OrderByDescending(x => x.chance).First();
            tela.Filtro.SoTenho = true;
            tela.Filtro.Busca = "dragao";
            tela.Pintar();
            tela.Ver(facil.id, null);
            yield return Assentar();
            yield return Apertar("boosters");
            yield return new WaitForSecondsRealtime(2.5f);
            yield return Imagens(loja);
            yield return Clicar(loja.Botoes.First(b => b.name == "Abrir10"));
            yield return Encenar(loja, "abertura_procurada", true);
            Verificar("a carta procurada saiu", Colecao.Tenho(facil.id) > 0, $"{facil.id}, {facil.chance:0.#}% por pacote");
            Program.instance.ExitCurrentServant();
            yield return new WaitForSecondsRealtime(2.5f);
            Verificar("na volta aparecem todas, com as novas na frente", editor.showing && !tela.Buscando && tela.Filtro.Vazio && tela.Achadas.Count > 10000 && tela.Achadas[0].Raiz == Conta.Atual.chegadas.Last()
                && tela.Achadas.Take(10).All(c => Colecao.Tenho(c.Id) > 0), $"{tela.Achadas.Count} cartas, primeira {tela.Achadas[0].Nome}");
            int Baloes() => tela.NaGrade.Sum(c => c.Rect.GetComponentsInChildren<Image>(false).Count(i => i.name == "nova"));
            var baloes = Baloes();
            Verificar("as novas tem o balao", baloes > 3, baloes.ToString());
            yield return Foto("inicio_novas");
            tela.Ver(tela.Achadas[0].Id, null);
            yield return Assentar();
            Verificar("abrir a carta tira o balao dela", !Conta.Atual.novas.Contains(tela.Achadas[0].Id) && Baloes() <= baloes, $"{baloes} e {Baloes()}");
            var semDono = tela.Achadas.SkipWhile(c => Colecao.Tenho(c.Id) > 0).ToList();
            Verificar("as outras vao do lancamento mais novo ao mais antigo", semDono.Zip(semDono.Skip(1), (a, b) => a.Lancamento >= b.Lancamento).All(ok => ok), $"{semDono[0].Nome} a {semDono.Last().Nome}");
            Verificar("salva", editor.Salvar() && new Deck(Program.deckPath + "Incompleto" + Program.ydkExpansion).Main.Contains(70095154), null);
            Program.instance.ExitCurrentServant();
            yield return new WaitForSecondsRealtime(2f);

            // Duelo: recusado com o deck incompleto, aceito com o completo.
            Program.instance.ShiftToServant(Program.instance.menu);
            yield return new WaitForSecondsRealtime(1f);
            Program.instance.menu.OnSolo();
            yield return new WaitForSecondsRealtime(1.5f);
            Program.instance.solo.Launch("Name='Mokey Mokey' Deck='MokeyMokey' Dialog=Mokey.PT", false, true, false);
            var limite = Time.realtimeSinceStartup + 20f;
            while (Time.realtimeSinceStartup < limite && (!Program.instance.room.showing || Room.players[Room.selfType] == null))
                yield return null;
            yield return new WaitForSecondsRealtime(1.5f);
            Program.instance.room.OnReady();
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Foto("inicio_duelo_recusado");
            Verificar("deck incompleto nao duela", Qualquer() != null && !Room.players[Room.selfType].ready, null);
            FecharAviso();
            yield return new WaitForSecondsRealtime(1f);
            Verificar("aviso de incompleto fecha no botao", Qualquer() == null, null);
            // Completo, mas com um card proibido que o jogador tem.
            Colecao.Entregar(55144522, 1);
            var proibido = new Deck(Program.deckPath + "Destiny HERO" + Program.ydkExpansion);
            proibido.Main.Add(55144522);
            proibido.Save("Proibido", DateTime.Now, false);
            Config.Set("DeckInUse", "Proibido");
            Program.instance.room.OnReady();
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Foto("inicio_duelo_proibido");
            Verificar("deck com card proibido nao duela", Program.instance.ui_.popup.childCount == 1 && !Room.players[Room.selfType].ready, null);
            FecharAviso();
            yield return new WaitForSecondsRealtime(1f);
            Verificar("aviso de proibido fecha no botao", Qualquer() == null, null);
            Config.Set("DeckInUse", "Destiny HERO");
            Program.instance.room.OnReady();
            yield return new WaitForSecondsRealtime(1.5f);
            Verificar("deck completo fica pronto", Room.players[Room.selfType] != null && Room.players[Room.selfType].ready, null);
            yield return Foto("inicio_duelo_pronto");
        }

        // A abertura inteira, com foto em cada etapa e o tempo de cada quadro.
        IEnumerator Encenar(TelaLoja loja, string nome, bool pular)
        {
            var fim = Time.realtimeSinceStartup + 25f;
            while (loja.Cena == null && Time.realtimeSinceStartup < fim)
                yield return null;
            Verificar(nome + ": a cena abre", loja.Cena != null, null);
            if (loja.Cena == null)
                yield break;
            var cena = loja.Cena;
            yield return new WaitForSecondsRealtime(0.55f);
            yield return Foto(nome + "_00_entrada");
            var quadros = new List<float>();
            var vistas = new HashSet<OmniDeck.Decks.EstadoAbertura>();
            fim = Time.realtimeSinceStartup + 60f;
            while (cena.Estado != OmniDeck.Decks.EstadoAbertura.Finished && Time.realtimeSinceStartup < fim)
            {
                var estado = cena.Estado;
                if (vistas.Add(estado))
                {
                    yield return new WaitForSecondsRealtime(estado == OmniDeck.Decks.EstadoAbertura.CardSpecialEffect ? 0.55f : estado == OmniDeck.Decks.EstadoAbertura.PackIntro ? 1.4f : 0.08f);
                    yield return Foto($"{nome}_{(int)estado:00}_{estado}");
                }
                if (cena.EsperaToque || estado == OmniDeck.Decks.EstadoAbertura.CardReveal)
                    cena.Confirmar();
                if (estado == OmniDeck.Decks.EstadoAbertura.ResultPresentation && cena.Pacote == 0 && pular)
                {
                    cena.Pular();
                    pular = false;
                    var abertas = 0;
                    for (var n = 0; n < (nome == "abertura_procurada" ? 30 : 12); n++)
                    {
                        var ate = Time.realtimeSinceStartup + 0.38f;
                        while (Time.realtimeSinceStartup < ate)
                        {
                            if (cena.Estado is OmniDeck.Decks.EstadoAbertura.PackOpening or OmniDeck.Decks.EstadoAbertura.CardsEmerging)
                                abertas += cena.Cartas.Count(c => c.Visivel && c.FrenteVisivel);
                            yield return null;
                            quadros.Add(Time.unscaledDeltaTime * 1000f);
                        }
                        yield return Foto($"{nome}_pulando_{n:00}");
                    }
                    Verificar(nome + ": nenhuma carta aparece aberta antes da hora", abertas == 0, abertas.ToString());
                }
                yield return null;
                quadros.Add(Time.unscaledDeltaTime * 1000f);
            }
            yield return new WaitForSecondsRealtime(2.5f);
            yield return Foto(nome + "_99_resultado");
            var artes = loja.GetComponent<OmniDeck.Decks.ArteDasCartas>();
            var semImagem = cena.GetComponentsInChildren<UnityEngine.UI.RawImage>().Count(i => i.texture == artes.Verso || i.texture == null);
            Verificar(nome + ": toda carta tem imagem", semImagem == 0 && artes.Prontas > 0, semImagem + " sem imagem, " + artes.Prontas + " lidas");
            Verificar(nome + ": o resumo mostra a procurada ou diz que ela nao saiu", nome != "abertura_procurada" || cena.NomeProcurada.Length > 0 && cena.Titulo.Contains(cena.NomeProcurada) && cena.Evidenciada == cena.Cartas.Any(c => c.Visivel && c.Dados.Procurada), cena.Titulo);
            // Clicar em uma carta abre os detalhes dela, como no deck; fechar nao fecha o resumo.
            var vista = cena.Viradas.Last();
            var naEntrada = (RectTransform)cena.Entrada.transform;
            var clique = Ponteiro();
            clique.position = RectTransformUtility.WorldToScreenPoint(cena.GetComponentInParent<Canvas>().rootCanvas.worldCamera, naEntrada.TransformPoint(new Vector3(vista.Pos.x - 960f, 540f - vista.Pos.y, 0f)));
            clique.pointerPressRaycast = new RaycastResult { module = cena.GetComponentInParent<GraphicRaycaster>() };
            ExecuteEvents.Execute(cena.Entrada.gameObject, clique, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(cena.Entrada.gameObject, clique, ExecuteEvents.pointerClickHandler);
            yield return new WaitForSecondsRealtime(0.8f);
            var detalhes = Program.instance.ui_.cardDetail;
            Verificar(nome + ": clicar na carta abre os detalhes", detalhes.showing, CardsManager.Get(vista.Dados.CartaId).Name);
            yield return Foto(nome + "_99b_detalhes");
            detalhes.Hide();
            yield return new WaitForSecondsRealtime(0.4f);
            Verificar(nome + ": fechar os detalhes volta ao resumo", !detalhes.showing && loja.Cena == cena && cena.Estado == OmniDeck.Decks.EstadoAbertura.Finished, null);
            quadros.Sort();
            Verificar(nome + ": chega ao resultado, na ordem", cena.Estado == OmniDeck.Decks.EstadoAbertura.Finished && cena.ForaDeOrdem == 0, $"mediana {quadros[quadros.Count / 2]:0.0} ms, 95% ate {quadros[(int)(quadros.Count * 0.95f)]:0.0} ms por quadro");
            cena.Voltar();
            yield return new WaitForSecondsRealtime(0.4f);
            Verificar(nome + ": volta para o booster", loja.Cena == null && loja.CamadaAberta, null);
        }

        /// <summary>Um Enter de verdade no teclado, mesmo com a janela do teste sem foco.</summary>
        static IEnumerator TeclaEnter()
        {
            var teclado = UnityEngine.InputSystem.Keyboard.current;
            UnityEngine.InputSystem.InputSystem.settings.backgroundBehavior = UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(teclado, new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.Enter));
            yield return new WaitForSecondsRealtime(0.15f);
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(teclado, new UnityEngine.InputSystem.LowLevel.KeyboardState());
            yield return new WaitForSecondsRealtime(0.4f);
        }

        IEnumerator SoColecao()
        {
            var home = Program.instance.menu.Home;
            home.Mostrar();
            Conta.Atual.moedas = 5000;
            Boosters.Comprar(Boosters.Todos[0], 10, out _);
            var colecao = Program.instance.colecao;
            yield return Abrir(home, "abrir_colecao", colecao);
            for (var n = 0; n < 3; n++)
            {
                yield return Clicar(colecao.Botoes.Where(b => b.name.StartsWith("Booster_")).ElementAt(n));
                do
                {
                    yield return Conferir(colecao, $"colecao_{n}_{colecao.Folha}");
                    if (n == 0 && colecao.Folha == 0)
                        Mapa(colecao);
                    var folha = colecao.Folha;
                    var proxima = colecao.Botoes.FirstOrDefault(b => b.name == "Proxima"); // booster pequeno cabe em uma pagina
                    if (proxima == null)
                        break;
                    yield return Clicar(proxima);
                    if (colecao.Folha <= folha)
                        break;
                } while (true);
                Program.instance.ExitCurrentServant();
                yield return new WaitForSecondsRealtime(0.5f);
            }
        }

        // Varre a tela a cada 8 px: todo ponto dentro de um botao precisa chegar nele.
        void Mapa(TelaBase tela)
        {
            var camera = tela.GetComponentInParent<Canvas>().rootCanvas.worldCamera;
            var botoes = tela.Botoes.ToList();
            var lista = new List<RaycastResult>();
            var furos = new List<string>();
            var total = 0;
            for (var y = 4; y < Screen.height; y += 8)
                for (var x = 4; x < Screen.width; x += 8)
                {
                    var ponto = new Vector2(x, y);
                    var dono = botoes.FirstOrDefault(b => RectTransformUtility.RectangleContainsScreenPoint((RectTransform)b.transform, ponto, camera));
                    if (dono == null)
                        continue;
                    total++;
                    EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = ponto }, lista);
                    if (lista.Count == 0 || lista[0].gameObject.GetComponentInParent<BotaoKit>() != dono)
                        furos.Add($"{x},{Screen.height - y} {dono.name}");
                }
            Verificar("todos os pontos dos botoes recebem o clique", furos.Count == 0, $"{furos.Count} de {total}: {string.Join(" | ", furos.Take(60))}");
        }

        IEnumerator Aparencia(HomeTela home)
        {
            home.Acionar(home.Elementos.First(e => e.acao == "abrir_configuracoes"));
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Foto("configuracoes");
            var atalho = Program.instance.setting.Manager.GetElement<SelectionToggle_Setting>("Page5 Expansions");
            ExecuteEvents.Execute(atalho.gameObject, Ponteiro(), ExecuteEvents.pointerClickHandler);
            yield return new WaitForSecondsRealtime(2f);
            Verificar("Animacoes mostra as velocidades nas configuracoes", Program.instance.setting.showing && !Program.instance.cutin.showing, null);
            yield return Foto("animacoes");


            var aparencia = Program.instance.appearance;
            aparencia.SwitchCondition(Appearance.Condition.Duel);
            Program.instance.ShiftToServant(aparencia);
            yield return new WaitForSecondsRealtime(1f);
            aparencia.ShowItems("Protector");
            yield return new WaitForSecondsRealtime(3f);
            yield return Foto("aparencia_protetores");
            var itens = aparencia.GetComponentsInChildren<SelectionToggle_AppearanceItem>().ToList();
            var preso = itens.First(i => !Cosmeticos.Possui(i.itemID));
            var atual = Config.Get("DuelProtector0", "");
            ExecuteEvents.Execute(preso.gameObject, Ponteiro(), ExecuteEvents.pointerClickHandler);
            yield return new WaitForSecondsRealtime(1.2f);
            yield return Foto("aparencia_bloqueado");
            Verificar("item bloqueado nao e aplicado", Config.Get("DuelProtector0", "") == atual, preso.itemName);
            var janela = Janela();
            Verificar("item bloqueado oferece a compra", janela != null, null);
            Confirmar();
            yield return new WaitForSecondsRealtime(1f);
            Verificar("comprar aplica o item", Config.Get("DuelProtector0", "") == preso.itemID.ToString(), null);
            yield return Foto("aparencia_comprado");
        }

        static Transform Qualquer() => Program.instance.ui_.popup.childCount > 0 ? Program.instance.ui_.popup.GetChild(Program.instance.ui_.popup.childCount - 1) : null;

        static MDPro3.UI.Popup.PopupYesOrNo Janela() => Program.instance.ui_.popup.GetComponentInChildren<MDPro3.UI.Popup.PopupYesOrNo>();

        static void FecharAviso()
        {
            var aviso = Program.instance.ui_.popup.GetComponentInChildren<MDPro3.UI.Popup.PopupConfirm>();
            if (aviso != null)
                ExecuteEvents.Execute(aviso.GetComponent<YgomSystem.ElementSystem.ElementObjectManager>().GetElement("DecideButton"), Ponteiro(), ExecuteEvents.pointerClickHandler);
        }

        // Clica no botao Confirmar da janela aberta, como o jogador faria.
        static void Confirmar()
        {
            var janela = Janela();
            if (janela != null)
                ExecuteEvents.Execute(janela.GetComponent<YgomSystem.ElementSystem.ElementObjectManager>().GetElement("DecideButton"), Ponteiro(), ExecuteEvents.pointerClickHandler);
        }

        IEnumerator Abrir(HomeTela home, string acao, TelaBase tela)
        {
            home.Acionar(home.Elementos.First(e => e.acao == acao));
            yield return new WaitForSecondsRealtime(1.2f);
            Verificar("abre " + acao, tela.showing, null);
        }

        IEnumerator Voltar()
        {
            Program.instance.ExitCurrentServant();
            yield return new WaitForSecondsRealtime(1.1f);
            Verificar("volta para a home", Program.instance.menu.showing, null);
        }

        IEnumerator Aba(TelaBase tela, int aba, string nome)
        {
            yield return Clicar(tela.Botoes.First(b => b.name == "Aba" + aba));
            yield return Conferir(tela, nome);
        }

        IEnumerator Imagens(TelaBase tela)
        {
            var limite = Time.realtimeSinceStartup + 20f;
            while (tela.Carregando && Time.realtimeSinceStartup < limite)
                yield return null;
            var apagadas = tela.GetComponentsInChildren<Graphic>(false).Where(g => (g.name == "Item" || g.name == "Arte" || g.name == "Carta") && (!g.enabled || g is RawImage r && r.texture == MDPro3.TextureManager.Verso)).ToList();
            Verificar("imagens carregadas", !tela.Carregando && apagadas.Count == 0, string.Join(",", apagadas.Select(g => g.transform.parent.name)));
        }

        // Foto, imagens, texto cortado, foco pelas setas e clique de verdade chegando em cada botao.
        IEnumerator Conferir(TelaBase tela, string nome)
        {
            yield return null;
            yield return Imagens(tela);
            yield return Foto(nome);
            var botoes = tela.Botoes.Where(b => b.IsInteractable()).ToList();
            var vistos = new HashSet<BotaoKit> { botoes[0] };
            var fila = new Queue<BotaoKit>(vistos);
            while (fila.Count > 0)
            {
                var atual = fila.Dequeue();
                foreach (var direcao in new[] { Vector2.left, Vector2.right, Vector2.up, Vector2.down })
                {
                    var novo = tela.Vizinho(atual, direcao);
                    if (novo != null && vistos.Add(novo))
                        fila.Enqueue(novo);
                }
            }
            Verificar(nome + ": teclado alcanca todos", vistos.Count == botoes.Count, $"{vistos.Count} de {botoes.Count} {string.Join(",", botoes.Except(vistos).Select(b => b.name))}");
            var camera = tela.GetComponentInParent<Canvas>().rootCanvas.worldCamera;
            var cobertos = botoes.Select(b =>
            {
                var rect = (RectTransform)b.transform;
                var lista = new List<RaycastResult>();
                // Fora do centro exato: na diagonal do retangulo a Unity erra um pixel, e o centro cai em cima dela.
                EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = Vector2Int.RoundToInt(RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center + Vector2.right * rect.rect.width * 0.1f))) }, lista);
                if (lista.Count > 0 && lista[0].gameObject.GetComponentInParent<BotaoKit>() == b)
                    return null;
                return $"{b.name} atras de {(lista.Count == 0 ? "nada" : lista[0].gameObject.name + "/" + lista[0].gameObject.transform.parent?.name + "/" + lista[0].gameObject.transform.root.name)}";
            }).Where(t => t != null).ToList();
            Verificar(nome + ": mouse alcanca todos", cobertos.Count == 0, string.Join(",", cobertos));
            var cortados = tela.GetComponentsInChildren<TMPro.TextMeshProUGUI>(false).Where(t => t.isTextTruncated).Select(t => t.text).ToList();
            Linha($"     {nome}: textos cortados {cortados.Count} {string.Join(" | ", cortados.Take(6))}");
        }

        static PointerEventData Ponteiro() => new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };

        IEnumerator Clicar(BotaoKit botao)
        {
            ExecuteEvents.Execute(botao.gameObject, Ponteiro(), ExecuteEvents.pointerClickHandler);
            yield return new WaitForSecondsRealtime(0.25f);
        }

        #endregion

        /// <summary>Le a imagem de cada item a venda: nada pode ser vendido sem ter o que mostrar.</summary>
        // Os dois modos de tela, na configuracao de verdade.
        IEnumerator ModosDeTela()
        {
            var monitor = Screen.mainWindowDisplayInfo;
            Config.Set("TamanhoDaJanela", string.Empty);
            IEnumerator Medir(string nome, bool cheia, int w, int h)
            {
                yield return new WaitForSecondsRealtime(1.5f);
                Verificar(nome, Screen.width == w && Screen.height == h && Screen.fullScreenMode == (cheia ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed), $"{Screen.width}x{Screen.height} {Screen.fullScreenMode}; monitor {monitor.width}x{monitor.height}");
            }
            ModoDeTela.PorJanela();
            var padrao = monitor.width >= 1600 && monitor.height >= 900;
            yield return Medir("janela abre em 1600x900", false, padrao ? 1600 : ModoDeTela.DaJanela.x, padrao ? 900 : ModoDeTela.DaJanela.y);
            Program.instance.ShowSubServant(Program.instance.setting);
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Foto("tela_janela");
            ModoDeTela.PorTelaCheia();
            yield return Medir("tela cheia ocupa o monitor", true, monitor.width, monitor.height);
            yield return Foto("tela_cheia");
            ModoDeTela.PorJanela(new Vector2Int(1280, 720));
            yield return Medir("tamanho escolhido", false, 1280, 720);
            ModoDeTela.Alternar();
            yield return Medir("alternar vai para a tela cheia", true, monitor.width, monitor.height);
            ModoDeTela.Alternar();
            yield return Medir("volta para a ultima janela", false, 1280, 720);
            Verificar("tamanho guardado", Config.Get("TamanhoDaJanela", "") == "1280x720" && Config.Get("ScreenMode", "") == "2", Config.Get("TamanhoDaJanela", ""));
            yield return Foto("tela_janela_1280");
        }

        // Loja e abertura, com capas de varios formatos: pacote, caixa e pacote sem capa.
        IEnumerator SoLoja()
        {
            Conta.Atual.moedas = 50000;
            var home = Program.instance.menu.Home;
            home.Mostrar();
            var loja = Program.instance.loja;
            yield return Abrir(home, "abrir_loja", loja);
            yield return Conferir(loja, "loja_boosters");
            yield return Clicar(loja.Botoes.First(b => b.name == "Regiao_OCG"));
            yield return Conferir(loja, "loja_ocg");
            Verificar("filtro OCG", loja.Botoes.Where(b => b.name.StartsWith("Booster_")).All(b => Boosters.Todos.First(x => "Booster_" + x.id == b.name).regiao == "OCG"), null);
            yield return Clicar(loja.Botoes.First(b => b.name == "Regiao_"));
            var campo = loja.GetComponentInChildren<TMPro.TMP_InputField>();
            campo.ActivateInputField();
            campo.text = "legend of blue";
            yield return new WaitForSecondsRealtime(1f);
            campo = loja.GetComponentInChildren<TMPro.TMP_InputField>();
            Verificar("a busca continua no campo", campo.isFocused && campo.text == "legend of blue", campo.text);
            yield return Conferir(loja, "loja_busca");
            Verificar("a busca acha o pacote", loja.Botoes.Count(b => b.name.StartsWith("Booster_")) is > 0 and < 10, null);
            campo.DeactivateInputField();
            var vez = 0;
            foreach (var booster in new[] { Boosters.Todos.First(b => b.codigo == "LOB"), Boosters.Todos.First(b => File.Exists("Data/pack/capas/" + b.id + "-pacote.jpg")), Boosters.Todos.First(b => b.id == "previa-paso") })
            {
                if (booster == null)
                    continue;
                loja.MostrarBooster(booster);
                yield return null;
                yield return Foto("loja_carregando_" + vez);
                yield return Imagens(loja);
                yield return Foto("loja_aberto_" + vez);
                yield return Clicar(loja.Botoes.First(b => b.name == (vez == 1 ? "Abrir10" : "Abrir1")));
                yield return Encenar(loja, "abertura_" + vez, vez == 1);
                vez++;
            }

            // Com 3 copias de tudo, o booster inteiro vira essencia.
            var repetido = Boosters.Todos.First(b => b.codigo == "LOB");
            foreach (var carta in repetido.cartas)
                Conta.Atual.cartas[carta.id] = 3;
            Conta.Atual.raridades.Clear();
            Conta.Alterar();
            loja.MostrarBooster(repetido);
            yield return Imagens(loja);
            var (essencias, moedas, copias) = (Conta.Atual.essencias.Values.Sum(), Conta.Atual.moedas, Conta.Atual.cartas.Values.Sum());
            yield return Clicar(loja.Botoes.First(b => b.name == "Abrir1"));
            Verificar("9 repetidas viram 90 essencias", Conta.Atual.essencias.Values.Sum() == essencias + 90 && Conta.Atual.moedas == moedas - Boosters.PrecoUm && Conta.Atual.cartas.Values.Sum() == copias,
                string.Join(" ", Conta.Atual.essencias.Select(e => e.Key + " " + e.Value)));
            yield return Encenar(loja, "abertura_repetidas", false);
            yield return Foto("loja_aviso_essencias");
        }

        IEnumerator Itens()
        {
            var inicio = Time.realtimeSinceStartup;
            foreach (var tipo in Cosmeticos.Tipos)
            {
                var lista = Cosmeticos.Lista(tipo);
                var faltam = new List<int>();
                var semNome = 0;
                foreach (var item in lista)
                {
                    if (string.IsNullOrWhiteSpace(item.name) || item.name == Items.nullString)
                        semNome++;
                    if (tipo == Items.ItemType.Protector)
                    {
                        if (!Directory.Exists(Program.root + "MasterDuel/Protector/" + item.id))
                            faltam.Add(item.id);
                        continue;
                    }
                    var leitura = Program.items.LoadItemIconAsync(item.id.ToString(), Items.ItemType.Unknown);
                    while (leitura.MoveNext())
                        yield return null;
                    if (leitura.Current == null)
                        faltam.Add(item.id);
                }
                Verificar($"imagens de {tipo}", faltam.Count == 0, $"{lista.Count} itens, {semNome} sem nome nos dados; faltam {string.Join(",", faltam)}");
            }
            Linha($"tempo {Time.realtimeSinceStartup - inicio:0} s");
        }

        #region Duelo

        /// <summary>Joga um duelo inteiro contra a IA pelo servidor local, respondendo no lugar do jogador.</summary>
        // Gemini Elf: tem arte internacional que so o OmniDeck conhece.
        const int ComArteNossa = 69140098, SemTerOverFrame = 63928794;

        IEnumerator Duelo(bool soFotos = false, bool janelas = false, bool opcoes = false)
        {
            var banco = Decks.BancoDoJogo.Obter();
            while (!banco.IsCompleted)
                yield return null;
            var deck = new StringBuilder("#main\n");
            // Deck dentro da lista: a sala recusa carta proibida e mais de 3 copias.
            var usados = new[] { 70095154, 54343893, 33911264, 69140098, 43096270 } // Cyber Dragon, Vice Dragon, Solar Wind Jammer, Gemini Elf, Alexandrite Dragon
                .Concat(janelas ? new[] { 69162969, 79759861, 89631139, 46986414, 70781052, 74677422, 39111158, 38999506, 6368038 } // pedem descarte: Lightning Vortex, Tribute to the Doomed; e monstros que ficam na mao
                    : new[] { 65367484, 45894482, 46130346, 19523799, 76103675, 73134081, 56260110, 45311864, 8842266 }).ToArray(); // Photon Slasher, Gilasaurus e magias de dano
            // Sem embaralhar, as cartas saem na ordem do arquivo: o que o teste precisa ver nao depende de sorte.
            var primeiras = opcoes ? new[] { 8842266 } // escolha entre dois efeitos
                : janelas ? new[] { 33911264, 89631139, 46986414, 74677422, 39111158, 38999506, 70781052, 6368038, 69162969 } // Solar Wind Jammer (posicao e efeito obrigatorio), sete que ficam na mao (limite), Lightning Vortex (descarte)
                : new int[0];
            foreach (var id in primeiras)
                deck.Append(id).Append('\n');
            foreach (var id in usados)
                for (var i = primeiras.Count(p => p == id); i < (opcoes && id == 8842266 ? 2 : 3); i++)
                    deck.Append(id == ComArteNossa && i == 0 ? Decks.BancoDoJogo.Obter().Result.Todas.First(c => c.Raiz == id && c.ArteExtra).Id : id).Append('\n');
            var arquivo = Program.deckPath + DeckDeTeste + Program.ydkExpansion;
            File.WriteAllText(arquivo, deck + "#extra\n!side\n");
            foreach (var id in usados)
                Conta.Atual.cartas[id] = 3;
            Colecao.Esquecer();
            Verificar("deck de teste segue a lista", Colecao.SegueLista(new Deck(arquivo)), null);
            Config.Set("DeckInUse", DeckDeTeste);
            var vozes = Argumento("-passo") == "vozes";
            var vozAntes = Config.GetBool("DuelVoice", false);
            if (vozes)
                Conta.Atual.personagem = "yusei_fudo";
            if (vozes)
                Config.SetBool("DuelVoice", true);
            var antes = Resumo();
            Linha("antes: " + antes);
            Program.instance.menu.OnSolo();
            yield return new WaitForSecondsRealtime(1.5f);
            Program.instance.solo.Launch("Name='Mokey Mokey' Deck='MokeyMokey' Dialog=Mokey.PT", false, true, opcoes || janelas);

            var duelo = Program.instance.ocgcore;
            var fim = typeof(OcgCore).GetField("duelEnded", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            var fila = typeof(OcgCore).GetField("packages", BindingFlags.Instance | BindingFlags.NonPublic);
            var todos = typeof(OcgCore).GetField("allPackages", BindingFlags.Instance | BindingFlags.NonPublic);
            var turnos = typeof(OcgCore).GetField("turns", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            var limite = Time.realtimeSinceStartup + float.Parse(Argumento("-limite") ?? "200");
            var respondida = -1;
            var comecou = false;
            while (Time.realtimeSinceStartup < limite)
            {
                yield return new WaitForSecondsRealtime(0.25f);
                if (!comecou)
                    Confirmar();
                if (Program.instance.room.showing && !duelo.showing)
                {
                    if (Room.players[Room.selfType] != null && !Room.players[Room.selfType].ready)
                        Program.instance.room.OnReady();
                    else if (Room.isHost && Room.players[0] != null && Room.players[1] != null && Room.players[0].ready && Room.players[1].ready)
                        TcpHelper.CtosMessage_HsStart();
                    yield return new WaitForSecondsRealtime(0.5f);
                    continue;
                }
                if (!duelo.showing)
                    continue;
                if (!comecou)
                    yield return Foto("duelo_inicio");
                comecou = true;
                if (vozes && (AudioManager.falasTocadas >= 5 || (bool)fim.GetValue(duelo) && (int)turnos.GetValue(duelo) > 0))
                    break;
                if ((bool)fim.GetValue(duelo) && (int)turnos.GetValue(duelo) > 0)
                    break;
                var lista = (List<Package>)todos.GetValue(duelo);
                if (((List<Package>)fila.GetValue(duelo)).Count > 0 || lista.Count == 0 || lista.Count - 1 == respondida)
                    continue;
                if (soFotos)
                {
                    yield return Nitidez();
                    break;
                }
                if (opcoes && lista[lista.Count - 1].Function == (int)GameMessage.SelectOption)
                {
                    yield return EscolherEfeito(lista);
                    yield break;
                }
                if (janelas && (lista[lista.Count - 1].Function is (int)GameMessage.SelectPosition or (int)GameMessage.SelectCard || Obrigatorio(lista[lista.Count - 1])))
                {
                    var qual = (GameMessage)lista[lista.Count - 1].Function;
                    yield return Escolher(qual, lista);
                    if (descarte > 0 && posicao > 0 && limiteDaMao > 0 && obrigatorio > 0)
                        break;
                    continue;
                }
                if (!viuMao && lista[lista.Count - 1].Function == (int)GameMessage.SelectIdleCmd)
                {
                    viuMao = true;
                    var naMao = duelo.cards.Count(c => c.p.controller == 0 && (c.p.location & (uint)CardLocation.Hand) > 0);
                    var turnoAgora = (int)turnos.GetValue(duelo);
                    Verificar("mao inicial de 5, e 1 compra so para quem nao comeca", naMao == (turnoAgora == 1 ? 5 : 6), $"{naMao} cards no turno {turnoAgora}");
                }
                // O proprio jogo responde sozinho a parte das perguntas: espera para nao responder duas vezes.
                var quantos = lista.Count;
                yield return new WaitForSecondsRealtime(0.35f);
                if (lista.Count != quantos)
                    continue;
                var resposta = Responder(lista[quantos - 1], !janelas && (Contar(lista).especial > 0 || (int)turnos.GetValue(duelo) > 6));
                respondida = quantos - 1;
                if (resposta != null)
                    duelo.SendReturn(resposta);
                // A resposta vai direto ao motor: a janela que ela atende precisa fechar junto.
                if (resposta != null && duelo.currentPopup != null)
                {
                    duelo.currentPopup.whenQuitDo = null;
                    duelo.currentPopup.Hide();
                }
                Rosa(false);
            }
            if (vozes)
            {
                Verificar("cada lado com a sua voz", VoiceHelper.hero == (Perfil.Personagens.De(Conta.Atual.personagem)?.voz ?? VoiceHelper.defaultCharacter), VoiceHelper.hero + " x " + VoiceHelper.rival);
                foreach (var q in Perfil.Personagens.Todos.Where(q => q.voz != null))
                    if (!Directory.Exists(VoiceHelper.voicePath + "v" + q.voz) || !File.Exists(VoiceHelper.jsonPath + "ja-JP/voice/V" + q.voz + ".json"))
                        Verificar("voz de " + q.nome, false, q.voz);
                Verificar("personagens com voz", Perfil.Personagens.Todos.Count(q => q.voz != null) >= 60, Perfil.Personagens.Todos.Count(q => q.voz != null).ToString());
                Config.SetBool("DuelVoice", vozAntes);
                yield return Foto("duelo_vozes");
                Verificar("as falas dos personagens tocam no duelo", AudioManager.falasTocadas >= 5, AudioManager.falasTocadas + " falas");
                yield break;
            }
            if (janelas)
            {
                Verificar("testou as configuracoes sobre a janela", viuConfiguracoes, null);
                Verificar("testou descarte, posicao, limite da mao e efeito obrigatorio", descarte > 0 && posicao > 0 && limiteDaMao > 0 && obrigatorio > 0, $"{descarte}, {posicao}, {limiteDaMao} e {obrigatorio}");
                PhaseButtonHandler.SetHint();
                yield return new WaitForSecondsRealtime(1f);
                Rosa(true);
                yield return Foto("janelas_fim");
            }
            if (opcoes)
                Verificar("a janela de efeitos apareceu", false, null);
            if (soFotos || janelas || opcoes)
                yield break;
            yield return new WaitForSecondsRealtime(2f);
            yield return Foto("duelo_fim");
            var depois = Resumo();
            var real = Contar((List<Package>)todos.GetValue(duelo));
            Linha($"depois: {depois}; mensagens do duelo {real}; turnos {turnos.GetValue(duelo)}");
            Verificar("duelo terminou", (bool)fim.GetValue(duelo), null);
            Verificar("duelo contou uma vez", De(Evento.Duelo) == 1, De(Evento.Duelo).ToString());
            Verificar("vitoria so conta se venceu", De(Evento.Vitoria) == real.vitoria, null);
            Verificar("especiais, efeitos e dano iguais aos do duelo", real.especial > 0 && real.efeito > 0 && real.dano > 0
                && De(Evento.Especial) == real.especial && De(Evento.Efeito) == real.efeito && De(Evento.Dano) == real.dano, null);
            Verificar("progresso gravado no arquivo", File.ReadAllText(Conta.Caminho).Contains("\"s_duelo\": 1"), null);
            // Relatorio do deck: compara o arquivo com as mensagens do motor.
            var gravados = Decks.DiarioDuelos.Ler(RegistroDuelo.ArquivoDosDuelos, DeckDeTeste);
            Verificar("duelo gravado uma vez para o relatorio", gravados.Count == 1, gravados.Count.ToString());
            if (gravados.Count == 1)
            {
                var g = gravados[0];
                Linha($"relatorio: comecou {g.comecou}, venceu {g.venceu}, {g.turnos} turnos, mao {string.Join(",", g.mao)}, {g.jogadas.Count} jogadas, campos {string.Join(" ", g.campos.Select(c => $"{c.turno}:{c.ataque}"))}");
                Verificar("mao inicial de 5 cartas do deck", g.mao.Count == 5 && g.mao.All(c => usados.Contains(Colecao.Raiz(c))), string.Join(",", g.mao));
                Verificar("resultado e turnos do relatorio", g.venceu == (real.vitoria > 0) && g.turnos == (int)turnos.GetValue(duelo), null);
                Verificar("jogadas so no turno do jogador", g.jogadas.Count > 0 && g.jogadas.All(j => j.turno % 2 == (g.comecou ? 1 : 0)), null);
                Verificar("especiais do relatorio dentro das do duelo", g.jogadas.Count(j => j.tipo == Decks.TipoJogada.Especial) is var esp && esp > 0 && esp <= real.especial, null);
                Verificar("campo guardado com ataque", g.campos.Any(c => c.ataque > 0 && c.cartas.Count > 0), null);
            }
            File.Delete(arquivo);
        }

        static int De(Evento evento) => new[] { Ciclo.Semanal, Ciclo.Mensal }.SelectMany(Missoes.Lista).Where(m => m.evento == evento).Select(m => m.Progresso).DefaultIfEmpty(0).Max();
        static string Resumo() => string.Join(", ", Enum.GetValues(typeof(Evento)).Cast<Evento>().Select(e => $"{e} {De(e)}"));

        static byte[] Inteiro(int valor) => BitConverter.GetBytes(valor);

        // Conta direto nas mensagens do motor, sem passar pelo codigo das missoes.
        static (int especial, int efeito, int dano, int vitoria) Contar(List<Package> lista)
        {
            var duelo = Program.instance.ocgcore;
            int especial = 0, efeito = 0, dano = 0, vitoria = 0;
            foreach (var pacote in lista.ToArray())
            {
                var r = pacote.Data.reader;
                var posicao = r.BaseStream.Position;
                r.BaseStream.Seek(0, 0);
                switch ((GameMessage)pacote.Function)
                {
                    case GameMessage.SpSummoning: r.ReadInt32(); if (duelo.LocalPlayer(r.ReadByte()) == 0) especial++; break;
                    case GameMessage.Chaining: r.ReadInt32(); if (duelo.LocalPlayer(r.ReadByte()) == 0) efeito++; break;
                    case GameMessage.Damage: if (duelo.LocalPlayer(r.ReadByte()) != 0) dano += r.ReadInt32(); break;
                    case GameMessage.Win: if (duelo.LocalPlayer(r.ReadByte()) == 0) vitoria++; break;
                }
                r.BaseStream.Seek(posicao, 0);
            }
            return (especial, efeito, dano, vitoria);
        }

        // Efeito que o jogador e obrigado a ativar: o motor nao aceita recusa.
        static bool Obrigatorio(Package pacote)
        {
            if (pacote.Function != (int)GameMessage.SelectChain)
                return false;
            var r = pacote.Data.reader;
            r.BaseStream.Seek(1, 0); // jogador
            var quantas = r.ReadByte();
            r.BaseStream.Seek(9, SeekOrigin.Current); // especiais e as duas dicas
            for (var i = 0; i < quantas; i++)
            {
                r.ReadByte();
                if (r.ReadByte() != 0)
                    return true;
                r.BaseStream.Seek(12, SeekOrigin.Current); // carta, lugar e descricao
            }
            return false;
        }

        // Segura a Invocacao-Normal ate sair uma Especial: o Dragao Cibernetico exige campo vazio.
        static byte[] Responder(Package pacote, bool podeInvocar)
        {
            var r = pacote.Data.reader;
            r.BaseStream.Seek(0, 0);
            switch ((GameMessage)pacote.Function)
            {
                case GameMessage.SelectIdleCmd:
                {
                    r.ReadByte();
                    var opcoes = new int[6];
                    for (var i = 0; i < 6; i++)
                    {
                        opcoes[i] = r.ReadByte();
                        r.ReadBytes(opcoes[i] * (i == 5 ? 11 : 7));
                    }
                    var batalha = r.ReadByte() == 1;
                    foreach (var tipo in podeInvocar ? new[] { 5, 1, 0 } : new[] { 5, 1 }) // ativar, invocar por efeito, invocar
                        if (opcoes[tipo] > 0)
                            return Inteiro(tipo);
                    return Inteiro(batalha ? 6 : 7);
                }
                case GameMessage.SelectBattleCmd:
                {
                    r.ReadByte();
                    r.ReadBytes(r.ReadByte() * 11);
                    var ataques = r.ReadByte();
                    r.ReadBytes(ataques * 8);
                    var principal2 = r.ReadByte() == 1;
                    return Inteiro(ataques > 0 ? 1 : principal2 ? 2 : 3);
                }
                case GameMessage.SelectChain: return Inteiro(Obrigatorio(pacote) ? 0 : -1);
                case GameMessage.SelectEffectYn:
                case GameMessage.SelectYesNo:
                case GameMessage.SelectOption: return Inteiro(0);
                case GameMessage.SelectPosition: return Inteiro(1);
                case GameMessage.SelectPlace:
                case GameMessage.SelectDisfield:
                {
                    var jogador = r.ReadByte();
                    r.ReadByte();
                    var ocupadas = r.ReadUInt32();
                    for (var i = 0; i < 16; i++)
                        if ((ocupadas & (1u << i)) == 0)
                            return new[] { jogador, (byte)(i < 8 ? 4 : 8), (byte)(i % 8) };
                    return null;
                }
                case GameMessage.SelectCard:
                case GameMessage.SelectTribute:
                {
                    r.ReadByte();
                    r.ReadByte();
                    var minimo = r.ReadByte();
                    return new[] { minimo }.Concat(Enumerable.Range(0, minimo).Select(i => (byte)i)).ToArray();
                }
                default: return null;
            }
        }

        #endregion

        void Registrar(string mensagem, string pilha, LogType tipo)
        {
            if (tipo != LogType.Error && tipo != LogType.Exception)
                return;
            if (ensaiando) // erro provocado pelo proprio teste
            {
                provocados++;
                Linha("provocado: " + mensagem.Split('\n')[0]);
                return;
            }
            erros++;
            if (pilha.Contains(nameof(EconomiaAutoTeste)))
                Application.Quit(); // o proprio teste quebrou: nao adianta esperar o limite
            Linha("ERRO " + mensagem + " | " + pilha.Split('\n').FirstOrDefault());
        }

        int descarte, posicao, limiteDaMao, obrigatorio;
        bool viuConfiguracoes, viuMao;
        readonly HashSet<string> rosas = new HashSet<string>();

        // Material sem shader aparece como um quadrado rosa.
        void Rosa(bool detalhar)
        {
            foreach (var r in Program.instance.container_3D.GetComponentsInChildren<Renderer>(true))
            {
                var caminho = r.name;
                for (var t = r.transform.parent; t != null && t != Program.instance.container_3D; t = t.parent)
                    caminho = t.name + "/" + caminho;
                var materiais = r.sharedMaterials;
                foreach (var m in materiais)
                    if (r.enabled && !(r is ParticleSystemRenderer s && s.renderMode == ParticleSystemRenderMode.None) && (m == null || m.shader == null || !m.shader.isSupported || m.shader.name.Contains("InternalError")) && rosas.Add(caminho))
                        Linha($"ROSA {caminho} [{r.GetType().Name}] ativo {r.gameObject.activeInHierarchy}: {(m == null ? "sem material" : m.name + " / " + (m.shader == null ? "sem shader" : m.shader.name))}");
                if (r is ParticleSystemRenderer p && p.GetComponent<ParticleSystem>().trails.enabled && p.trailMaterial == null && rosas.Add(caminho + " trilha"))
                    Linha("ROSA trilha sem material: " + caminho);
                if (detalhar && caminho.ToLower().Contains("phasebutton"))
                    Linha($"botao: {caminho} ativo {r.gameObject.activeInHierarchy} ligado {r.enabled}: {string.Join(", ", materiais.Select(m => m == null ? "null" : m.name + " / " + m.shader.name + (m.shader.isSupported ? "" : " NAO SUPORTADO")))}");
            }
        }

        // A segunda opcao da Pocao do Homem Velho causa 800 de dano: o clique precisa chegar ao motor.
        IEnumerator EscolherEfeito(List<Package> lista)
        {
            var duelo = Program.instance.ocgcore;
            yield return new WaitForSecondsRealtime(2f);
            var janela = duelo.currentPopup as PopupDuelSelection;
            Verificar("janela de efeitos abriu", janela != null, null);
            if (janela == null)
                yield break;
            var botoes = janela.scrollRect.content.GetComponentsInChildren<Button>();
            Verificar("um botao para cada efeito", botoes.Length == 2, string.Join(" / ", botoes.Select(b => b.GetComponentInChildren<Text>().text)));
            ConferirOpcoes(janela, botoes);
            yield return Foto("efeitos");
            if (botoes.Length < 2)
                yield break;
            var dano = Contar(lista).dano;
            for (var i = 0; i < 2; i++) // o segundo clique nao pode mandar outra resposta
                ExecuteEvents.Execute(botoes[1].gameObject, Ponteiro(), ExecuteEvents.pointerClickHandler);
            var ate = Time.realtimeSinceStartup + 10f;
            while (Contar(lista).dano == dano && Time.realtimeSinceStartup < ate)
                yield return null;
            Verificar("o efeito escolhido aconteceu", Contar(lista).dano == dano + 800, $"{Contar(lista).dano - dano} de dano");
            yield return new WaitForSecondsRealtime(2f);
            Verificar("janela de efeitos sumiu", janela == null, null);
            yield return Foto("efeitos_depois");

            // Lista comprida, como a de tipos de monstro, com um texto longo: so confere o desenho, sem responder.
            var tipos = Enumerable.Range(0, 26).Select(i => StringHelper.GetUnsafe(1020 + i)).ToList();
            tipos[1] = CardsManager.Get(23064604).Str[1]; // a opcao mais comprida do banco de cartas, com 177 letras
            duelo.ShowPopupSelection(new List<string> { InterString.Get("宣言种族") }.Concat(tipos).ToList(), Enumerable.Range(0, 26).ToList());
            yield return new WaitForSecondsRealtime(2f);
            janela = duelo.currentPopup as PopupDuelSelection;
            Verificar("lista comprida abriu", janela != null, null);
            if (janela == null)
                yield break;
            botoes = janela.scrollRect.content.GetComponentsInChildren<Button>();
            ConferirOpcoes(janela, botoes.Take(3).ToArray());
            yield return Foto("tipos");
            janela.scrollRect.verticalNormalizedPosition = 0f;
            yield return new WaitForSecondsRealtime(0.5f);
            ConferirOpcoes(janela, botoes.Skip(23).ToArray());
            yield return Foto("tipos_fim");
            janela.Hide();
            yield return new WaitForSecondsRealtime(1f);
        }

        void ConferirOpcoes(PopupDuelSelection janela, Button[] botoes)
        {
            var quadro = Cantos(janela.scrollRect.viewport);
            var tela = new Rect(-1f, -1f, Screen.width + 2f, Screen.height + 2f);
            var fora = botoes.Where(b => { var c = Cantos((RectTransform)b.transform); return c.xMin < quadro.xMin - 1f || c.xMax > quadro.xMax + 1f || c.yMin < quadro.yMin - 1f || c.yMax > quadro.yMax + 1f || c.yMin < tela.yMin || c.yMax > tela.yMax; });
            var cortados = botoes.Select(b => b.GetComponentInChildren<Text>()).Where(t => t.cachedTextGenerator.characterCountVisible < t.text.Length);
            Verificar("opcoes inteiras dentro do quadro", !fora.Any(), $"{botoes.Length} opcoes");
            Verificar("textos das opcoes inteiros", !cortados.Any(), string.Join(" / ", cortados.Select(t => $"{t.cachedTextGenerator.characterCountVisible} de {t.text.Length} letras")));
        }

        // Escolhe pelos botoes da janela, como o jogador: ela precisa esperar a escolha e sumir depois dela.
        IEnumerator Escolher(GameMessage qual, List<Package> lista)
        {
            var duelo = Program.instance.ocgcore;
            var noFim = qual == GameMessage.SelectCard && duelo.phase == DuelPhase.End;
            var nome = qual == GameMessage.SelectPosition ? $"posicao{++posicao}" : qual == GameMessage.SelectChain ? $"obrigatorio{++obrigatorio}" : noFim ? $"limite{++limiteDaMao}" : $"descarte{++descarte}";
            var campoTurno = typeof(OcgCore).GetField("turns", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            var turno = (int)campoTurno.GetValue(duelo);
            var ate = Time.realtimeSinceStartup + 5f;
            if (qual == GameMessage.SelectChain)
            {
                // O efeito obrigatorio e perguntado no painel da direita, e nao em uma janela.
                while (!Perguntando && Time.realtimeSinceStartup < ate)
                    yield return null;
                Verificar(nome + ": a pergunta abriu", Perguntando, null);
                var havia = lista.Count;
                yield return new WaitForSecondsRealtime(3f);
                Verificar(nome + ": o duelo espera a escolha", lista.Count == havia && Perguntando, $"{lista.Count - havia} mensagens novas");
                if (obrigatorio == 1)
                    yield return Foto("janela_" + nome);
                if (!Perguntando)
                    yield break;
                Anuncios.EscolherPorNumero(0);
                yield return new WaitForSecondsRealtime(1.2f);
                Verificar(nome + ": a pergunta fechou e o duelo continuou", lista.Count > havia, null);
                yield break;
            }
            while (duelo.currentPopup == null && Time.realtimeSinceStartup < ate)
                yield return null;
            var janela = duelo.currentPopup;
            Verificar(nome + ": janela abriu", janela != null, null);
            if (janela == null)
                yield break;
            var quantos = lista.Count;
            yield return new WaitForSecondsRealtime(3f);
            if (noFim)
                Verificar(nome + ": descarta so o excesso, com o turno ainda aberto", janela is PopupDuelSelectCard e && e.monos.Count - e.min == 6 && (int)campoTurno.GetValue(duelo) == turno, $"{((PopupDuelSelectCard)janela).monos.Count} na mao, descarta {((PopupDuelSelectCard)janela).min}");
            yield return Foto("janela_" + nome);
            if (!viuConfiguracoes && duelo.description.showing) // no primeiro turno pode ainda nao haver carta no painel
            {
                viuConfiguracoes = true;
                Program.instance.ShowSubServant(Program.instance.setting);
                yield return new WaitForSecondsRealtime(1.5f);
                yield return Foto("configuracoes_no_duelo");
                Verificar("configuracoes escondem a carta", !duelo.description.showing, null);
                Program.instance.ExitCurrentServant();
                yield return new WaitForSecondsRealtime(1.5f);
                yield return Foto("configuracoes_fechadas");
                Verificar("janela da escolha volta ao fechar", janela != null && duelo.currentPopup == janela && Program.instance.currentSubServant == null, null);
            }
            Verificar(nome + ": o duelo espera a escolha", lista.Count == quantos && janela != null && duelo.currentPopup == janela, $"{lista.Count - quantos} mensagens novas");
            void Clique(Button b) => ExecuteEvents.Execute(b.gameObject, Ponteiro(), ExecuteEvents.pointerClickHandler);
            if (janela is PopupDuelPosition lados)
                Clique(posicao % 2 == 0 ? lados.btnPositionAttack : lados.btnPositionDefense); // a primeira em defesa, para sobreviver ate o efeito obrigatorio
            else if (janela is PopupDuelSelectCard cartas)
            {
                var caixa = Cantos(cartas.baseRect);
                var fora = cartas.monos.Count > 8 ? 0f : cartas.monos.Max(m => Cantos(m.cardFace.rectTransform).xMax) - caixa.xMax;
                var sobra = cartas.monos.Min(m => Cantos(m.cardFace.rectTransform).xMin) - caixa.xMin;
                Verificar(nome + ": cards dentro do quadro", fora <= 0f && sobra >= 0f, $"{cartas.monos.Count} cards; folga direita {-fora:0} px, esquerda {sobra:0} px");
                foreach (var m in cartas.monos.Skip(cartas.monos.Count - cartas.min))
                {
                    Clique(m.button);
                    yield return new WaitForSecondsRealtime(0.4f);
                }
                yield return Foto("janela_" + nome + "_escolhida");
                Clique(cartas.btnConfirm);
            }
            yield return new WaitForSecondsRealtime(1.2f);
            Verificar(nome + ": janela sumiu", janela == null, janela == null ? null : $"y {janela.window.anchoredPosition.y:0}, tempo {Time.timeScale}");
            Verificar(nome + ": o duelo continuou", lista.Count > quantos, null);
            if (noFim)
            {
                ate = Time.realtimeSinceStartup + 12f;
                while ((int)campoTurno.GetValue(duelo) == turno && Time.realtimeSinceStartup < ate)
                    yield return null;
                Verificar(nome + ": so depois do descarte o turno passa", (int)campoTurno.GetValue(duelo) == turno + 1, null);
            }
            yield return Foto("janela_" + nome + "_depois");
        }

        static Rect Cantos(RectTransform alvo)
        {
            var c = new Vector3[4];
            alvo.GetWorldCorners(c);
            var camera = alvo.GetComponentInParent<Canvas>().rootCanvas.worldCamera;
            Vector2 a = RectTransformUtility.WorldToScreenPoint(camera, c[0]), b = RectTransformUtility.WorldToScreenPoint(camera, c[2]);
            return Rect.MinMaxRect(a.x, a.y, b.x, b.y);
        }

        // A mesma mao com e sem o ajuste das texturas; recorte em PNG, sem perda.
        IEnumerator Nitidez()
        {
            yield return new WaitForSecondsRealtime(6f);
            foreach (var (nome, filtro, aniso, vies) in new[] { ("antes", FilterMode.Bilinear, 1, 0f), ("aniso", FilterMode.Trilinear, 8, 0f), ("vies05", FilterMode.Trilinear, 8, -0.5f), ("vies07", FilterMode.Trilinear, 8, -0.7f), ("vies12", FilterMode.Trilinear, 8, -1.2f) })
            {
                foreach (var t in Resources.FindObjectsOfTypeAll<Texture2D>().Where(t => t.name.StartsWith("Card_")))
                    (t.filterMode, t.anisoLevel, t.mipMapBias) = (filtro, aniso, vies);
                yield return new WaitForSecondsRealtime(0.5f);
                yield return new WaitForEndOfFrame();
                var tela = ScreenCapture.CaptureScreenshotAsTexture();
                int w = tela.width * 44 / 100, h = tela.height * 18 / 100, x0 = tela.width * 28 / 100;
                var recorte = new Texture2D(w, h, TextureFormat.RGB24, false);
                recorte.SetPixels(tela.GetPixels(x0, 0, w, h));
                recorte.Apply();
                File.WriteAllBytes(Path.Combine(pasta, "mao_" + nome + ".png"), recorte.EncodeToPNG());
                var pontos = recorte.GetPixels();
                var soma = 0f;
                for (var y = 0; y < h; y++)
                    for (var x = 1; x < w; x++)
                        soma += Mathf.Abs(pontos[y * w + x].grayscale - pontos[y * w + x - 1].grayscale);
                Linha($"nitidez {nome}: {soma / (w * h) * 1000f:0.00} ({tela.width}x{tela.height})");
                Destroy(recorte);
                Destroy(tela);
            }
        }

        IEnumerator Foto(string nome)
        {
            yield return new WaitForEndOfFrame();
            var textura = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(pasta, nome + ".jpg"), textura.EncodeToJPG(88));
            Destroy(textura);
        }

        void Verificar(string nome, bool certo, string detalhe) => Linha($"{(certo ? "OK   " : "FALHA")} {nome}{(string.IsNullOrEmpty(detalhe) ? "" : ": " + detalhe)}");

        void Linha(string texto)
        {
            relatorio.AppendLine(texto);
            File.WriteAllText(Path.Combine(pasta, "relatorio.txt"), relatorio.ToString());
        }
    }
}
