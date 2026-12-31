using System;
using System.Collections.Generic;

namespace OmniDeck.Decks
{
    public enum Zona { Principal, Adicional, Side }
    public enum Categoria { Monstro, Magia, Armadilha }
    public enum Atributo { Nenhum, Luz, Trevas, Fogo, Agua, Terra, Vento, Divino }

    [Flags]
    public enum Subtipo
    {
        Nenhum = 0, Normal = 1, Efeito = 2, Regulador = 4, Ritual = 8, Fusao = 16, Sincro = 32, Xyz = 64, Link = 128, Pendulo = 256,
        Continua = 512, Rapida = 1024, Campo = 2048, Equipamento = 4096, Marcador = 8192,
        DoAdicional = Fusao | Sincro | Xyz | Link
    }

    /// <summary>O que o editor precisa saber de uma carta. Raiz junta as artes alternativas da mesma carta.</summary>
    public sealed class Carta
    {
        /// <summary>ATK ou DEF "?" ou inexistente. Nao entra em nenhuma comparacao de busca.</summary>
        public const int SemValor = -1;

        public int Id, Raiz, Nivel, Atk = SemValor, Def = SemValor;
        int regra;
        /// <summary>Nome que conta no limite de copias. "Lady Harpia 2" vale como "Lady Harpia", mas e outra carta na colecao.</summary>
        public int Regra { get => regra == 0 ? Raiz : regra; set => regra = value; }
        public string Nome = string.Empty, Texto = string.Empty, Tipo = string.Empty, Raridade;
        /// <summary>"Guerreiro · Efeito", ja no idioma do jogo.</summary>
        public string Descricao = string.Empty;
        /// <summary>"TCG" ou "OCG" quando a carta so saiu em um dos dois. Nulo quando saiu nos dois.</summary>
        public string SoEm;
        /// <summary>Todas as raridades em que a carta ja saiu, da menor para a maior. Raridade e a maior delas.</summary>
        public string[] Raridades = Array.Empty<string>();
        /// <summary>Primeiro produto, como 20261009. Zero quando ninguem sabe.</summary>
        public int Lancamento;
        /// <summary>Arte que so o OmniDeck tem. Na lista de cartas, so aparece para quem tem.</summary>
        public bool ArteExtra;
        /// <summary>A arte sai da moldura e ocupa a carta (OverFrame).</summary>
        public bool Estendida;
        public string[] Arquetipos = Array.Empty<string>();
        public Categoria Categoria;
        public Atributo Atributo;
        public Subtipo Subtipos;

        public bool DoAdicional => (Subtipos & Subtipo.DoAdicional) != 0;
        public Zona ZonaPropria => DoAdicional ? Zona.Adicional : Zona.Principal;
    }

    public interface IBancoCartas
    {
        IReadOnlyList<Carta> Todas { get; }
        /// <summary>Nulo quando o codigo nao existe.</summary>
        Carta De(int id);
    }

    public interface IColecao
    {
        /// <summary>Copias que o jogador tem, somando artes alternativas.</summary>
        int Copias(int raiz);
    }

    public sealed class ListaLimites
    {
        readonly IReadOnlyDictionary<int, int> porRaiz;
        public string Id { get; }
        public string Nome { get; }
        /// <summary>De quando e a lista, como "Outubro 2026".</summary>
        public string Periodo { get; }

        public ListaLimites(string id, string nome, IReadOnlyDictionary<int, int> porRaiz, string periodo = null)
        {
            Periodo = periodo;
            Id = id;
            Nome = nome;
            this.porRaiz = porRaiz ?? new Dictionary<int, int>();
        }

        public int Limite(int raiz, int maximo) => porRaiz.TryGetValue(raiz, out var n) ? Math.Min(n, maximo) : maximo;
    }

    /// <summary>Secao "regras" do layout.json.</summary>
    public sealed class RegrasDeck
    {
        public sealed class Faixa { public int min, max; }
        public Faixa principal, adicional, side;
        public int maximoCopias, mao, desfazer;

        public Faixa Da(Zona zona) => zona == Zona.Principal ? principal : zona == Zona.Adicional ? adicional : side;
    }
}
