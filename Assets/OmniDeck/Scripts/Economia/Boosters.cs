using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using MDPro3;
using MDPro3.Utility;
using MDPro3.YGOSharp;
using MDPro3.YGOSharp.OCGWrapper.Enums;
using Newtonsoft.Json;
using UnityEngine;

namespace OmniDeck.Economia
{
    public enum Raridade { N, R, SR, UR }

    /// <summary>Um pacote que existe de verdade. As cartas e as raridades impressas sao as do produto real.</summary>
    public class Booster
    {
        public string id, codigo, nome, regiao;
        /// <summary>O nome na outra lingua, para a busca achar pelos dois.</summary>
        public string outroNome;
        public DateTime data;
        /// <summary>raridade: a faixa do sorteio, pela impressao mais comum. impressas: todas as do produto, como "UR,SE".</summary>
        public readonly List<(int id, Raridade raridade, string impressas)> cartas = new List<(int, Raridade, string)>();

        public int Obtidas => cartas.Count(c => Conta.Atual.cartas.ContainsKey(c.id));
        public string Ficha => regiao + " · " + codigo + (data.Year > 1 ? " · " + data.Year : string.Empty);

        /// <summary>Faixa de onde a vaga tira a carta. Produto sem a faixa pedida usa a de cima; sem nenhuma acima, a de baixo.</summary>
        public Raridade Fonte(Raridade vaga)
        {
            for (var r = vaga; r <= Raridade.UR; r++)
                if (Quantas(r) > 0)
                    return r;
            for (var r = vaga; r > Raridade.N; r--)
                if (Quantas(r - 1) > 0)
                    return r - 1;
            return Raridade.N;
        }

        int[] quantas;
        public int Quantas(Raridade faixa)
        {
            if (quantas == null)
            {
                quantas = new int[4];
                foreach (var c in cartas)
                    quantas[(int)c.raridade]++;
            }
            return quantas[(int)faixa];
        }

        /// <summary>Junta a uma vizinha a faixa que tem menos cartas do que um pacote pode pedir dela.</summary>
        internal void Ajustar()
        {
            for (var volta = 0; volta < 4; volta++)
            {
                quantas = null;
                var pequena = -1;
                for (var r = 0; r < 4 && pequena < 0; r++)
                    if (Quantas((Raridade)r) > 0 && Quantas((Raridade)r) < Boosters.Ultimas.Max(u => Boosters.Vagas(u.faixa).Count(v => Fonte(v) == (Raridade)r)))
                        pequena = r;
                if (pequena < 0)
                    return;
                var destino = Enumerable.Range(0, 4).Where(r => r != pequena && Quantas((Raridade)r) > 0).OrderBy(r => Mathf.Abs(r - pequena)).ThenByDescending(r => r).DefaultIfEmpty(-1).First();
                if (destino < 0)
                    return;
                for (var i = 0; i < cartas.Count; i++)
                    if ((int)cartas[i].raridade == pequena)
                        cartas[i] = (cartas[i].id, (Raridade)destino, cartas[i].impressas);
            }
            quantas = null;
        }
    }

    /// <summary>
    /// Os pacotes reais do TCG e do OCG, de Data/pack/boosters.json (tools/boosters/montar.mjs). Chances e precos sao do OmniDeck.
    /// Toda carta do jogo sai em pelo menos um pacote.
    /// </summary>
    public static class Boosters
    {
        public const int PrecoUm = 100, PrecoDez = 900, CartasPorBooster = 9;
        public const int MaximoDeCopias = 3;
        /// <summary>O que vale a copia que passa do maximo: o mesmo que desmontar, em economia.json.</summary>
        public const int EssenciasPorRepetida = 10;
        public const int ChanceSR = 82, ChanceUR = 18; // ultima carta de cada booster
        /// <summary>Em ate quantos boosters do mesmo pacote sai uma Ultra ou melhor.</summary>
        public const int Garantia = 10;

        internal const string Arquivo = "Data/pack/boosters.json";
        const string PastaDasCapas = "Data/pack/capas/";
        const int MenorPacote = 20;
        static List<Booster> todos;
        static ILookup<int, Booster> porCarta;

