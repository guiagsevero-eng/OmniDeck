using System;
using System.Collections.Generic;
using System.Linq;
using MDPro3;
using OmniDeck.UI;
using TMPro;
using UnityEngine;

namespace OmniDeck.Economia
{
    /// <summary>Missoes do dia, da semana e do mes, a trilha do passe e os presentes dos 7 primeiros dias.</summary>
    public class TelaMissoes : TelaBase
    {
        public const int AbaPasse = 3, AbaLogin = 4;
        TextMeshProUGUI prazo;
        float proximo;

        protected override string Titulo => "Missões e passe";
        protected override IReadOnlyList<string> Abas => new[] { "Diárias", "Semanais", "Mensais", "Passe", "7 dias de login" };
        protected override int AvisosDaAba(int indice) => indice == AbaLogin ? (Recompensas.Pronta ? 1 : 0) : indice == AbaPasse ? Passe.Prontas() : Missoes.Prontas((Ciclo)indice);

        Ciclo Ciclo => aba == AbaPasse ? Ciclo.Mensal : aba == AbaLogin ? Ciclo.Diaria : (Ciclo)aba;

        protected override void MontarPagina()
        {
            prazo = Kit.Texto(palco, "Prazo", 120f, Y + 5 * 82f + 10f, 320f, 70f, string.Empty, 23f, HorizontalAlignmentOptions.Left, false, new Color(1f, 1f, 1f, 0.75f));
            AtualizarPrazo();
            if (aba == AbaLogin)
                MontarLogin();
            else if (aba == AbaPasse)
                MontarPasse();
            else
                MontarMissoes();
        }

        void MontarMissoes()
        {
            var lista = Missoes.Lista(Ciclo);
            for (var i = 0; i < lista.Count; i++)
            {
                var missao = lista[i];
                var linha = Kit.Painel(pagina, "Missao_" + missao.id, 0f, i * 172f, L, 154f);
                Kit.Texto(linha, "Texto", 32f, 16f, 760f, 56f, missao.Texto, 31f, HorizontalAlignmentOptions.Left, true);
                Kit.Barra(linha, 32f, 100f, 560f, 16f, missao.Progresso / (float)missao.meta);
                Kit.Texto(linha, "Progresso", 610f, 86f, 220f, 44f, $"{missao.Progresso:N0} / {missao.meta:N0}", 25f);
                Kit.Moeda(linha, 838f, 28f, 40f);
                Kit.Texto(linha, "Omnis", 890f, 22f, 130f, 52f, missao.moedas.ToString("N0"), 31f, HorizontalAlignmentOptions.Left, true, Kit.Dourado);
                Kit.Texto(linha, "Pontos", 838f, 84f, 190f, 44f, InterString.Get("+[?] no passe", missao.pontos.ToString()), 22f);
                if (missao.Resgatada)
                    Kit.Texto(linha, "Resgatada", 1030f, 42f, 206f, 70f, InterString.Get("Resgatada"), 26f, HorizontalAlignmentOptions.Center, true, Kit.Tom(0.45f, 1f));
                else
                {
                    var botao = Kit.BotaoTexto(linha, "Resgatar_" + missao.id, 1030f, 42f, 206f, 70f, InterString.Get("Resgatar"), () => { if (Missoes.Resgatar(missao)) Remontar(); }, missao.Pronta);
                    botao.interactable = missao.Pronta;
                }
            }
            Kit.Texto(pagina, "Regra", 0f, lista.Count * 172f + 8f, L, 70f, InterString.Get("Contam duelos contra a IA e online. O duelo conta a partir do 3º turno, ou antes disso se você vencer."), 22f, HorizontalAlignmentOptions.Left, false, new Color(1f, 1f, 1f, 0.65f));
        }

