using System;
using System.Collections.Generic;
using System.Linq;
using DG.Tweening;
using MDPro3;
using MDPro3.YGOSharp;
using OmniDeck.Decks;
using OmniDeck.UI;
using TMPro;
using UnityEngine;

namespace OmniDeck.Economia
{
    /// <summary>Missoes do dia, da semana e do mes, a trilha do passe e os presentes dos 7 primeiros dias.</summary>
    public class TelaMissoes : TelaBase
    {
        public const int AbaPasse = 3, AbaLogin = 4, AbaExtrato = 5;
        TextMeshProUGUI prazo;
        float proximo;

        protected override string Titulo => "Missões e passe";
        protected override IReadOnlyList<string> Abas => new[] { "Diárias", "Semanais", "Mensais", "Passe", "7 dias de login", "Extrato de Omnis" };
        protected override int AvisosDaAba(int indice) => indice == AbaLogin ? (Recompensas.Pronta ? 1 : 0) : indice == AbaPasse ? Passe.Prontas() : indice == AbaExtrato ? 0 : Missoes.Prontas((Ciclo)indice);

        // Recebido o ultimo presente, a aba dos 7 dias some para sempre nesta conta.
        protected override bool AbaVisivel(int indice) => indice != AbaLogin || !Recompensas.Completo;

        Ciclo Ciclo => aba == AbaPasse ? Ciclo.Mensal : aba == AbaLogin || aba == AbaExtrato ? Ciclo.Diaria : (Ciclo)aba;

