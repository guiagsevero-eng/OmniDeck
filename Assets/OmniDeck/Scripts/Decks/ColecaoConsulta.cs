using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace OmniDeck.Decks
{
    public enum AbaColecao { Colecao, Favoritas, Recentes }
    public enum FiltroTipo { Todas, Monstro, Magia, Armadilha, Adicional }
    public enum OrdemColecao { Nome, Nivel, Atk, Def, Quantidade, Raridade }

    /// <summary>Cartas dos decks salvos: todas, ou so as que faltam para montar todos eles.</summary>
    public enum FiltroDecks { Nao, Usadas, Faltam }

    public sealed class FiltroColecao
    {
        public string Busca = string.Empty;
        public AbaColecao Aba;
        public FiltroTipo Tipo;
        public OrdemColecao Ordem;
        public bool SoTenho;
        public FiltroDecks Decks;
        /// <summary>Raiz da carta de "Relacionadas" sem arquetipo. Zero desliga.</summary>
        public int ParecidasCom;
        public readonly HashSet<Atributo> Atributos = new HashSet<Atributo>();
        public readonly HashSet<int> Niveis = new HashSet<int>(), Limites = new HashSet<int>();
        public readonly HashSet<Subtipo> Subtipos = new HashSet<Subtipo>();
        public readonly HashSet<string> Arquetipos = new HashSet<string>(), Raridades = new HashSet<string>();

        public int Ativos => Atributos.Count + Niveis.Count + Limites.Count + Subtipos.Count + Arquetipos.Count + Raridades.Count + (ParecidasCom != 0 ? 1 : 0);
        public bool Vazio => string.IsNullOrWhiteSpace(Busca) && Tipo == FiltroTipo.Todas && !SoTenho && Decks == FiltroDecks.Nao && Ativos == 0;

        /// <summary>Copia para buscar em outra thread enquanto a tela muda o original.</summary>
        public FiltroColecao Copiar()
        {
            var copia = new FiltroColecao { Busca = Busca, Aba = Aba, Tipo = Tipo, Ordem = Ordem, SoTenho = SoTenho, Decks = Decks, ParecidasCom = ParecidasCom };
            copia.Atributos.UnionWith(Atributos);
            copia.Niveis.UnionWith(Niveis);
            copia.Limites.UnionWith(Limites);
            copia.Subtipos.UnionWith(Subtipos);
            copia.Arquetipos.UnionWith(Arquetipos);
            copia.Raridades.UnionWith(Raridades);
            return copia;
        }

        public void Limpar()
        {
            Busca = string.Empty;
            Tipo = FiltroTipo.Todas;
            SoTenho = false;
            Decks = FiltroDecks.Nao;
            ParecidasCom = 0;
            Atributos.Clear();
            Niveis.Clear();
            Limites.Clear();
            Subtipos.Clear();
            Arquetipos.Clear();
            Raridades.Clear();
        }
    }

    /// <summary>Dados do jogador usados na busca. A busca roda fora da thread principal: passe copias que ninguem altera.</summary>
    public sealed class DadosConsulta
    {
        public IReadOnlyDictionary<int, int> Copias = new Dictionary<int, int>(); // por raiz
        public ICollection<int> Favoritas = Array.Empty<int>();                   // por raiz
        public IReadOnlyList<int> Recentes = Array.Empty<int>();                  // por raiz, mais nova primeiro
        /// <summary>Por raiz, quantas copias os decks salvos pedem.</summary>
        public IReadOnlyDictionary<int, int> NosDecks = new Dictionary<int, int>();
        public Func<string, int> OrdemRaridade = _ => 0;
        public Func<int, int> Limite = _ => 3;

        public int Tem(int raiz) => Copias.TryGetValue(raiz, out var n) ? n : 0;
    }

    /// <summary>Busca, filtros, ordem e sugestoes. O indice e imutavel e pode ser usado de qualquer thread.</summary>
    public sealed class ColecaoConsulta
    {
        sealed class Item { public Carta Carta; public string Nome, Resto; public int Ordem; }

        static readonly Regex Operador = new Regex(@"\b(nv|nivel|atk|def)\s*(>=|<=|:|=|>|<)\s*(\d{1,6})", RegexOptions.CultureInvariant);

        /// <summary>Troca um codigo antigo pelo atual, quando a busca e so um codigo.</summary>
        public Func<int, int> Codigo;

        readonly Item[] itens; // em ordem de nome
        readonly Dictionary<int, Item> porRaiz = new Dictionary<int, Item>();

        public ColecaoConsulta(IEnumerable<Carta> cartas)
        {
            itens = cartas.Select(c => new Item { Carta = c, Nome = SemAcento(c.Nome), Resto = SemAcento(c.Texto + "\n" + string.Join("\n", c.Arquetipos) + "\n" + c.Tipo) }).ToArray();
            Array.Sort(itens, (a, b) => string.CompareOrdinal(a.Nome, b.Nome) is var r && r != 0 ? r : a.Carta.Id.CompareTo(b.Carta.Id));
            for (var i = 0; i < itens.Length; i++)
            {
                itens[i].Ordem = i;
                // Quem representa a carta e a arte comum, nao uma alternativa.
                if (itens[i].Carta.Id == itens[i].Carta.Raiz || !porRaiz.ContainsKey(itens[i].Carta.Raiz))
                    porRaiz[itens[i].Carta.Raiz] = itens[i];
            }
        }

        public static string SemAcento(string texto)
        {
            var saida = new StringBuilder(texto.Length);
            foreach (var letra in texto.Normalize(NormalizationForm.FormD))
                if (CharUnicodeInfo.GetUnicodeCategory(letra) != UnicodeCategory.NonSpacingMark)
                    saida.Append(char.ToLowerInvariant(letra));
            return saida.ToString();
        }

        /// <summary>Cartas na ordem pedida. Em "Recentes" vale a ordem em que foram abertas.</summary>
        public List<Carta> Buscar(FiltroColecao filtro, DadosConsulta dados, CancellationToken cancelar = default)
        {
            var comparacoes = new List<(string campo, string sinal, int valor)>();
            var frase = Operador.Replace(SemAcento(filtro.Busca ?? string.Empty), m =>
            {
                comparacoes.Add((m.Groups[1].Value, m.Groups[2].Value, int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture)));
                return " ";
            });
            var palavras = frase.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            var inteira = string.Join(" ", palavras);
            int.TryParse(inteira.Length >= 3 ? inteira : string.Empty, out var codigo);
            if (codigo > 0 && Codigo != null)
                codigo = Codigo(codigo);
            Item parecida = null;
            if (filtro.ParecidasCom != 0)
                porRaiz.TryGetValue(filtro.ParecidasCom, out parecida);

            var origem = filtro.Aba == AbaColecao.Recentes
                ? dados.Recentes.Select(r => porRaiz.TryGetValue(r, out var i) ? i : null).Where(i => i != null)
                : filtro.Aba == AbaColecao.Favoritas ? itens.Where(i => dados.Favoritas.Contains(i.Carta.Raiz)) : itens;
            var achadas = new List<(Item item, bool noNome)>();
            var vistas = 0;
            foreach (var item in origem)
            {
                if ((++vistas & 255) == 0)
                    cancelar.ThrowIfCancellationRequested();
                // Nos decks, artes alternativas sao a mesma carta: aparece uma vez so.
                if (filtro.Decks != FiltroDecks.Nao && porRaiz[item.Carta.Raiz] != item)
                    continue;
                if (!Passa(item.Carta, filtro, dados, parecida?.Carta) || !comparacoes.All(c => Compara(item.Carta, c)))
                    continue;
                if (codigo > 0 && item.Carta.Id == codigo || palavras.All(p => item.Nome.Contains(p) || item.Resto.Contains(p)))
                    achadas.Add((item, inteira.Length > 0 && item.Nome.Contains(inteira)));
            }
            if (filtro.Aba == AbaColecao.Recentes)
                return achadas.Select(a => a.item.Carta).ToList();

            var valor = Valor(filtro.Ordem, dados);
            return achadas.Select(a => (a.item, a.noNome, valor: valor(a.item.Carta))).OrderByDescending(a => a.noNome)
                .ThenByDescending(a => a.valor).ThenBy(a => a.item.Ordem).Select(a => a.item.Carta).ToList();
        }

        static Func<Carta, int> Valor(OrdemColecao ordem, DadosConsulta dados)
        {
            switch (ordem)
            {
                case OrdemColecao.Nivel: return c => c.Nivel;
                case OrdemColecao.Atk: return c => c.Atk;
                case OrdemColecao.Def: return c => c.Def;
                case OrdemColecao.Quantidade: return c => dados.Tem(c.Raiz);
                case OrdemColecao.Raridade: return c => dados.OrdemRaridade(c.Raridade);
                default: return _ => 0;
            }
        }

        static bool Compara(Carta carta, (string campo, string sinal, int valor) c)
        {
            if (carta.Categoria != Categoria.Monstro)
                return false;
            var x = c.campo == "atk" ? carta.Atk : c.campo == "def" ? carta.Def : carta.Nivel;
            if (x < 0)
                return false;
            switch (c.sinal)
            {
                case ">": return x > c.valor;
                case "<": return x < c.valor;
                case ">=": return x >= c.valor;
                case "<=": return x <= c.valor;
                default: return x == c.valor;
            }
        }

        static bool Passa(Carta c, FiltroColecao f, DadosConsulta dados, Carta parecida)
        {
            if (f.Tipo == FiltroTipo.Adicional ? !c.DoAdicional : f.Tipo != FiltroTipo.Todas && (c.DoAdicional || (int)c.Categoria != (int)f.Tipo - 1))
                return false;
            if (f.SoTenho && dados.Tem(c.Raiz) == 0
                || f.Decks != FiltroDecks.Nao && !(dados.NosDecks.TryGetValue(c.Raiz, out var pedem) && (f.Decks == FiltroDecks.Usadas || pedem > dados.Tem(c.Raiz)))
                || f.Atributos.Count > 0 && !f.Atributos.Contains(c.Atributo)
                || f.Niveis.Count > 0 && !(c.Categoria == Categoria.Monstro && f.Niveis.Contains(c.Nivel))
                || f.Subtipos.Count > 0 && !f.Subtipos.Any(s => (c.Subtipos & s) != 0)
                || f.Arquetipos.Count > 0 && !c.Arquetipos.Any(f.Arquetipos.Contains)
                || f.Limites.Count > 0 && !f.Limites.Contains(dados.Limite(c.Raiz))
                || f.Raridades.Count > 0 && !f.Raridades.Contains(c.Raridade))
                return false;
            if (parecida == null)
                return true;
            return c.Raiz != parecida.Raiz && (parecida.Atributo != Atributo.Nenhum && c.Atributo == parecida.Atributo
                || parecida.Tipo.Length > 0 && c.Tipo == parecida.Tipo || parecida.Categoria != Categoria.Monstro && c.Categoria == parecida.Categoria);
        }

        /// <summary>"Combina com o seu deck": copias sobrando, do arquetipo e dos atributos mais usados no deck.</summary>
        public List<Carta> Sugestoes(EditorDeck editor, DadosConsulta dados, int quantas)
        {
            var noDeck = editor.Deck.Principal.Concat(editor.Deck.Adicional).ToList();
            var usadas = noDeck.Concat(editor.Deck.Side).Select(Achar).Where(c => c != null).GroupBy(c => c.Raiz).ToDictionary(g => g.Key, g => g.Count());
            var cartas = noDeck.Select(Achar).Where(c => c != null).ToList();
            var arquetipo = cartas.SelectMany(c => c.Arquetipos).GroupBy(a => a).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault();
            var atributos = cartas.Where(c => c.Atributo != Atributo.Nenhum).GroupBy(c => c.Atributo).OrderByDescending(g => g.Count()).Select(g => g.Key).Take(2).ToList();
            return dados.Copias.Where(p => p.Value > 0 && porRaiz.ContainsKey(p.Key)).Select(p =>
            {
                var item = porRaiz[p.Key];
                var c = item.Carta;
                usadas.TryGetValue(c.Raiz, out var n);
                var lugar = atributos.IndexOf(c.Atributo);
                var pontos = (c.Arquetipos.Length == 0 ? 0 : arquetipo != null && c.Arquetipos.Contains(arquetipo) ? 6 : -4)
                    + (lugar == 0 ? 3 : lugar == 1 ? 2 : 0) + 2 + (editor.Iniciadora(c.Id) ? 1 : 0) - (n > 0 ? 1 : 0);
                return (item, pontos, sobra: p.Value > n);
            }).Where(x => x.sobra && x.pontos > 2 && editor.MotivoRecusa(x.item.Carta.Id, x.item.Carta.ZonaPropria) == null)
                .OrderByDescending(x => x.pontos).ThenBy(x => x.item.Ordem).Take(quantas).Select(x => x.item.Carta).ToList();

            Carta Achar(int id) => editor.Ficha(id);
        }
    }
}
