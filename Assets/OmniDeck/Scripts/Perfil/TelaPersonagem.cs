using System.Collections.Generic;
using System.Linq;
using MDPro3;
using OmniDeck.Economia;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OmniDeck.Perfil
{
    /// <summary>Escolha do personagem do perfil. O clique mostra o personagem ao lado; o botao embaixo dele usa ou compra.</summary>
    public class TelaPersonagem : TelaBase
    {
        const int Colunas = 5, PorFolha = 15;
        static readonly string[] Series = { null, null, "Duel Monsters", "GX", "5D's", "ZEXAL", "ARC-V", "VRAINS", "SEVENS" };

        protected override string Titulo => "Seu perfil";
        protected override IReadOnlyList<string> Abas => new[] { "Todos", "Meus personagens", "Duel Monsters", "GX", "5D's", "ZEXAL", "ARC-V", "VRAINS", "SEVENS" };
        public const int AbaMeus = 1;

        /// <summary>O personagem aberto no quadro ao lado. So passa a ser o do jogador no botao de usar.</summary>
        public string Visto { get; private set; }

        protected override void ApplyShowArrangement(int preDepth)
        {
            Visto = Personagens.Atual;
            base.ApplyShowArrangement(preDepth);
        }

        protected override void MontarPagina()
        {
            var atual = Personagens.Atual;
            var lista = Personagens.Todos.Where(p => aba == AbaMeus ? Personagens.Possui(p.id) : Series[aba] == null || p.serie.EndsWith(Series[aba]) || Series[aba] == "SEVENS" && p.serie.EndsWith("GO RUSH!!")).ToList();
            folhas = Mathf.Max(1, Mathf.CeilToInt(lista.Count / (float)PorFolha));
            folha = Mathf.Clamp(folha, 0, folhas - 1);
            Kit.Texto(pagina, "Rotulo", 0f, -46f, 880f, 40f, InterString.Get("Escolha o seu personagem"), 28f, HorizontalAlignmentOptions.Left, true);
            var i = 0;
            foreach (var p in lista.Skip(folha * PorFolha).Take(PorFolha))
            {
                var id = p.id;
                var botao = Kit.Botao(pagina, "Personagem_" + id, i % Colunas * 178f, i / Colunas * 280f, 166f, 266f, () => Ver(id), id == Visto);
                var meu = Personagens.Possui(id);
                Figura(botao.transform, 6f, 6f, 154f, 185f, id, meu ? 1f : 0.4f);
                Kit.Texto(botao.transform, "Nome", 8f, 192f, 150f, meu && id != atual ? 68f : 44f, p.nome, meu ? 21f : 18f, HorizontalAlignmentOptions.Center, true);
                if (id == atual)
                    Kit.Texto(botao.transform, "EmUso", 8f, 236f, 150f, 26f, InterString.Get("Em uso"), 19f, HorizontalAlignmentOptions.Center, true, Kit.Dourado);
                if (!meu)
                    Kit.Valor(botao.transform, 8f, 234f, 150f, 28f, Personagens.Preco, 20f, TelaLoja.PodePagar(Personagens.Preco));
                i++;
            }

            var visto = Personagens.De(Visto);
            Kit.Painel(pagina, "Cartao", 910f, 0f, 350f, 620f);
            Figura(pagina, 925f, 14f, 320f, 384f, visto.id);
            Kit.Texto(pagina, "Escolhido", 925f, 404f, 320f, 76f, visto.nome, 32f, HorizontalAlignmentOptions.Center, true);
            Kit.Texto(pagina, "Nota", 925f, 484f, 320f, 120f, InterString.Get(Visto == atual ? "Este personagem representa você na tela inicial e nos duelos."
                : Personagens.Possui(Visto) ? "Este personagem já é seu." : "Compre este personagem para poder usar."), 23f, HorizontalAlignmentOptions.Center);
            if (Visto == atual)
                Kit.Texto(pagina, "EmUso", 910f, 640f, 350f, 72f, InterString.Get("Em uso"), 27f, HorizontalAlignmentOptions.Center, true, Kit.Dourado);
            else if (Personagens.Possui(Visto))
                Kit.BotaoTexto(pagina, "Usar", 910f, 640f, 350f, 72f, InterString.Get("Usar este personagem"), () => Escolher(Visto), true);
            else
                Kit.BotaoTexto(pagina, "Comprar", 910f, 640f, 350f, 72f, InterString.Get("Comprar por [?] Omnis", Personagens.Preco.ToString()), () => TelaLoja.OferecerPersonagem(Visto, Remontar), true);
        }

        public void Ver(string id)
        {
            Visto = id;
            Remontar();
        }

        public static void Figura(Transform pai, float x, float y, float w, float h, string id, float brilho = 1f)
        {
            var imagem = Kit.Caixa(pai, "Figura", x, y, w, h).gameObject.AddComponent<RawImage>();
            imagem.raycastTarget = false;
            imagem.enabled = false;
            imagem.color = new Color(brilho, brilho, brilho);
            var leitura = Resources.LoadAsync<Texture2D>("Oponentes/" + id);
            leitura.completed += _ =>
            {
                if (imagem == null)
                    return;
                imagem.texture = leitura.asset as Texture2D;
                imagem.enabled = imagem.texture != null;
                if (!imagem.enabled)
                    Debug.LogError("[Perfil] personagem sem imagem: " + id);
            };
        }

        public void Escolher(string id)
        {
            if (!Personagens.Possui(id))
                return;
            Visto = Conta.Atual.personagem = id;
            Conta.Alterar();
            Program.instance.menu.Home.Jogador.Atualizar();
            Remontar();
        }
    }
}
