using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json;

namespace OmniDeck.Confronto
{
    /// <summary>Um oponente da tela "Contra a IA": o robo do bot.conf com o retrato e o texto do oponentes.json.</summary>
    public sealed class Oponente
    {
        public string id, deckBot, nome, estilo, texto, cor, retrato;
        /// <summary>Quando o oponente e um personagem: a serie dele e o nome do deck com que joga.</summary>
        public string serie, deck;
        public string[] categorias = Array.Empty<string>();
        public int dificuldade;
        /// <summary>Linha de comando do robo, como esta no bot.conf.</summary>
        [JsonIgnore] public string comando;
    }

    /// <summary>Le os oponentes, junta com o bot.conf instalado e responde filtro e busca.</summary>
    public sealed class ListaDeOponentes
    {
        public sealed class Categoria { public string id, nome, flag; }
        sealed class Arquivo { public List<Categoria> categorias; public List<Oponente> oponentes; }

        public const string Favoritos = "F";
        /// <summary>Silhueta neutra para quem esta sem retrato.</summary>
        public const string Reserva = "reserva.png";
        const string Rush = "R";

        public readonly List<Categoria> Categorias;
        public readonly List<Oponente> Todos = new List<Oponente>();
        /// <summary>Robos sem entrada no oponentes.json. Quem chama registra no log.</summary>
        public readonly List<string> SemEntrada = new List<string>();
        /// <summary>Robos do bot.conf sem robo para o deck, ou com carta que o banco nao tem: ficam fora da tela.</summary>
        public readonly List<string> SemRobo = new List<string>();

        /// <param name="temRobo">Diz se o robo sabe jogar com o deck. Sem isso ele entraria com um deck sorteado.</param>
        public ListaDeOponentes(string json, IEnumerable<string> botConf, Func<string, bool> temRobo)
        {
            var arquivo = JsonConvert.DeserializeObject<Arquivo>(json);
            var porDeck = arquivo.oponentes.ToDictionary(o => o.deckBot);
            foreach (var (nome, comando, descricao, marcas) in Robos(botConf))
            {
                if (marcas.Contains("SELECT_DECKFILE")) // joga com qualquer deck: aqui cada oponente usa o proprio
                    continue;
                var deck = Regex.Match(comando, "Deck='([^']*)'");
                if (!deck.Success) // linhas de sorteio: viraram o cartao Surpresa
                    continue;
                // A marca do bot.conf pode ter um numero depois: AI_RD1, AI_RD2.
                var categorias = arquivo.categorias.Where(c => marcas.Any(m => m == c.flag || c.id == Rush && m.StartsWith(c.flag))).ToList();
                if (!temRobo(deck.Groups[1].Value))
                {
                    SemRobo.Add(nome);
                    continue;
                }
                if (!porDeck.TryGetValue(deck.Groups[1].Value, out var oponente))
                {
                    SemEntrada.Add(nome);
                    oponente = new Oponente
                    {
                        id = deck.Groups[1].Value.ToLowerInvariant(), deckBot = deck.Groups[1].Value, nome = nome, texto = descricao, estilo = string.Empty, cor = "#2f6fc0",
                        categorias = categorias.Select(c => c.id).ToArray(), dificuldade = categorias.Select(c => int.TryParse(c.id, out var n) ? n : 0).DefaultIfEmpty(0).Max(),
                        retrato = Reserva // a imagem de um personagem nunca aparece com outro nome
                    };
                }
                // No duelo o robo entra com o nome do personagem.
                oponente.comando = oponente.serie == null ? comando : Regex.Replace(comando, "Name='[^']*'", "Name='" + oponente.nome + "'");
                if (!Todos.Contains(oponente))
                    Todos.Add(oponente);
            }
            // A ordem e a do arquivo; robos novos ficam no fim.
            var ordem = arquivo.oponentes.Select((o, i) => (o, i)).ToDictionary(x => x.o, x => x.i);
            Todos = Todos.OrderBy(o => ordem.TryGetValue(o, out var i) ? i : int.MaxValue).ToList();
            Categorias = arquivo.categorias.Where(c => Todos.Any(o => o.categorias.Contains(c.id))).ToList();
        }

        static IEnumerable<(string nome, string comando, string descricao, string[] marcas)> Robos(IEnumerable<string> linhas)
        {
            var l = linhas.Select(x => x.Trim()).ToList();
            for (var i = 0; i + 3 < l.Count; i++)
                if (l[i].StartsWith("!"))
                    yield return (l[i].TrimStart('!'), l[i + 1], l[i + 2], l[i + 3].Split(' '));
        }

        public Oponente De(string id) => Todos.FirstOrDefault(o => o.id == id);

        /// <param name="categoria">Vazio para todas, ou o id de uma categoria, ou Favoritos.</param>
        public List<Oponente> Filtrar(string categoria, string busca, ICollection<string> favoritos)
        {
            var procura = Normal(busca ?? string.Empty);
            return Todos.Where(o => string.IsNullOrEmpty(categoria) || (categoria == Favoritos ? favoritos.Contains(o.id) : o.categorias.Contains(categoria)))
                .Where(o => procura.Length == 0 || Normal(string.Join(" ", o.nome, o.estilo, o.deckBot, o.deck, o.serie)).Contains(procura)).ToList();
        }

        public static string Normal(string texto) =>
            new string(texto.Trim().Normalize(NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray()).ToLowerInvariant();
    }
}
