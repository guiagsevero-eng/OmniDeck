using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MDPro3;
using MDPro3.YGOSharp;

namespace OmniDeck.Economia
{
    public class DeckPronto
    {
        public string nome;
        public int capa;
        public (int id, int copias)[] principal, extra;
    }

    /// <summary>
    /// Presentes dos 7 primeiros dias de login, uma vez por conta. Um por dia; faltar um dia nao perde a sequencia.
    /// </summary>
    public static class Recompensas
    {
        public const int Dias = 7;
        /// <summary>
        /// Vem com o primeiro deck: 150 boosters. Abrindo os que ajudam, desmontando o que sobra e fabricando o que falta, monta 2 decks
        /// com folga ou 3 com sorte. Conta feita por tools/simular-boas-vindas.mjs; refazer se o preco, as chances ou os custos mudarem.
        /// </summary>
        public const int BoasVindas = 15 * Boosters.PrecoDez;
        public enum Tipo { Deck, Moedas, Campo }

        public struct Dia
        {
            public Tipo tipo;
            public int moedas;
            public DeckPronto deck;
        }

        // Deck oficial da Konami: Legendary Hero Decks (2018), LEHD-ENA00 a ENA37, com as quantidades do produto.
        // Mudanca nossa: 1 Transformacao Campal, o limite da lista 2026.10, e 2 Sinal do Destino.
        static readonly DeckPronto Hero = new DeckPronto
        {
            nome = "Destiny HERO", capa = 83965310,
            principal = new[]
            {
                (17132130, 1), (83965310, 1), (40591390, 1), (9411399, 2), (63362460, 1), (13093792, 1), (36625827, 1), (56570271, 1), (26964762, 1), (37780349, 1),
                (91691605, 2), (64184058, 1), (66262416, 1), (99357565, 3), (50720316, 1), (63060238, 1), (45809008, 2), (72204747, 2), (75041269, 1), (53527835, 1),
                (21143940, 2), (24094653, 2), (83764718, 1), (98494543, 1), (73628505, 1), (49140998, 1), (35464895, 2), (99075257, 1), (35787450, 2), (26841274, 1)
            },
            extra = new[] { (63813056, 1), (76263644, 1), (93657021, 2), (90579153, 2), (30757127, 1), (58481572, 1), (59642500, 1), (1948619, 1) }
        };

        // Lista publicada em ygoprodeck.com/deck/667717 (nov/2026). Mudanca nossa: 2 Florescer de Cinzas, o limite da lista 2026.10, e 3 Olhos Azuis.
        static readonly DeckPronto OlhosAzuis = new DeckPronto
        {
            nome = "Dragão Branco de Olhos Azuis", capa = 89631139,
            principal = new[]
            {
                (89631139, 3), (8240199, 3), (17947697, 3), (54332792, 1), (63198739, 3), (97268402, 3), (73642296, 3), (14558127, 2), (42141493, 3),
                (80326401, 3), (56506740, 3), (29095457, 2), (17725109, 1), (24382602, 1), (71143015, 1), (62089826, 1), (43219114, 1), (10045474, 3)
            },
            extra = new[]
            {
                (11443677, 1), (56532353, 1), (33698022, 1), (10515412, 1), (43321985, 1), (59822133, 3), (89604813, 2), (63436931, 1), (26268488, 1), (42097666, 2), (24361622, 1)
            }
        };

        public static readonly Dia[] Lista =
        {
            new Dia { tipo = Tipo.Deck, deck = Hero, moedas = BoasVindas },
            new Dia { tipo = Tipo.Moedas, moedas = 200 },
            new Dia { tipo = Tipo.Moedas, moedas = 300 },
            new Dia { tipo = Tipo.Campo },
            new Dia { tipo = Tipo.Moedas, moedas = 400 },
            new Dia { tipo = Tipo.Moedas, moedas = 500 },
            new Dia { tipo = Tipo.Deck, deck = OlhosAzuis },
        };

        static string Hoje => Missoes.Agora().ToString("yyyy-MM-dd");

        /// <summary>Quantos dias ja foram recebidos.</summary>
        public static int Recebidos => Conta.Atual.loginDias;
        public static bool Completo => Recebidos >= Dias;
        // Comparar datas em ordem impede ganhar de novo so voltando o relogio.
        public static bool Pronta => !Completo && string.CompareOrdinal(Hoje, Conta.Atual.loginUltimo) > 0;

        /// <summary>Entrega o presente de hoje. O item sorteado sai em <paramref name="item"/>.</summary>
        public static bool Receber(out Dia dia, out int item)
        {
            dia = default;
            item = 0;
            if (!Pronta)
                return false;
            dia = Lista[Recebidos];
            Conta.Atual.moedas += dia.moedas;
            switch (dia.tipo)
            {
                case Tipo.Campo:
                    var campos = Cosmeticos.Compraveis(Items.ItemType.Mat).Where(c => !Cosmeticos.Possui(c.id)).ToList();
                    if (campos.Count > 0)
                        Conta.Entregar(new Premio(Premio.Tipo.Item, item = campos[UnityEngine.Random.Range(0, campos.Count)].id));
                    break;
                case Tipo.Deck:
                    foreach (var (id, copias) in dia.deck.principal.Concat(dia.deck.extra))
                        Colecao.Entregar(id, copias);
                    Montar(dia.deck);
                    break;
            }
            Conta.Atual.loginDias++;
            Conta.Atual.loginUltimo = Hoje;
            Conta.Alterar();
            return true;
        }

        public static Deck Criar(DeckPronto pronto)
        {
            var deck = new Deck();
            foreach (var (id, copias) in pronto.principal)
                deck.Main.AddRange(Enumerable.Repeat(id, copias));
            foreach (var (id, copias) in pronto.extra)
                deck.Extra.AddRange(Enumerable.Repeat(id, copias));
            deck.Pickup.Add(pronto.capa);
            return deck;
        }

        // Nunca passa por cima de um deck do jogador com o mesmo nome.
        static void Montar(DeckPronto pronto)
        {
            var nome = pronto.nome;
            for (var n = 2; File.Exists(Program.deckPath + nome + Program.ydkExpansion); n++)
                nome = $"{pronto.nome} ({n})";
            Criar(pronto).Save(nome, DateTime.Now);
            if (!File.Exists(Program.deckPath + Config.Get("DeckInUse", string.Empty) + Program.ydkExpansion))
                Config.Set("DeckInUse", nome);
        }
    }
}
