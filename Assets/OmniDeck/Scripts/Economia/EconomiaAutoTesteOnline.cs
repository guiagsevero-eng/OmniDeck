using System;
using System.Collections;
using System.IO;
using System.Linq;
using MDPro3;
using MDPro3.YGOSharp;
using MDPro3.YGOSharp.OCGWrapper.Enums;
using OmniDeck.Acesso;
using OmniDeck.Online;
using TMPro;
using UnityEngine;

namespace OmniDeck.Economia
{
    // Parte "online": o jogo contra o servidor local (tools/online.ps1), com robos nas salas.
    public partial class EconomiaAutoTeste
    {
        static TelaOnline Salas => Program.instance.salas;
        static BotaoKit NaTela(string nome) => Salas.Botoes.FirstOrDefault(b => b.name == nome);
        static SalaNaLista Sala(string nome) => Nuvem.Salas.Values.FirstOrDefault(s => s.nome == nome);

        static void Digitar(string campo, string texto) => Salas.GetComponentsInChildren<TMP_InputField>(false).Last(c => c.name == campo).text = texto;

        IEnumerator OnlineNaNuvem()
        {
            var ids = new[] { 70095154, 54343893, 33911264, 69140098, 43096270, 65367484, 45894482, 46130346, 19523799, 76103675, 73134081, 56260110, 45311864, 8842266 };
            File.WriteAllText(Program.deckPath + DeckDeTeste + Program.ydkExpansion, "#main\n" + string.Join("\n", ids.SelectMany(i => Enumerable.Repeat(i, 3))) + "\n#extra\n!side\n");
            foreach (var id in ids)
                Conta.Atual.cartas[id] = 3;
            Colecao.Esquecer();
            Config.Set("DeckInUse", DeckDeTeste);

            Program.instance.menu.OnOnline();
            yield return Ate(() => Nuvem.Estado == EstadoPraca.SemConta, 8f);
            yield return Assentar();
            Verificar("sem conta, a tela explica e nao mostra salas", Nuvem.Estado == EstadoPraca.SemConta && NaTela("Criar") == null && NaTela("Tentar") != null, Nuvem.Estado.ToString());
            yield return Foto("sem_conta");
            Contas.Atual.Lembrar = false;
            var login = Contas.Atual.EntrarAsync("prova@omnideck.local", "prova", default);
            yield return Ate(() => login.IsCompleted, 10f);
            Verificar("entrou na conta de teste", login.IsCompleted && login.Result.Entrou && Contas.Atual.PodeJogarOnline, null);
            Nuvem.AbrirPraca();
            yield return Ate(() => Sala("Sala do Rival") != null && Sala("Só amigos") != null, 15f);
            Verificar("a lista chega com as salas do servidor", Nuvem.Estado == EstadoPraca.Ligada && Nuvem.Nome == "Njogador", $"{Nuvem.Estado} {Nuvem.Nome} {Nuvem.Salas.Count} salas, {Nuvem.Jogadores} online");
            switch (Argumento("-passo"))
            {
                case "salas": yield return ListaDeSalas(); break;
                case "duelo": yield return DueloOnline(false); break;
                case "convite": yield return DueloOnline(true); break;
                case "assistir": yield return AssistirOnline(); break;
            }
        }

