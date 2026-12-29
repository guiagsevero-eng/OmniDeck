using System;
using System.Collections.Generic;
using System.Linq;
using DG.Tweening;
using MDPro3;
using MDPro3.YGOSharp;
using OmniDeck.UI;
using TMPro;
using UnityEngine;

namespace OmniDeck.Economia
{
    /// <summary>Troca Omnis por boosters e itens de aparencia.</summary>
    public class TelaLoja : TelaBase
    {
        const int PorFolha = 10;

        static readonly Items.ItemType[] tipos = Cosmeticos.Tipos.ToArray();

        // Raiz da carta que trouxe o jogador do editor. Zero quando ele entrou pela loja.
        int procurada;
        Booster aberto;
        int folhaDoBooster, folhasDoBooster;
        Dictionary<int, int> pedidoDosDecks = new Dictionary<int, int>();

        bool DoEditor => procurada != 0;
        bool FaltaNosDecks(int raiz) => pedidoDosDecks.TryGetValue(raiz, out var pedem) && pedem > Colecao.Tenho(raiz);

        /// <summary>Abre o booster em que a carta mais sai. Ao fechar, volta para o editor de deck.</summary>
        public void AbrirPelaCarta(int id)
        {
            procurada = Colecao.Raiz(id);
            aberto = OndeSai()[0];
            returnServant = Program.instance.editorOmni;
            IrPara(0, Boosters.Todos.IndexOf(aberto) / PorFolha);
            Program.instance.ShiftToServant(this);
        }

        List<Booster> OndeSai() => Colecao.Onde(procurada).OrderByDescending(b => Boosters.Chance(b, procurada)).ToList();

        protected override void ApplyShowArrangement(int preDepth)
        {
            pedidoDosDecks = Oficina.PedidoDosDecks();
            base.ApplyShowArrangement(preDepth);
            if (!DoEditor)
                return;
            // So o booster interessa: a pagina de tras nem carrega.
            Limpar();
            MostrarBooster(aberto);
        }

        public override void OnReturn()
        {
            if (!DoEditor || inTransition || camada == null)
            {
                base.OnReturn();
                return;
            }
            AudioManager.PlaySE("SE_MENU_CANCEL");
            OnExit();
        }

        public override void OnExit()
        {
            base.OnExit();
            returnServant = Program.instance.menu;
            procurada = 0;
        }

        public override void Virar(int passo)
        {
            if (camada == null)
            {
                base.Virar(passo);
                return;
            }
            if (aberto == null || folhasDoBooster < 2)
                return;
            folhaDoBooster = (folhaDoBooster + passo + folhasDoBooster) % folhasDoBooster;
            MontarBooster(passo > 0 ? "Proxima" : "Anterior");
        }

        protected override string Titulo => "Loja";
        protected override IReadOnlyList<string> Abas => new[] { "Boosters", "Protetores", "Campos", "Colegas", "Ícones", "Molduras", "Caixas de deck", "Cemitérios", "Pedestais" };

        protected override void MontarPagina()
        {
            if (aba == 0)
                MontarBoosters(pagina, Boosters.Todos, ref folha, ref folhas, MostrarBooster, null, booster => booster.cartas.Select(c => Colecao.Raiz(c.id)).Distinct().Count(FaltaNosDecks));
            else
                MontarItens(tipos[aba - 1]);
        }

        public static void MontarBoosters(RectTransform pagina, List<Booster> lista, ref int folha, ref int folhas, Action<Booster> escolher,
            Func<Booster, (int tenho, int total)> progresso, Func<Booster, int> faltamNosDecks = null)
        {
            var tela = pagina.GetComponentInParent<TelaBase>();
            folhas = Mathf.Max(1, Mathf.CeilToInt(lista.Count / (float)PorFolha));
            folha = Mathf.Clamp(folha, 0, folhas - 1);
            var i = 0;
            foreach (var booster in lista.Skip(folha * PorFolha).Take(PorFolha))
            {
                var ladrilho = Ladrilho(pagina, "Booster_" + booster.codigo, i++, () => escolher(booster));
                tela.Arte(ladrilho, 10f, 10f, 217f, 250f, booster.Capa);
                Kit.Texto(ladrilho, "Nome", 12f, 268f, 213f, 60f, booster.nome, 23f, HorizontalAlignmentOptions.Center, true);
                if (progresso == null)
                {
                    Kit.Texto(ladrilho, "Codigo", 12f, 330f, 213f, 30f, booster.Ficha, 19f, HorizontalAlignmentOptions.Center, false, new Color(1f, 1f, 1f, 0.7f));
                    var faltam = faltamNosDecks?.Invoke(booster) ?? 0;
                    if (faltam > 0)
                        Kit.Texto(ladrilho, "Faltam", 10f, 364f, 217f, 32f, faltam == 1 ? InterString.Get("1 carta para seus decks") : InterString.Get("[?] cartas para seus decks", faltam.ToString()), 19f, HorizontalAlignmentOptions.Center, true, Kit.Dourado);
                    continue;
                }
                Kit.Texto(ladrilho, "Codigo", 14f, 330f, 100f, 30f, booster.Ficha, 19f, HorizontalAlignmentOptions.Left, false, new Color(1f, 1f, 1f, 0.7f));
                var (tenho, total) = progresso(booster);
                Kit.Texto(ladrilho, "Progresso", 113f, 330f, 110f, 30f, $"{tenho}/{total}", 21f, HorizontalAlignmentOptions.Right, true);
                Kit.Barra(ladrilho, 14f, 374f, 209f, 10f, tenho / (float)total);
            }
        }

