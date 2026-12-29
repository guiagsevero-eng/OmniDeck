using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MDPro3;
using MDPro3.Net;
using MDPro3.YGOSharp;
using OmniDeck.Confronto;
using UnityEngine;

namespace OmniDeck.Economia
{
    // Parte "confronto": do botao Duelar ate o duelo abrir. Passos: partidas, voltar, falha.
    public partial class EconomiaAutoTeste
    {
        static TelaContraIA Contra_IA => Program.instance.contraIA;
        readonly List<EstadoConfronto> passados = new List<EstadoConfronto>();
        readonly HashSet<string> vistas = new HashSet<string>();
        bool salaApareceu, janelaApareceu;
        int jogadaDoTeste;
        float esperouMao;

        IEnumerator Confrontos()
        {
            var deckAntes = Config.Get("DeckInUse", string.Empty);
            File.WriteAllText(Program.deckPath + DeckDeTeste + Program.ydkExpansion, DeckSimples());
            Config.Set("DeckInUse", DeckDeTeste);
            Program.instance.ShiftToServant(Contra_IA);
            yield return Ate(() => Contra_IA.showing && Contra_IA.Pronta, 20f);
            Verificar("a tela de escolha abriu", Contra_IA.Pronta, $"{Contra_IA.Tela.Achados.Count} oponentes");
            yield return new WaitForSecondsRealtime(3f);
            yield return Foto("escolha");
            foreach (var carta in new Deck(Program.deckPath + DeckDeTeste + Program.ydkExpansion).Main)
                Conta.Atual.cartas[carta] = 3;
            Contra_IA.Confronto.Mudou += e =>
            {
                passados.Add(e);
                if (e == EstadoConfronto.Efeito)
                    vistas.Add(Contra_IA.Confronto.UltimoResultado.Item1 + "x" + Contra_IA.Confronto.UltimoResultado.Item2);
            };
            var passo = Argumento("-passo") ?? "partidas";
            if (passo == "partidas")
                yield return Partidas();
            else if (passo == "seguidos")
                yield return Seguidos();
            else if (passo == "voltar")
                yield return VoltarEmCadaEstado();
            else
                yield return SemOponente();
            File.Delete(Program.deckPath + DeckDeTeste + Program.ydkExpansion);
            Config.Set("DeckInUse", deckAntes);
        }

        // Joga ate "parar" ficar verdadeiro, com uma tecla por decisao e mais nada.
        IEnumerator Confrontar(string id, int jogada, bool euComeco, bool depressa, Func<bool> parar, string foto = null)
        {
            passados.Clear();
            (salaApareceu, janelaApareceu, jogadaDoTeste) = (false, false, jogada);
            Contra_IA.Tela.Marcar(id);
            var c = Contra_IA.Confronto;
            var inicio = Time.realtimeSinceStartup;
            esperouMao = -1f;
            var fotos = new HashSet<EstadoConfronto>();
            Contra_IA.Duelar();
            while (!parar() && Time.realtimeSinceStartup - inicio < 60f)
            {
                salaApareceu |= Program.instance.room.showing;
                janelaApareceu |= Program.instance.ui_.popup.childCount > 0;
                if (c.Estado == EstadoConfronto.Escolhendo && esperouMao < 0f)
                    esperouMao = Time.realtimeSinceStartup - inicio;
                if (foto != null && c.Aberto && fotos.Add(c.Estado))
                {
                    yield return new WaitForSecondsRealtime(0.45f);
                    yield return Foto(foto + "_" + c.Estado);
                }
                if (c.Estado == EstadoConfronto.Escolhendo)
                    c.Escolher(jogada);
                else if (c.Estado == EstadoConfronto.EscolhendoQuemComeca)
                    c.Escolher(euComeco ? 0 : 1);
                else if (depressa && c.Aberto)
                    c.Adiantar();
                yield return null;
            }
        }

        // As primeiras mensagens so sao lidas depois que o campo carrega; Start diz quem comeca.
        static bool Comecou() => Todas.Count > 4 && Fila.Count == 0;