        IEnumerator ListaDeSalas()
        {
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Foto("salas");
            Verificar("sala com vaga tem Entrar, em duelo tem Assistir", NaTela("Entrar_" + Sala("Sala do Rival").codigo) != null && NaTela("Entrar_" + Sala("Duelo para assistir").codigo) == null && NaTela("Assistir_" + Sala("Duelo para assistir").codigo) != null, null);
            Digitar("Busca", "rival");
            yield return new WaitForSecondsRealtime(0.8f);
            Verificar("busca por nome", Salas.Visiveis.Count == 1 && Salas.Botoes.Count(b => b.name.StartsWith("Entrar_")) == 1, Salas.Visiveis.Count.ToString());
            Digitar("Busca", "zzz");
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Foto("busca_vazia");
            Digitar("Busca", "");
            yield return Clicar(NaTela("Modo"));
            yield return Clicar(NaTela("Modo"));
            Verificar("filtro de duplas", Salas.Visiveis.Count == 1 && Salas.Visiveis[0].duplas, Salas.Visiveis.Count.ToString());
            yield return Clicar(NaTela("Modo"));
            yield return Clicar(NaTela("Vaga"));
            Verificar("filtro com vaga", Salas.Visiveis.Count > 0 && Salas.Visiveis.All(s => s.TemVaga), Salas.Visiveis.Count.ToString());
            yield return Clicar(NaTela("Vaga"));

            yield return new WaitForSecondsRealtime(0.8f);
            yield return Clicar(NaTela("Entrar_" + Sala("Só amigos").codigo));
            Digitar("Senha", "errada");
            yield return Clicar(NaTela("Entrar"));
            yield return Ate(() => !Nuvem.NaSala && NaTela("Entrar") != null, 6f);
            yield return Foto("senha_errada");
            Verificar("senha errada volta a pedir", !Nuvem.NaSala && Salas.CamadaAberta && Salas.GetComponentsInChildren<TextMeshProUGUI>().Any(t => t.text == "Senha incorreta."), null);
            Digitar("Senha", "abc");
            yield return Clicar(NaTela("Entrar"));
            yield return Ate(() => Program.instance.room.showing, 8f);
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Foto("sala_duplas");
            Verificar("senha certa entra; quatro lugares", Program.instance.room.showing && Room.mode == 2 && Room.selfType == 1, $"modo {Room.mode} lugar {Room.selfType}");
            Verificar("a lista da sala e a mesma do jogo", BanlistManager.GetName(Room.lfList) == Decks_Lista("OCG"), BanlistManager.GetName(Room.lfList));
            Program.instance.ExitCurrentServant();
            yield return Ate(() => Salas.showing && Nuvem.Estado == EstadoPraca.Ligada, 8f);
            Verificar("sair da sala volta para a lista", Salas.showing && !Nuvem.NaSala && !Program.instance.room.showing, null);

            yield return new WaitForSecondsRealtime(1f);
            yield return Clicar(NaTela("Codigo"));
            Digitar("CodigoDaSala", "zzzzzz");
            yield return Clicar(NaTela("Entrar"));
            yield return Ate(() => !Nuvem.NaSala, 6f);
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Foto("codigo_errado");
            Verificar("codigo que nao existe avisa e fica na lista", Salas.showing && !Salas.CamadaAberta && !Nuvem.NaSala, null);

            yield return Clicar(NaTela("Criar"));
            yield return Clicar(NaTela("Acesso"));
            yield return Clicar(NaTela("Acesso"));
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Foto("criar");
            yield return Clicar(NaTela("Confirmar"));
            Verificar("senha vazia nao cria", Salas.CamadaAberta && !Nuvem.NaSala, null);
            yield return Clicar(NaTela("Acesso"));
            yield return Clicar(NaTela("Acesso"));
            Digitar("NomeDaSala", "Minha sala");
            yield return Clicar(NaTela("Confirmar"));
            yield return Ate(() => Program.instance.room.showing, 10f);
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Foto("minha_sala");
            Verificar("criou e entrou como dono, com codigo", Program.instance.room.showing && Room.isHost && Nuvem.Codigo?.Length == 6 && Nuvem.NomeDaSala == "Minha sala", Nuvem.Codigo);
            Verificar("a lista da sala e a do jogo", BanlistManager.GetName(Room.lfList) == Decks_Lista("TCG"), BanlistManager.GetName(Room.lfList));
            Program.instance.room.OnToObserver();
            yield return Ate(() => Room.selfType == 7, 4f);
            Verificar("passa para a plateia", Room.selfType == 7, Room.selfType.ToString());
            Program.instance.room.OnToDuel();
            yield return Ate(() => Room.selfType == 0, 4f);
            Verificar("volta a jogar e continua dono", Room.selfType == 0 && Room.isHost, Room.selfType.ToString());
            Program.instance.ExitCurrentServant();
            yield return Ate(() => Salas.showing && Nuvem.Estado == EstadoPraca.Ligada, 8f);
            yield return new WaitForSecondsRealtime(1f);
            yield return Clicar(NaTela("Aba1"));
            yield return Ate(() => Nuvem.Historico != null, 5f);
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Foto("historico_vazio");
            Verificar("historico sem partidas", Nuvem.Historico?.Count == 0, null);
            Program.instance.ExitCurrentServant();
            yield return new WaitForSecondsRealtime(1.5f);
            Verificar("voltar leva ao inicio e desliga", Program.instance.menu.showing && Nuvem.Estado == EstadoPraca.Desligada, null);
        }