        protected override void MontarPagina()
        {
            prazo = Kit.Texto(palco, "Prazo", 120f, Y + 6 * 82f + 10f, 320f, 70f, string.Empty, 23f, HorizontalAlignmentOptions.Left, false, new Color(1f, 1f, 1f, 0.75f));
            AtualizarPrazo();
            prazo.gameObject.SetActive(aba != AbaExtrato);
            if (aba == AbaExtrato)
                MontarExtrato();
            else if (aba == AbaLogin)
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

        void MontarExtrato()
        {
            const int porFolha = 12;
            var lista = Conta.Atual.extrato;
            if (lista.Count == 0)
            {
                Kit.Texto(pagina, "Vazio", 0f, 300f, L, 60f, InterString.Get("Nenhum ganho ou gasto ainda."), 28f, HorizontalAlignmentOptions.Center);
                return;
            }
            folhas = Mathf.CeilToInt(lista.Count / (float)porFolha);
            folha = Mathf.Clamp(folha, 0, folhas - 1);
            var i = 0;
            foreach (var item in Enumerable.Reverse(lista).Skip(folha * porFolha).Take(porFolha))
            {
                var linha = Kit.Painel(pagina, "Lancamento_" + i, 0f, i++ * 70f, L, 62f);
                var quando = System.DateTime.TryParse(item.quando, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var data) ? data.ToString("dd/MM/yyyy HH:mm") : item.quando;
                Kit.Texto(linha, "Quando", 24f, 0f, 210f, 62f, quando, 21f, HorizontalAlignmentOptions.Left, false, new Color(1f, 1f, 1f, 0.7f));
                Kit.Texto(linha, "Motivo", 244f, 0f, 610f, 62f, item.motivo, 24f, HorizontalAlignmentOptions.Left, true);
                Kit.Texto(linha, "Valor", 864f, 0f, 170f, 62f, item.valor.ToString("+#,0;-#,0"), 27f, HorizontalAlignmentOptions.Right, true, item.valor > 0 ? Kit.Dourado : new Color(1f, 0.48f, 0.53f));
                Kit.Texto(linha, "Saldo", 1044f, 0f, 192f, 62f, item.saldo.ToString("N0"), 24f, HorizontalAlignmentOptions.Right);
            }
        }

        public void AbrirDaLoja()
        {
            returnServant = Program.instance.loja;
            IrPara(0);
            Program.instance.ShiftToServant(this);
        }

        public override void OnExit()
        {
            base.OnExit();
            returnServant = Program.instance.menu;
        }

        // ---------------------------------------------------------------- 7 dias de login

        // Seis cartoes a esquerda e o do ultimo dia, o maior, a direita.
        void MontarLogin()
        {
            const float topo = 74f, w = 270f, h = 380f, vao = 15f;
            Kit.Texto(pagina, "Sequencia", 0f, 0f, 760f, 40f, InterString.Get("Um presente por dia. Faltar um dia não perde a sequência."), 24f);
            Kit.Texto(pagina, "Conta", 960f, 0f, 300f, 40f, InterString.Get("[?] recebidos", Recompensas.Recebidos + " / " + Recompensas.Dias), 24f, HorizontalAlignmentOptions.Right, true, Kit.Dourado);
            Kit.Barra(pagina, 0f, 48f, L, 10f, Recompensas.Recebidos / (float)Recompensas.Dias);
            for (var i = 0; i < Recompensas.Dias; i++)
                if (i == Recompensas.Dias - 1)
                    CartaoDoDia(i, 3 * (w + vao) + 5f, topo, L - 3 * (w + vao) - 5f, 2 * h + vao);
                else
                    CartaoDoDia(i, i % 3 * (w + vao), topo + i / 3 * (h + vao), w, h);
        }

        void CartaoDoDia(int i, float x, float y, float w, float h)
        {
            var numero = i + 1;
            var dia = Recompensas.Lista[i];
            var recebido = i < Recompensas.Recebidos;
            var proximo = i == Recompensas.Recebidos;
            var pronto = proximo && Recompensas.Pronta;
            var ouro = pronto || numero == Recompensas.Dias && !recebido;
            var t = Kit.Botao(pagina, "Dia_" + numero, x, y, w, h, () => Receber(numero)).transform;
            Figurar(t, dia, 5f, 5f, w - 10f, h - 10f);
            Kit.Imagem(t, "Sombra", 5f, h * 0.45f, w - 10f, h * 0.55f - 5f, Kit.Degrade, new Color(0.02f, 0.03f, 0.06f, 0.96f));

            var pe = pronto || recebido || proximo ? 58f : 14f;
            var premios = Premios(dia).ToList();
            var ultimo = numero == Recompensas.Dias;
            // O nome do deck do ultimo dia ocupa duas linhas.
            var alto = h - pe - premios.Count * 38f - (ultimo ? 38f : 0f);
            for (var p = 0; p < premios.Count; p++)
            {
                var (icone, textura, texto, cor) = premios[p];
                var altura = ultimo && p == 0 ? 76f : 38f;
                var linha = alto + (altura - 38f) / 2f;
                if (icone != null)
                    Kit.Imagem(t, "Icone", 16f, linha + 3f, 32f, 32f, icone, Color.white).preserveAspect = true;
                else if (textura != null)
                    Textura(t, 16f, linha + 3f, 32f, 32f, textura);
                Kit.Texto(t, "Premio", 56f, alto, w - 68f, altura, texto, ultimo ? 28f : 24f, HorizontalAlignmentOptions.Left, true, cor);
                alto += altura;
            }

            if (recebido)
                Kit.Imagem(t, "Veu", 5f, 5f, w - 10f, h - 10f, Kit.Cheio, new Color(0f, 0f, 0f, 0.62f));
            var selo = Kit.Imagem(t, "Selo", 14f, 14f, 100f, 36f, Kit.Cheio, ouro ? Kit.Dourado : new Color(0.03f, 0.05f, 0.09f, 0.9f));
            Kit.Texto(selo.transform, "Numero", 0f, 0f, 100f, 36f, InterString.Get("Dia [?]", numero.ToString()), 22f, HorizontalAlignmentOptions.Center, true, ouro ? new Color(0.1f, 0.07f, 0.02f) : (Color?)null);
            if (pronto || recebido || proximo)
            {
                var faixa = Kit.Imagem(t, "Faixa", 12f, h - 54f, w - 24f, 42f, Kit.Cheio, pronto ? Kit.Dourado : new Color(0.03f, 0.05f, 0.09f, 0.9f));
                Kit.Texto(faixa.transform, "Estado", 0f, 0f, w - 24f, 42f, InterString.Get(recebido ? "Recebido" : pronto ? "Receber" : "Volte amanhã"), 24f, HorizontalAlignmentOptions.Center, true, pronto ? new Color(0.1f, 0.07f, 0.02f) : (Color?)null);
            }
            if (!ouro)
                return;
            var borda = Kit.Imagem(t, "BordaDeOuro", 0f, 0f, w, h, Kit.Contorno, Kit.Dourado);
            borda.pixelsPerUnitMultiplier = 0.6f;
            if (pronto && !MovimentoReduzido.Ligado)
                borda.DOFade(0.35f, 0.9f).SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine).SetLink(borda.gameObject);
        }