        static string idioma;
        public static List<Booster> Todos
        {
            get
            {
                if (todos != null && idioma == Language.GetConfig())
                    return todos;
                (idioma, porCarta) = (Language.GetConfig(), null);
                return todos = Carregar();
            }
        }

        /// <summary>Pacotes em que esta arte da carta sai.</summary>
        public static IEnumerable<Booster> Com(int id)
        {
            var todos = Todos; // primeiro: trocar de idioma refaz a lista e apaga o indice
            return
            (porCarta ??= todos.SelectMany(b => b.cartas.Select(c => (c.id, b))).ToLookup(x => x.id, x => x.b))[id];
        }

        internal static readonly (Raridade faixa, int chance)[] Ultimas = { (Raridade.SR, ChanceSR), (Raridade.UR, ChanceUR) };
        internal static Raridade[] Vagas(Raridade ultima) => new[] { Raridade.N, Raridade.N, Raridade.N, Raridade.N, Raridade.N, Raridade.N, Raridade.N, Raridade.R, ultima };

        /// <summary>Imagem do pacote. Produto que e caixa ou lata tem outra, no formato de pacote, para a abertura.</summary>
        public static string Capa(Booster booster, bool paraAbrir = false)
        {
            var id = booster.id == "novas" ? "promo-ocg" : booster.id; // pre-lancamento ainda sem produto: a capa do pacote de brindes
            var nomes = paraAbrir ? new[] { "-pacote.jpg", ".jpg", ".png" } : new[] { ".jpg", ".png", "-pacote.jpg" };
            return nomes.Select(fim => PastaDasCapas + id + fim).FirstOrDefault(File.Exists);
        }

        public struct Carta
        {
            public int id;
            public Raridade raridade;
            /// <summary>A raridade desta copia, como em economia.json.</summary>
            public string impressa;
            public bool nova;
            /// <summary>Ja havia o maximo de copias: a de menor raridade virou essencia desta raridade. Nulo quando a carta ficou.</summary>
            public string virouEssencia;
        }

        sealed class Lido { public string i, c, n, e, r, d; public Dictionary<int, string> k; }

        static List<Booster> Carregar()
        {
            var portugues = Language.GetConfig().StartsWith("pt");
            var lista = new List<Booster>();
            var cobertas = new HashSet<int>();
            foreach (var lido in JsonConvert.DeserializeObject<List<Lido>>(File.ReadAllText(Arquivo)))
            {
                DateTime.TryParse(lido.d, CultureInfo.InvariantCulture, DateTimeStyles.None, out var data);
                var booster = new Booster { id = lido.i, codigo = lido.c, nome = portugues ? lido.n : lido.e ?? lido.n, outroNome = portugues ? lido.e : lido.n, regiao = lido.r, data = data };
                foreach (var carta in lido.k)
                    if (CardsManager.GetCardRaw(carta.Key) != null)
                        booster.cartas.Add((carta.Key, Faixa(carta.Value), carta.Value));
                if (booster.cartas.Count < MenorPacote)
                    continue;
                cobertas.UnionWith(booster.cartas.Select(c => Colecao.Raiz(c.id)));
                lista.Add(booster);
            }
            // Carta que o jogo recebeu depois da lista: sai em um pacote proprio ate o produto dela entrar.
            var novas = CardsManager._cards.Values.Where(c => !c.HasType(CardType.Token) && Colecao.Raiz(c.Id) == c.Id && !cobertas.Contains(c.Id)).Select(c => c.Id).OrderBy(id => id).ToList();
            if (novas.Count > 0)
            {
                var destino = novas.Count >= MenorPacote ? null : lista.LastOrDefault(b => b.id.StartsWith("promo"));
                if (destino == null)
                    lista.Insert(0, destino = new Booster { id = "novas", codigo = "NEW", nome = InterString.Get("Pré-lançamentos"), regiao = "OCG" });
                destino.cartas.AddRange(novas.Select(id => (id, Raridade.N, string.Empty)));
            }
            var artes = PorArtes(lista);
            foreach (var booster in lista)
                booster.Ajustar();
            Debug.Log($"[Economia] {lista.Count} boosters, {lista.Sum(b => b.cartas.Count)} cartas, {novas.Count} fora da lista de produtos, {artes} artes alternativas");
            return lista;
        }

