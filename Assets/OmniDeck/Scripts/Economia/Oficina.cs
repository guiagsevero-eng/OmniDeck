using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MDPro3;
using MDPro3.YGOSharp;
using OmniDeck.Decks;

namespace OmniDeck.Economia
{
    /// <summary>
    /// Desmontar e fabricar cartas da conta. A essencia e sempre a da raridade da carta, e nada aqui muda a raridade.
    /// O saldo fica no arquivo da conta, neste computador; em um jogo com servidor, isto e dele.
    /// </summary>
    public static class Oficina
    {
        public static int Essencias(string raridade) => Conta.Atual.essencias.TryGetValue(raridade, out var n) ? n : 0;

        /// <summary>Copias que vieram nos decks de presente. Essas nao podem ser desmontadas.</summary>
        public static int DePresente(int raiz) => Recompensas.Lista.Take(Conta.Atual.loginDias).Where(d => d.deck != null)
            .SelectMany(d => d.deck.principal.Concat(d.deck.extra)).Where(c => Colecao.Raiz(c.id) == raiz).Sum(c => c.copias);

        public static int PodeDesmontar(int raiz) => Math.Max(0, Colecao.Tenho(raiz) - DePresente(raiz));

        /// <summary>Tira as copias e soma a essencia de uma vez so. Falso, sem mudar nada, quando nao ha copias livres.</summary>
        public static bool Desmontar(IReadOnlyList<(int raiz, int quantas, EconomiaCartas.Raridade raridade)> pedido)
        {
            if (pedido.Count == 0 || pedido.Any(p => p.quantas < 1 || PodeDesmontar(p.raiz) < p.quantas))
                return false;
            foreach (var (raiz, quantas, raridade) in pedido)
            {
                Tirar(raiz, quantas);
                Conta.Atual.essencias[raridade.id] = Essencias(raridade.id) + quantas * raridade.desmontar;
            }
            Conta.Alterar();
            return true;
        }

        static void Tirar(int raiz, int quantas)
        {
            // Artes alternativas primeiro: a arte comum fica por ultimo.
            foreach (var id in Conta.Atual.cartas.Where(p => p.Value > 0 && Colecao.Raiz(p.Key) == raiz).Select(p => p.Key).OrderBy(id => id == raiz).ToList())
            {
                var saem = Math.Min(quantas, Conta.Atual.cartas[id]);
                quantas -= saem;
                if ((Conta.Atual.cartas[id] -= saem) == 0)
                    Conta.Atual.cartas.Remove(id);
            }
        }

        /// <summary>Paga e entrega todas de uma vez. Falso, sem mudar nada, quando falta essencia.</summary>
        public static bool Fabricar(IReadOnlyList<(int id, int quantas, EconomiaCartas.Raridade raridade)> pedido)
        {
            var custos = pedido.GroupBy(p => p.raridade.id).ToDictionary(g => g.Key, g => g.Sum(p => p.quantas * p.raridade.fabricar));
            if (pedido.Count == 0 || pedido.Any(p => p.quantas < 1) || custos.Any(c => Essencias(c.Key) < c.Value))
                return false;
            foreach (var custo in custos)
                Conta.Atual.essencias[custo.Key] = Essencias(custo.Key) - custo.Value;
            foreach (var (id, quantas, _) in pedido)
                Conta.Atual.cartas[id] = (Conta.Atual.cartas.TryGetValue(id, out var tinha) ? tinha : 0) + quantas;
            Conta.Alterar();
            return true;
        }

        /// <summary>Raizes com mais de 3 copias, sem as favoritas, e quantas saem.</summary>
        public static List<(int raiz, int quantas)> Excedentes(Func<int, bool> favorita) => Conta.Atual.cartas.Where(p => p.Value > 0).Select(p => Colecao.Raiz(p.Key)).Distinct()
            .Where(raiz => !favorita(raiz)).Select(raiz => (raiz, Math.Min(Colecao.Tenho(raiz) - Boosters.MaximoDeCopias, PodeDesmontar(raiz)))).Where(x => x.Item2 > 0).ToList();

        /// <summary>Por raiz, quantas copias pede o deck salvo que mais usa a carta. Os decks dividem as mesmas copias.</summary>
        public static Dictionary<int, int> PedidoDosDecks() => !Directory.Exists(Program.deckPath) ? new Dictionary<int, int>()
            : Directory.GetFiles(Program.deckPath, "*" + Program.ydkExpansion).Select(arquivo => new Deck(arquivo))
                .SelectMany(deck => deck.Main.Concat(deck.Extra).Concat(deck.Side).GroupBy(Colecao.Raiz)).GroupBy(g => g.Key)
                .ToDictionary(g => g.Key, g => Math.Min(Boosters.MaximoDeCopias, g.Max(x => x.Count())));

        /// <summary>Decks salvos que ficariam sem copias suficientes.</summary>
        public static List<string> DecksQueUsam(int raiz, int sobram) => Directory.GetFiles(Program.deckPath, "*" + Program.ydkExpansion).Where(arquivo =>
        {
            var deck = new Deck(arquivo);
            return deck.Main.Concat(deck.Extra).Concat(deck.Side).Count(id => Colecao.Raiz(id) == raiz) > sobram;
        }).Select(Path.GetFileNameWithoutExtension).ToList();
    }
}