        static IEnumerable<(Sprite icone, Texture2D textura, string texto, Color? cor)> Premios(Recompensas.Dia dia)
        {
            if (dia.deck != null)
                yield return (EstiloOmni.Atual.cartas, null, InterString.Get("Deck [?]", dia.deck.nome), null);
            if (dia.item != null)
                yield return (EstiloOmni.Atual.simbolo, null, InterString.Get(dia.item == Items.ItemType.Mat ? "Campo surpresa" : "Protetor surpresa"), null);
            if (dia.personagem)
                yield return (EstiloOmni.Atual.simbolo, null, InterString.Get("Personagem surpresa"), null);
            if (dia.essencias.Length > 0)
                yield return (null, Essencia("super"), InterString.Get("[?] essências", dia.essencias.Sum(e => e.quantas).ToString("N0")), null);
            if (dia.moedas > 0)
                yield return (EstiloOmni.Atual.moeda, null, InterString.Get("[?] Omnis", dia.moedas.ToString("N0")), Kit.Dourado);
            if (dia.bilhetes > 0)
                yield return (EstiloOmni.Atual.cartas, null, InterString.Get("[?] boosters grátis", dia.bilhetes.ToString()), null);
        }

        static Texture2D Essencia(string raridade) => Resources.Load<Texture2D>("Essencias/" + raridade);

        static void Textura(Transform pai, float x, float y, float w, float h, Texture2D textura)
        {
            var imagem = Kit.Caixa(pai, "Essencia", x, y, w, h).gameObject.AddComponent<UnityEngine.UI.RawImage>();
            imagem.raycastTarget = false;
            imagem.texture = textura;
        }

        /// <summary>O desenho grande do cartao.</summary>
        void Figurar(Transform t, Recompensas.Dia dia, float x, float y, float w, float h)
        {
            var meio = x + w / 2f;
            if (dia.deck != null)
                Arte(t, x, y, w, h, dia.deck.capa);
            else if (dia.item == Items.ItemType.Mat)
                ImagemDeItem(t, x + 8f, y + 34f, w - 16f, h * 0.6f, Amostra(Items.ItemType.Mat, 1)[0]);
            else if (dia.item is { } tipo)
            {
                var tres = Amostra(tipo, 3);
                ImagemDeItem(t, meio - 118f, y + 62f, 104f, 148f, tres[0]);
                ImagemDeItem(t, meio + 14f, y + 62f, 104f, 148f, tres[1]);
                ImagemDeItem(t, meio - 62f, y + 48f, 124f, 177f, tres[2]);
            }
            else if (dia.personagem)
                Perfil.TelaPersonagem.Figura(t, meio - 118f, y + 20f, 236f, 283f, "surpresa");
            else if (dia.essencias.Length > 0)
                for (var n = 0; n < dia.essencias.Length; n++)
                    Textura(t, meio - 108f + n % 2 * 112f, y + 44f + n / 2 * 102f, 104f, 104f, Essencia(dia.essencias[n].raridade));
            else
            {
                Capa(t, meio - 112f, y + 50f, 110f, 176f, Boosters.Todos[0]);
                Capa(t, meio + 2f, y + 50f, 110f, 176f, Boosters.Todos[1]);
                Kit.Moeda(t, meio - 62f, y + 104f, 124f);
            }
        }

        // Exemplos do que pode sair no sorteio, espalhados pela lista.
        static int[] Amostra(Items.ItemType tipo, int quantas)
        {
            var lista = Cosmeticos.Compraveis(tipo);
            return Enumerable.Range(1, quantas).Select(n => lista[lista.Count * n / (quantas + 1)].id).ToArray();
        }

        /// <summary>Tempo para ver o presente antes de os boosters abrirem sozinhos.</summary>
        internal static float EsperaDosBoosters = 2f;
        Action abrir;

        void AbrirBoosters()
        {
            var acao = abrir;
            abrir = null;
            if (acao == null || !showing)
                return;
            FecharCamada();
            acao();
        }

        public override void OnReturn()
        {
            if (abrir != null && !inTransition)
                AbrirBoosters();
            else
                base.OnReturn();
        }