        const int EntreOsMaisNovos = 8;

        /// <summary>
        /// Os produtos nao dizem qual arte imprimem. Regra do OmniDeck: cada arte alternativa sai em um dos pacotes mais novos em que a carta ja sai,
        /// com a mesma raridade. O codigo dela escolhe qual, para ser sempre o mesmo.
        /// </summary>
        static int PorArtes(List<Booster> lista)
        {
            var onde = lista.SelectMany(b => b.cartas.Select(c => (c, b))).ToLookup(x => x.c.id);
            var artes = 0;
            foreach (var id in CardsManager._cards.Values.Where(c => !c.HasType(CardType.Token) && Colecao.Raiz(c.Id) != c.Id && !onde.Contains(c.Id)).Select(c => c.Id).OrderBy(id => id))
            {
                var pacotes = onde[Colecao.Raiz(id)].OrderBy(x => x.b.id.StartsWith("promo")).ThenByDescending(x => x.b.data).ThenBy(x => x.b.id, StringComparer.Ordinal).Take(EntreOsMaisNovos).ToList();
                if (pacotes.Count == 0)
                    continue;
                var (carta, booster) = pacotes[id % pacotes.Count];
                booster.cartas.Add((id, carta.raridade, carta.impressas));
                artes++;
            }
            return artes;
        }

        /// <summary>Faixa do sorteio: a impressao mais comum da carta naquele produto.</summary>
        static Raridade Faixa(string impressas)
        {
            var menor = Raridade.UR;
            foreach (var parte in impressas.Split(','))
            {
                var sigla = parte.Trim();
                var faixa = Array.IndexOf(comuns, sigla) >= 0 ? Raridade.N : sigla == "R" || sigla == "KC+R" ? Raridade.R : sigla == "SR" || sigla.EndsWith("+SR") ? Raridade.SR : Raridade.UR;
                if (faixa < menor)
                    menor = faixa;
            }
            return menor;
        }

        static readonly string[] comuns = { "", "C", "N", "NR", "P", "M", "KC", "H", "ST", "SH", "MR" };

        /// <summary>O que vem no pacote, como "7 N, 1 R e a ultima SR (82%) ou UR (18%)".</summary>
        public static string Regra(Booster booster)
        {
            var fixas = Vagas(Raridade.R).Take(CartasPorBooster - 1).GroupBy(booster.Fonte).Select(g => g.Count() + " " + g.Key).ToList();
            var ultima = Ultimas.GroupBy(u => booster.Fonte(u.faixa)).Select(g => (faixa: g.Key, chance: g.Sum(u => u.chance))).ToList();
            if (fixas.Count == 1 && ultima.Count == 1 && fixas[0].EndsWith(" " + ultima[0].faixa))
                return InterString.Get("9 cards: [a].").Replace("[a]", CartasPorBooster + " " + ultima[0].faixa);
            var fim = ultima.Count == 1 ? ultima[0].faixa.ToString() : string.Join(", ", ultima.Take(ultima.Count - 1).Select(u => $"{u.faixa} ({u.chance}%)"))
                + InterString.Get(" ou ") + $"{ultima.Last().faixa} ({ultima.Last().chance}%)";
            return InterString.Get("9 cards: [a] e a última [b].").Replace("[a]", string.Join(", ", fixas)).Replace("[b]", fim);
        }

        public static bool Comprar(Booster booster, int quantidade, out List<Carta> cartas)
        {
            cartas = null;
            if (!Conta.Gastar(quantidade == 10 ? PrecoDez : PrecoUm * quantidade, $"{InterString.Get("Abrir [?]", quantidade.ToString())}: {booster.nome}"))
                return false;
            cartas = Abrir(booster, quantidade);
            return true;
        }

        /// <summary>O booster que abre sozinho nos presentes: o mais novo com N, R, SR e UR. Ha produtos so de Ultra e outros sem raridade divulgada.</summary>
        public static Booster DoPresente => Todos.FirstOrDefault(b => TemUltra(b) && Enumerable.Range(0, 4).All(r => b.Quantas((Raridade)r) > 0)) ?? Todos[0];