        static RectTransform Ladrilho(RectTransform pagina, string nome, int i, Action acao) =>
            (RectTransform)Kit.Botao(pagina, nome, i % 5 * 255.75f, i / 5 * 428f, 237f, 410f, acao).transform;

        void MontarItens(Items.ItemType tipo)
        {
            // O que falta comprar aparece antes do que ja e seu.
            var lista = Cosmeticos.Lista(tipo).OrderBy(x => Cosmeticos.Possui(x.id)).ToList();
            folhas = Mathf.CeilToInt(lista.Count / (float)PorFolha);
            folha = Mathf.Clamp(folha, 0, folhas - 1);
            var i = 0;
            foreach (var item in lista.Skip(folha * PorFolha).Take(PorFolha))
            {
                var id = item.id;
                var meu = Cosmeticos.Possui(id);
                var ladrilho = Ladrilho(pagina, "Item_" + id, i++, () => Oferecer(id));
                ImagemDeItem(ladrilho, 14f, 14f, 209f, 250f, id);
                Kit.Texto(ladrilho, "Nome", 12f, 272f, 213f, 66f, Cosmeticos.Nome(id), 23f, HorizontalAlignmentOptions.Center);
                if (meu)
                    Kit.Texto(ladrilho, "Adquirido", 12f, 348f, 213f, 48f, InterString.Get("Adquirido"), 25f, HorizontalAlignmentOptions.Center, true, Kit.Tom(0.45f, 1f));
                else
                    Kit.Valor(ladrilho, 12f, 348f, 213f, 48f, Cosmeticos.Preco(id), 28f, PodePagar(Cosmeticos.Preco(id)));
            }
        }

        static Color? PodePagar(int preco) => Conta.Atual.moedas >= preco ? (Color?)null : new Color(1f, 0.5f, 0.5f);

        void Oferecer(int id) => Oferecer(id, Remontar);

        /// <summary>Pergunta e compra. Usada tambem pela tela de aparencia.</summary>
        public static void Oferecer(int id, Action aoComprar)
        {
            if (Cosmeticos.Possui(id))
            {
                MessageManager.Toast(InterString.Get("Este item já é seu. Escolha-o na aparência do duelo ou do deck."));
                return;
            }
            var preco = Cosmeticos.Preco(id);
            if (Conta.Atual.moedas < preco)
            {
                MessageManager.Toast(InterString.Get("Faltam [?] Omnis. Complete missões para ganhar mais.", (preco - Conta.Atual.moedas).ToString("N0")));
                return;
            }
            UIManager.ShowPopupYesOrNo(new List<string>
            {
                InterString.Get("Comprar"),
                Cosmeticos.Nome(id) + "\r\n" + InterString.Get("[?] Omnis", preco.ToString("N0")),
                InterString.Get("确认"),
                InterString.Get("取消")
            }, () =>
            {
                if (Cosmeticos.Comprar(id))
                    aoComprar?.Invoke();
            }, null);
        }

        public void MostrarBooster(Booster booster)
        {
            aberto = booster;
            folhaDoBooster = 0;
            MontarBooster(null);
        }

        const int ColunasDoBooster = 7, CartasPorFolha = 21;