        void Receber(int numero)
        {
            if (numero != Recompensas.Recebidos + 1 || !Recompensas.Receber(out var dia, out var sorteado))
            {
                MessageManager.Toast(numero <= Recompensas.Recebidos ? InterString.Get("Você já recebeu este presente.")
                    : InterString.Get("Entre no jogo em outro dia para receber. É um presente por dia."));
                return;
            }
            // Os boosters gratis ja saem abertos e guardados; a abertura vem logo depois deste quadro.
            var booster = Boosters.DoPresente;
            if (Boosters.UsarBilhetes(booster, dia.bilhetes, out var cartas))
                abrir = () => Program.instance.loja.AbrirPresente(booster, cartas);
            Remontar();

            // Um quadro para cada parte do presente.
            var quadros = new List<(string texto, System.Action<Transform> desenhar)>();
            if (dia.deck != null)
                quadros.Add((InterString.Get("Deck [?]", dia.deck.nome), q => Arte(q, 8f, 8f, 284f, 284f, dia.deck.capa)));
            if (sorteado.item != 0)
                quadros.Add((Cosmeticos.Nome(sorteado.item), q => ImagemDeItem(q, 20f, 14f, 260f, 272f, sorteado.item)));
            if (sorteado.personagem.Length > 0)
                quadros.Add((Perfil.Personagens.De(sorteado.personagem).nome, q => Perfil.TelaPersonagem.Figura(q, 32f, 8f, 236f, 284f, sorteado.personagem)));
            foreach (var (raridade, quantas) in dia.essencias)
                quadros.Add(("+" + quantas, q => Textura(q, 40f, 40f, 220f, 220f, Essencia(raridade))));
            if (dia.moedas > 0)
                quadros.Add((InterString.Get("[?] Omnis", dia.moedas.ToString("N0")), q => Kit.Moeda(q, 50f, 50f, 200f)));
            if (dia.bilhetes > 0)
                quadros.Add((InterString.Get("[?] boosters grátis", dia.bilhetes.ToString()), q => Capa(q, 60f, 14f, 180f, 272f, booster)));

            var escala = quadros.Count > 4 ? 0.8f : 1f;
            float passo = 324f * escala, w = Mathf.Max(900f, quadros.Count * passo + 56f);
            var h = 130f + 384f * escala + (dia.deck != null ? 62f : 20f) + 90f;
            var janela = AbrirCamada(w, h);
            Kit.Texto(janela, "Titulo", 40f, 30f, w - 80f, 66f, InterString.Get("Presente do dia [?]", numero.ToString()).ToUpper(), 42f, HorizontalAlignmentOptions.Center, true, Kit.Dourado);
            for (var i = 0; i < quadros.Count; i++)
            {
                var quadro = Kit.Painel(janela, "Quadro_" + i, (w - quadros.Count * passo) / 2f + i * passo + 12f * escala, 130f, 300f, 384f);
                quadros[i].desenhar(quadro);
                Kit.Texto(quadro, "Nome", 12f, 298f, 276f, 78f, quadros[i].texto, 27f, HorizontalAlignmentOptions.Center, true);
                quadro.localScale = Vector3.one * escala;
                if (!MovimentoReduzido.Ligado)
                    quadro.DOScale(escala * 0.6f, 0.35f).From().SetDelay(i * 0.12f).SetEase(Ease.OutBack).SetLink(quadro.gameObject);
            }
            if (dia.deck != null)
                Kit.Texto(janela, "Detalhe", 40f, h - 146f, w - 80f, 44f, InterString.Get("Os cards são seus e o deck já está montado em Decks."), 24f, HorizontalAlignmentOptions.Center);
            Kit.BotaoTexto(janela, "Continuar", w / 2f - 165f, h - 90f, 330f, 64f, abrir != null ? InterString.Get("Abrir [?]", dia.bilhetes.ToString()) : InterString.Get("Continuar"), OnReturn, true);
            FocarCamada();
            if (abrir != null)
                DOVirtual.DelayedCall(EsperaDosBoosters, AbrirBoosters).SetLink(janela.gameObject);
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
            // Com uma janela aberta, a virada do dia espera: refazer a pagina cobriria a janela.
            if (!showing || prazo == null || camada != null || Time.unscaledTime < proximo)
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
