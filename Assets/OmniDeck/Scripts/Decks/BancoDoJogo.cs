using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using MDPro3;
using MDPro3.Utility;
using MDPro3.YGOSharp;
using MDPro3.YGOSharp.OCGWrapper.Enums;
using Mono.Data.Sqlite;
using Newtonsoft.Json;
using OmniDeck.Economia;
using Debug = UnityEngine.Debug;

namespace OmniDeck.Decks
{
    /// <summary>Todas as cartas do jogo no formato do editor, com o indice de busca. Montado uma vez, fora da thread principal, e refeito quando o idioma muda.</summary>
    public sealed class BancoDoJogo : IBancoCartas
    {
        const string Produtos = "Data/pack/pack.db";

        static Task<BancoDoJogo> montando;
        static (string idioma, Card primeira, int quantas) versao;

        readonly Dictionary<int, Carta> porId;
        public IReadOnlyList<Carta> Todas { get; }
        public ColecaoConsulta Consulta { get; }
        /// <summary>Raizes que nunca sairam em um produto do banco. Ficam como comum.</summary>
        public IReadOnlyList<Carta> SemRaridade { get; }

        /// <summary>Tambem acha pelo codigo antigo ou provisorio. Confira o Id da carta devolvida.</summary>
        public Carta De(int id) => porId.TryGetValue(id, out var carta) || porId.TryGetValue(Codigos.Atual(id), out carta) ? carta : null;

        BancoDoJogo(List<Carta> cartas, List<Carta> semRaridade)
        {
            Todas = cartas;
            SemRaridade = semRaridade;
            porId = cartas.ToDictionary(c => c.Id);
            Consulta = new ColecaoConsulta(cartas) { Codigo = Codigos.Atual };
        }

        /// <summary>Chamar da thread principal. Repetir devolve o mesmo banco enquanto o idioma e as cartas forem os mesmos.</summary>
        public static Task<BancoDoJogo> Obter()
        {
            var cartas = CardsManager._cards.Values.ToList();
            var agora = (Language.GetConfig(), cartas.FirstOrDefault(), cartas.Count);
            if (montando != null && !montando.IsFaulted && versao == agora)
                return montando;
            versao = agora;
            // As palavras do jogo sao lidas aqui: a traducao nao pode ser usada de outra thread.
            var racas = cartas.Select(c => c.Race).Distinct().ToDictionary(r => r, r => StringHelper.Race(r));
            var tipos = cartas.Select(c => c.Type).Distinct().ToDictionary(t => t, Descricao);
            var estendidas = OmniDeck.Cartas.CartasEstendidas.Codigos();
            return montando = Task.Run(() => Montar(cartas, racas, tipos, estendidas));
        }

        /// <summary>As 3 cartas da previa do deck. Chamar da thread principal.</summary>
        public static Task<int[]> Capa(Deck deck) => Obter().ContinueWith(banco => banco.IsFaulted ? new int[CapaDoDeck.Vagas]
            : CapaDoDeck.Escolher(deck.Main, deck.Extra, deck.Pickup, banco.Result.De), TaskScheduler.Default);

        static string Descricao(int tipo)
        {
            var segundo = StringHelper.SecondType(tipo).Trim('/', ' ');
            if (segundo.Length == 0)
                segundo = InterString.Get("Normal");
            return (tipo & (int)CardType.Monster) != 0 ? segundo.Replace("/", " / ") : StringHelper.MainType(tipo) + " · " + segundo.Replace("/", " · ");
        }