        /// <summary>A capa e a compra a esquerda; a direita, as imagens de todas as cartas que podem vir.</summary>
        void MontarBooster(string foco)
        {
            var booster = aberto;
            var janela = AbrirCamada(1720f, 980f);
            Arte(janela, 40f, 40f, 360f, 250f, booster.Capa);
            Kit.Texto(janela, "Nome", 40f, 300f, 360f, 62f, booster.nome, 32f, HorizontalAlignmentOptions.Left, true);
            Kit.Texto(janela, "Resumo", 40f, 362f, 360f, 32f, booster.Ficha, 22f, HorizontalAlignmentOptions.Left, false, new Color(1f, 1f, 1f, 0.7f));
            var regras = Kit.Texto(janela, "Regras", 40f, 402f, 360f, 136f,
                InterString.Get("5 cards: 3 N, 1 R e a última R ([r]%), SR ([s]%) ou UR ([u]%). Eles entram na sua Coleção e liberam o uso nos decks. Cópia além de [m] vira [o] Omnis.")
                    .Replace("[r]", Boosters.ChanceR.ToString()).Replace("[s]", Boosters.ChanceSR.ToString()).Replace("[u]", Boosters.ChanceUR.ToString())
                    .Replace("[m]", Boosters.MaximoDeCopias.ToString()).Replace("[o]", Boosters.MoedasPorRepetida.ToString()),
                19f, HorizontalAlignmentOptions.Left, false, new Color(1f, 1f, 1f, 0.8f));
            regras.verticalAlignment = VerticalAlignmentOptions.Top;

            Comprar("Abrir1", 40f, 1, Boosters.PrecoUm);
            Comprar("Abrir10", 226f, 10, Boosters.PrecoDez);
            if (Conta.Atual.bilhetes > 0)
                Kit.BotaoTexto(janela, "Bilhete", 40f, 650f, 360f, 50f, InterString.Get("Usar 1 bilhete (você tem [?])", Conta.Atual.bilhetes.ToString("N0")), () =>
                {
                    if (Boosters.UsarBilhete(booster, out var cartas))
                        Revelar(booster, cartas);
                });
            Kit.BotaoTexto(janela, "Voltar", 40f, 900f, 360f, 56f, InterString.Get(DoEditor ? "Voltar ao deck" : "Voltar"), OnReturn);

            Kit.Texto(janela, "Total", 440f, 22f, 800f, 42f, InterString.Get("[?] cartas neste booster", booster.cartas.Count.ToString()), 29f, HorizontalAlignmentOptions.Left, true);
            Kit.Valor(janela, 1440f, 22f, 240f, 42f, Conta.Atual.moedas, 27f, Kit.Dourado);
            var dica = InterString.Get("Clique em uma carta para ver os detalhes.");
            if (DoEditor)
            {
                dica = InterString.Get("[c] sai em [p]% dos boosters daqui.").Replace("[c]", CardsManager.Get(procurada).Name).Replace("[p]", Boosters.Chance(booster, procurada).ToString("0.#"));
                var outros = OndeSai().Where(b => b != booster).Take(8).ToList();
                if (outros.Count > 0)
                    Kit.Texto(janela, "Tambem", 40f, 712f, 360f, 30f, InterString.Get("Também sai em:"), 21f, HorizontalAlignmentOptions.Left, true);
                for (var i = 0; i < outros.Count; i++)
                {
                    var outro = outros[i];
                    Kit.BotaoTexto(janela, "Outro_" + outro.codigo, 40f + i % 4 * 92f, 748f + i / 4 * 54f, 84f, 46f, outro.codigo, () => MostrarBooster(outro));
                }
            }
            Kit.Texto(janela, "Dica", 440f, 62f, 1240f, 32f, dica, 21f, HorizontalAlignmentOptions.Left, DoEditor, DoEditor ? Kit.Dourado : new Color(1f, 1f, 1f, 0.7f));

            // Quem o jogador procura vem antes, depois o que falta nos decks dele, depois as mais raras.
            var ordem = booster.cartas.OrderByDescending(c => DoEditor && Colecao.Raiz(c.id) == procurada).ThenByDescending(c => FaltaNosDecks(Colecao.Raiz(c.id)))
                .ThenByDescending(c => c.raridade).ThenBy(c => c.id).ToList();
            var ids = ordem.Select(c => c.id).ToList();
            folhasDoBooster = Mathf.CeilToInt(ordem.Count / (float)CartasPorFolha);
            const float w = 146f, h = 213f;
            for (var i = 0; i < CartasPorFolha && folhaDoBooster * CartasPorFolha + i < ordem.Count; i++)
            {
                var lugar = folhaDoBooster * CartasPorFolha + i;
                var (id, raridade) = ordem[lugar];
                var raiz = Colecao.Raiz(id);
                var falta = FaltaNosDecks(raiz);
                var botao = Kit.Botao(janela, "Carta_" + id, 440f + i % ColunasDoBooster * 180f, 102f + i / ColunasDoBooster * 264f, w + 10f, h + 42f,
                    () => Program.instance.ui_.cardDetail.Show(CardsManager.Get(id), null, null, ids, lugar), DoEditor && raiz == procurada);
                ImagemDeCarta(botao.transform, 5f, 5f, w, h, id, true);
                Kit.Texto(botao.transform, "Raridade", 12f, h + 7f, 40f, 32f, raridade.ToString(), 21f, HorizontalAlignmentOptions.Left, true, Kit.Cor(raridade));
                var tenho = Colecao.Tenho(raiz);
                if (falta)
                    Kit.Texto(botao.transform, "Falta", 50f, h + 7f, 96f, 32f, InterString.Get("Deck [?]", tenho + "/" + pedidoDosDecks[raiz]), 19f, HorizontalAlignmentOptions.Right, true, Kit.Dourado);
                else if (tenho > 0)
                    Kit.Texto(botao.transform, "Copias", 50f, h + 7f, 96f, 32f, "x" + tenho, 21f, HorizontalAlignmentOptions.Right, true);
            }
            if (folhasDoBooster > 1)
            {
                Seta(janela, "Anterior", 870f, 906f, -1);
                Kit.Texto(janela, "Folha", 950f, 906f, 220f, 56f, $"{folhaDoBooster + 1} / {folhasDoBooster}", 28f, HorizontalAlignmentOptions.Center);
                Seta(janela, "Proxima", 1182f, 906f, 1);
            }
            FocarCamada(foco ?? "Abrir1");

            void Comprar(string nome, float x, int quantidade, int preco)
            {
                const float largura = 174f;
                var botao = Kit.Botao(janela, nome, x, 548f, largura, 92f, () =>
                {
                    if (Boosters.Comprar(booster, quantidade, out var cartas))
                        Revelar(booster, cartas);
                    else
                        MessageManager.Toast(InterString.Get("Faltam [?] Omnis. Complete missões para ganhar mais.", (preco - Conta.Atual.moedas).ToString("N0")));
                }, true);
                Kit.Texto(botao.transform, "Rotulo", 8f, 8f, largura - 16f, 38f, InterString.Get("Abrir [?]", quantidade.ToString()), 25f, HorizontalAlignmentOptions.Center, true);
                Kit.Valor(botao.transform, 8f, 44f, largura - 16f, 40f, preco, 25f, PodePagar(preco));
            }
        }

