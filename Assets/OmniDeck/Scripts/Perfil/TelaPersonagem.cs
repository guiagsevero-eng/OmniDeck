using System.Collections.Generic;
using System.Linq;
using MDPro3;
using OmniDeck.Economia;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OmniDeck.Perfil
{
    /// <summary>Escolha do personagem do perfil. Um clique ja guarda; ele aparece no avatar e no confronto.</summary>
    public class TelaPersonagem : TelaBase
    {
        const int Colunas = 5, PorFolha = 15;
        static readonly string[] Series = { null, "Duel Monsters", "GX", "5D's", "ZEXAL", "ARC-V", "VRAINS", "SEVENS" };

        protected override string Titulo => "Seu perfil";
        protected override IReadOnlyList<string> Abas => new[] { "Todos", "Duel Monsters", "GX", "5D's", "ZEXAL", "ARC-V", "VRAINS", "SEVENS" };
        protected override void MontarPagina()
        {
            var escolhido = Conta.Atual.personagem;
            var lista = Personagens.Todos.Where(p => Series[aba] == null || p.serie.EndsWith(Series[aba]) || Series[aba] == "SEVENS" && p.serie.EndsWith("GO RUSH!!")).ToList();
            folhas = Mathf.Max(1, Mathf.CeilToInt(lista.Count / (float)PorFolha));
            folha = Mathf.Clamp(folha, 0, folhas - 1);
            Kit.Texto(pagina, "Rotulo", 0f, -46f, 880f, 40f, InterString.Get("Escolha o seu personagem"), 28f, HorizontalAlignmentOptions.Left, true);
            var i = 0;
            foreach (var p in lista.Skip(folha * PorFolha).Take(PorFolha))
            {
                var id = p.id;
                var botao = Kit.Botao(pagina, "Personagem_" + id, i % Colunas * 178f, i / Colunas * 280f, 166f, 266f, () => Clicar(id), id == escolhido);
                var meu = Personagens.Possui(id);
                Figura(botao.transform, 6f, 6f, 154f, 185f, id, meu ? 1f : 0.4f);
                Kit.Texto(botao.transform, "Nome", 8f, 192f, 150f, meu ? 68f : 44f, p.nome, meu ? 21f : 18f, HorizontalAlignmentOptions.Center, true);
                if (!meu)
                    Kit.Valor(botao.transform, 8f, 234f, 150f, 28f, Personagens.Preco, 20f, TelaLoja.PodePagar(Personagens.Preco));
                i++;
            }

            var atual = Personagens.De(escolhido);
            Kit.Painel(pagina, "Cartao", 910f, 0f, 350f, 620f);
            Figura(pagina, 925f, 14f, 320f, 384f, atual?.id ?? "jogador");
            Kit.Texto(pagina, "Escolhido", 925f, 404f, 320f, 76f, atual?.nome ?? InterString.Get("Figura padrão"), 32f, HorizontalAlignmentOptions.Center, true);
            Kit.Texto(pagina, "Nota", 925f, 484f, 320f, 120f, InterString.Get("Este personagem representa você na tela inicial e no confronto contra a IA."), 23f, HorizontalAlignmentOptions.Center);
            if (atual != null)
                Kit.BotaoTexto(pagina, "Padrao", 910f, 640f, 350f, 72f, InterString.Get("Usar a figura padrão"), () => Escolher(string.Empty));
        }

        void Clicar(string id)
        {
            if (Personagens.Possui(id))
                Escolher(id);
            else
                TelaLoja.OferecerPersonagem(id, () => Escolher(id)); // quem compra aqui quer usar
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
            if (Conta.Atual.personagem == id || id.Length > 0 && !Personagens.Possui(id))
                return;
            Conta.Atual.personagem = id;
            Conta.Alterar();
            Program.instance.menu.Home.Jogador.Atualizar();
            Remontar();
        }
    }
}
