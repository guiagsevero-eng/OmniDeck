using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using MDPro3;
using MDPro3.YGOSharp;
using MDPro3.YGOSharp.OCGWrapper.Enums;
using Mono.Data.Sqlite;
using UnityEngine;

namespace OmniDeck.Economia
{
    public enum Raridade { N, R, SR, UR }

    public class Booster
    {
        public string codigo, nome;
        public DateTime data;
        public readonly List<(int id, Raridade raridade)> cartas = new List<(int, Raridade)>();

        public int Obtidas => cartas.Count(c => Conta.Atual.cartas.ContainsKey(c.id));
        public string Ficha => data.Year > 1 ? $"{codigo} · {data.Year}" : codigo;
        public int Capa => cartas.OrderByDescending(c => c.raridade).First().id;
    }

    /// <summary>
    /// Colecoes principais reais, lidas do banco de produtos do jogo (Data/pack/pack.db). Chances e precos sao do OmniDeck.
    /// O que nao saiu em nenhuma delas vem nas coletaneas, montadas pelo OmniDeck: todo card do jogo pode ser conseguido.
    /// </summary>
    public static class Boosters
    {
        public const int PrecoUm = 100, PrecoDez = 900, CartasPorBooster = 5;
        public const int MaximoDeCopias = 3, MoedasPorRepetida = 10;
        public const int ChanceR = 50, ChanceSR = 32, ChanceUR = 18; // ultima carta de cada booster

        const string Banco = "Data/pack/pack.db";
        static List<Booster> todos;

        public static List<Booster> Todos => todos ??= Carregar();

        public struct Carta
        {
            public int id;
            public Raridade raridade;
            public bool nova;
            public bool virouMoeda;
        }

        static List<Booster> Carregar()
        {
            var mapa = new Dictionary<string, Booster>();
            var conhecidas = new Dictionary<int, (DateTime data, Raridade raridade)>();
            using (var conexao = new SqliteConnection("Data Source=" + Banco))
            {
                conexao.Open();
                using IDbCommand comando = new SqliteCommand("SELECT id, pack_id, pack, rarity, date FROM pack;", conexao);
                using var leitor = comando.ExecuteReader();
                while (leitor.Read())
                {
                    var raiz = Colecao.Raiz((int)leitor.GetInt64(0));
                    if (!DateTime.TryParse(leitor.GetString(4), CultureInfo.InvariantCulture, DateTimeStyles.None, out var saiu))
                        saiu = DateTime.MaxValue;
                    var melhor = Ler(leitor.GetString(3));
                    conhecidas[raiz] = conhecidas.TryGetValue(raiz, out var antes)
                        ? (antes.data < saiu ? antes.data : saiu, antes.raridade > melhor ? antes.raridade : melhor) : (saiu, melhor);
                    // As colecoes principais trazem o nome internacional entre colchetes; promocoes e decks nao.
                    var nome = Regex.Match(leitor.GetString(2), @"\[\s*([^\]]*[A-Za-z][^\]]*?)\s*\]");
                    if (!nome.Success)
                        continue;
                    var id = (int)leitor.GetInt64(0);
                    if (CardsManager.GetCardRaw(id) == null)
                        continue;
                    if (!mapa.TryGetValue(nome.Groups[1].Value, out var booster))
                    {
                        DateTime.TryParse(leitor.GetString(4), CultureInfo.InvariantCulture, DateTimeStyles.None, out var data);
                        mapa[nome.Groups[1].Value] = booster = new Booster
                        {
                            nome = nome.Groups[1].Value,
                            codigo = leitor.GetString(1).Split('-')[0],
                            data = data
                        };
                    }
                    if (booster.cartas.All(c => c.id != id))
                        booster.cartas.Add((id, Ler(leitor.GetString(3))));
                }
            }
            // Todo booster precisa ter as quatro raridades para o sorteio funcionar.
            var lista = mapa.Values.Where(b => b.cartas.Count >= 40 && Enum.GetValues(typeof(Raridade)).Cast<Raridade>().All(r => b.cartas.Any(c => c.raridade == r)))
                .OrderByDescending(b => b.data).ToList();
            var principais = lista.Count;
            lista.AddRange(Coletaneas(lista, conhecidas));
            Debug.Log($"[Economia] {principais} boosters e {lista.Count - principais} coletaneas, {lista.Sum(b => b.cartas.Count)} cartas");
            return lista;
        }

        const int CartasPorColetanea = 80;

