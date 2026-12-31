using System.Collections.Generic;
using System.Linq;

namespace OmniDeck.Decks
{
    /// <summary>As cartas de um deck, uma por copia e na ordem do deck, e quais delas o jogador quer exportar. E uma foto: nunca mexe no deck.</summary>
    public sealed class SelecaoDeCartas
    {
        public readonly struct Item
        {
            public readonly int Id;
            /// <summary>Nula nas fichas: elas nao fazem parte do deck.</summary>
            public readonly Zona? Zona;
            public bool EhFicha => Zona == null;
            public Item(int id, Zona? zona) => (Id, Zona) = (id, zona);
        }

        readonly bool[] marcadas;

        public string Nome { get; }
        public IReadOnlyList<Item> Itens { get; }
        public int Total => Itens.Count;
        public int Quantas => marcadas.Count(m => m);
        /// <summary>So as cartas do deck, sem as fichas. E o que cabe em um .ydk.</summary>
        public int CartasDoDeck => Itens.Count(i => !i.EhFicha);
        public int CartasMarcadas => Itens.Where((item, i) => marcadas[i] && !item.EhFicha).Count();
        public int Fichas => Total - CartasDoDeck;
        public int FichasMarcadas => Quantas - CartasMarcadas;
        public bool Marcada(int lugar) => marcadas[lugar];

        /// <param name="fichas">As fichas que as cartas do deck criam. Vem depois das cartas.</param>
        public SelecaoDeCartas(DeckAtual deck, IEnumerable<int> fichas = null)
        {
            Nome = deck.Nome;
            Itens = new[] { Zona.Principal, Zona.Adicional, Zona.Side }.SelectMany(z => deck.Da(z).Select(id => new Item(id, z)))
                .Concat((fichas ?? Enumerable.Empty<int>()).Select(id => new Item(id, null))).ToArray();
            marcadas = Enumerable.Repeat(true, Itens.Count).ToArray();
        }

        public void Alternar(int lugar) => marcadas[lugar] = !marcadas[lugar];

        public void Todas(bool marcar)
        {
            for (var i = 0; i < marcadas.Length; i++)
                marcadas[i] = marcar;
        }

        public void MarcarFichas(bool marcar)
        {
            for (var i = 0; i < marcadas.Length; i++)
                if (Itens[i].EhFicha)
                    marcadas[i] = marcar;
        }

        public void Desmarcar(ICollection<int> ids)
        {
            for (var i = 0; i < marcadas.Length; i++)
                marcadas[i] &= !ids.Contains(Itens[i].Id);
        }

        /// <summary>Codigos marcados, com as copias repetidas e na ordem do deck. As fichas vem no fim.</summary>
        public List<int> Escolhidas() => Itens.Where((item, i) => marcadas[i]).Select(item => item.Id).ToList();
        public List<int> Escolhidas(Zona zona) => Itens.Where((item, i) => marcadas[i] && item.Zona == zona).Select(item => item.Id).ToList();
        public List<int> EscolhidasDoDeck() => Itens.Where((item, i) => marcadas[i] && !item.EhFicha).Select(item => item.Id).ToList();
    }
}
