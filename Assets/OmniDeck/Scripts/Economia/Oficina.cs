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
    /// Desmontar, fabricar e melhorar cartas da conta. Cada copia tem a sua raridade, e a essencia e sempre a dela. A aparencia da carta nao muda.
    /// O saldo fica no arquivo da conta, neste computador; em um jogo com servidor, isto e dele.
    /// </summary>
    public static class Oficina
    {
        public static int Essencias(string raridade) => Conta.Atual.essencias.TryGetValue(raridade, out var n) ? n : 0;

        internal static void Receber(string raridade, int quantas) => Conta.Atual.essencias[raridade] = Essencias(raridade) + quantas;

        public const string Comum = RaridadeReal.SemRegistro;

        public static int Copias(int id, string raridade)
        {
            Conta.Atual.raridades.TryGetValue(id, out var raras);
            if (raridade != Comum)
                return raras != null && raras.TryGetValue(raridade, out var n) ? n : 0;
            return Math.Max(0, Colecao.TenhoArte(id) - (raras?.Values.Sum() ?? 0));
        }

        /// <summary>Raridades das copias que o jogador tem, da menor para a maior.</summary>
        public static List<string> Raridades(int id)
        {
            var lista = Conta.Atual.raridades.TryGetValue(id, out var raras) ? RaridadeReal.Ordenar(raras.Keys) : new List<string>();
            if (Copias(id, Comum) > 0)
                lista.Insert(0, Comum);
            return lista;
        }

        /// <summary>Anota quantas copias entraram ou sairam em uma raridade. A comum e o que sobra, e nao se anota.</summary>
        internal static void Somar(int id, string raridade, int quantas)
        {
            if (raridade == Comum)
                return;
            if (!Conta.Atual.raridades.TryGetValue(id, out var raras))
                Conta.Atual.raridades[id] = raras = new Dictionary<string, int>();
            if ((raras[raridade] = Copias(id, raridade) + quantas) <= 0)
                raras.Remove(raridade);
            if (raras.Count == 0)
                Conta.Atual.raridades.Remove(id);
        }

        /// <summary>A copia de menor raridade passa a ser desta, se esta for maior. Devolve a raridade da copia que sobrou.</summary>
        internal static string TrocarMenor(int id, string raridade)
        {
            var menor = Raridades(id).FirstOrDefault();
            if (menor == null || RaridadeReal.Maior(menor, raridade) == menor)
                return raridade;
            Somar(id, menor, -1);
            Somar(id, raridade, 1);
            return menor;
        }

        /// <summary>Tira as copias e soma a essencia de uma vez so. Falso, sem mudar nada, quando nao ha copias livres.</summary>
        public static bool Desmontar(IReadOnlyList<(int id, int quantas, EconomiaCartas.Raridade raridade)> pedido)
        {
            if (pedido.Count == 0 || pedido.Any(p => p.quantas < 1 || Copias(p.id, p.raridade.id) < p.quantas) || pedido.GroupBy(p => p.id).Any(g => Colecao.TenhoArte(g.Key) < g.Sum(p => p.quantas)))
                return false;
            foreach (var (id, quantas, raridade) in pedido)
            {
                Tirar(id, quantas);
                Somar(id, raridade.id, -quantas);
                Receber(raridade.id, quantas * raridade.desmontar);
            }
            Conta.Alterar();
            return true;
        }

        static void Tirar(int id, int quantas)
        {
            if ((Conta.Atual.cartas[id] -= quantas) <= 0)
                Conta.Atual.cartas.Remove(id);
        }

        /// <summary>
        /// Antes a raridade era anotada na carta, somando todas as artes. O que passa das copias da arte comum vai para as artes que o jogador tem.
        /// Pode rodar sempre: com tudo no lugar, nao muda nada.
        /// </summary>
        public static bool SepararArtes(Conta.Dados dados)
        {
            var mudou = false;
            foreach (var (raiz, raras) in dados.raridades.Select(p => (p.Key, p.Value)).ToList())
            {
                int Livres(int id) => (dados.cartas.TryGetValue(id, out var n) ? n : 0) - (dados.raridades.TryGetValue(id, out var r) ? r.Values.Sum() : 0);
                if (Livres(raiz) >= 0)
                    continue;
                foreach (var arte in dados.cartas.Keys.Where(id => id != raiz && Colecao.Raiz(id) == raiz).OrderBy(id => id).ToList())
                    foreach (var raridade in RaridadeReal.Ordenar(raras.Keys))
                    {
                        var vao = Math.Min(raras[raridade], Math.Min(-Livres(raiz), Livres(arte)));
                        if (vao <= 0)
                            continue;
                        if (!dados.raridades.TryGetValue(arte, out var dela))
                            dados.raridades[arte] = dela = new Dictionary<string, int>();
                        dela[raridade] = (dela.TryGetValue(raridade, out var tinha) ? tinha : 0) + vao;
                        if ((raras[raridade] -= vao) == 0)
                            raras.Remove(raridade);
                        mudou = true;
                    }
                if (raras.Count == 0)
                    dados.raridades.Remove(raiz);
            }
            return mudou;
        }

        /// <summary>Paga e entrega todas de uma vez. Falso, sem mudar nada, quando falta essencia.</summary>
        public static bool Fabricar(IReadOnlyList<(int id, int quantas, EconomiaCartas.Raridade raridade)> pedido)
        {
            var custos = pedido.GroupBy(p => p.raridade.id).ToDictionary(g => g.Key, g => g.Sum(p => p.quantas * p.raridade.fabricar));
            if (pedido.Count == 0 || pedido.Any(p => p.quantas < 1) || custos.Any(c => Essencias(c.Key) < c.Value))
                return false;
            foreach (var custo in custos)
                Conta.Atual.essencias[custo.Key] = Essencias(custo.Key) - custo.Value;
            foreach (var (id, quantas, raridade) in pedido)
            {
                Conta.Atual.cartas[id] = (Conta.Atual.cartas.TryGetValue(id, out var tinha) ? tinha : 0) + quantas;
                Somar(id, raridade.id, quantas);
                Colecao.Chegou(id);
            }
            Conta.Alterar();
            return true;
        }

        /// <summary>Uma copia comum passa a ser de outra raridade, pelo preco de fabricar nela. Falso, sem mudar nada, quando falta a copia ou a essencia.</summary>
        public static bool Melhorar(int id, EconomiaCartas.Raridade raridade)
        {
            if (raridade.id == Comum || Copias(id, Comum) < 1 || Essencias(raridade.id) < raridade.fabricar)
                return false;
            Conta.Atual.essencias[raridade.id] = Essencias(raridade.id) - raridade.fabricar;
            Somar(id, raridade.id, 1);
            Conta.Alterar();
            return true;
        }

        /// <summary>Copias acima de 3 da mesma arte, sem as favoritas. Saem as de menor raridade.</summary>
        public static List<(int id, int quantas, string raridade)> Excedentes(Func<int, bool> favorita) => ComSobra(favorita).SelectMany(x =>
        {
            var faltam = x.quantas;
            return Raridades(x.id).Select(r =>
            {
                var saem = Math.Min(faltam, Copias(x.id, r));
                faltam -= saem;
                return (x.id, saem, r);
            }).Where(s => s.saem > 0).ToList();
        }).ToList();

        static IEnumerable<(int id, int quantas)> ComSobra(Func<int, bool> favorita) => Conta.Atual.cartas.Where(p => p.Value > 0).Select(p => p.Key)
            .Where(id => !favorita(Colecao.Raiz(id))).Select(id => (id, Colecao.TenhoArte(id) - Boosters.MaximoDeCopias)).Where(x => x.Item2 > 0);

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
