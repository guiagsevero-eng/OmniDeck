using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using MDPro3;
using MDPro3.YGOSharp;

namespace OmniDeck
{
    /// <summary>
    /// Os decks dos adversarios sao antigos. Ao carregar, saem as copias que a lista mais nova nao permite,
    /// e entram no lugar mais copias de cartas do mesmo deck, que o adversario ja sabe usar. O arquivo nao muda.
    /// </summary>
    public static class DeckNaLista
    {
        const int Minimo = 40;
        const string Chave = "ListaDeLimites";

        /// <summary>Sem lista: toda carta liberada, ate 3 copias.</summary>
        public const string Todas = "ALL";
        /// <summary>O que o jogador pode seguir. No arquivo, a TCG vem com o nome da regiao e a OCG so com a data.</summary>
        public static readonly string[] Regioes = { "TCG", "OCG", Todas };

        /// <summary>A escolha vale para o editor e para os duelos contra a IA. Sem escolha, TCG.</summary>
        public static string Regiao
        {
            get => Regioes.Contains(Config.Get(Chave, Regioes[0])) ? Config.Get(Chave, Regioes[0]) : Regioes[0];
            set
            {
                Config.Set(Chave, value);
                Config.Save();
            }
        }

        public static Banlist Atual => MaisNova(Regiao);

        public static Banlist MaisNova(string regiao) => regiao == Todas ? BanlistManager.Banlists.First(l => l.Name == BanlistManager.EmptyBanlistName) :
            BanlistManager.Banlists.Where(l => Regex.IsMatch(l.Name, regiao == "TCG" ? @"^\d{4}\.\d{2} TCG$" : @"^\d{4}\.\d{2}( OCG)?$"))
                .OrderByDescending(l => l.Name, StringComparer.Ordinal).FirstOrDefault() ?? BanlistManager.Banlists[0];

        // Para quem ja tem o maximo de tudo: Impermanencia Infinita, Ocultador de Efeitos, Fantasma Belle, Florescer de Cinzas e Ogro Fantasma.
        static readonly int[] comuns = { 10045474, 97268402, 73642296, 14558127, 59438930 };

        public static void Ajustar(List<int> principal, List<int> extra, List<int> reserva)
        {
            var lista = Atual;
            var limites = new Dictionary<int, int>();
            int Limite(int nome) => limites.TryGetValue(nome, out var l) ? l : limites[nome] = lista.GetQuantity(nome);

            var usadas = new Dictionary<int, int>();
            int Usadas(int nome) => usadas.TryGetValue(nome, out var n) ? n : 0;
            var tamanho = principal.Count;
            foreach (var parte in new[] { principal, extra, reserva })
                parte.RemoveAll(id =>
                {
                    var nome = Nome(id);
                    if (Usadas(nome) >= Limite(nome))
                        return true;
                    usadas[nome] = Usadas(nome) + 1;
                    return false;
                });

            var falta = Math.Min(tamanho, Minimo) - principal.Count;
            for (; falta > 0; falta--)
            {
                // Quem ja aparece mais vezes e a carta mais importante do deck.
                var mais = principal.Distinct().Where(id => Usadas(Nome(id)) < Limite(Nome(id))).OrderByDescending(id => Usadas(Nome(id))).FirstOrDefault();
                if (mais == 0)
                    mais = comuns.FirstOrDefault(id => Usadas(Nome(id)) < Limite(Nome(id)));
                if (mais == 0)
                    return;
                principal.Add(mais);
                usadas[Nome(mais)] = Usadas(Nome(mais)) + 1;
            }
        }

        /// <summary>Artes alternativas contam como a mesma carta.</summary>
        static int Nome(int id)
        {
            var original = CardsManager.Get(id).Alias;
            return original == 0 ? id : original;
        }

        /// <summary>Cartas com mais copias do que a lista mais nova permite.</summary>
        public static List<(int id, int copias, int limite)> ForaDaLista(IEnumerable<int> cartas)
        {
            var lista = Atual;
            return cartas.GroupBy(Nome).Select(g => (g.Key, g.Count(), lista.GetQuantity(g.Key))).Where(x => x.Item2 > x.Item3).ToList();
        }
    }
}