        // Em ordem de lancamento. Raridade: a ordem vem da melhor raridade real; a proporcao e a mesma em todas.
        static IEnumerable<Booster> Coletaneas(List<Booster> principais, Dictionary<int, (DateTime data, Raridade raridade)> conhecidas)
        {
            var cobertas = new HashSet<int>(principais.SelectMany(b => b.cartas).Select(c => Colecao.Raiz(c.id)));
            var fora = CardsManager._cards.Values.Where(c => !c.HasType(CardType.Token) && Colecao.Raiz(c.Id) == c.Id && !cobertas.Contains(c.Id))
                .Select(c => (id: c.Id, dados: conhecidas.TryGetValue(c.Id, out var d) ? d : (data: DateTime.MaxValue, raridade: Raridade.N)))
                .OrderBy(c => c.dados.data).ThenBy(c => c.id).ToList();
            var partes = Mathf.Max(1, Mathf.RoundToInt(fora.Count / (float)CartasPorColetanea));
            for (var p = 0; p < partes; p++)
            {
                int inicio = fora.Count * p / partes, fim = fora.Count * (p + 1) / partes;
                var trecho = fora.GetRange(inicio, fim - inicio).OrderByDescending(c => c.dados.raridade).ThenBy(c => c.id).ToList();
                if (trecho.Count < 10)
                    yield break;
                var ultima = trecho.Where(c => c.dados.data != DateTime.MaxValue).Select(c => c.dados.data).DefaultIfEmpty(DateTime.MinValue).Max();
                var booster = new Booster { nome = InterString.Get("Coletânea [?]", (p + 1).ToString()), codigo = "C" + (p + 1).ToString("000"), data = ultima };
                for (var i = 0; i < trecho.Count; i++)
                {
                    var posicao = i / (float)trecho.Count;
                    booster.cartas.Add((trecho[i].id, posicao < 0.1f ? Raridade.UR : posicao < 0.3f ? Raridade.SR : posicao < 0.55f ? Raridade.R : Raridade.N));
                }
                yield return booster;
            }
        }

        static Raridade Ler(string texto)
        {
            if (texto.Contains("UR")) return Raridade.UR;
            if (texto.Contains("SR")) return Raridade.SR;
            if (texto.Split(',').Any(p => p.Trim() == "R")) return Raridade.R;
            return texto.Split(',').Any(p => p.Trim() == "N") ? Raridade.N : texto.Contains("SE") ? Raridade.UR : Raridade.N;
        }

        public static bool Comprar(Booster booster, int quantidade, out List<Carta> cartas)
        {
            cartas = null;
            if (!Conta.Gastar(quantidade == 10 ? PrecoDez : PrecoUm * quantidade))
                return false;
            cartas = Abrir(booster, quantidade);
            return true;
        }

        public static bool UsarBilhete(Booster booster, out List<Carta> cartas)
        {
            cartas = null;
            if (Conta.Atual.bilhetes < 1)
                return false;
            Conta.Atual.bilhetes--;
            cartas = Abrir(booster, 1);
            return true;
        }

        // O resultado e gravado antes de a tela mostrar: fechar o jogo no meio nao perde nem repete o sorteio.
        static List<Carta> Abrir(Booster booster, int quantidade)
        {
            var saida = new List<Carta>();
            for (var n = 0; n < quantidade; n++)
            {
                var pacote = new HashSet<int>();
                for (var i = 0; i < CartasPorBooster; i++)
                {
                    var raridade = i < 3 ? Raridade.N : i == 3 ? Raridade.R : SortearRaridade();
                    var opcoes = booster.cartas.Where(c => c.raridade == raridade && !pacote.Contains(c.id)).ToList();
                    if (opcoes.Count == 0)
                        opcoes = booster.cartas.Where(c => !pacote.Contains(c.id)).ToList();
                    var escolhida = opcoes[UnityEngine.Random.Range(0, opcoes.Count)];
                    pacote.Add(escolhida.id);
                    Conta.Atual.cartas.TryGetValue(escolhida.id, out var tinha);
                    if (tinha >= MaximoDeCopias)
                        Conta.Atual.moedas += MoedasPorRepetida;
                    else
                        Conta.Atual.cartas[escolhida.id] = tinha + 1;
                    saida.Add(new Carta { id = escolhida.id, raridade = escolhida.raridade, nova = tinha == 0, virouMoeda = tinha >= MaximoDeCopias });
                }
            }
            Missoes.Registrar(Evento.Booster, quantidade, true);
            return saida;
        }

        /// <summary>Em quantos por cento dos boosters a carta aparece. Conta certa: as 3 N sao diferentes, e a ultima R nunca repete a primeira.</summary>
        public static float Chance(Booster booster, int raiz)
        {
            var total = 0f;
            foreach (var c in booster.cartas.Where(c => Colecao.Raiz(c.id) == raiz))
                total += (c.raridade == Raridade.N ? 300f : c.raridade == Raridade.R ? 100f + ChanceR : c.raridade == Raridade.SR ? ChanceSR : ChanceUR)
                    / booster.cartas.Count(x => x.raridade == c.raridade);
            return Mathf.Min(100f, total);
        }

        static Raridade SortearRaridade()
        {
            var valor = UnityEngine.Random.Range(0, 100);
            return valor < ChanceUR ? Raridade.UR : valor < ChanceUR + ChanceSR ? Raridade.SR : Raridade.R;
        }
    }
}