        IEnumerator Partidas()
        {
            var primeira = int.Parse(Argumento("-de") ?? "0");
            var quantas = int.Parse(Argumento("-quantos") ?? "5");
            var todos = Contra_IA.Tela.Achados.Select(o => o.id).ToList();
            for (var i = primeira; i < primeira + quantas; i++)
            {
                var id = todos[i * 7 % todos.Count];
                var duelo = Program.instance.ocgcore;
                yield return Confrontar(id, i % 3, i % 2 == 0, i > primeira, () => duelo.showing, i == primeira ? "partida" : null);
                var c = Contra_IA.Confronto;
                var (a, b) = c.UltimoResultado;
                var frase = a % 3 + 1 == b ? $"venceu / {(b == 2 ? "Pedra quebra tesoura" : b == 3 ? "Papel embrulha pedra" : "Tesoura corta papel")}" : $"Você venceu! / {(a == 2 ? "Pedra quebra tesoura" : a == 3 ? "Papel embrulha pedra" : "Tesoura corta papel")}";
                Verificar($"partida {i + 1} ({id}): do botao ao duelo sem sala nem janela", duelo.showing && !salaApareceu && !janelaApareceu, $"escolha da jogada em {esperouMao:0.0} s, {string.Join(" ", passados)}");
                Verificar($"partida {i + 1}: a frase bate com o servidor", c.FraseDoResultado != null && c.FraseDoResultado.EndsWith(frase), $"{a} x {b}: {c.FraseDoResultado}");
                yield return Ate(Comecou, 40f);
                var anunciado = c.UltimaFrase == "Você começa";
                Verificar($"partida {i + 1}: comeca quem foi anunciado", Comecou() && duelo.isFirst == anunciado, $"{c.UltimaFrase}; no duelo {(duelo.isFirst ? "eu" : "ele")}; {Todas.Count} mensagens");
                if (i == primeira)
                {
                    yield return new WaitForSecondsRealtime(3f);
                    yield return Foto("partida_duelo");
                }
                duelo.OnExit();
                yield return Ate(() => Contra_IA.showing && Contra_IA.Pronta && !Contra_IA.inTransition, 20f);
                Verificar($"partida {i + 1}: volta com o mesmo oponente marcado", Contra_IA.Tela.Escolhido == id, Contra_IA.Tela.Escolhido);
                yield return new WaitForSecondsRealtime(0.3f);
            }
            Linha("combinacoes vistas: " + string.Join(", ", vistas.OrderBy(v => v)));
        }

        // Duelo terminado, resultado confirmado e outro duelo, como o jogador faz.
        IEnumerator Seguidos()
        {
            var duelo = Program.instance.ocgcore;
            string Situacao() => $"duelo {duelo.showing}, escolha {Contra_IA.showing}, sala {Program.instance.room.showing}, atual {Program.instance.currentServant?.GetType().Name}, mensagens {Todas.Count}, fila {Fila.Count}, fim {DoDuelo<bool>("duelEnded")}";
            for (var i = 0; i < 3; i++)
            {
                yield return Confrontar(Contra_IA.Tela.Achados[i + 1].id, i, true, true, () => duelo.showing);
                yield return Ate(() => Comecou() && !DoDuelo<bool>("duelEnded"), 30f);
                Verificar($"duelo seguido {i + 1} abre", duelo.showing && Comecou() && !DoDuelo<bool>("duelEnded"), Situacao());
                yield return new WaitForSecondsRealtime(3f);
                TcpHelper.CtosMessage_Surrender();
                yield return Ate(() => DoDuelo<bool>("duelEnded"), 30f);
                yield return new WaitForSecondsRealtime(5f);
                yield return Foto("fim" + (i + 1));
                Verificar($"duelo seguido {i + 1} termina", DoDuelo<bool>("duelEnded"), Situacao());
                if (duelo.currentPopup != null) // pergunta se quer guardar o replay
                {
                    duelo.currentPopup.whenQuitDo = null;
                    duelo.currentPopup.Hide();
                }
                yield return new WaitForSecondsRealtime(0.5f);
                duelo.OnDuelResultConfirmed();
                yield return Ate(() => Contra_IA.showing && Contra_IA.Pronta && !Contra_IA.inTransition && !duelo.showing, 20f);
                Verificar($"duelo seguido {i + 1} volta para a escolha", Contra_IA.showing && !duelo.showing, Situacao());
                yield return new WaitForSecondsRealtime(1f);
            }
        }

