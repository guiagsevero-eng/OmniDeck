using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MDPro3;
using MDPro3.YGOSharp.OCGWrapper.Enums;
using OmniDeck.Decks;
using UnityEngine;

namespace OmniDeck.Economia
{
    /// <summary>Liga o duelo as missoes e ao relatorio do deck. Contam duelos contra a IA e online; desafio, teste de mao, replay e plateia nao.</summary>
    public static class RegistroDuelo
    {
        const int TurnosMinimos = 3; // desistir logo no comeco nao conta como duelo disputado

        static bool encerrado = true;
        static DueloJogado diario;
        static int turno;
        static bool minhaVez;

        /// <summary>Um arquivo por conta, ao lado do progresso dela.</summary>
        public static string ArquivoDosDuelos => Path.Combine(Path.GetDirectoryName(Conta.Caminho), "duelos.jsonl");

        static bool Valendo
        {
            get
            {
                var duelo = Program.instance.ocgcore;
                return !encerrado && duelo.condition == OcgCore.Condition.Duel && !duelo.inAi;
            }
        }

        public static void Comecar()
        {
            encerrado = false;
            turno = 0;
            minhaVez = false;
            // Em dupla, parte das jogadas do lado do jogador e do parceiro: fica fora do relatorio.
            var duelo = Program.instance.ocgcore;
            diario = Valendo && !duelo.isTag ? new DueloJogado { deck = Config.Get("DeckInUse", string.Empty), quando = DateTime.Now, comecou = duelo.isFirst, oponente = Room.fromSolo ? Confronto.TelaContraIA.OponenteAtual : null } : null;
        }

        /// <summary>Cartas compradas antes do primeiro turno formam a mao inicial.</summary>
        public static void Comprar(bool meu, IEnumerable<int> cartas)
        {
            if (meu && turno == 0)
                diario?.mao.AddRange(cartas.Where(c => c > 0));
        }

        /// <summary>Chamado quando um turno comeca: o campo ainda e o do fim do turno anterior.</summary>
        public static void NovoTurno(bool meu, int numero)
        {
            GuardarCampo();
            (turno, minhaVez) = (numero, meu);
        }

        static void GuardarCampo()
        {
            if (diario == null || !minhaVez)
                return;
            var campo = new CampoFinal { turno = turno };
            foreach (var carta in Program.instance.ocgcore.cards)
            {
                var local = carta.p.location;
                if (carta.p.controller != 0 || (local & (uint)CardLocation.Onfield) == 0 || (local & (uint)CardLocation.Overlay) != 0 || carta.GetData().Id <= 0)
                    continue;
                campo.cartas.Add(carta.GetData().Id);
                if ((local & (uint)CardLocation.MonsterZone) != 0 && (carta.p.position & (int)CardPosition.FaceUp) != 0)
                    campo.ataque += Math.Max(0, carta.GetData().Attack);
            }
            diario.campos.Add(campo);
        }

        public static void Registrar(Evento evento, bool meu, int quantidade = 1, int carta = 0)
        {
            if (meu && minhaVez && carta > 0)
                diario?.jogadas.Add(new Jogada { turno = turno, carta = carta, tipo = evento == Evento.Invocacao ? TipoJogada.Invocacao : evento == Evento.Especial ? TipoJogada.Especial : TipoJogada.Efeito });
            if (meu && Valendo)
                Missoes.Registrar(evento, quantidade, false);
        }

        public static void Terminar(bool venceu, bool empatou, int turnos)
        {
            if (Valendo)
                Relatar(venceu, empatou, turnos);
            diario = null;
            if (Valendo)
            {
                if (venceu || turnos >= TurnosMinimos)
                    Missoes.Registrar(Evento.Duelo, 1, false);
                if (venceu)
                    Missoes.Registrar(Evento.Vitoria, 1, false);
                Conta.Salvar();
            }
            encerrado = true;
        }

        // Quem sai antes de o jogador agir nao diz nada sobre o deck.
        static void Relatar(bool venceu, bool empatou, int turnos)
        {
            if (diario == null || turnos < 2 && diario.jogadas.Count == 0)
                return;
            GuardarCampo();
            (diario.venceu, diario.empatou, diario.turnos) = (venceu, empatou, turnos);
            try
            {
                DiarioDuelos.Acrescentar(ArquivoDosDuelos, diario);
            }
            catch (Exception erro) when (erro is IOException || erro is UnauthorizedAccessException)
            {
                Debug.LogError("[Relatorio] nao foi possivel gravar o duelo: " + erro.Message);
            }
        }
    }
}
