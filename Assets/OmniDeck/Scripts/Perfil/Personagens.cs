using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;

namespace OmniDeck.Perfil
{
    /// <summary>Personagens que o jogador pode usar no perfil e no confronto. A lista vem de tools/personagens.</summary>
    public static class Personagens
    {
        public sealed class Personagem
        {
            public string id, nome, serie;
            /// <summary>Pasta da voz em Sound/Voice. Nulo em quem nao tem voz.</summary>
            public string voz;
        }

        /// <summary>O mesmo preco dos icones de perfil.</summary>
        public const int Preco = 200;
        const string Inicial = "yami_yugi";
        /// <summary>O protagonista de cada serie ja vem liberado.</summary>
        static readonly HashSet<string> iniciais = new HashSet<string> { "yami_yugi", "jaden_yuki", "yusei_fudo", "yuma_tsukumo", "yuya_sakaki", "playmaker", "yuga_ohdo" };

        const string Pasta = "Oponentes/";
        static List<Personagem> todos;

        public static IReadOnlyList<Personagem> Todos => todos ??= JsonConvert.DeserializeObject<List<Personagem>>(Resources.Load<TextAsset>(Pasta + "personagens").text);

        public static bool Possui(string id) => iniciais.Contains(id) || Economia.Conta.Atual.personagens.Contains(id);

        /// <summary>O personagem do jogador. Todos tem um: quem ainda nao escolheu usa o inicial.</summary>
        public static string Atual
        {
            get
            {
                var id = Economia.Conta.Atual.personagem;
                return De(id) != null && Possui(id) ? id : Inicial;
            }
        }

        public static bool Comprar(string id)
        {
            if (De(id) == null || Possui(id) || !Economia.Conta.Gastar(Preco, De(id).nome))
                return false;
            Economia.Conta.Atual.personagens.Add(id);
            Economia.Conta.Alterar();
            return true;
        }

        public static Personagem De(string id)
        {
            foreach (var p in Todos)
                if (p.id == id)
                    return p;
            return null;
        }

        /// <summary>Nulo quando a imagem nao existe mais.</summary>
        public static Texture2D Retrato(string id)
        {
            if (string.IsNullOrEmpty(id))
                return null;
            var textura = De(id) == null ? null : Resources.Load<Texture2D>(Pasta + id);
            if (textura == null)
                Debug.LogError("[Perfil] personagem sem imagem: " + id);
            return textura;
        }

        /// <summary>So o rosto, quadrado e com fundo, para o avatar e o hexagono do duelo. Nulo sem personagem.</summary>
        public static Sprite Rosto(string id)
        {
            if (string.IsNullOrEmpty(id))
                return null;
            var rosto = Resources.Load<Sprite>(Pasta + "rosto/" + id);
            if (rosto == null)
                Debug.LogError("[Perfil] personagem sem rosto: " + id);
            return rosto;
        }

        /// <summary>A cabeca inteira, sem fundo, para a moeda redonda do sorteio. Sem imagem, a silhueta.</summary>
        public static Texture2D Moeda(string id)
        {
            var moeda = Resources.Load<Texture2D>(Pasta + "moeda/" + id);
            if (moeda != null)
                return moeda;
            Debug.LogError("[Perfil] personagem sem imagem para a moeda: " + id);
            return Resources.Load<Texture2D>(Pasta + "moeda/reserva");
        }

        /// <summary>A voz de quem esta no duelo. Vazio quando o personagem nao tem voz: ele fica calado, em vez de falar com a voz de outro.
        /// O oponente sem personagem usa a voz escolhida nas configuracoes.</summary>
        public static string Voz(bool minha, string escolhida)
        {
            var core = MDPro3.Program.instance.ocgcore;
            if (core.condition != MDPro3.OcgCore.Condition.Duel)
                return escolhida;
            var id = minha ? Atual : MDPro3.Room.fromSolo ? Confronto.TelaContraIA.PersonagemAtual : null;
            var personagem = string.IsNullOrEmpty(id) ? null : De(id);
            return personagem == null ? escolhida : personagem.voz ?? "";
        }

        /// <summary>No duelo, o personagem do perfil entra no lugar do icone.</summary>
        public static Sprite Meu(Sprite icone)
        {
            var rosto = Rosto(Atual);
            return rosto != null ? rosto : icone;
        }

        /// <summary>Contra a IA, o oponente aparece com o proprio rosto.</summary>
        public static Sprite Oponente(Sprite icone)
        {
            var rosto = MDPro3.Room.fromSolo ? Rosto(Confronto.TelaContraIA.PersonagemAtual) : null;
            return rosto != null ? rosto : icone;
        }
    }
}