        static BancoDoJogo Montar(List<Card> cartas, Dictionary<int, string> racas, Dictionary<int, string> tipos, HashSet<int> estendidas)
        {
            var relogio = Stopwatch.StartNew();
            var existentes = cartas.ToDictionary(c => c.Id);
            int Raiz(Card c) => c.Alias != 0 && Math.Abs(c.Alias - c.Id) < 20 && existentes.ContainsKey(c.Alias) ? c.Alias : c.Id;
            var produtos = LerProdutos(id => existentes.TryGetValue(id, out var c) ? Raiz(c) : id);
            var saida = new List<Carta>(cartas.Count);
            var semRaridade = new List<Carta>();
            foreach (var c in cartas)
            {
                if (c.Id == 0 || (c.Type & (int)CardType.Token) != 0)
                    continue;
                var monstro = (c.Type & (int)CardType.Monster) != 0;
                var raiz = Raiz(c);
                var saiu = produtos.TryGetValue(raiz, out var impressa);
                var temRaridade = saiu && impressa.Raridades.Count > 0;
                var ordenadas = temRaridade ? RaridadeReal.Ordenar(impressa.Raridades).ToArray() : new[] { RaridadeReal.SemRegistro };
                var link = (c.Type & (int)CardType.Link) != 0;
                var carta = new Carta
                {
                    Id = c.Id,
                    Raiz = raiz,
                    ArteExtra = Codigos.ArteNossa(c.Id),
                    Estendida = estendidas.Contains(c.Id),
                    Regra = c.Alias != 0 ? c.Alias : c.Id,
                    Nome = c.Name ?? string.Empty,
                    Texto = (c.Desc ?? string.Empty).Replace("\r", string.Empty),
                    Tipo = monstro ? racas[c.Race] : string.Empty,
                    Descricao = monstro ? racas[c.Race] + " / " + tipos[c.Type] : tipos[c.Type],
                    Categoria = monstro ? Categoria.Monstro : (c.Type & (int)CardType.Spell) != 0 ? Categoria.Magia : Categoria.Armadilha,
                    Atributo = monstro ? Atributos.TryGetValue(c.Attribute, out var a) ? a : Atributo.Nenhum : Atributo.Nenhum,
                    Subtipos = Subtipos(c.Type, monstro),
                    Nivel = monstro ? c.Level : 0,
                    Atk = monstro && c.Attack >= 0 ? c.Attack : Carta.SemValor,
                    Def = monstro && !link && c.Defense >= 0 ? c.Defense : Carta.SemValor,
                    Arquetipos = string.IsNullOrEmpty(c.strSetName) ? Array.Empty<string>() : c.strSetName.Split('|').Select(s => s.Trim()).Where(s => s.Length > 0).Distinct().ToArray(),
                    Raridade = ordenadas[ordenadas.Length - 1],
                    Raridades = ordenadas,
                    Lancamento = saiu ? impressa.Data : AindaNaoSaiu,
                    SoEm = (c.Ot & 3) == 1 ? "OCG" : (c.Ot & 3) == 2 ? "TCG" : null
                };
                saida.Add(carta);
                if (!temRaridade && carta.Id == raiz)
                    semRaridade.Add(carta);
            }
            var banco = new BancoDoJogo(saida, semRaridade);
            Debug.Log($"[Editor] {saida.Count} cartas prontas em {relogio.ElapsedMilliseconds} ms, {semRaridade.Count} sem raridade");
            return banco;
        }

        static readonly Dictionary<int, Atributo> Atributos = new Dictionary<int, Atributo>
        {
            [(int)CardAttribute.Earth] = Atributo.Terra, [(int)CardAttribute.Water] = Atributo.Agua, [(int)CardAttribute.Fire] = Atributo.Fogo, [(int)CardAttribute.Wind] = Atributo.Vento,
            [(int)CardAttribute.Light] = Atributo.Luz, [(int)CardAttribute.Dark] = Atributo.Trevas, [(int)CardAttribute.Divine] = Atributo.Divino
        };

        static readonly (CardType tipo, Subtipo subtipo)[] Partes =
        {
            (CardType.Normal, Subtipo.Normal), (CardType.Effect, Subtipo.Efeito), (CardType.Tuner, Subtipo.Regulador), (CardType.Ritual, Subtipo.Ritual), (CardType.Fusion, Subtipo.Fusao),
            (CardType.Synchro, Subtipo.Sincro), (CardType.Xyz, Subtipo.Xyz), (CardType.Link, Subtipo.Link), (CardType.Pendulum, Subtipo.Pendulo), (CardType.Continuous, Subtipo.Continua),
            (CardType.QuickPlay, Subtipo.Rapida), (CardType.Field, Subtipo.Campo), (CardType.Equip, Subtipo.Equipamento), (CardType.Counter, Subtipo.Marcador)
        };

        static Subtipo Subtipos(int tipo, bool monstro)
        {
            var saida = Partes.Where(p => (tipo & (int)p.tipo) != 0).Aggregate(Subtipo.Nenhum, (todos, p) => todos | p.subtipo);
            return saida == Subtipo.Nenhum && !monstro ? Subtipo.Normal : saida;
        }

        // Carta sem nenhum produto e de pre-lancamento: a mais nova de todas.
        const int AindaNaoSaiu = 99999999;

        sealed class Impressa { public readonly HashSet<string> Raridades = new HashSet<string>(); public int Data; }
        sealed class Produto { public string d; public Dictionary<int, string> k; }

