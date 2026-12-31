using System;
using System.Collections.Generic;
using System.Linq;
using MDPro3;
using OmniDeck.Economia;
using UnityEngine.UI;

namespace OmniDeck.Decks
{
    /// <summary>Colecao, essencias, favoritas e imagens reais do jogador para o editor.</summary>
    public sealed class ContextoDoJogo : IContextoEditor
    {
        const int MaximoRecentes = 30;

        readonly ArteDasCartas artes;
        Dictionary<int, int> copias;
        HashSet<int> favoritas;
        Dictionary<int, int> nosDecks;

        /// <summary>Nome com que o deck esta salvo: os duelos estao gravados com ele.</summary>
        public string Arquivo { get; set; }

        public ContextoDoJogo(ArteDasCartas artes) => this.artes = artes;

        /// <summary>A conta mudou: as copias sao contadas de novo.</summary>
        public void Esquecer() => copias = null;

        /// <summary>Um deck foi salvo: o que eles pedem e lido de novo.</summary>
        public void EsquecerDecks() => nosDecks = null;

        public IReadOnlyDictionary<int, int> NosDecks => nosDecks ??= Oficina.PedidoDosDecks();

        Dictionary<int, int> PorRaiz() => copias ??= Conta.Atual.cartas.Where(p => p.Value > 0).GroupBy(p => Colecao.Raiz(p.Key)).ToDictionary(g => g.Key, g => g.Sum(p => p.Value));
        HashSet<int> Marcadas() => favoritas ??= new HashSet<int>(CardRarity.GetBookCards().Select(Colecao.Raiz));

        public int Copias(int raiz) => PorRaiz().TryGetValue(raiz, out var n) ? n : 0;
        public int Copias(int id, string raridade) => Oficina.Copias(id, raridade);
        public int Artes(int id) => Colecao.TenhoArte(id);
        public string OndeSai(int id) => Colecao.Onde(id).OrderByDescending(b => Boosters.Chance(b, id)).FirstOrDefault()?.nome;
        public int Essencias(string raridade) => Oficina.Essencias(raridade);
        public bool Favorita(int raiz) => Marcadas().Contains(raiz);

        public void AlternarFavorita(int raiz)
        {
            var marcadas = CardRarity.GetBookCards().Where(id => Colecao.Raiz(id) == raiz).ToList();
            foreach (var id in marcadas)
                CardRarity.UnbookmarkCard(id);
            if (marcadas.Count == 0)
                CardRarity.BookmarkCard(raiz);
            CardRarity.Save();
            favoritas = null;
        }

        public bool Nova(int id) => Conta.Atual.novas.Contains(id) && Artes(id) > 0;

        public void Vista(int id)
        {
            RecentesMudaram |= Conta.Atual.novas.Remove(id);
            var raiz = Colecao.Raiz(id);
            var recentes = Conta.Atual.recentes;
            if (recentes.Count > 0 && recentes[0] == raiz)
                return;
            recentes.Remove(raiz);
            recentes.Insert(0, raiz);
            if (recentes.Count > MaximoRecentes)
                recentes.RemoveRange(MaximoRecentes, recentes.Count - MaximoRecentes);
            RecentesMudaram = true;
        }

        public bool RecentesMudaram { get; set; }

        // Os conjuntos nunca sao alterados depois de entregues: a busca le de outra thread.
        public DadosConsulta Dados => new DadosConsulta { Copias = PorRaiz(), Artes = new Dictionary<int, int>(Conta.Atual.cartas), Favoritas = Marcadas(), Recentes = Conta.Atual.recentes.ToArray(), Chegadas = Chegadas() };

        // Quem ja tinha cartas antes de o jogo anotar a chegada: elas vem primeiro, na ordem em que entraram na conta.
        Dictionary<int, int> Chegadas()
        {
            var saida = new Dictionary<int, int>();
            var anotadas = Conta.Atual.chegadas;
            foreach (var raiz in PorRaiz().Keys.Except(anotadas).Concat(anotadas.Where(PorRaiz().ContainsKey)))
                saida[raiz] = saida.Count;
            return saida;
        }

        public void Arte(RawImage destino, int cartaId) => artes.Por(destino, cartaId);

        // InterString troca todos os [?] pelo mesmo valor; aqui cada um recebe o seu.
        public string Traduzir(string frase, params string[] valores) => Frase(frase, valores);

        public static string Frase(string frase, params string[] valores)
        {
            var texto = InterString.Get(frase);
            var de = 0;
            foreach (var valor in valores)
            {
                var i = texto.IndexOf("[?]", de, StringComparison.Ordinal);
                if (i < 0)
                    break;
                texto = texto.Substring(0, i) + valor + texto.Substring(i + 3);
                de = i + valor.Length;
            }
            return texto;
        }

        public IReadOnlyList<DueloJogado> Duelos(string deck) => DiarioDuelos.Ler(RegistroDuelo.ArquivoDosDuelos, Arquivo);
    }
}
