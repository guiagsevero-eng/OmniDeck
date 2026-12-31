using MDPro3.YGOSharp.OCGWrapper.Enums;
using OmniDeck.Duelo;
using UnityEngine;

namespace MDPro3
{
    // As animacoes do duelo seguem o tempo do jogo, uma mensagem de cada vez: basta correr o tempo na velocidade do tipo que esta passando.
    public partial class OcgCore
    {
        /// <summary>So os testes usam: acelera tudo, alem do que o jogador escolheu.</summary>
        public static float ritmoDosTestes = 1f;
        /// <summary>O tipo que esta na tela. Nulo: nada passando, o jogo espera alguem.</summary>
        TipoDeAnimacao? animando;

        static TipoDeAnimacao? TipoDa(GameMessage mensagem) => mensagem switch
        {
            GameMessage.Start => TipoDeAnimacao.Abertura,
            GameMessage.NewTurn or GameMessage.NewPhase => TipoDeAnimacao.Turno,
            GameMessage.Draw => TipoDeAnimacao.Compra,
            GameMessage.Move or GameMessage.PosChange or GameMessage.Set or GameMessage.Swap or GameMessage.TagSwap or GameMessage.ReloadField or GameMessage.SwapGraveDeck => TipoDeAnimacao.Movimento,
            GameMessage.ShuffleDeck or GameMessage.ShuffleHand or GameMessage.ShuffleSetCard or GameMessage.ReverseDeck => TipoDeAnimacao.Embaralhar,
            GameMessage.Summoning or GameMessage.SpSummoning or GameMessage.FlipSummoning => TipoDeAnimacao.Invocacao,
            GameMessage.Chaining => TipoDeAnimacao.Ativacao,
            GameMessage.Chained or GameMessage.ChainSolving or GameMessage.ChainSolved or GameMessage.ChainEnd or GameMessage.ChainNegated or GameMessage.ChainDisabled => TipoDeAnimacao.Corrente,
            GameMessage.BecomeTarget or GameMessage.RandomSelected or GameMessage.ConfirmCards or GameMessage.ConfirmDecktop or GameMessage.DeckTop => TipoDeAnimacao.Alvo,
            GameMessage.Attack or GameMessage.Battle => TipoDeAnimacao.Ataque,
            GameMessage.Damage or GameMessage.Recover or GameMessage.PayLpCost or GameMessage.LpUpdate => TipoDeAnimacao.Dano,
            GameMessage.TossCoin or GameMessage.TossDice => TipoDeAnimacao.Sorte,
            _ => null
        };

        void MarcarRitmo(GameMessage mensagem)
        {
            if (EsperaResposta(mensagem) || mensagem == GameMessage.Win)
                animando = null;
            else
                animando = TipoDa(mensagem) ?? animando; // as que nao animam deixam a anterior terminar
            AjustarRitmo();
        }

        void AjustarRitmo()
        {
            // O golpe final tem a propria camera lenta.
            if (!showing || GolpeFinal)
                return;
            if (packages.Count == 0 && messagePass && Program.TimePassed() >= MessageBeginTime)
                animando = null;
            var ritmo = ritmoDosTestes;
            if (Program.instance.currentSubServant == null && animando is { } tipo)
                ritmo *= RitmoDoDuelo.De(MonsterCutin.Passando ? TipoDeAnimacao.Cena : TimelineManager.inSummonMaterial ? TipoDeAnimacao.Invocacao : tipo);
            if (!Mathf.Approximately(Program.instance.timeScale, ritmo))
                Program.instance.timeScale = ritmo;
        }

        bool GolpeFinal => turns > 0 && (life0 <= 0 || life1 <= 0);
    }
}