        static string Decks_Lista(string regiao) => DeckNaLista.MaisNova(regiao).Name;

        IEnumerator DueloOnline(bool convido)
        {
            yield return new WaitForSecondsRealtime(1f);
            var duelo = Program.instance.ocgcore;
            if (convido)
            {
                yield return Clicar(NaTela("Criar"));
                Digitar("NomeDaSala", "Convite do teste");
                yield return Clicar(NaTela("Confirmar"));
                yield return Ate(() => Program.instance.room.showing && Room.players[1] != null, 15f);
                Verificar("um jogador entra na minha sala", Room.players[1]?.name == "Nconvidado", Room.players[1]?.name);
            }
            else
            {
                yield return Clicar(NaTela("Entrar_" + Sala("Sala do Rival").codigo));
                yield return Ate(() => Program.instance.room.showing, 10f);
            }
            yield return new WaitForSecondsRealtime(1f);
            TcpHelper.CtosMessage_Chat("Bom duelo!");
            Program.instance.room.OnReady();
            yield return new WaitForSecondsRealtime(1f);
            yield return Foto("sala_prontos");
            Verificar("fico pronto com o meu deck", Room.players[Room.selfType]?.ready == true, null);
            if (convido)
            {
                yield return Ate(() => Room.players[1]?.ready == true, 8f);
                Program.instance.room.OnStart();
            }
            for (var ate = Time.realtimeSinceStartup + 25f; !duelo.showing && Time.realtimeSinceStartup < ate;)
            {
                yield return new WaitForSecondsRealtime(0.4f);
                if (Janela() != null)
                    yield return Foto("escolha_da_ordem");
                Confirmar();
            }
            Verificar("o duelo abre", duelo.showing, null);
            yield return JogarOnline(25f, () => Todas.Count(p => p.Function == (int)GameMessage.NewTurn) >= 3);
            yield return Foto("duelo");
            yield return Ate(() => Fila.Count == 0, 10f); // o turno na tela vem depois das animacoes
            var turno = duelo.turns;
            var cartas = Contagem();

            // A internet cai no meio e volta sozinha.
            Nuvem.Cortar();
            yield return Ate(() => Nuvem.Reconectando, 5f);
            yield return Foto("reconectando");
            Verificar("a queda aparece na tela e o duelo nao fecha", Nuvem.Reconectando && duelo.showing, null);
            yield return Ate(() => !Nuvem.Reconectando, 20f);
            yield return Ate(() => Fila.Count == 0, 10f);
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Foto("voltou");
            Verificar("voltou ao mesmo duelo", duelo.showing && !duelo.duelEnded && duelo.turns >= turno && duelo.turns <= turno + 1, $"turno {turno} e depois {duelo.turns}; cartas {cartas} e depois {Contagem()}");
            var veladas = duelo.cards.Count(c => c.p.controller == 1 && (c.p.location & (uint)CardLocation.Hand) > 0 && c.GetData().Id > 0);
            Verificar("a mao do adversario continua escondida", veladas == 0, veladas + " reveladas");
            yield return JogarOnline(240f, () => duelo.duelEnded);
            Verificar("o duelo chega ao fim", duelo.duelEnded, "turno " + duelo.turns);
            if (!duelo.duelEnded)
            {
                TcpHelper.CtosMessage_Surrender();
                yield return Ate(() => duelo.duelEnded, 10f);
            }
            yield return new WaitForSecondsRealtime(3f);
            yield return Foto("fim");
            duelo.OnDuelResultConfirmed();
            yield return Ate(() => Salas.showing && Nuvem.Estado == EstadoPraca.Ligada, 15f);
            Verificar("depois do duelo volta para as salas", Salas.showing && !Nuvem.NaSala, null);
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Clicar(NaTela("Aba1"));
            yield return Ate(() => Nuvem.Historico?.Count > 0, 6f);
            yield return new WaitForSecondsRealtime(1f);
            yield return Foto("historico");
            Verificar("a partida entrou no historico", Nuvem.Historico?.Count == 1 && Nuvem.Historico[0].jogadores.Length == 2 && Nuvem.Historico[0].turnos > 0, null);
        }

