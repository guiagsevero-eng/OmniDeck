using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

namespace OmniDeck.Decks
{
    public enum TipoJogada { Invocacao, Especial, Efeito }

    public sealed class Jogada
    {
        public int turno, carta;
        public TipoJogada tipo;
    }

    /// <summary>O lado do jogador no fim de um turno dele.</summary>
    public sealed class CampoFinal
    {
        public int turno, ataque;
        public List<int> cartas = new List<int>();
    }

    /// <summary>O que fica gravado de cada duelo. So o lado do jogador, e so o que aconteceu no turno dele.</summary>
    public sealed class DueloJogado
    {
        public string deck = string.Empty;
        /// <summary>Id do oponente contra a IA. Nulo online e nos duelos gravados antes de ele existir.</summary>
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public string oponente;
        public DateTime quando;
        public bool venceu, empatou, comecou;
        public int turnos;
        public List<int> mao = new List<int>();
        public List<Jogada> jogadas = new List<Jogada>();
        public List<CampoFinal> campos = new List<CampoFinal>();

        [JsonIgnore] public int PrimeiroTurno => comecou ? 1 : 2;
    }

    /// <summary>Um duelo por linha. Gravar so acrescenta: uma queda no meio perde no maximo o ultimo duelo.</summary>
    public static class DiarioDuelos
    {
        /// <summary>Os duelos mais antigos que isto ficam no arquivo, mas saem da conta: o deck ja mudou.</summary>
        public const int Maximo = 300;

        public static void Acrescentar(string arquivo, DueloJogado duelo) =>
            File.AppendAllText(arquivo, "\n" + JsonConvert.SerializeObject(duelo, Formatting.None) + "\n");

        /// <summary>Os duelos mais novos daquele deck.</summary>
        public static List<DueloJogado> Ler(string arquivo, string deck)
        {
            var duelos = Ler(arquivo).Where(d => d.deck == deck).ToList();
            return duelos.Skip(duelos.Count - Maximo).ToList();
        }

        /// <summary>Todos os duelos gravados.</summary>
        public static List<DueloJogado> Ler(string arquivo)
        {
            var duelos = new List<DueloJogado>();
            if (!File.Exists(arquivo))
                return duelos;
            foreach (var linha in File.ReadLines(arquivo))
            {
                if (linha.Length == 0)
                    continue;
                try
                {
                    var duelo = JsonConvert.DeserializeObject<DueloJogado>(linha);
                    if (duelo != null)
                        duelos.Add(duelo);
                }
                catch (JsonException) { } // linha cortada por uma queda
            }
            return duelos;
        }

        /// <summary>O deck mudou de nome: os duelos dele vao junto. Linhas que nao dao para ler ficam como estao.</summary>
        public static void Renomear(string arquivo, string de, string para)
        {
            if (de == para || !File.Exists(arquivo))
                return;
            var linhas = File.ReadAllLines(arquivo);
            var mudou = false;
            for (var i = 0; i < linhas.Length; i++)
                try
                {
                    var duelo = linhas[i].Length == 0 ? null : JsonConvert.DeserializeObject<DueloJogado>(linhas[i]);
                    if (duelo == null || duelo.deck != de)
                        continue;
                    duelo.deck = para;
                    linhas[i] = JsonConvert.SerializeObject(duelo, Formatting.None);
                    mudou = true;
                }
                catch (JsonException) { }
            if (!mudou)
                return;
            var novo = arquivo + ".parcial";
            File.WriteAllLines(novo, linhas);
            File.Replace(novo, arquivo, null);
        }
    }

    /// <summary>Numeros de um deck a partir dos duelos jogados com ele. Nada aqui e estimado: sem duelo, sem numero.</summary>
    public sealed class RelatorioDeck
    {
        /// <summary>Com menos duelos que isto a tela avisa que os numeros ainda mudam muito.</summary>
        public const int Poucos = 10;
        const int MaiorCombo = 5;

        public sealed class Contagem
        {
            public int Vezes, Vitorias;
            public int Porcento => Vezes == 0 ? 0 : (int)Math.Round(100.0 * Vitorias / Vezes, MidpointRounding.AwayFromZero);
            internal void Somar(DueloJogado duelo) { Vezes++; if (duelo.venceu) Vitorias++; }
        }

        public sealed class Abertura
        {
            public int Carta;
            /// <summary>Maos iniciais com a carta, e quantas delas terminaram em vitoria.</summary>
            public readonly Contagem Maos = new Contagem();
            /// <summary>Em quantas dessas maos ela foi a primeira jogada do primeiro turno.</summary>
            public int Abriu;
        }

        public sealed class Combo
        {
            public int[] Cartas;
            public readonly Contagem Duelos = new Contagem();
        }

        public readonly Contagem Total = new Contagem(), Comecando = new Contagem(), Segundo = new Contagem();
        public double Turnos { get; private set; }
        public List<Abertura> Iniciadoras { get; private set; }
        public List<Combo> Combos { get; private set; }
        /// <summary>O duelo vencido que teve o campo mais forte no primeiro turno. Nulo sem vitoria.</summary>
        public DueloJogado MelhorMao { get; private set; }
        public DueloJogado DueloDoCampo { get; private set; }
        public CampoFinal MelhorCampo { get; private set; }

