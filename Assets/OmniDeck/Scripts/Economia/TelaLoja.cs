using System;
using System.Collections.Generic;
using System.Linq;
using DG.Tweening;
using MDPro3;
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

        Booster pedido;

        /// <summary>Abre a loja direto em um booster. Ao sair, volta para o editor de deck.</summary>
        public void AbrirNoBooster(Booster booster)
        {
            pedido = booster;
            returnServant = Program.instance.editorOmni;
            IrPara(0, Boosters.Todos.IndexOf(booster) / PorFolha);
            Program.instance.ShiftToServant(this);
        }

        protected override void ApplyShowArrangement(int preDepth)
        {
            base.ApplyShowArrangement(preDepth);
            if (pedido != null)
                MostrarBooster(pedido);
            pedido = null;
        }

        public override void OnExit()
        {
            base.OnExit();
            returnServant = Program.instance.menu;
        }

        protected override string Titulo => "Loja";
        protected override IReadOnlyList<string> Abas => new[] { "Boosters", "Protetores", "Campos", "Colegas", "Ícones", "Molduras", "Caixas de deck", "Cemitérios", "Pedestais" };

        protected override void MontarPagina()
        {
            if (aba == 0)
                MontarBoosters(pagina, Boosters.Todos, ref folha, ref folhas, MostrarBooster);
            else
                MontarItens(tipos[aba - 1]);
        }

        public static void MontarBoosters(RectTransform pagina, List<Booster> lista, ref int folha, ref int folhas, Action<Booster> escolher)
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
                Kit.Texto(ladrilho, "Codigo", 14f, 330f, 100f, 30f, booster.Ficha, 19f, HorizontalAlignmentOptions.Left, false, new Color(1f, 1f, 1f, 0.7f));
                var tenho = booster.Obtidas;
                Kit.Texto(ladrilho, "Progresso", 113f, 330f, 110f, 30f, $"{tenho}/{booster.cartas.Count}", 21f, HorizontalAlignmentOptions.Right, true);
                Kit.Barra(ladrilho, 14f, 374f, 209f, 10f, tenho / (float)booster.cartas.Count);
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
            var janela = AbrirCamada(1040f, 620f);
            Arte(janela, 40f, 40f, 380f, 540f, booster.Capa);
            Kit.Texto(janela, "Nome", 460f, 40f, 540f, 90f, booster.nome, 38f, HorizontalAlignmentOptions.Left, true);
            Kit.Texto(janela, "Resumo", 460f, 132f, 540f, 40f, $"{booster.Ficha} · {booster.Obtidas}/{booster.cartas.Count}", 25f);
            var regras = Kit.Texto(janela, "Regras", 460f, 180f, 540f, 150f,
                InterString.Get("5 cards: 3 N, 1 R e a última R ([r]%), SR ([s]%) ou UR ([u]%). Eles entram na sua Coleção e liberam o uso nos decks. Cópia além de [m] vira [o] Omnis.")
                    .Replace("[r]", Boosters.ChanceR.ToString()).Replace("[s]", Boosters.ChanceSR.ToString()).Replace("[u]", Boosters.ChanceUR.ToString())
                    .Replace("[m]", Boosters.MaximoDeCopias.ToString()).Replace("[o]", Boosters.MoedasPorRepetida.ToString()),
                22f, HorizontalAlignmentOptions.Left, false, new Color(1f, 1f, 1f, 0.8f));
            regras.verticalAlignment = VerticalAlignmentOptions.Top;

            Comprar("Abrir1", 460f, 345f, 262f, 1, Boosters.PrecoUm);
            Comprar("Abrir10", 738f, 345f, 262f, 10, Boosters.PrecoDez);
            if (Conta.Atual.bilhetes > 0)
                Kit.BotaoTexto(janela, "Bilhete", 460f, 455f, 540f, 56f, InterString.Get("Usar 1 bilhete (você tem [?])", Conta.Atual.bilhetes.ToString("N0")), () =>
                {
                    if (Boosters.UsarBilhete(booster, out var cartas))
                        Revelar(booster, cartas);
                });
            Kit.BotaoTexto(janela, "Voltar", 460f, 524f, 540f, 56f, InterString.Get("Voltar"), OnReturn);
            FocarCamada();

            void Comprar(string nome, float x, float y, float w, int quantidade, int preco)
            {
                var botao = Kit.Botao(janela, nome, x, y, w, 96f, () =>
                {
                    if (Boosters.Comprar(booster, quantidade, out var cartas))
                        Revelar(booster, cartas);
                    else
                        MessageManager.Toast(InterString.Get("Faltam [?] Omnis. Complete missões para ganhar mais.", (preco - Conta.Atual.moedas).ToString("N0")));
                }, true);
                Kit.Texto(botao.transform, "Rotulo", 10f, 8f, w - 20f, 40f, InterString.Get("Abrir [?]", quantidade.ToString()), 27f, HorizontalAlignmentOptions.Center, true);
                Kit.Valor(botao.transform, 10f, 46f, w - 20f, 42f, preco, 27f, PodePagar(preco));
            }
        }

        void Revelar(Booster booster, List<Boosters.Carta> cartas)
        {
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
            Kit.BotaoTexto(janela, "Continuar", 870f, 896f, 330f, 60f, InterString.Get("Continuar"), OnReturn, true);
            FocarCamada();
        }
    }
}