        void MontarLogin()
        {
            for (var i = 0; i < Recompensas.Dias; i++)
            {
                var numero = i + 1;
                var dia = Recompensas.Lista[i];
                var recebido = i < Recompensas.Recebidos;
                var pronto = i == Recompensas.Recebidos && Recompensas.Pronta;
                var ultimo = numero == Recompensas.Dias;
                float w = ultimo ? 622f : 303f, x = i < 4 ? i * 319f : (i - 4) * 319f;
                var botao = Kit.Botao(pagina, "Dia_" + numero, x, i < 4 ? 0f : 430f, w, 414f, () => Receber(numero), pronto);
                var t = botao.transform;
                switch (dia.tipo)
                {
                    case Recompensas.Tipo.Deck:
                        Arte(t, 12f, 56f, w - 24f, 250f, dia.deck.capa);
                        break;
                    case Recompensas.Tipo.Moedas:
                        Kit.Moeda(t, w / 2f - 60f, 120f, 120f);
                        break;
                    default:
                        Kit.Texto(t, "Surpresa", 12f, 56f, w - 24f, 250f, "?", 150f, HorizontalAlignmentOptions.Center, true, Kit.Tom(0.45f, 1f));
                        break;
                }
                Kit.Texto(t, "Numero", 0f, 8f, w, 44f, InterString.Get("Dia [?]", numero.ToString()), 28f, HorizontalAlignmentOptions.Center, true);
                Kit.Texto(t, "Premio", 10f, 310f, w - 20f, 56f, Descrever(dia), 25f, HorizontalAlignmentOptions.Center, true, dia.tipo == Recompensas.Tipo.Moedas ? Kit.Dourado : (Color?)null);
                if (recebido)
                    Kit.Imagem(t, "Veu", 0f, 0f, w, 414f, Kit.Cheio, new Color(0f, 0f, 0f, 0.55f));
                Kit.Texto(t, "Estado", 10f, 366f, w - 20f, 40f, recebido ? InterString.Get("Recebido") : pronto ? InterString.Get("Receber") : string.Empty, 25f, HorizontalAlignmentOptions.Center, true);
            }
        }

        static string Descrever(Recompensas.Dia dia) => dia.tipo switch
        {
            Recompensas.Tipo.Deck => InterString.Get("Deck [?]", dia.deck.nome) + (dia.moedas > 0 ? "\n+ " + InterString.Get("[?] Omnis", dia.moedas.ToString("N0")) : string.Empty),
            Recompensas.Tipo.Moedas => InterString.Get("[?] Omnis", dia.moedas.ToString("N0")),
            _ => InterString.Get("Campo aleatório")
        };

        void Receber(int numero)
        {
            if (numero != Recompensas.Recebidos + 1 || !Recompensas.Receber(out var dia, out var item))
            {
                MessageManager.Toast(numero <= Recompensas.Recebidos ? InterString.Get("Você já recebeu este presente.")
                    : InterString.Get("Entre no jogo em outro dia para receber. É um presente por dia."));
                return;
            }
            Remontar();
            var janela = AbrirCamada(900f, 700f);
            Kit.Texto(janela, "Titulo", 40f, 28f, 820f, 60f, InterString.Get("Você recebeu"), 36f, HorizontalAlignmentOptions.Center, true);
            if (dia.tipo == Recompensas.Tipo.Deck)
                Arte(janela, 200f, 104f, 500f, 380f, dia.deck.capa);
            else if (item != 0)
                ImagemDeItem(janela, 200f, 104f, 500f, 380f, item);
            else
                Kit.Moeda(janela, 350f, 194f, 200f);
            Kit.Texto(janela, "Nome", 40f, 496f, 820f, 50f, item != 0 ? Cosmeticos.Nome(item) : Descrever(dia).Replace("\n", " "), 32f, HorizontalAlignmentOptions.Center, true);
            if (dia.tipo == Recompensas.Tipo.Deck)
                Kit.Texto(janela, "Detalhe", 40f, 546f, 820f, 40f, InterString.Get("Os cards são seus e o deck já está montado em Decks."), 24f, HorizontalAlignmentOptions.Center);
            Kit.BotaoTexto(janela, "Continuar", 285f, 606f, 330f, 60f, InterString.Get("Continuar"), OnReturn, true);
            FocarCamada();
        }

