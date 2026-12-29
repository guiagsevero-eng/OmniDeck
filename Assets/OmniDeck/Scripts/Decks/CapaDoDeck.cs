using System;
using System.Collections.Generic;
using System.Linq;

namespace OmniDeck.Decks
{
    /// <summary>
    /// As 3 cartas da previa do deck. Valem as que o jogador escolheu; as vagas que sobram vem dos arquetipos predominantes:
    /// um arquetipo da as 3, dois dividem em 2 e 1, tres dao uma cada. Monstros do Deck Adicional primeiro.
    /// </summary>
    public static class CapaDoDeck
    {
        public const int Vagas = 3;
        const int MinimoDoPrimeiro = 5, MinimoDosOutros = 4, MinimoNoPrincipal = 2;
        // Abaixo disto e so um pacote de apoio, nao um segundo tema.
        const float ParteDoPrimeiro = 0.4f;

        /// <summary>Sempre 3 codigos; zero onde o deck nao tem carta. O sorteio so muda quando o deck muda.</summary>
        public static int[] Escolher(IEnumerable<int> principal, IEnumerable<int> adicional, IEnumerable<int> escolhidas, Func<int, Carta> ficha)
        {
            var cartas = principal.Concat(adicional).Select(ficha).Where(c => c != null).ToList();
            var saida = escolhidas.Where(id => ficha(id) is var c && c != null && cartas.Any(x => x.Raiz == c.Raiz)).Distinct().Take(Vagas).ToList();
            var usadas = new HashSet<int>(saida.Select(id => ficha(id).Raiz));
            var sorte = new Random(cartas.Aggregate(17, (soma, c) => unchecked(soma + c.Id)));
            var ordem = cartas.GroupBy(c => c.Raiz).Select(g => g.First()).OrderBy(c => c.Id).Select(c => (c, n: sorte.Next()))
                .OrderBy(x => Parte(x.c)).ThenBy(x => x.n).Select(x => x.c).ToList();
            var temas = Predominantes(cartas);
            var partes = temas.Count == 3 ? new[] { 1, 1, 1 } : temas.Count == 2 ? sorte.Next(2) == 0 ? new[] { 2, 1 } : new[] { 1, 2 } : new[] { 3 };
            for (var i = 0; i < temas.Count; i++)
                Pegar(partes[i], c => c.Arquetipos.Contains(temas[i]));
            Pegar(Vagas, c => c.Arquetipos.Any(temas.Contains));
            // Sem tema, as cartas com mais copias dizem mais sobre o deck.
            ordem = ordem.OrderBy(Parte).ThenByDescending(c => cartas.Count(x => x.Raiz == c.Raiz)).ToList();
            Pegar(Vagas, _ => true);
            while (saida.Count < Vagas)
                saida.Add(0);
            return saida.ToArray();

            static int Parte(Carta c) => c.DoAdicional ? 0 : c.Categoria == Categoria.Monstro ? 1 : 2;

            void Pegar(int quantas, Func<Carta, bool> serve)
            {
                foreach (var c in ordem.Where(serve))
                {
                    if (quantas <= 0 || saida.Count >= Vagas)
                        return;
                    if (!usadas.Add(c.Raiz))
                        continue;
                    saida.Add(c.Id);
                    quantas--;
                }
            }
        }

        /// <summary>Ate 3 arquetipos, do mais usado ao menos. Quem ja contou em um nao conta no seguinte: "HERO" nao divide com "HERO do Destino".</summary>
        public static List<string> Predominantes(IEnumerable<Carta> deck)
        {
            var restam = deck.Where(c => c.Arquetipos.Length > 0).ToList();
            var temas = new List<string>();
            var minimo = MinimoDoPrimeiro;
            while (temas.Count < Vagas)
            {
                var maior = restam.SelectMany(c => c.Arquetipos.Select(a => (a, c))).GroupBy(x => x.a).Where(g => g.Any(x => x.c.Categoria == Categoria.Monstro) && g.Count(x => !x.c.DoAdicional) >= MinimoNoPrincipal)
                    .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).FirstOrDefault();
                if (maior == null || maior.Count() < minimo)
                    break;
                if (temas.Count == 0)
                    minimo = Math.Max(MinimoDosOutros, (int)Math.Ceiling(maior.Count() * ParteDoPrimeiro));
                temas.Add(maior.Key);
                restam.RemoveAll(c => c.Arquetipos.Contains(maior.Key));
            }
            return temas;
        }
    }
}
