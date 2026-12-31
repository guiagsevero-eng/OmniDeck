using System.Collections.Generic;
using MDPro3;
using UnityEngine;

namespace OmniDeck.Duelo
{
    public enum TipoDeAnimacao { Abertura, Turno, Compra, Movimento, Embaralhar, Invocacao, Cena, Ativacao, Corrente, Alvo, Ataque, Dano, Sorte, Anuncio }

    /// <summary>Velocidade de cada tipo de animacao do duelo, de 1x a 5x. Fica nas configuracoes e vale na hora.</summary>
    public static class RitmoDoDuelo
    {
        public const int Maximo = 5;

        public static readonly IReadOnlyList<(TipoDeAnimacao tipo, string nome, string explicacao)> Tipos = new[]
        {
            (TipoDeAnimacao.Invocacao, "Invocação", "Invocação Normal, Especial, por Fusão, Sincro, Xyz, Link, Ritual e Pêndulo"),
            (TipoDeAnimacao.Cena, "Cena do monstro", "A arte animada que passa quando alguns monstros são invocados"),
            (TipoDeAnimacao.Ativacao, "Ativação de efeito", "A carta que ativa um efeito aparecendo em destaque"),
            (TipoDeAnimacao.Corrente, "Corrente", "Os elos da corrente e a resolução dos efeitos"),
            (TipoDeAnimacao.Movimento, "Movimento das cartas", "Cartas indo para o campo, a mão, o Cemitério ou banidas, e mudança de posição"),
            (TipoDeAnimacao.Compra, "Compra", "Cartas indo do deck para a mão no começo do turno ou por efeito"),
            (TipoDeAnimacao.Embaralhar, "Embaralhar", "Deck, mão e cartas baixadas sendo embaralhados"),
            (TipoDeAnimacao.Alvo, "Alvos e cartas reveladas", "Cartas escolhidas como alvo e cartas mostradas aos jogadores"),
            (TipoDeAnimacao.Ataque, "Ataque", "Declaração de ataque e batalha"),
            (TipoDeAnimacao.Dano, "Dano e pontos de vida", "Dano, cura e pagamento de pontos de vida"),
            (TipoDeAnimacao.Sorte, "Dado e moeda", "Lançamento de dado e de moeda"),
            (TipoDeAnimacao.Turno, "Turno e fases", "Troca de turno e de fase"),
            (TipoDeAnimacao.Anuncio, "Avisos na tela", "Etiquetas de invocação, de efeito e de corrente"),
            (TipoDeAnimacao.Abertura, "Abertura do duelo", "Entrada dos campos e das cartas no começo"),
        };

        static readonly Dictionary<TipoDeAnimacao, int> valores = new Dictionary<TipoDeAnimacao, int>();

        public static int De(TipoDeAnimacao tipo)
        {
            if (!valores.TryGetValue(tipo, out var valor))
                valores[tipo] = valor = Mathf.Clamp(int.TryParse(Config.Get("Ritmo" + tipo, "1"), out var lido) ? lido : 1, 1, Maximo);
            return valor;
        }

        public static void Por(TipoDeAnimacao tipo, int valor)
        {
            valores[tipo] = Mathf.Clamp(valor, 1, Maximo);
            Config.Set("Ritmo" + tipo, valores[tipo].ToString());
        }

        /// <summary>O valor comum a todos os tipos, ou 0 se forem diferentes.</summary>
        public static int DeTodos
        {
            get
            {
                var primeiro = De(Tipos[0].tipo);
                foreach (var (tipo, _, _) in Tipos)
                    if (De(tipo) != primeiro)
                        return 0;
                return primeiro;
            }
        }
    }
}