        void MontarPasse()
        {
            var pontos = Conta.Atual.passePontos;
            var topo = Kit.Painel(pagina, "Resumo", 0f, 0f, L, 128f);
            Kit.Texto(topo, "Etapa", 30f, 12f, 500f, 54f, InterString.Get("Etapa [?]", $"{Passe.Etapa} / {Passe.Etapas}"), 33f, HorizontalAlignmentOptions.Left, true);
            var completo = Passe.Etapa >= Passe.Etapas;
            var noNivel = completo ? Passe.PontosPorEtapa : pontos % Passe.PontosPorEtapa;
            Kit.Barra(topo, 30f, 82f, 700f, 16f, noNivel / (float)Passe.PontosPorEtapa);
            Kit.Texto(topo, "Pontos", 750f, 68f, 200f, 44f, completo ? InterString.Get("Completo") : $"{noNivel} / {Passe.PontosPorEtapa}", 25f);
            if (Passe.Prontas() > 0)
                Kit.BotaoTexto(topo, "ResgatarTudo", 960f, 30f, 270f, 68f, InterString.Get("Resgatar tudo"), () =>
                {
                    foreach (var etapa in Enumerable.Range(1, Passe.Etapas).Where(Passe.Pronta).ToList())
                        Passe.Resgatar(etapa);
                    Remontar();
                }, true);

            for (var i = 0; i < Passe.Etapas; i++)
            {
                var etapa = i + 1;
                var premio = Passe.PremioDa(etapa);
                var pronta = Passe.Pronta(etapa);
                var resgatada = Passe.Resgatada(etapa);
                var botao = Kit.Botao(pagina, "Etapa_" + etapa, i % 10 * 127f, 148f + i / 10 * 236f, 117f, 222f, () => Tocar(etapa), pronta);
                var t = botao.transform;
                Kit.Texto(t, "Numero", 0f, 6f, 117f, 34f, etapa.ToString(), 23f, HorizontalAlignmentOptions.Center, true);
                var alfa = resgatada ? 0.35f : 1f;
                switch (premio.tipo)
                {
                    case Premio.Tipo.Moedas:
                        Kit.Moeda(t, 27f, 58f, 63f);
                        Rodape(premio.valor.ToString("N0"), Kit.Dourado);
                        break;
                    case Premio.Tipo.Bilhetes:
                        Kit.Imagem(t, "Bilhete", 22f, 54f, 73f, 70f, EstiloOmni.Atual.cartas, Color.white).preserveAspect = true;
                        Rodape(InterString.Get("Booster"), null);
                        break;
                    default:
                        ImagemDeItem(t, 10f, 42f, 97f, 100f, premio.valor, alfa);
                        Rodape(Cosmeticos.Nome(premio.valor), null);
                        break;
                }
                if (resgatada)
                    Kit.Imagem(t, "Veu", 0f, 0f, 117f, 222f, Kit.Cheio, new Color(0f, 0f, 0f, 0.45f));
                Kit.Texto(t, "Estado", 4f, 188f, 109f, 28f, resgatada ? InterString.Get("Resgatada") : pronta ? InterString.Get("Resgatar") : string.Empty, 18f, HorizontalAlignmentOptions.Center, true);

                void Rodape(string texto, Color? cor) => Kit.Texto(t, "Premio", 6f, 142f, 105f, 46f, texto, 19f, HorizontalAlignmentOptions.Center, true, cor);
            }
        }

        void Tocar(int etapa)
        {
            if (Passe.Pronta(etapa))
            {
                Passe.Resgatar(etapa);
                Remontar();
                return;
            }
            var premio = Passe.PremioDa(etapa);
            var descricao = premio.tipo switch
            {
                Premio.Tipo.Moedas => InterString.Get("[?] Omnis", premio.valor.ToString("N0")),
                Premio.Tipo.Bilhetes => InterString.Get("1 bilhete de booster"),
                _ => $"{Cosmeticos.NomeDoTipo(Cosmeticos.TipoDe(premio.valor))}: {Cosmeticos.Nome(premio.valor)}"
            };
            MessageManager.Toast($"{InterString.Get("Etapa [?]", etapa.ToString())}: {descricao}");
        }

        void AtualizarPrazo()
        {
            var falta = Missoes.Virada(Ciclo) - Missoes.Agora();
            prazo.text = InterString.Get("Renova em [?]", falta.TotalDays >= 1 ? $"{(int)falta.TotalDays} d {falta.Hours} h" : falta.Hours > 0 ? $"{falta.Hours} h {falta.Minutes} min" : $"{falta.Minutes} min");
        }

        public override void PerFrameFunction()
        {
            base.PerFrameFunction();
            if (!showing || prazo == null || Time.unscaledTime < proximo)
                return;
            proximo = Time.unscaledTime + 1f;
            var antes = Missoes.De(Ciclo.Diaria).chave;
            Missoes.Renovar();
            if (antes != Missoes.De(Ciclo.Diaria).chave)
                Remontar();
            else
                AtualizarPrazo();
        }
    }
}