        /// <summary>Em que raridades cada carta ja saiu e quando saiu primeiro, somando os dois arquivos de produtos.</summary>
        static Dictionary<int, Impressa> LerProdutos(Func<int, int> raizDe)
        {
            var saida = new Dictionary<int, Impressa>();
            void Somar(int id, string raridades, string data)
            {
                var raiz = raizDe(id);
                if (!saida.TryGetValue(raiz, out var impressa))
                    saida[raiz] = impressa = new Impressa();
                impressa.Raridades.UnionWith(RaridadeReal.Separar(raridades));
                if (int.TryParse((data ?? string.Empty).Replace("-", string.Empty), out var dia) && dia > 0 && (impressa.Data == 0 || dia < impressa.Data))
                    impressa.Data = dia;
            }
            foreach (var produto in JsonConvert.DeserializeObject<List<Produto>>(File.ReadAllText(Boosters.Arquivo)))
                foreach (var carta in produto.k)
                    Somar(carta.Key, carta.Value, produto.d);
            using var conexao = new SqliteConnection("Data Source=" + Produtos);
            conexao.Open();
            using IDbCommand comando = new SqliteCommand("SELECT id, rarity, date FROM pack;", conexao);
            using var leitor = comando.ExecuteReader();
            while (leitor.Read())
                Somar((int)leitor.GetInt64(0), leitor.IsDBNull(1) ? null : leitor.GetString(1), leitor.IsDBNull(2) ? null : leitor.GetString(2));
            return saida;
        }

        /// <summary>Relatorio das cartas que entraram como comum por falta de registro.</summary>
        public void GravarSemRaridade(string caminho) => File.WriteAllText(caminho,
            "codigo;nome;tipo\r\n" + string.Join("\r\n", SemRaridade.OrderBy(c => c.Nome).Select(c => $"{c.Id};{c.Nome};{c.Descricao}")), new UTF8Encoding(true));

        // ---------------------------------------------------------------- listas de limites

        static readonly string[] Meses = { "Janeiro", "Fevereiro", "Março", "Abril", "Maio", "Junho", "Julho", "Agosto", "Setembro", "Outubro", "Novembro", "Dezembro" };

        /// <summary>A lista mais nova de cada regiao: OCG e TCG.</summary>
        public IReadOnlyList<ListaLimites> Listas() => DeckNaLista.Regioes.Select(regiao =>
        {
            var lista = DeckNaLista.MaisNova(regiao);
            var limites = new Dictionary<int, int>();
            if (lista.IsWhitelist)
                foreach (var carta in Todas)
                    limites[carta.Regra] = lista.GetQuantity(carta.Id);
            foreach (var (ids, n) in new[] { (lista.SemiLimitedIds, 2), (lista.LimitedIds, 1), (lista.BannedIds, 0) })
                foreach (var id in ids)
                    limites[id] = n;
            return new ListaLimites(regiao, regiao, limites, regiao == DeckNaLista.Todas ? InterString.Get("Tudo liberado") : Periodo(lista.Name));
        }).ToList();

        // "2026.10 TCG" vira "Outubro 2026".
        static string Periodo(string nome)
        {
            var data = nome.Split(' ')[0].Split('.');
            if (data.Length != 2 || !int.TryParse(data[1], out var mes) || mes < 1 || mes > 12)
                return nome;
            return $"{InterString.Get(Meses[mes - 1])} {data[0]}";
        }

        // ---------------------------------------------------------------- busca por nome exato

        static readonly string[] outrosIdiomas = { "pt-PT", "en-US", "es-ES" };
        Task<Dictionary<string, int>> nomes;

        /// <summary>Codigo de cada nome de carta, no idioma do jogo e tambem em portugues, ingles e espanhol. A chave vem de ArquivoDeck.Chave.</summary>
        public Task<Dictionary<string, int>> Nomes() => nomes ??= Task.Run(() =>
        {
            var saida = new Dictionary<string, int>();
            void Por(string nome, Carta carta)
            {
                var chave = ArquivoDeck.Chave(nome ?? string.Empty);
                if (chave.Length > 0 && carta != null)
                    saida.TryAdd(chave, carta.Raiz);
            }
            foreach (var carta in Todas.OrderBy(c => c.Id != c.Raiz))
                Por(carta.Nome, carta);
            foreach (var idioma in outrosIdiomas)
            {
                var arquivo = Program.localesPath + idioma + "/cards.cdb";
                if (!File.Exists(arquivo))
                    continue;
                using var conexao = new SqliteConnection("Data Source=" + arquivo);
                conexao.Open();
                using IDbCommand comando = new SqliteCommand("SELECT id, name FROM texts;", conexao);
                using var leitor = comando.ExecuteReader();
                while (leitor.Read())
                    if (!leitor.IsDBNull(1))
                        Por(leitor.GetString(1), De((int)leitor.GetInt64(0)));
            }
            return saida;
        });
    }
}