        public static int AtaqueNoPrimeiroTurno(DueloJogado duelo) => duelo.campos.Where(c => c.turno == duelo.PrimeiroTurno).Select(c => c.ataque).DefaultIfEmpty(0).Max();

        /// <param name="noDeck">Raizes das cartas que estao no deck agora: iniciadoras e combos so falam delas.</param>
        public static RelatorioDeck Calcular(IReadOnlyList<DueloJogado> duelos, Func<int, int> raiz, ICollection<int> noDeck, int quantos = 5, int quantosCombos = 3)
        {
            var r = new RelatorioDeck();
            var aberturas = new Dictionary<int, Abertura>();
            var combos = new Dictionary<string, Combo>();
            foreach (var duelo in duelos)
            {
                r.Total.Somar(duelo);
                (duelo.comecou ? r.Comecando : r.Segundo).Somar(duelo);

                var primeira = duelo.jogadas.FirstOrDefault(j => j.turno == duelo.PrimeiroTurno);
                foreach (var carta in duelo.mao.Select(raiz).Distinct().Where(noDeck.Contains))
                {
                    if (!aberturas.TryGetValue(carta, out var abertura))
                        aberturas[carta] = abertura = new Abertura { Carta = carta };
                    abertura.Maos.Somar(duelo);
                    if (primeira != null && raiz(primeira.carta) == carta)
                        abertura.Abriu++;
                }

                foreach (var (chave, cartas) in Sequencias(duelo, raiz, noDeck))
                {
                    if (!combos.TryGetValue(chave, out var combo))
                        combos[chave] = combo = new Combo { Cartas = cartas };
                    combo.Duelos.Somar(duelo);
                }

                if (duelo.venceu && duelo.mao.Count > 0 && (r.MelhorMao == null || AtaqueNoPrimeiroTurno(duelo) > AtaqueNoPrimeiroTurno(r.MelhorMao)
                    || AtaqueNoPrimeiroTurno(duelo) == AtaqueNoPrimeiroTurno(r.MelhorMao) && duelo.turnos < r.MelhorMao.turnos))
                    r.MelhorMao = duelo;
                foreach (var campo in duelo.campos)
                    if (campo.ataque > 0 && (r.MelhorCampo == null || campo.ataque > r.MelhorCampo.ataque || campo.ataque == r.MelhorCampo.ataque && campo.cartas.Count > r.MelhorCampo.cartas.Count))
                        (r.MelhorCampo, r.DueloDoCampo) = (campo, duelo);
            }
            r.Turnos = duelos.Count == 0 ? 0 : duelos.Average(d => d.turnos);

            // +2 no divisor: abrir em 1 de 1 mao nao passa na frente de abrir em 8 de 10.
            r.Iniciadoras = aberturas.Values.Where(a => a.Abriu > 0).OrderByDescending(a => a.Abriu / (a.Maos.Vezes + 2.0)).ThenByDescending(a => a.Maos.Vitorias).ThenBy(a => a.Carta).Take(quantos).ToList();

            // Um combo aparece uma vez so: quem esta dentro de um ja escolhido, ou o contem, fica de fora.
            r.Combos = new List<Combo>();
            foreach (var combo in combos.Values.Where(c => c.Duelos.Vezes >= 2).OrderByDescending(c => c.Duelos.Vezes * (c.Cartas.Length - 1)).ThenByDescending(c => c.Duelos.Vitorias)
                .ThenByDescending(c => c.Cartas.Length).ThenBy(c => Chave(c.Cartas), StringComparer.Ordinal))
            {
                if (r.Combos.Count == quantosCombos)
                    break;
                var chave = Chave(combo.Cartas);
                if (!r.Combos.Any(c => Chave(c.Cartas).Contains(chave) || chave.Contains(Chave(c.Cartas))))
                    r.Combos.Add(combo);
            }
            return r;
        }

        static string Chave(IEnumerable<int> cartas) => "," + string.Join(",", cartas) + ",";

        // Cartas diferentes usadas em seguida no mesmo turno, de 2 a 5. Cada sequencia conta uma vez por duelo.
        static IEnumerable<(string, int[])> Sequencias(DueloJogado duelo, Func<int, int> raiz, ICollection<int> noDeck)
        {
            var vistas = new HashSet<string>();
            foreach (var turno in duelo.jogadas.GroupBy(j => j.turno))
            {
                var cartas = new List<int>();
                foreach (var carta in turno.Select(j => raiz(j.carta)).Where(noDeck.Contains))
                    if (cartas.Count == 0 || cartas[cartas.Count - 1] != carta) // invocar e ativar o efeito dela e uma jogada so
                        cartas.Add(carta);
                for (var i = 0; i < cartas.Count; i++)
                    for (var n = 2; n <= MaiorCombo && i + n <= cartas.Count; n++)
                    {
                        var parte = cartas.GetRange(i, n);
                        if (parte.Distinct().Count() < n)
                            break;
                        var chave = Chave(parte);
                        if (vistas.Add(chave))
                            yield return (chave, parte.ToArray());
                    }
            }
        }
    }
}