        static string Contagem() => string.Join(" ", Program.instance.ocgcore.cards.Where(c => c.p.location != 0).GroupBy(c => (c.p.controller, c.p.location & 0x7F)).OrderBy(g => g.Key).Select(g => $"{g.Key.Item1}:{g.Key.Item2:X}={g.Count()}"));

        IEnumerator JogarOnline(float limite, Func<bool> parar)
        {
            var respondida = -1;
            for (var ate = Time.realtimeSinceStartup + limite; Time.realtimeSinceStartup < ate && !parar();)
            {
                yield return new WaitForSecondsRealtime(0.15f);
                var todas = Todas;
                var quantas = todas.Count;
                if (Fila.Count > 0 || quantas == 0 || quantas - 1 == respondida)
                    continue;
                yield return new WaitForSecondsRealtime(0.35f); // o jogo responde sozinho parte das perguntas
                if (todas.Count != quantas || parar())
                    continue;
                respondida = quantas - 1;
                var resposta = Responder(todas[respondida], Program.instance.ocgcore.turns > 8);
                if (resposta != null)
                    Enviar(resposta);
            }
        }

        IEnumerator AssistirOnline()
        {
            yield return new WaitForSecondsRealtime(1f);
            var duelo = Program.instance.ocgcore;
            yield return Ate(() => Sala("Duelo para assistir")?.estado == "duelo", 10f);
            yield return new WaitForSecondsRealtime(1f);
            yield return Clicar(NaTela("Assistir_" + Sala("Duelo para assistir").codigo));
            yield return Ate(() => duelo.showing, 15f);
            yield return Ate(() => duelo.cards.Count > 0 && Fila.Count == 0, 20f);
            yield return new WaitForSecondsRealtime(3f);
            yield return Foto("assistindo");
            var maos = duelo.cards.Count(c => (c.p.location & (uint)CardLocation.Hand) > 0);
            var vistas = duelo.cards.Count(c => (c.p.location & (uint)CardLocation.Hand) > 0 && c.GetData().Id > 0);
            Verificar("quem assiste entra no meio e nao ve nenhuma mao", duelo.showing && duelo.condition == OcgCore.Condition.Watch && maos > 0 && vistas == 0, $"{maos} cards nas maos, {vistas} vistas");
            var turno = duelo.turns;
            yield return Ate(() => duelo.turns > turno || duelo.duelEnded, 60f);
            Verificar("a plateia acompanha ao vivo", duelo.turns > turno || duelo.duelEnded, $"turno {turno} e depois {duelo.turns}");
            duelo.OnDuelResultConfirmed(true);
            yield return Ate(() => Salas.showing && Nuvem.Estado == EstadoPraca.Ligada, 15f);
            Verificar("sair da plateia volta para as salas", Salas.showing && !Nuvem.NaSala, null);
        }
    }
}
