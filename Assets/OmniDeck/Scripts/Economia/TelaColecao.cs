using System.Collections.Generic;
using System.Linq;
using MDPro3;
using MDPro3.YGOSharp;
using TMPro;
using UnityEngine;

namespace OmniDeck.Economia
{
    /// <summary>Album das cartas tiradas em boosters. Carta que falta aparece escurecida.</summary>
    public class TelaColecao : TelaBase
    {
        const int Colunas = 8, PorFolha = 24;

        readonly FiltroBoosters filtro = new FiltroBoosters();
        Booster aberto;
        int folhaDosBoosters;

        protected override string Titulo => "Coleção";
        protected override IReadOnlyList<string> Abas => new[] { "Por booster", "Minhas cartas" };

        protected override void MontarPagina()
        {
            var total = Boosters.Todos.SelectMany(b => b.cartas).Select(c => c.id).Distinct().Count();
            Kit.Texto(palco, "Total", 120f, 330f, 320f, 40f, InterString.Get("Cartas diferentes"), 24f);
            Kit.Texto(palco, "Numero", 120f, 368f, 320f, 56f, $"{Conta.Atual.cartas.Count:N0} / {total:N0}", 38f, HorizontalAlignmentOptions.Left, true);
            Kit.Barra(palco, 120f, 432f, 320f, 12f, Conta.Atual.cartas.Count / (float)total);

            if (aba == 1)
            {
                aberto = null;
                var minhas = Boosters.Todos.SelectMany(b => b.cartas).Where(c => Conta.Atual.cartas.ContainsKey(c.id))
                    .GroupBy(c => c.id).Select(g => g.OrderByDescending(c => c.raridade).First())
                    .OrderByDescending(c => c.raridade).ThenBy(c => c.id)
                    // Uma por raridade que o jogador tem: as copias nao se misturam.
                    .SelectMany(c => Oficina.Raridades(c.id).AsEnumerable().Reverse().Select(r => (c.id, c.raridade, r))).ToList();
                if (minhas.Count == 0)
                    Kit.Texto(pagina, "Vazio", 0f, 300f, L, 80f, InterString.Get("Abra boosters na Loja para começar sua coleção."), 30f, HorizontalAlignmentOptions.Center);
                else
                    MontarCartas(minhas, 0f, true);
            }
            else if (aberto == null)
                TelaLoja.MontarBoosters(pagina, filtro, ref folha, ref folhas, Abrir, booster => (booster.Obtidas, booster.cartas.Count));
            else
            {
                Kit.BotaoTexto(palco, "Boosters", 120f, 470f, 320f, 60f, InterString.Get("Todos os boosters"), Fechar);
                Kit.Texto(pagina, "Nome", 0f, -6f, 900f, 44f, aberto.nome, 32f, HorizontalAlignmentOptions.Left, true);
                Kit.Texto(pagina, "Progresso", 900f, -6f, 360f, 44f, $"{aberto.Obtidas}/{aberto.cartas.Count}", 30f, HorizontalAlignmentOptions.Right, true);
                MontarCartas(aberto.cartas, 44f);
            }
        }

        public void Abrir(Booster booster)
        {
            aberto = booster;
            folhaDosBoosters = folha;
            folha = 0;
            Remontar();
        }

        void Fechar()
        {
            aberto = null;
            folha = folhaDosBoosters;
            Remontar();
        }

        public override void OnReturn()
        {
            if (aberto == null || inTransition || CamadaAberta)
            {
                base.OnReturn();
                return;
            }
            AudioManager.PlaySE("SE_MENU_CANCEL");
            Fechar();
        }

        public override void OnExit()
        {
            aberto = null;
            base.OnExit();
        }

        void MontarCartas(List<(int id, Raridade raridade, string impressas)> cartas, float topo, bool porRaridade = false)
        {
            const float w = 142f, h = 207f;
            folhas = Mathf.Max(1, Mathf.CeilToInt(cartas.Count / (float)PorFolha));
            folha = Mathf.Clamp(folha, 0, folhas - 1);
            var i = 0;
            foreach (var (id, raridade, copia) in cartas.Skip(folha * PorFolha).Take(PorFolha))
            {
                var tenho = porRaridade ? Oficina.Copias(id, copia) : Colecao.TenhoArte(id);
                var botao = Kit.Botao(pagina, "Carta_" + id, i % Colunas * 158f, topo + i / Colunas * 266f, w + 10f, h + 48f, () => Program.instance.ui_.cardDetail.Show(CardsManager.Get(id), null, null));
                ImagemDeCarta(botao.transform, 5f, 5f, w, h, id, tenho > 0);
                if (porRaridade)
                {
                    var essencia = Kit.Caixa(botao.transform, "Essencia", 10f, h + 10f, 32f, 32f).gameObject.AddComponent<UnityEngine.UI.RawImage>();
                    (essencia.texture, essencia.raycastTarget) = (Resources.Load<Texture2D>("Essencias/" + copia), false);
                }
                else
                    Kit.Texto(botao.transform, "Raridade", 12f, h + 9f, 70f, 34f, raridade.ToString(), 22f, HorizontalAlignmentOptions.Left, true, Kit.Cor(raridade));
                if (tenho > 0)
                    Kit.Texto(botao.transform, "Copias", 72f, h + 9f, 68f, 34f, "x" + tenho, 22f, HorizontalAlignmentOptions.Right, true);
                i++;
            }
        }
    }
}