        public static bool UsarBilhetes(Booster booster, int quantidade, out List<Carta> cartas)
        {
            cartas = null;
            if (quantidade < 1 || Conta.Atual.bilhetes < quantidade)
                return false;
            Conta.Atual.bilhetes -= quantidade;
            cartas = Abrir(booster, quantidade);
            return true;
        }

        static bool ComUltra(string impressas) => Decks.RaridadeReal.Separar(impressas) is { Count: > 0 } ids && Decks.RaridadeReal.UltraOuMelhor(ids[0]);
        public static bool TemUltra(Booster booster) => booster.cartas.Any(c => ComUltra(c.impressas));
        /// <summary>Boosters seguidos deste pacote sem Ultra ou melhor.</summary>
        public static int SemUltra(Booster booster) => Conta.Atual.semUltra.TryGetValue(booster.id, out var n) ? n : 0;

        // O resultado e gravado antes de a tela mostrar: fechar o jogo no meio nao perde nem repete o sorteio.
        static List<Carta> Abrir(Booster booster, int quantidade)
        {
            var saida = new List<Carta>();
            var semUltra = SemUltra(booster);
            var garante = TemUltra(booster);
            for (var n = 0; n < quantidade; n++)
            {
                var pacote = new HashSet<int>();
                var saiuUltra = false;
                foreach (var vaga in Vagas(SortearRaridade()))
                {
                    var faixa = booster.Fonte(vaga);
                    var devida = garante && !saiuUltra && pacote.Count == CartasPorBooster - 1 && semUltra >= Garantia - 1;
                    var opcoes = booster.cartas.Where(c => (devida ? ComUltra(c.impressas) : c.raridade == faixa) && !pacote.Contains(c.id)).ToList();
                    var escolhida = opcoes[RandomNumberGenerator.GetInt32(opcoes.Count)];
                    pacote.Add(escolhida.id);
                    Conta.Atual.cartas.TryGetValue(escolhida.id, out var tinha);
                    var impressa = Decks.RaridadeReal.Sortear(escolhida.impressas, RandomNumberGenerator.GetInt32(1 << 24) / (double)(1 << 24));
                    saiuUltra |= Decks.RaridadeReal.UltraOuMelhor(impressa);
                    string virou = null;
                    if (tinha >= MaximoDeCopias)
                    {
                        Colecao.Esquecer();
                        virou = Oficina.TrocarMenor(escolhida.id, impressa);
                        Oficina.Receber(virou, EssenciasPorRepetida);
                    }
                    else
                    {
                        Conta.Atual.cartas[escolhida.id] = tinha + 1;
                        Oficina.Somar(escolhida.id, impressa, 1);
                    }
                    Colecao.Chegou(escolhida.id);
                    if (tinha == 0)
                        Conta.Atual.novas.Add(escolhida.id);
                    saida.Add(new Carta { id = escolhida.id, raridade = escolhida.raridade, impressa = impressa, nova = tinha == 0, virouEssencia = virou });
                }
                semUltra = saiuUltra ? 0 : semUltra + 1;
            }
            if (garante)
                Conta.Atual.semUltra[booster.id] = semUltra;
            Missoes.Registrar(Evento.Booster, quantidade, true);
            return saida;
        }

        /// <summary>Em quantos por cento dos boosters a carta aparece. Conta certa: cartas da mesma faixa nunca se repetem no pacote.</summary>
        public static float Chance(Booster booster, int id)
        {
            var total = 0f;
            foreach (var c in booster.cartas.Where(c => c.id == id))
                total += Ultimas.Sum(u => u.chance * Vagas(u.faixa).Count(v => booster.Fonte(v) == c.raridade)) / (float)booster.Quantas(c.raridade);
            return Mathf.Min(100f, total);
        }

        static Raridade SortearRaridade()
        {
            var valor = RandomNumberGenerator.GetInt32(100);
            return valor < ChanceUR ? Raridade.UR : Raridade.SR;
        }
    }
}
