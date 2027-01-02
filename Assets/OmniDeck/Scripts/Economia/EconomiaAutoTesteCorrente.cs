using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using MDPro3;
using MDPro3.Net;
using MDPro3.UI;
using MDPro3.YGOSharp;
using MDPro3.YGOSharp.OCGWrapper.Enums;
using OmniDeck.Decks;
using OmniDeck.Duelo;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OmniDeck.Economia
{
    // Parte "corrente": a fila de mensagens do duelo nao pode parar. Passos: fichas, erros, efeitos, real, duelos.
    public partial class EconomiaAutoTeste
    {
        const int Leao = 72291078, FichaLeao = 72291079, Bode = 73915051, Raio = 12580477, Enterro = 81439173, Caveira = 70781052,
            Aranha = 98978921, Jarro = 83968380, Buraco = 53129443, Elfa = 43096270; // Alexandrite Dragon
        const int Mao = 2, Campo = 4, MagiaCampo = 8;

        bool ensaiando;
        int provocados;
        readonly List<string> falhasVistas = new List<string>();

        static T DoDuelo<T>(string nome) => (T)typeof(OcgCore).GetField(nome, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).GetValue(Program.instance.ocgcore);
        static List<Package> Fila => DoDuelo<List<Package>>("packages");
        static List<Package> Todas => DoDuelo<List<Package>>("allPackages");
        static bool Visivel(GameCard c) => c.model != null && c.model.activeInHierarchy && !c.Animando;
        static List<GameCard> Fichas(int dono) => Program.instance.ocgcore.cards.Where(c => c.p.controller == dono && c.p.location == Campo && c.GetData().HasType(CardType.Token)).ToList();
        static GameCard NoCampo(int codigo) => Program.instance.ocgcore.cards.FirstOrDefault(c => c.p.location == Campo && c.GetData().Id == codigo);
        static bool JanelaDeFalha => Program.instance.ocgcore.popup.Find("AvisoDeFalha") != null;

        IEnumerator Corrente()
        {
            var passo = Argumento("-passo") ?? "fichas";
            foreach (var lote in new[] { true, false })
            {
                Settings.Data.BatchMove = lote;
                var modo = lote ? " (BatchMove ligado)" : " (BatchMove desligado)";
                if (passo == "fichas")
                {
                    yield return Quebra("bodes" + (lote ? 1 : 0), Lua(0, Mao, Bode) + Lua(0, Mao, Raio, 1) + Lua(1, MagiaCampo, Bode, 0, 8), 5, 1, 0);
                    Verificar("fichas do jogador entram" + modo, Fichas(0).Count == 4 && Fichas(0).All(Visivel), $"{Fichas(0).Count(Visivel)} visiveis");
                    Verificar("fichas do oponente entram e a destruicao tira todas" + modo, Saiu(1, Bode + 1, 4) && Fichas(1).Count == 0, $"{Fichas(1).Count} no campo");
                    yield return Sair();

                    yield return Quebra("tributo" + (lote ? 1 : 0), Lua(0, Mao, Enterro) + Lua(0, Mao, Caveira, 1) + Lua(0, 1, Leao), 5, 0);
                    Verificar("ficha do O-Leao do jogador e tributada" + modo, Entrou(FichaLeao) && Fichas(0).Count == 0 && NoCampo(Caveira) is GameCard cav && Visivel(cav), null);
                    yield return Sair();

                    yield return Quebra("material" + (lote ? 1 : 0), Lua(0, Mao, Enterro) + Lua(0, 1, Leao) + Lua(0, 0x40, Aranha, 0, 8), 5, 1);
                    Verificar("ficha vira material" + modo, Entrou(FichaLeao) && Fichas(0).Count == 0 && NoCampo(Aranha) is GameCard ar && Visivel(ar), null);
                    yield return Sair();

                    yield return Quebra("leao" + (lote ? 1 : 0), Lua(0, Mao, Raio) + Lua(1, Campo, Leao), 5);
                    Verificar("ficha do O-Leao do oponente entra" + modo, Entrou(FichaLeao) && Fichas(1).Count == 1 && Fichas(1).All(Visivel), $"{Fichas(1).Count(Visivel)} visivel");
                    yield return Sair();
                }
                else if (passo == "erros")
                {
                    ensaiando = true;
                    var quantos = 0;
                    OcgCore.ensaio = m => { if (m == GameMessage.Move) { quantos++; throw new InvalidOperationException("erro de ensaio"); } };
                    yield return Quebra("movimento" + (lote ? 1 : 0), Lua(0, Mao, Raio) + Lua(1, Campo, Leao), 5);
                    OcgCore.ensaio = null;
                    Verificar("erro em todo Move: a fila segue e as cartas ficam no lugar" + modo, quantos >= 3 && Fila.Count == 0 && Fichas(1).Count == 1 && Fichas(1).All(Visivel), $"{quantos} erros provocados, {Fichas(1).Count(Visivel)} ficha visivel");
                    yield return Sair();
                    ensaiando = false;
                }
            }
            Settings.Data.BatchMove = true;
            if (passo == "erros")
                yield return Janelas();
            else if (passo == "anuncios")
                yield return AnunciosNoDuelo();
            else if (passo == "declarar")
                yield return Declaracoes();
            else if (passo == "efeitos")
                yield return Efeitos();
            else if (passo == "real")
                yield return Real();
            else if (passo == "ritmo")
                yield return Ritmo();
            else if (passo == "cliques")
                yield return Cliques();
            else if (passo == "brilho")
                yield return Brilho();
            else if (passo == "duelos")
                yield return Duelos();
            else if (passo == "consertos")
                yield return Consertos();
            Verificar("o vigia nao precisou agir", OcgCore.filasSoltas == (passo == "erros" ? 1 : 0), OcgCore.filasSoltas.ToString());
            Linha($"maior espera da fila: {OcgCore.maiorEspera:0.0} s em {OcgCore.maiorEsperaEm}; erros provocados {provocados}");
        }

        #region Quebra-cabecas

        static string Lua(int dono, int lugar, int codigo, int ordem = 0, int posicao = 1) => $"Debug.AddCard({codigo},{dono},{dono},{lugar},{ordem},{posicao})\n";

        // Campo montado: tudo o que acontece depois passa pelas mesmas mensagens de um duelo comum.
        IEnumerator Quebra(string nome, string cartas, params int[] ordem)
        {
            yield return Montar(nome, cartas);
            yield return Jogar(ordem, 45f, () => false);
            yield return Foto("corrente_" + nome);
        }

        IEnumerator Montar(string nome, string cartas)
        {
            var lua = new StringBuilder("Debug.SetAIName(\"Teste\")\nDebug.ReloadFieldBegin(DUEL_ATTACK_FIRST_TURN+DUEL_SIMPLE_AI,5)\nDebug.SetPlayerInfo(0,8000,0,0)\nDebug.SetPlayerInfo(1,8000,0,0)\n");
            lua.Append(cartas);
            for (var i = 0; i < 6; i++)
                lua.Append(Lua(0, 1, Buraco, 0, 8)).Append(Lua(1, 1, Jarro, 0, 8));
            lua.Append("Debug.ReloadFieldEnd()\n");
            Directory.CreateDirectory(Program.tempFolder);
            File.WriteAllText(Program.tempFolder + "corrente.lua", lua.ToString());
            zonaRespondida = 0;
            // O duelo anterior so termina de sair no fim da transicao; pelos menus nao da para chegar antes.
            yield return Ate(() => !Program.instance.ocgcore.showing && Todas.Count == 0, 5f);
            Program.instance.puzzle.StartPuzzle(Program.tempFolder + "corrente");
            var ate = Time.realtimeSinceStartup + 25f;
            while ((!Program.instance.ocgcore.showing || Todas.Count == 0 || Fila.Count > 0) && Time.realtimeSinceStartup < ate)
                yield return null;
            Verificar(nome + ": campo montado", Fila.Count == 0 && Todas.Count > 0, Todas.Count + " mensagens");
        }

        IEnumerator Sair()
        {
            OcgCore.ensaio = null;
            OcgCore.janelasQuebradas = 0;
            var duelo = Program.instance.ocgcore;
            if (duelo.showing)
            {
                duelo.OnExit();
                yield return new WaitForSecondsRealtime(2f);
            }
            File.Delete(Program.tempFolder + "corrente.lua");
        }

        // Responde como um jogador ate as opcoes de "ordem" acabarem. Fila parada por 20 s encerra e reprova.
        IEnumerator Jogar(int[] ordem, float limite, Func<bool> parar)
        {
            var duelo = Program.instance.ocgcore;
            var ate = Time.realtimeSinceStartup + limite;
            var ultima = -1;
            var andou = Time.realtimeSinceStartup;
            var tamanho = 0;
            while (Time.realtimeSinceStartup < ate && !parar())
            {
                yield return new WaitForSecondsRealtime(0.2f);
                var todas = Todas;
                if (Fila.Count != tamanho || Fila.Count == 0 || !DoDuelo<bool>("campoPronto")) // o campo ainda carrega
                    andou = Time.realtimeSinceStartup;
                tamanho = Fila.Count;
                if (Time.realtimeSinceStartup - andou > 20f)
                {
                    Verificar("a fila nao para", false, $"{tamanho} mensagens depois de {duelo.lastMessage}");
                    yield break;
                }
                if (Fila.Count > 0 || todas.Count == 0 || todas.Count - 1 == ultima)
                    continue;
                var quantas = todas.Count;
                yield return new WaitForSecondsRealtime(0.5f); // o jogo responde sozinho parte das perguntas
                if (todas.Count != quantas)
                    continue;
                ultima = quantas - 1;
                var resposta = Resposta(todas[ultima], ordem);
                if (resposta == null)
                    yield break;
                Enviar(resposta);
            }
        }

        static void Enviar(byte[] resposta)
        {
            var duelo = Program.instance.ocgcore;
            var janela = duelo.currentPopup;
            duelo.SendReturn(resposta);
            if (janela != null && duelo.currentPopup == janela)
            {
                janela.whenQuitDo = null;
                janela.Hide();
            }
        }

        // Nulo: acabaram as jogadas pedidas.
        static byte[] Resposta(Package pacote, int[] ordem)
        {
            var pedida = escolha?.Invoke(pacote);
            if (pedida != null)
                return pedida;
            var r = pacote.Data.reader;
            r.BaseStream.Seek(0, 0);
            switch ((GameMessage)pacote.Function)
            {
                case GameMessage.SelectIdleCmd:
                    r.ReadByte();
                    var opcoes = new int[6];
                    for (var i = 0; i < 6; i++)
                    {
                        opcoes[i] = r.ReadByte();
                        r.ReadBytes(opcoes[i] * (i == 5 ? 11 : 7));
                    }
                    foreach (var tipo in ordem)
                        if (tipo == 7 || opcoes[tipo] > 0)
                            return Inteiro(tipo);
                    return null;
                case GameMessage.SelectChain:
                    r.ReadByte();
                    return Inteiro(r.ReadByte() > 0 ? 0 : -1);
                case GameMessage.SelectEffectYn:
                case GameMessage.SelectYesNo: return Inteiro(1);
                case GameMessage.SelectPosition:
                    r.ReadByte();
                    r.ReadInt32();
                    var lados = r.ReadByte();
                    return Inteiro(lados & -lados);
                case GameMessage.SelectUnselect:
                    r.ReadByte();
                    var pronto = r.ReadByte() != 0;
                    r.ReadBytes(3);
                    return pronto || r.ReadByte() == 0 ? Inteiro(-1) : new byte[] { 1, 0 };
                case GameMessage.SelectSum:
                    var aoMenos = r.ReadByte() != 0;
                    r.ReadByte();
                    var soma = r.ReadInt32();
                    int minimo = Math.Max(1, (int)r.ReadByte()), maximo = r.ReadByte();
                    RegraDeSoma.Valor Nivel()
                    {
                        r.ReadBytes(7);
                        var v = r.ReadInt32();
                        return new RegraDeSoma.Valor(v & 0xffff, v >> 16);
                    }
                    var fixas = Enumerable.Range(0, r.ReadByte()).Select(_ => Nivel()).ToList();
                    var livresDaSoma = Enumerable.Range(0, r.ReadByte()).Select(_ => Nivel()).ToList();
                    for (var m = 1; m < 1 << Math.Min(12, livresDaSoma.Count); m++)
                    {
                        var marcadas = Enumerable.Range(0, livresDaSoma.Count).Where(i => (m >> i & 1) != 0).ToList();
                        if (!RegraDeSoma.Vale(fixas, marcadas.Select(i => livresDaSoma[i]).ToList(), soma, minimo, maximo < 1 ? 99 : maximo, aoMenos))
                            continue;
                        var indices = Enumerable.Range(0, fixas.Count).Concat(marcadas).Select(i => (byte)i).ToList();
                        indices.Insert(0, (byte)indices.Count);
                        return indices.ToArray();
                    }
                    return null;
                case GameMessage.AnnounceAttrib:
                    r.ReadByte();
                    var faltam = r.ReadByte();
                    var livres = r.ReadInt32();
                    var juntos = 0;
                    for (; faltam > 0; faltam--)
                    {
                        juntos |= livres & -livres;
                        livres &= livres - 1;
                    }
                    return Inteiro(juntos);
                default: return Responder(pacote, true);
            }
        }

        static bool Entrou(int codigo) => Movimentos().Any(m => m.codigo == codigo && m.para.location == Campo && m.de.location == 0);
        // O Bode Expiatorio cria quatro fichas com codigos seguidos.
        static bool Saiu(int dono, int codigo, int quantas) => Movimentos().Count(m => m.codigo >= codigo && m.codigo < codigo + quantas && m.de.controller == dono && m.de.location == Campo && m.para.location != Campo) >= quantas;

        static IEnumerable<(int codigo, GPS de, GPS para)> Movimentos()
        {
            foreach (var p in Todas.Where(p => p.Function == (int)GameMessage.Move).ToArray())
            {
                p.Data.reader.BaseStream.Seek(0, 0);
                yield return (p.Data.reader.ReadInt32(), p.Data.reader.ReadGPS(), p.Data.reader.ReadGPS());
            }
        }

        #endregion

        #region Janelas que falham

        IEnumerator Janelas()
        {
            var duelo = Program.instance.ocgcore;
            var condicao = duelo.chainCondition;
            ensaiando = true;

            // Corrente de 3 elos: a ficha do O-Leao do oponente abre, o jogador responde no segundo e no terceiro.
            foreach (var quebradas in new[] { 0, 1, 2 })
            {
                yield return Montar("elos" + quebradas, Lua(0, MagiaCampo, Jarro, 0, 8) + Lua(0, MagiaCampo, Jarro, 1, 8) + Lua(0, Mao, Raio) + Lua(1, Campo, Leao));
                var respondidas = 0;
                yield return AteAsJogadas();
                if (Ultima() != GameMessage.SelectIdleCmd)
                {
                    yield return Sair();
                    continue;
                }
                duelo.chainCondition = OcgCore.ChainCondition.All;
                Enviar(Ativar(Raio));
                yield return Ate(() =>
                {
                    Zona();
                    if (Encadeou(Leao))
                        return true;
                    if (Ultima() == GameMessage.SelectChain && Todas.Count != respondidas && Perguntando)
                    {
                        respondidas = Todas.Count;
                        Enviar(Inteiro(-1)); // ao proprio Raigeki, ninguem responde
                    }
                    return false;
                }, 25f);
                Verificar("o efeito do oponente abre a corrente", Encadeou(Leao), null);
                OcgCore.janelasQuebradas = quebradas;
                yield return Ate(() => Ultima() == GameMessage.SelectChain && (Perguntando || quebradas == 2 && OcgCore.janelasQuebradas == 0), 25f);
                if (quebradas == 2)
                {
                    var antes = Todas.Count;
                    yield return Ate(() => Fichas(1).Count == 1, 15f);
                    Verificar("janela da corrente falhou duas vezes: responde que nao e o duelo segue", Todas.Count >= antes && Fichas(1).Count == 1 && !Encadeou(Jarro) && !JanelaDeFalha, null);
                }
                else
                {
                    Verificar(quebradas == 0 ? "janela da corrente abre" : "janela da corrente falhou uma vez e abriu na segunda", Perguntando, null);
                    for (var elo = 2; elo <= 3; elo++)
                    {
                        yield return Ate(() => Perguntando && Anuncios.Elos == elo - 1, 12f);
                        yield return new WaitForSecondsRealtime(0.8f);
                        yield return Foto($"corrente_elo{elo}_{quebradas}");
                        if (!Perguntando)
                            break;
                        if (elo == 2)
                            Tocar(Anuncios.transform.Find("palco/vez/sua_vez/cartas/conteudo/carta0").gameObject);
                        else
                            Anuncios.EscolherPorNumero(0);
                        Verificar("uma escolha fecha a pergunta", !Perguntando, "elo " + elo);
                        yield return new WaitForSecondsRealtime(1.5f);
                    }
                    yield return Ate(() => Fichas(1).Count == 1 && Fila.Count == 0, 30f);
                    var elos = Elos().SkipWhile(c => c != Leao).ToList();
                    Verificar("corrente de 3 elos resolve ate o fim", elos.Count == 3 && Fichas(1).Count == 1, elos.Count + " elos");
                    Verificar("a coluna resolveu na ordem 3, 2, 1", Anuncios.Resolvidos.SequenceEqual(new[] { 3, 2, 1 }), string.Join(",", Anuncios.Resolvidos));
                    yield return new WaitForSecondsRealtime(1.2f);
                    Verificar("a coluna fica limpa no fim da corrente", Anuncios.Elos == 0, Anuncios.Elos.ToString());
                }
                duelo.chainCondition = condicao;
                yield return Sair();
            }

            // Escolha de carta: ninguem escolhe pelo jogador.
            foreach (var encerrar in new[] { false, true })
            {
                yield return Montar("aviso" + (encerrar ? 1 : 0), Lua(0, Mao, Enterro) + Lua(0, 1, Leao) + Lua(0, 1, Leao));
                yield return Ate(() => Ultima() == GameMessage.SelectIdleCmd && Fila.Count == 0, 20f);
                OcgCore.janelasQuebradas = 2;
                Enviar(Inteiro(5));
                yield return Ate(() => Ultima() is GameMessage.SelectPlace && Fila.Count == 0, 6f);
                if (Ultima() == GameMessage.SelectPlace && Fila.Count == 0)
                    Enviar(Resposta(Todas[Todas.Count - 1], new int[0]));
                yield return Ate(() => JanelaDeFalha, 15f);
                yield return new WaitForSecondsRealtime(0.5f);
                yield return Foto("corrente_aviso");
                var quantas = Todas.Count;
                Verificar("escolha falhou duas vezes: mostra o aviso", JanelaDeFalha, null);
                yield return new WaitForSecondsRealtime(2f);
                Verificar("nenhuma carta escolhida pelo jogador", Todas.Count == quantas && !Movimentos().Any(m => m.codigo == Leao), null);
                if (!JanelaDeFalha)
                    break;
                var botao = duelo.popup.Find("AvisoDeFalha/Painel/" + (encerrar ? "EncerrarDuelo" : "TentarDeNovo"));
                yield return Clicar(botao.GetComponent<BotaoKit>());
                if (encerrar)
                {
                    yield return Ate(() => !duelo.showing, 6f);
                    Verificar("Encerrar duelo sai do duelo", !duelo.showing, null);
                }
                else
                {
                    yield return Ate(() => duelo.currentPopup is PopupDuelSelectCard, 6f);
                    Verificar("Tentar de novo abre a escolha", duelo.currentPopup is PopupDuelSelectCard && !JanelaDeFalha, null);
                    yield return Jogar(new int[0], 20f, () => false);
                    Verificar("o duelo segue depois do aviso", Entrou(FichaLeao), null);
                }
                yield return Sair();
            }

            yield return CliqueDuplo();
            yield return PedraPapelTesoura();

            // Vigia: a fila fica presa de proposito.
            yield return Montar("vigia", Lua(0, Mao, Raio) + Lua(1, Campo, Leao));
            yield return Ate(() => Ultima() == GameMessage.SelectIdleCmd && Fila.Count == 0, 20f);
            var prender = true;
            OcgCore.ensaio = m =>
            {
                if (!prender || m != GameMessage.Chaining)
                    return;
                prender = false;
                StartCoroutine(Prender());
            };
            var inicio = Time.realtimeSinceStartup;
            Enviar(Inteiro(5));
            yield return Ate(() => { Zona(); return OcgCore.filasSoltas > 0; }, 40f);
            var demorou = Time.realtimeSinceStartup - inicio;
            yield return Ate(() => Fichas(1).Count == 1 && Fila.Count == 0, 15f);
            Verificar("vigia solta a fila presa e o duelo segue", OcgCore.filasSoltas == 1 && Fichas(1).Count == 1, $"{demorou:0.0} s");
            yield return Sair();
            ensaiando = false;
        }

        // Cartas que pedem varios Atributos de uma vez: o motor recusa a resposta que nao traz todos.
        IEnumerator Declaracoes()
        {
            const int Poder = 71599345, Agitador = 60866277, Tokusano = 50357013;
            foreach (var opcao in new[] { 0, 1, 2 })
            {
                yield return Montar("poder" + opcao, Lua(0, Mao, Poder) + Lua(0, Campo, Elfa) + Lua(1, Campo, Leao) + Lua(1, Campo, Leao, 1));
                yield return AteAsJogadas();
                Enviar(Ativar(Poder));
                yield return Declarar("Poder do Duelista", opcao, opcao + 2);
                yield return Jogar(new int[0], 15f, () => false);
                var saiu = Movimentos().Count(m => m.para.location == 32);
                var comprou = Todas.Count(p => p.Function == (int)GameMessage.Draw);
                Verificar($"Poder do Duelista com {opcao + 2} Atributos aconteceu", opcao == 0 ? saiu == 1 : opcao == 1 ? comprou >= 1 : Todas.Any(p => p.Function == (int)GameMessage.ChainSolved), $"{saiu} banidas, {comprou} compras");
                yield return Sair();
            }

            yield return Montar("agitador", Lua(0, MagiaCampo, Agitador, 0, 8) + Lua(0, Campo, Elfa) + Lua(1, Campo, Caveira));
            yield return AteAsJogadas();
            Enviar(Ativar(Agitador));
            yield return Declarar("Agitador de Terra", -1, 2);
            yield return Jogar(new int[0], 15f, () => false);
            Verificar("Agitador de Terra destruiu", Movimentos().Any(m => m.de.location == Campo && m.para.location == 16), null);
            yield return Sair();

            // Resposta que o motor recusa: a janela tem de voltar, e a resposta certa tem de valer.
            yield return Montar("recusa", Lua(0, MagiaCampo, Agitador, 0, 8) + Lua(0, Campo, Elfa) + Lua(1, Campo, Caveira));
            yield return AteAsJogadas();
            Enviar(Ativar(Agitador));
            for (var vez = 0; vez < 3; vez++)
            {
                MDPro3.UI.PopupDuel velha = Program.instance.ocgcore.currentPopup;
                yield return Ate(() =>
                {
                    Zona();
                    if (Perguntando)
                        Anuncios.Passar();
                    return Todas.Count(p => p.Function == (int)GameMessage.Retry) == vez && Todas.Any(p => p.Function == (int)GameMessage.AnnounceAttrib)
                        && Program.instance.ocgcore.currentPopup is PopupDuelSelection j && j != velha;
                }, 12f);
                yield return new WaitForSecondsRealtime(1f);
                var aberta = Program.instance.ocgcore.currentPopup as PopupDuelSelection;
                Verificar(vez == 0 ? "a declaracao abre" : "recusada, a janela volta a abrir", aberta != null, Ultima().ToString());
                if (aberta == null)
                    break;
                if (vez < 2)
                {
                    ensaiando = true;
                    Enviar(Inteiro(1));
                    continue;
                }
                yield return Foto("declarar_recusa");
                foreach (var b in aberta.scrollRect.content.GetComponentsInChildren<Button>().Take(2))
                    Tocar(b.gameObject);
                yield return Jogar(new int[0], 15f, () => false);
                Verificar("depois de recusada, a resposta certa vale", Movimentos().Any(m => m.de.location == Campo && m.para.location == 16), null);
            }
            ensaiando = false;
            yield return Sair();

            // Soma exata de nivel 10 com cartas da mao, 6 + 4: so libera o botao na soma certa, e a que passaria dela nao entra.
            yield return Montar("soma", Lua(0, Mao, Tokusano) + Lua(0, Mao, Elfa) + Lua(0, Mao, Elfa) + Lua(0, Mao, Caveira) + Lua(0, Mao, Caveira));
            yield return AteAsJogadas();
            Enviar(Ativar(Tokusano));
            var duelo = Program.instance.ocgcore;
            yield return Ate(() =>
            {
                Zona();
                if (Perguntando)
                    Anuncios.Passar();
                if (Ultima() == GameMessage.SelectCard && duelo.currentPopup is PopupDuelSelectCard && Fila.Count == 0)
                    Enviar(Resposta(Todas[Todas.Count - 1], new int[0]));
                return Ultima() == GameMessage.SelectSum && duelo.currentPopup is PopupDuelSelectCard;
            }, 20f);
            var janela = Ultima() == GameMessage.SelectSum ? duelo.currentPopup as PopupDuelSelectCard : null;
            Verificar("abre a escolha da soma", janela != null, Ultima().ToString());
            if (janela != null)
            {
                yield return Ate(() => janela.monos.Count == janela.cards.Count, 5f);
                yield return new WaitForSecondsRealtime(1f);
                var seis = janela.monos.Where(m => m.card.GetData().Id == Caveira).ToList();
                var quatro = janela.monos.Where(m => m.card.GetData().Id == Elfa).ToList();
                Verificar("as cartas da soma estao na janela", seis.Count == 2 && quatro.Count == 2, janela.monos.Count + " cartas");
                seis[0].button.onClick.Invoke();
                yield return new WaitForSecondsRealtime(0.5f);
                Verificar("6 de 10 ainda nao confirma", !janela.btnConfirm.interactable, janela.title.text);
                seis[1].button.onClick.Invoke();
                yield return new WaitForSecondsRealtime(0.3f);
                Verificar("a carta que passaria de 10 nao entra", !seis[1].selected, janela.title.text);
                quatro[0].button.onClick.Invoke();
                yield return new WaitForSecondsRealtime(0.5f);
                Verificar("10 de 10 confirma", janela.btnConfirm.interactable, janela.title.text);
                yield return Foto("declarar_soma");
                janela.btnConfirm.onClick.Invoke();
                yield return Jogar(new int[0], 15f, () => false);
                Verificar("a soma foi aceita e o efeito aconteceu", Movimentos().Count(m => m.de.location == Mao && m.para.location == 16) >= 2 && !Reclamou, null);
            }
            yield return Sair();
        }

        static bool Reclamou => Todas.Any(p => p.Function == (int)GameMessage.Retry);

        // Clica como o jogador: a opcao do efeito, se houver, e depois os Atributos um a um.
        IEnumerator Declarar(string nome, int opcao, int quantas)
        {
            var duelo = Program.instance.ocgcore;
            for (var etapa = opcao < 0 ? 1 : 0; etapa < 2; etapa++)
            {
                var esperada = etapa == 0 ? GameMessage.SelectOption : GameMessage.AnnounceAttrib;
                yield return Ate(() =>
                {
                    Zona();
                    if (Perguntando)
                        Anuncios.Passar();
                    return Ultima() == esperada && Fila.Count == 0 && duelo.currentPopup is PopupDuelSelection;
                }, 15f);
                var janela = Ultima() == esperada ? duelo.currentPopup as PopupDuelSelection : null;
                Verificar(nome + ": janela de " + (etapa == 0 ? "efeito" : "Atributos"), janela != null, Ultima().ToString());
                if (janela == null)
                    yield break;
                yield return new WaitForSecondsRealtime(0.8f);
                var botoes = janela.scrollRect.content.GetComponentsInChildren<Button>();
                if (etapa == 0)
                {
                    Tocar(botoes[opcao].gameObject);
                    continue;
                }
                var mensagens = Todas.Count;
                Tocar(botoes[0].gameObject);
                Tocar(botoes[0].gameObject); // desmarca
                yield return new WaitForSecondsRealtime(0.3f);
                Verificar(nome + ": clicar de novo desmarca", janela.title.text.EndsWith($"(0/{quantas})"), janela.title.text);
                for (var i = 0; i < quantas - 1; i++)
                    Tocar(botoes[i].gameObject);
                yield return new WaitForSecondsRealtime(0.6f);
                Verificar(nome + ": espera a quantidade pedida", Todas.Count == mensagens && janela.title.text.EndsWith($"({quantas - 1}/{quantas})"), janela.title.text);
                yield return Foto($"declarar_{quantas}{(opcao < 0 ? "b" : "")}");
                Tocar(botoes[quantas - 1].gameObject);
                yield return Ate(() => Todas.Count > mensagens, 5f);
                yield return new WaitForSecondsRealtime(0.5f);
                Verificar(nome + ": o motor aceitou a declaracao", Todas.Count > mensagens && !Reclamou, null);
            }
        }

        // Engrenagem de Transmissao: a unica carta que pede pedra, papel ou tesoura no meio do duelo.
        IEnumerator PedraPapelTesoura()
        {
            const int Engrenagem = 58297729;
            var duelo = Program.instance.ocgcore;
            yield return Montar("maos", Lua(0, Campo, 46986414) + Lua(0, MagiaCampo, Engrenagem, 0, 8) + Lua(1, Campo, 89631139));
            yield return AteAsJogadas();
            Enviar(Inteiro(6)); // fase de batalha
            var rodadas = 0;
            var caminho = new List<string>();
            var abriu = false;
            var ate = Time.realtimeSinceStartup + 60f;
            var vista = -1;
            while (Time.realtimeSinceStartup < ate && Movimentos().Count(m => m.para.location == 32) == 0)
            {
                yield return new WaitForSecondsRealtime(0.3f);
                if (Fila.Count > 0 || Todas.Count == 0 || Todas.Count - 1 == vista)
                    continue;
                yield return new WaitForSecondsRealtime(0.6f);
                if (Fila.Count > 0)
                    continue; // chegou mais coisa: a pergunta ainda vem
                vista = Todas.Count - 1;
                var pergunta = Ultima();
                caminho.Add(pergunta.ToString());
                if (pergunta == GameMessage.RockPaperScissors)
                {
                    yield return Ate(() => duelo.currentPopup is MDPro3.UI.PopupDuelSelection, 6f);
                    abriu = duelo.currentPopup is MDPro3.UI.PopupDuelSelection;
                    if (rodadas++ == 0)
                        yield return Foto("corrente_maos");
                    Enviar(Inteiro(rodadas % 3 + 1));
                }
                else if (pergunta == GameMessage.SelectBattleCmd)
                    Enviar(Inteiro(1)); // ataca com o primeiro
                else
                {
                    var resposta = Resposta(Todas[vista], new[] { 7 });
                    if (resposta != null)
                        Enviar(resposta);
                }
            }
            Verificar("carta de pedra, papel ou tesoura abre a escolha", abriu, rodadas + " rodadas");
            Verificar("o duelo segue depois da escolha", rodadas > 0 && Movimentos().Any(m => m.para.location == 32), string.Join(" ", caminho));
            yield return Sair();
        }

        static List<int> Elos()
        {
            var elos = new List<int>();
            foreach (var p in Todas.Where(p => p.Function == (int)GameMessage.Chaining).ToArray())
            {
                p.Data.reader.BaseStream.Seek(0, 0);
                elos.Add(p.Data.reader.ReadInt32());
            }
            return elos;
        }

        static bool Encadeou(int codigo) => Elos().Contains(codigo);

        // Resposta que ativa a carta pedida, na lista de jogadas do turno.
        static byte[] Ativar(int codigo)
        {
            var r = Todas[Todas.Count - 1].Data.reader;
            r.BaseStream.Seek(1, 0);
            for (var i = 0; i < 5; i++)
                r.ReadBytes(r.ReadByte() * 7);
            var quantas = r.ReadByte();
            for (var i = 0; i < quantas; i++)
            {
                if ((r.ReadInt32() & 0x7fffffff) == codigo)
                    return Inteiro(i << 16 | 5);
                r.ReadBytes(7);
            }
            throw new InvalidOperationException("carta fora da lista de ativacoes: " + codigo);
        }

        static IEnumerator Prender()
        {
            for (var t = 0f; t < 35f && OcgCore.filasSoltas == 0; t += Time.unscaledDeltaTime) // nada alem do vigia pode devolver a fila
            {
                OcgCore.messagePass = false;
                yield return null;
            }
        }

        static GameMessage Ultima() => Fila.Count > 0 || Todas.Count == 0 ? GameMessage.Waiting : (GameMessage)Todas[Todas.Count - 1].Function;
        static void Tocar(GameObject g) => ExecuteEvents.Execute(g, Ponteiro(), ExecuteEvents.pointerClickHandler);
        static OmniDeck.Duelo.AnunciosTela Anuncios => Program.instance.ocgcore.Anuncios;
        static bool Perguntando => Anuncios != null && Anuncios.Perguntando;

        int zonaRespondida;

        // A zona da carta nao faz parte do que se testa: responde a primeira livre, uma vez por pergunta.
        void Zona()
        {
            if (Ultima() != GameMessage.SelectPlace || Todas.Count == zonaRespondida)
                return;
            zonaRespondida = Todas.Count;
            Enviar(Resposta(Todas[Todas.Count - 1], new int[0]));
        }

        // Recusa as perguntas da compra e da espera. As que o jogo responde sozinho nao podem ser respondidas de novo.
        IEnumerator AteAsJogadas()
        {
            yield return Ate(() =>
            {
                Zona();
                if (Perguntando)
                    Anuncios.Passar();
                return Ultima() == GameMessage.SelectIdleCmd;
            }, 20f);
            Verificar("chegou na lista de jogadas", Ultima() == GameMessage.SelectIdleCmd, Ultima().ToString());
        }

        static IEnumerator Ate(Func<bool> certo, float limite)
        {
            var ate = Time.realtimeSinceStartup + limite;
            while (!certo() && Time.realtimeSinceStartup < ate)
                yield return null;
        }

        #endregion

        #region Efeitos

        // O numero escrito na carta do campo tem de ser o que o motor calculou.
        IEnumerator Efeitos()
        {
            var caminhos = Argumento("-caminhos");
            if (caminhos != null)
            {
                var ausentes = File.ReadAllLines(caminhos).Where(c => c.Length > 0 && !ABLoader.Tem(c)).ToList();
                Verificar("todo efeito visual citado no codigo existe", ausentes.Count == 0, string.Join(" ", ausentes));
            }
            const int Jammer = 33911264, Vice = 54343893, Ventoa = 2009101;
            foreach (var (nome, cartas, ordem, codigo, atk, def) in new[]
            {
                ("disruptor", Lua(0, Mao, Jammer), new[] { 1 }, Jammer, 400, 1200),
                ("vice", Lua(0, Mao, Vice) + Lua(1, Campo, Elfa), new[] { 1 }, Vice, 1000, 1200),
                ("ventoa", Lua(0, Campo, Ventoa) + Lua(1, Campo, Elfa), new[] { 5 }, Elfa, 1000, 50)
            })
            {
                yield return Quebra("metade_" + nome, cartas, ordem);
                var carta = NoCampo(codigo);
                string Numero() => carta == null ? "" : System.Text.RegularExpressions.Regex.Replace(carta.model.GetComponent<YgomSystem.ElementSystem.ElementObjectManager>().GetElement<TextMeshPro>("TextPowerPoint").text, "<[^>]*>", "");
                yield return Ate(() => Numero() == $"{atk}/{def}", 3f); // o numero muda aos poucos
                var limpo = Numero();
                var bruto = carta == null ? "" : carta.model.GetComponent<YgomSystem.ElementSystem.ElementObjectManager>().GetElement<TextMeshPro>("TextPowerPoint").text;
                Verificar("ATK/DEF pela metade: " + nome, carta != null && carta.GetData().Attack == atk && carta.GetData().Defense == def && limpo == $"{atk}/{def}",
                    carta == null ? "nao entrou" : $"dados {carta.GetData().Attack}/{carta.GetData().Defense}, na carta {limpo}");
                Verificar("numero reduzido aparece em vermelho: " + nome, bruto.Contains("#FF0000") && bruto.Contains("#990000"), bruto);
                yield return Sair();
            }
        }

        #endregion

        #region Cartas corrigidas

        // Vem antes da resposta comum do teste; nulo deixa a comum valer.
        static Func<Package, byte[]> escolha;

        static int Efeito(int codigo, int qual) => codigo * 16 + qual;

        static int Ativacoes(int descricao)
        {
            var quantas = 0;
            foreach (var p in Todas.Where(p => p.Function == (int)GameMessage.Chaining).ToArray())
            {
                p.Data.reader.BaseStream.Seek(11, 0); // carta, lugar e quem ativou
                if (p.Data.reader.ReadInt32() == descricao)
                    quantas++;
            }
            return quantas;
        }

        static bool PodeAtivar(int codigo)
        {
            try { return Ativar(codigo) != null; }
            catch (InvalidOperationException) { return false; }
        }

        static byte[] EscolherElo(Package pacote, int descricao)
        {
            if (pacote.Function != (int)GameMessage.SelectChain)
                return null;
            var r = pacote.Data.reader;
            r.BaseStream.Seek(1, 0);
            var quantas = r.ReadByte();
            r.ReadBytes(9);
            for (var i = 0; i < quantas; i++)
            {
                r.ReadBytes(10);
                if (r.ReadInt32() == descricao)
                    return Inteiro(i);
            }
            return Inteiro(-1);
        }

        static byte[] EscolherCarta(Package pacote, int codigo)
        {
            if (pacote.Function != (int)GameMessage.SelectCard)
                return null;
            var r = pacote.Data.reader;
            r.BaseStream.Seek(4, 0);
            var quantas = r.ReadByte();
            for (var i = 0; i < quantas; i++)
            {
                if ((r.ReadInt32() & 0x7fffffff) == codigo)
                    return new byte[] { 1, (byte)i };
                r.ReadBytes(4);
            }
            return null;
        }

        IEnumerator Usar(int codigo)
        {
            yield return AteAsJogadas();
            var pode = PodeAtivar(codigo);
            Verificar("da para ativar " + codigo, pode, null);
            if (!pode)
                yield break;
            Enviar(Ativar(codigo));
            yield return Jogar(new int[0], 30f, () => false);
        }

        // As sete cartas com script corrigido: o efeito acontece, e a segunda vez no turno nao.
        IEnumerator Consertos()
        {
            const int Cemiterio = 16, Extra = 64, Banidas = 32, Aberta = 5;
            const int Dupla = 24096228, Pote = 55144522, Cortina = 53167658, Malha = 68663427, Expedicao = 52534264, Nessie = 70711847,
                Custennin = 78876707, Artorigus = 10613952, Kuri = 66102515, Discipulo = 32995276, Impulso = 70046172,
                Ascensao = 37910722, Mente = 40155554, Borboletal = 4035199;

            // A animacao propria do Engajar: com o aviso dela e com o aviso perdido, a carta chega na mao.
            const int Engajar = 63166095, Raye = 26077387;
            foreach (var perdido in new[] { false, true })
            {
                var caso = perdido ? " (aviso da animacao perdido)" : "";
                yield return Montar("engajar" + (perdido ? 1 : 0), Lua(0, Mao, Engajar) + Lua(0, 1, Raye));
                yield return AteAsJogadas();
                escolha = p => EscolherCarta(p, Raye);
                var especial = false;
                Enviar(Ativar(Engajar));
                var jogada = StartCoroutine(Jogar(new int[0], 30f, () => false));
                yield return Ate(() =>
                {
                    var nucleo = Program.instance.ocgcore;
                    especial |= nucleo.nextMoveManager != null;
                    if (perdido)
                        nucleo.nextMoveManager = null;
                    return Ultima() == GameMessage.SelectIdleCmd && Movimentos().Any(m => m.codigo == Raye && m.para.location == Mao);
                }, 25f);
                yield return jogada;
                var naMao = Program.instance.ocgcore.cards.FirstOrDefault(c => c.p.location == Mao && c.p.controller == 0 && c.GetData().Id == Raye);
                Verificar("Engajar: a animacao propria tocou" + caso, especial, null);
                Verificar("Engajar: a carta buscada chega na mao e aparece" + caso, naMao != null && Visivel(naMao) && Ultima() == GameMessage.SelectIdleCmd, naMao == null ? "nao chegou" : naMao.GetData().Name);
                yield return Foto("consertos_engajar" + (perdido ? 1 : 0));
                escolha = null;
                yield return Sair();
            }

            yield return Montar("magia_dupla", Lua(0, Mao, Dupla) + Lua(0, Mao, Raio) + Lua(0, Mao, Raio) + Lua(0, Cemiterio, Dupla, 0, Aberta) + Lua(1, Cemiterio, Dupla, 0, Aberta) + Lua(1, Cemiterio, Pote, 1, Aberta));
            escolha = p => EscolherCarta(p, Pote);
            var antes = Todas.Count(p => p.Function == (int)GameMessage.Draw);
            yield return Usar(Dupla);
            Verificar("Magia Dupla com copia nos dois Cemiterios: compra com o Pote e nao trava", Todas.Count(p => p.Function == (int)GameMessage.Draw) > antes && Ultima() == GameMessage.SelectIdleCmd, Ultima().ToString());
            yield return Foto("consertos_dupla");
            escolha = null;
            yield return Sair();

            yield return Montar("cortina", Lua(0, Cemiterio, Cortina, 0, Aberta) + Lua(0, Cemiterio, Cortina, 1, Aberta) + Lua(0, Mao, Raio) + Lua(0, Mao, Raio) + Lua(1, Campo, Elfa));
            yield return Usar(Raio);
            var banidas = Movimentos().Count(m => m.codigo == Cortina && m.para.location == Banidas);
            Verificar("Cortina de Bloqueio protege na primeira vez", banidas == 1 && NoCampo(Elfa) != null, banidas + " banidas");
            yield return Usar(Raio);
            banidas = Movimentos().Count(m => m.codigo == Cortina && m.para.location == Banidas);
            Verificar("Cortina de Bloqueio nao protege de novo no mesmo turno", banidas == 1 && NoCampo(Elfa) == null, banidas + " banidas");
            yield return Foto("consertos_cortina");
            yield return Sair();

            yield return Montar("malha", Lua(0, Mao, Malha) + Lua(0, Mao, Malha) + Lua(0, Campo, Elfa));
            yield return Usar(Malha);
            Verificar("Malha Reveladora equipa", Movimentos().Any(m => m.codigo == Malha && m.para.location == MagiaCampo), null);
            Verificar("a segunda Malha Reveladora nao ativa no mesmo turno", Ultima() == GameMessage.SelectIdleCmd && !PodeAtivar(Malha), Ultima().ToString());
            yield return Foto("consertos_malha");
            yield return Sair();

            yield return Montar("expedicao", Lua(0, MagiaCampo, Expedicao, 0, Aberta) + Lua(0, MagiaCampo, Expedicao, 1, Aberta) + Lua(0, Campo, Nessie) + Lua(0, Mao, Caveira) + Lua(0, Mao, Caveira) + Lua(0, Mao, Caveira));
            escolha = p => EscolherElo(p, -1);
            yield return Usar(Expedicao);
            Verificar("Segunda Expedicao aumenta o ATK", Ativacoes(Efeito(Expedicao, 0)) == 1 && NoCampo(Nessie)?.GetData().Attack == 2100, NoCampo(Nessie)?.GetData().Attack.ToString());
            Verificar("a outra Segunda Expedicao nao ativa no mesmo turno", Ultima() == GameMessage.SelectIdleCmd && !PodeAtivar(Expedicao), Ultima().ToString());
            yield return Foto("consertos_expedicao");
            escolha = null;
            yield return Sair();

            yield return Montar("custennin", Lua(0, Campo, Custennin) + Lua(0, Campo, Custennin, 1) + Lua(0, Mao, Buraco) + Lua(0, Extra, Artorigus, 0, 8) + Lua(0, Extra, Artorigus, 1, 8));
            yield return Usar(Buraco);
            Verificar("dois Custennin destruidos: so um efeito", Ativacoes(Efeito(Custennin, 1)) == 1 && Movimentos().Count(m => m.codigo == Artorigus && m.para.location == Campo) == 1, Ativacoes(Efeito(Custennin, 1)) + " efeitos");
            yield return Foto("consertos_custennin");
            yield return Sair();

            yield return Montar("kurikurinku", Lua(0, Campo, Kuri) + Lua(0, Campo, Kuri, 1) + Lua(0, Campo, Kuri, 2) + Lua(0, Extra, Discipulo, 0, 8) + Lua(0, Mao, Impulso) + Lua(0, Mao, Impulso));
            escolha = p => EscolherElo(p, Efeito(Kuri, 1));
            yield return AteAsJogadas();
            yield return Jogar(new[] { 1 }, 30f, () => false);
            Verificar("Link Discipulo entra", NoCampo(Discipulo) != null, null);
            yield return Usar(Impulso);
            Verificar("Kurikurinku nega na primeira vez", Ativacoes(Efeito(Kuri, 1)) == 1, Ativacoes(Efeito(Kuri, 1)) + " efeitos");
            yield return Usar(Impulso);
            Verificar("o outro Kurikurinku nao nega no mesmo turno", Ativacoes(Efeito(Kuri, 1)) == 1 && NoCampo(Kuri) != null && Elos().Count(c => c == Impulso) == 2, Ativacoes(Efeito(Kuri, 1)) + " efeitos");
            yield return Foto("consertos_kurikurinku");
            escolha = null;
            yield return Sair();

            yield return Montar("ascensao", Lua(0, Campo, Mente) + Lua(0, Campo, Borboletal, 1) + Lua(0, Campo, Mente, 2) + Lua(0, Campo, Borboletal, 3) + Lua(0, Extra, Ascensao, 0, 8) + Lua(0, Extra, Ascensao, 1, 8) + Lua(1, Campo, Elfa));
            yield return AteAsJogadas();
            yield return Jogar(new[] { 1 }, 45f, () => false);
            var entraram = Movimentos().Count(m => m.codigo == Ascensao && m.para.location == Campo);
            Verificar("dois Dragoes da Ascensao entram por Sincro", entraram == 2, entraram.ToString());
            int Caidos() => Movimentos().Count(m => m.codigo == Ascensao && m.para.location == Cemiterio);
            if (Ultima() == GameMessage.SelectIdleCmd)
                Enviar(Inteiro(6));
            yield return Jogar(new int[0], 60f, () => Caidos() == 2 && Ultima() == GameMessage.SelectBattleCmd);
            Verificar("dois Dragoes da Ascensao caem em batalha: so um efeito", Caidos() == 2 && Ativacoes(Efeito(Ascensao, 1)) == 1, $"{Caidos()} caidos, {Ativacoes(Efeito(Ascensao, 1))} efeitos");
            yield return Foto("consertos_ascensao");
            yield return Sair();
        }

        #endregion

        #region Duelos com robo

        int[] resultado;

        IEnumerator Contra(string comando, string deckDoJogador, Func<bool> parar, float limite)
        {
            var arquivo = Program.deckPath + DeckDeTeste + Program.ydkExpansion;
            File.WriteAllText(arquivo, deckDoJogador);
            foreach (var id in new Deck(arquivo).Main)
                Conta.Atual.cartas[id] = 3;
            Colecao.Esquecer();
            Config.Set("DeckInUse", DeckDeTeste);
            Program.instance.ShiftToServant(Program.instance.menu);
            yield return new WaitForSecondsRealtime(1f);
            Program.instance.menu.OnSolo();
            yield return new WaitForSecondsRealtime(1f);
            Program.instance.room.duelEnded = false; // no jogo, a tela de resultado e o Duelar limpam
            Program.instance.solo.Launch(comando, false, true, true);
            var duelo = Program.instance.ocgcore;
            var ate = Time.realtimeSinceStartup + limite;
            while (!duelo.showing && Time.realtimeSinceStartup < ate)
            {
                yield return new WaitForSecondsRealtime(0.3f);
                Confirmar();
                if (!Program.instance.room.showing)
                    continue;
                if (Room.players[Room.selfType] != null && !Room.players[Room.selfType].ready)
                    Program.instance.room.OnReady();
                else if (Room.isHost && Room.players[0] != null && Room.players[1] != null && Room.players[0].ready && Room.players[1].ready)
                    TcpHelper.CtosMessage_HsStart();
            }
            // O fim do duelo anterior continua marcado ate este comecar.
            while (Time.realtimeSinceStartup < ate && (Todas.Count <= 4 || DoDuelo<bool>("duelEnded")))
                yield return new WaitForSecondsRealtime(0.15f);
            var ultima = -1;
            var andou = Time.realtimeSinceStartup;
            var tamanho = 0;
            var travou = false;
            while (Time.realtimeSinceStartup < ate && !parar() && !DoDuelo<bool>("duelEnded"))
            {
                yield return new WaitForSecondsRealtime(0.15f);
                Confirmar();
                var todas = Todas;
                if (Fila.Count != tamanho || Fila.Count == 0 || !DoDuelo<bool>("campoPronto")) // o campo ainda carrega
                    andou = Time.realtimeSinceStartup;
                tamanho = Fila.Count;
                if (Time.realtimeSinceStartup - andou > 20f)
                {
                    travou = true;
                    break;
                }
                if (tamanho > 0 || todas.Count == 0 || todas.Count - 1 == ultima)
                    continue;
                var quantas = todas.Count;
                yield return new WaitForSecondsRealtime(0.35f);
                if (todas.Count != quantas)
                    continue;
                ultima = quantas - 1;
                var resposta = Responder(todas[ultima], true);
                if (resposta != null)
                    Enviar(resposta);
            }
            resultado = new[] { travou ? 1 : 0, DoDuelo<bool>("duelEnded") ? 1 : 0, duelo.turns, Todas.Count, Fila.Count };
        }

        IEnumerator SairDoRobo()
        {
            yield return new WaitForSecondsRealtime(1.5f);
            var duelo = Program.instance.ocgcore;
            if (duelo.currentPopup != null)
            {
                duelo.currentPopup.whenQuitDo = null;
                duelo.currentPopup.Hide();
            }
            if (duelo.showing)
                duelo.OnExit();
            yield return new WaitForSecondsRealtime(2.5f);
            File.Delete(Program.deckPath + DeckDeTeste + Program.ydkExpansion);
        }

        static string DeckSimples() => "#main\n" + string.Concat(new[] { Elfa, 69140098, 11091375, 43096270 + 0, 76103675, 73134081, 8842266, 45311864, 46130346, 19523799, 70095154, 65367484, 45894482, 54343893, 33911264 }.Distinct().SelectMany(c => Enumerable.Repeat(c + "\n", 3))) + "#extra\n!side\n";

        // O caso relatado: o Reciclador de Restolhos manda o O-Leao ao cemiterio e a ficha entra.
        IEnumerator Real()
        {
            var original = File.ReadAllLines("Data/Windbot/Decks/AI_Level8.ydk").ToList();
            var inicio = original.IndexOf("#main") + 1;
            foreach (var c in new[] { "12213463", "26118970", "4334811" }) // na frente: o Reciclador sai na mao inicial
                if (original.Remove(c))
                    original.Insert(inicio, c);
            var arquivo = Path.GetFullPath(Path.Combine(pasta, "AI_Level8_ordenado.ydk")).Replace('\\', '/');
            File.WriteAllLines(arquivo, original);
            var passivo = "#main\n" + string.Concat(new[] { 89631139, 46986414, 74677422, 39111158, 38999506, 70781052, 6368038, 5053103, 77585513, 66788016, 40044918, 89943723, 58932615, 21844576 }.Select(c => $"{c}\n{c}\n{c}\n")) + "#extra\n!side\n";
            var chegou = false;
            yield return Contra($"Name='Nível 8' Deck='Level VIII' DeckFile='{arquivo}' Dialog=Swordsman.PT", passivo, () => chegou = Fila.Count == 0 && Entrou(FichaLeao), 150f);
            Verificar("caso real: a ficha do O-Leao entrou contra o Nivel 8", chegou, $"turno {resultado[2]}, {resultado[3]} mensagens, travou {resultado[0]}");
            yield return Foto("corrente_real");
            var antes = Todas.Count;
            yield return Jogar(new[] { 7 }, 12f, () => Todas.Count > antes + 5 && Fila.Count == 0);
            Verificar("caso real: o duelo segue depois da ficha", Todas.Count > antes, $"{Todas.Count - antes} mensagens novas");
            yield return SairDoRobo();
        }

        static Vector2 NaTela(Vector3 mundo) => Program.instance.camera_.cameraMain.WorldToScreenPoint(mundo);
        static Vector2 NaTela(Component c) => ((RectTransform)c.transform).TransformPoint(((RectTransform)c.transform).rect.center) is var p && c.GetComponentInParent<Canvas>().rootCanvas is var q && q.renderMode == RenderMode.ScreenSpaceOverlay ? (Vector2)p : (Vector2)q.worldCamera.WorldToScreenPoint(p);

        // Um clique de gente: leva o ponteiro, aperta, segura e solta. Passa pelo mesmo caminho do mouse.
        static IEnumerator Clicar(Func<Vector2> onde, float segurando = 0.2f)
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            void Estado(bool apertado)
            {
                var s = new UnityEngine.InputSystem.LowLevel.MouseState { position = onde() };
                if (apertado)
                    s = s.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left);
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse, s);
            }
            Estado(false);
            yield return new WaitForSecondsRealtime(0.15f);
            Estado(true);
            yield return new WaitForSecondsRealtime(segurando);
            Estado(false);
            yield return new WaitForSecondsRealtime(0.15f);
        }

        IEnumerator Cliques()
        {
            var duelo = Program.instance.ocgcore;
            UnityEngine.InputSystem.InputSystem.settings.backgroundBehavior = UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;
            GPS Pilha(CardLocation l) => new GPS { controller = 0, location = (uint)l };
            DuelButton Botao(ButtonType tipo) => Program.instance.ui_.duelButton.GetComponentsInChildren<DuelButton>().FirstOrDefault(b => b.type == tipo && b.transform.localScale.x > 0.9f);

            // Deck Adicional
            yield return Montar("clique_extra", Lua(0, Campo, Elfa) + Lua(0, Campo, Elfa, 1) + string.Concat(Enumerable.Range(0, 15).Select(i => Lua(0, 0x40, 12014404, i, 8))));
            yield return Ate(() => Ultima() == GameMessage.SelectIdleCmd && Fila.Count == 0, 20f);
            yield return new WaitForSecondsRealtime(3.5f);
            yield return Clicar(() => NaTela(GameCard.GetCardPosition(Pilha(CardLocation.Extra))));
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Foto("clique_extra");
            var botao = Botao(ButtonType.SpSummon);
            Verificar("clicar no Deck Adicional mostra o botao de invocar", botao != null, null);
            if (botao != null)
            {
                yield return Clicar(() => NaTela(botao), 0.3f);
                yield return Ate(() => duelo.currentPopup is PopupDuelSelectCard j && j.monos.Count > 0, 4f);
                yield return new WaitForSecondsRealtime(0.8f);
                yield return Foto("clique_extra_janela");
                var janela = duelo.currentPopup as PopupDuelSelectCard;
                Verificar("clicar em invocar abre a escolha", janela != null && janela.monos.Count > 0, janela == null ? "nada abriu" : janela.monos.Count + " cartas");
                if (janela != null)
                {
                    yield return Clicar(() => NaTela(janela.monos[0]));
                    yield return Clicar(() => NaTela(janela.btnConfirm));
                    yield return Ate(() => Ultima() != GameMessage.SelectIdleCmd, 5f);
                    Verificar("confirmar comeca a Invocacao-Xyz", Ultima() != GameMessage.SelectIdleCmd, Ultima().ToString());
                    yield return Jogar(new int[0], 20f, () => NoCampo(12014404) != null);
                    Verificar("o monstro do Deck Adicional entra", NoCampo(12014404) != null, null);
                }
            }
            yield return Sair();

            // Cemiterio e banidas com muitas cartas
            var varias = new[] { 88570004, 46986414, 14965713, Leao, Raio, Enterro, Elfa, 41350418, Jarro, 13243125, Aranha, Buraco };
            yield return Montar("clique_listas", string.Concat(varias.Select((c, i) => Lua(0, 0x10, c, i))) + string.Concat(varias.Select((c, i) => Lua(0, 0x20, c, i))));
            yield return Ate(() => Ultima() == GameMessage.SelectIdleCmd && Fila.Count == 0, 20f);
            yield return new WaitForSecondsRealtime(1f);
            foreach (var (lugar, nome) in new[] { (CardLocation.Grave, "cemiterio"), (CardLocation.Removed, "banidas") })
            {
                yield return Clicar(() => NaTela(GameCard.GetCardPosition(Pilha(lugar))));
                yield return new WaitForSecondsRealtime(2f);
                duelo.list.scrollRect.verticalNormalizedPosition = 0.63f; // cartas cortadas nas duas bordas
                yield return new WaitForSecondsRealtime(0.5f);
                yield return Foto("lista_" + nome);
                var itens = duelo.list.scrollRect.GetComponentsInChildren<CardListItem>();
                Verificar(nome + ": a lista abre com todas e respeita a borda", itens.Length == varias.Length && itens.All(i => i.face.materialForRendering.shader.name == "OmniDeck/Carta na Lista"), itens.Length + " cartas");
            }
            yield return Clicar(() => NaTela(duelo.list.scrollRect.GetComponentsInChildren<CardListItem>()[4]));
            yield return new WaitForSecondsRealtime(1f);
            yield return Foto("lista_descricao");
            yield return Sair();

            // Revelar: uma carta sozinha e a mao inteira do oponente
            const int sentinela = 42829885;
            foreach (var quantas in new[] { 2, 5 })
            {
                yield return Montar("revelar" + quantas, Lua(0, Mao, sentinela) + string.Concat(new[] { Leao, Caveira, Raio, Enterro, Elfa }.Take(quantas).Select((c, i) => Lua(1, Mao, c, i, 8))));
                yield return Ate(() => Ultima() == GameMessage.SelectIdleCmd && Fila.Count == 0, 20f);
                var jogada = StartCoroutine(Jogar(new[] { 5 }, 30f, () => Todas.Any(p => (GameMessage)p.Function == GameMessage.ConfirmCards)));
                yield return Ate(() => Todas.Any(p => (GameMessage)p.Function == GameMessage.ConfirmCards), 20f);
                Verificar($"revelar {quantas}: o jogo pediu para mostrar", Todas.Any(p => (GameMessage)p.Function == GameMessage.ConfirmCards), Ultima().ToString());
                for (var i = 0; i < 6; i++)
                {
                    yield return new WaitForSecondsRealtime(0.5f);
                    yield return Foto($"revelar{quantas}_{i}");
                }
                StopCoroutine(jogada);
                yield return Sair();
            }
        }

        // O brilho do Deck Adicional em varios tamanhos: fotos do momento em que ele aparece e com o mouse em cima.
        IEnumerator Brilho()
        {
            foreach (var (w, h) in new[] { (1280, 720), (1920, 1080), (2560, 1080), (1920, 1200) })
            {
                Screen.SetResolution(w, h, FullScreenMode.Windowed);
                yield return new WaitForSecondsRealtime(1f);
                yield return Montar($"brilho_{w}x{h}", Lua(0, Campo, Elfa) + Lua(0, Campo, Elfa, 1) + string.Concat(Enumerable.Range(0, 15).Select(i => Lua(0, 0x40, 12014404, i, 8))));
                yield return Ate(() => Ultima() == GameMessage.SelectIdleCmd && Fila.Count == 0, 20f);
                yield return new WaitForSecondsRealtime(0.5f);
                yield return Foto($"brilho_{w}x{h}");
                yield return new WaitForSecondsRealtime(0.5f);
                yield return Foto($"brilho_{w}x{h}_b");
                yield return Sair();
            }
        }

        // A mesma jogada em 1x e em 5x, e a pagina das velocidades aberta durante o duelo.
        IEnumerator Ritmo()
        {
            var duelo = Program.instance.ocgcore;
            var tempos = new List<float>();
            foreach (var valor in new[] { 1, 5 })
            {
                foreach (var (tipo, _, _) in RitmoDoDuelo.Tipos)
                    RitmoDoDuelo.Por(tipo, valor);
                yield return Montar("ritmo" + valor, Lua(0, Mao, Raio) + Lua(1, Campo, Leao));
                yield return Ate(() => Ultima() == GameMessage.SelectIdleCmd && Fila.Count == 0, 20f);
                Verificar($"{valor}x: esperando o jogador, tempo normal", Mathf.Approximately(Time.timeScale, 1f), Time.timeScale.ToString());
                var maior = 0f;
                var antes = Time.realtimeSinceStartup;
                var jogada = StartCoroutine(Jogar(new[] { 5 }, 40f, () => false));
                while (!(Entrou(FichaLeao) && Fila.Count == 0) && Time.realtimeSinceStartup - antes < 40f)
                {
                    maior = Mathf.Max(maior, Time.timeScale);
                    yield return null;
                }
                tempos.Add(Time.realtimeSinceStartup - antes);
                Verificar($"{valor}x: a jogada termina", Entrou(FichaLeao) && Mathf.Approximately(maior, valor), $"{tempos.Last():0.0} s, tempo do jogo ate {maior}x");
                if (valor == 5)
                {
                    Program.instance.ShowSubServant(Program.instance.setting);
                    yield return new WaitForSecondsRealtime(1.5f);
                    var pagina = Program.instance.setting.Manager.GetElement<MDPro3.UI.SelectionToggle_Setting>("Page5 Expansions");
                    pagina.OnPointerClick(new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current) { button = UnityEngine.EventSystems.PointerEventData.InputButton.Left });
                    yield return new WaitForSecondsRealtime(1f);
                    var linhas = pagina.Conteudo.GetComponentsInChildren<MDPro3.UI.SelectionButton_Setting>(false);
                    Verificar("uma linha por tipo durante o duelo", linhas.Length == RitmoDoDuelo.Tipos.Count + 1, linhas.Length.ToString());
                    Verificar("configuracoes abertas correm no tempo normal", Mathf.Approximately(Time.timeScale, 1f), Time.timeScale.ToString());
                    yield return Foto("ritmo_pagina");
                    var vistos = new List<string>();
                    for (var i = 0; i < 5; i++)
                    {
                        linhas[1].GetComponent<Button>().onClick.Invoke();
                        vistos.Add(linhas[1].GetModeText());
                    }
                    Verificar("cada clique sobe 1x e volta depois de 5x", string.Join(" ", vistos) == "1x 2x 3x 4x 5x", string.Join(" ", vistos));
                    linhas[1].GetComponent<Button>().onClick.Invoke();
                    Verificar("so o tipo clicado muda", RitmoDoDuelo.De(RitmoDoDuelo.Tipos[0].tipo) == 1 && RitmoDoDuelo.De(RitmoDoDuelo.Tipos[1].tipo) == 5 && RitmoDoDuelo.DeTodos == 0, linhas[0].GetModeText());
                    linhas[0].GetComponent<Button>().onClick.Invoke();
                    Verificar("a linha Todas volta tudo para 1x", RitmoDoDuelo.DeTodos == 1, linhas[0].GetModeText());
                    Program.instance.ExitCurrentServant();
                    yield return new WaitForSecondsRealtime(1f);
                }
                StopCoroutine(jogada);
                yield return Sair();
                Verificar($"{valor}x: fora do duelo, tempo normal", Mathf.Approximately(Time.timeScale, 1f), Time.timeScale.ToString());
            }
            Verificar("5x e mais rapido que 1x", tempos[1] < tempos[0] * 0.6f, $"{tempos[0]:0.0} s contra {tempos[1]:0.0} s");
        }

        // Confirmar duas vezes seguidas: so a primeira vale, e vem a carta que foi clicada.
        IEnumerator CliqueDuplo()
        {
            var duelo = Program.instance.ocgcore;
            const int outra = 46986414;
            yield return Montar("clique_duplo", Lua(0, Mao, Enterro) + Lua(0, 1, Leao) + Lua(0, 1, outra));
            yield return Ate(() => Ultima() == GameMessage.SelectIdleCmd && Fila.Count == 0 && DoDuelo<object>("pergunta") != null, 20f); // recebida nao e o mesmo que perguntada
            var respostas = 0;
            var original = duelo.handler;
            duelo.handler = b => { respostas++; original(b); };
            Enviar(Inteiro(5));
            yield return Ate(() => Ultima() is GameMessage.SelectPlace && Fila.Count == 0, 6f);
            if (Ultima() == GameMessage.SelectPlace && Fila.Count == 0)
                Enviar(Resposta(Todas[Todas.Count - 1], new int[0]));
            yield return Ate(() => duelo.currentPopup is PopupDuelSelectCard j && j.monos.Count == 2, 15f);
            var janela = duelo.currentPopup as PopupDuelSelectCard;
            Verificar("clique duplo: a escolha abriu", janela != null, null);
            if (janela == null)
                yield break;
            respostas = 0;
            yield return new WaitForSecondsRealtime(18f); // mais que o limite do vigia da fila
            Verificar("a escolha do jogador espera sem fechar nem responder", janela != null && duelo.currentPopup == janela && respostas == 0 && Ultima() == GameMessage.SelectCard, $"{respostas} respostas");
            var alvo = janela.monos.First(m => m.card.GetData().Id == outra);
            alvo.button.onClick.Invoke();
            respostas = 0;
            janela.OnConfirm();
            janela.OnConfirm();
            yield return null;
            Verificar("clique duplo: uma resposta so", respostas == 1, respostas.ToString());
            Verificar("clique duplo: a janela nao aceita mais cliques", janela == null || !janela.GetComponent<CanvasGroup>().blocksRaycasts, null);
            yield return Ate(() => Movimentos().Any(m => m.codigo == outra), 8f);
            Verificar("clique duplo: foi a carta escolhida", Movimentos().Any(m => m.codigo == outra) && !Movimentos().Any(m => m.codigo == Leao), null);
            yield return Sair();
        }

        IEnumerator Duelos()
        {
            var robos = new[] { "'Nível 8' Deck='Level VIII'", "'Rank 5' Deck='Rank V'", "'Horus' Deck='Horus'", "'Dragunidade' Deck='Dragunity'", "'Ladrao' Deck='TimeThief'",
                "'Olhos Azuis' Deck='Blue-Eyes'", "'Forca' Deck='SkyStriker'", "'Mago' Deck='DarkMagician'", "'Zoodiac' Deck='Zoodiac'", "'Espadalma' Deck='Swordsoul'" };
            var primeiro = int.Parse(Argumento("-de") ?? "0");
            OcgCore.ritmoDosTestes = float.Parse(Argumento("-ritmo") ?? "1", System.Globalization.CultureInfo.InvariantCulture);
            for (var i = primeiro; i < Math.Min(robos.Length, primeiro + int.Parse(Argumento("-quantos") ?? "2")); i++)
            {
                yield return Contra($"Name={robos[i]} Dialog=Swordsman.PT", DeckSimples(), () => false, 600f);
                Verificar($"duelo {i + 1} contra {robos[i]} chega ao fim", resultado[1] == 1 && resultado[0] == 0 && resultado[3] > 50, $"{resultado[2]} turnos, {resultado[3]} mensagens, {resultado[4]} na fila");
                yield return Foto("corrente_duelo" + (i + 1));
                yield return SairDoRobo();
            }
            OcgCore.ritmoDosTestes = 1f;
        }

        #endregion
    }
}