        void Revelar(Booster booster, List<Boosters.Carta> cartas)
        {
            folhasDoBooster = 0; // aqui a roda do mouse nao troca de pagina
            var poucas = cartas.Count <= Boosters.CartasPorBooster;
            var janela = AbrirCamada(1720f, 980f);
            Kit.Texto(janela, "Nome", 40f, 24f, 1100f, 56f, booster.nome, 34f, HorizontalAlignmentOptions.Left, true);
            var novas = cartas.Count(c => c.nova);
            var devolvidas = cartas.Count(c => c.virouMoeda) * Boosters.MoedasPorRepetida;
            Kit.Texto(janela, "Resumo", 1140f, 24f, 540f, 56f, InterString.Get("Novas: [?]", novas.ToString()) + (devolvidas > 0 ? $" · +{InterString.Get("[?] Omnis", devolvidas.ToString())}" : string.Empty), 27f, HorizontalAlignmentOptions.Right);

            var colunas = poucas ? 5 : 10;
            float w = poucas ? 296f : 90f, h = w / 0.686f, passoX = poucas ? 328f : 164f, passoY = 160f;
            var x0 = (1720f - passoX * colunas) / 2f + (passoX - w) / 2f;
            for (var i = 0; i < cartas.Count; i++)
            {
                var carta = cartas[i];
                var espaco = Kit.Caixa(janela, "Carta" + i, x0 + i % colunas * passoX, (poucas ? 210f : 108f) + i / colunas * passoY, w, h);
                Kit.Imagem(espaco, "Verso", 0f, 0f, w, h, Kit.Cheio, Kit.Tom(0.7f, 0.2f));
                var frente = Kit.Caixa(espaco, "Frente", w / 2f, h / 2f, w, h);
                frente.pivot = new Vector2(0.5f, 0.5f);
                frente.localScale = new Vector3(0f, 1f, 1f);
                var folga = poucas ? 7f : 4f;
                Kit.Imagem(frente, "Raridade", -folga, -folga, w + folga * 2f, h + folga * 2f, Kit.Cheio, Kit.Cor(carta.raridade));
                ImagemDeCarta(frente, 0f, 0f, w, h, carta.id, true, () =>
                    frente.DOScaleX(1f, 0.22f).SetEase(Ease.OutBack).SetLink(frente.gameObject));
                var altura = poucas ? 34f : 19f;
                Kit.Texto(frente, "Sigla", -20f, -altura - folga, w + 40f, altura, carta.raridade + (carta.nova ? " · " + InterString.Get("NOVA") : string.Empty), poucas ? 25f : 16f, HorizontalAlignmentOptions.Center, true, Kit.Cor(carta.raridade));
            }
            Kit.BotaoTexto(janela, "Outro", 520f, 896f, 330f, 60f, InterString.Get("Abrir outro"), () => MostrarBooster(booster));
            Kit.BotaoTexto(janela, "Continuar", 870f, 896f, 330f, 60f, InterString.Get(DoEditor ? "Voltar ao deck" : "Continuar"), OnReturn, true);
            FocarCamada();
        }
    }
}