        IEnumerator VoltarEmCadaEstado()
        {
            foreach (var estado in new[] { EstadoConfronto.Confronto, EstadoConfronto.Escolhendo, EstadoConfronto.Contando, EstadoConfronto.Revelando, EstadoConfronto.Efeito, EstadoConfronto.Vencedor,
                EstadoConfronto.EscolhendoQuemComeca, EstadoConfronto.OponenteEscolhendo, EstadoConfronto.QuemComeca })
            {
                var c = Contra_IA.Confronto;
                // Vencedor e perdedor dependem da sorte: tenta algumas vezes.
                for (var vez = 0; vez < 8; vez++)
                {
                    yield return Confrontar("level-viii", vez % 3, true, true, () => c.Estado == estado || Program.instance.ocgcore.showing || c.Estado == EstadoConfronto.QuemComeca);
                    if (c.Estado == estado)
                        break;
                    Contra_IA.Desistir();
                    yield return null;
                }
                var chegou = c.Estado == estado;
                var porta = Contra_IA.Porta;
                Contra_IA.Desistir();
                yield return null;
                Verificar($"voltar em {estado}", chegou && !c.Aberto && !Contra_IA.EmConfronto && !Program.instance.ocgcore.showing, $"porta {porta}");
                yield return Ate(() => TcpHelper.IsPortAvailable(porta), 3f);
                Verificar($"voltar em {estado}: servidor fechado", !YgoServer.ServerRunning() && TcpHelper.IsPortAvailable(porta), null);
            }
            var duelo = Program.instance.ocgcore;
            yield return Confrontar("level-viii", 0, true, true, () => duelo.showing);
            Verificar("depois de tantas voltas, o duelo abre na mesma porta", duelo.showing && Contra_IA.Porta == 7911, $"porta {Contra_IA.Porta}");
            // Sair com o campo ainda carregando tambem precisa voltar para a escolha.
            duelo.OnExit();
            yield return Ate(() => Contra_IA.showing && Contra_IA.Pronta && !Contra_IA.inTransition, 30f);
            Verificar("sair com o campo carregando volta para a escolha", Contra_IA.showing && Contra_IA.Pronta, null);
            yield return Confrontar("level-viii", 0, true, true, () => duelo.showing);
            yield return Ate(Comecou, 60f);
            Verificar("e o duelo seguinte abre", duelo.showing && Comecou(), $"{Todas.Count} mensagens");
            yield return new WaitForSecondsRealtime(2f);
            yield return Foto("duelo_depois_de_sair");
            duelo.OnExit();
            yield return Ate(() => Contra_IA.showing && Contra_IA.Pronta, 20f);
        }

        IEnumerator SemOponente()
        {
            var c = Contra_IA.Confronto;
            Contra_IA.ComandoDeTeste = "Name='Ninguem' Deck='Level VIII' DeckFile='nao-existe.ydk' Dialog=Swordsman.PT";
            var inicio = Time.realtimeSinceStartup;
            yield return Confrontar("level-viii", 0, true, false, () => c.Estado == EstadoConfronto.SemResposta);
            var demorou = Time.realtimeSinceStartup - inicio;
            yield return Foto("sem_resposta");
            Verificar("robo que nao entra mostra o motivo", c.Estado == EstadoConfronto.SemResposta && demorou < 22f, $"{demorou:0.0} s");
            Contra_IA.ComandoDeTeste = null;
            c.GetComponentsInChildren<Decks.BotaoEditor>().First(b => b.name == "denovo").Acionar();
            yield return Ate(() => c.Estado == EstadoConfronto.Escolhendo, 25f);
            Verificar("tentar de novo chega na escolha da jogada", c.Estado == EstadoConfronto.Escolhendo, $"porta {Contra_IA.Porta}");
            Contra_IA.Desistir();
            yield return new WaitForSecondsRealtime(0.5f);
            Verificar("e da para voltar", !c.Aberto, null);
        }
    }
}
