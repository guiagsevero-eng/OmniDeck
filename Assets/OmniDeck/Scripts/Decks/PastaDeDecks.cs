using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MDPro3;
using MDPro3.Net;
using MDPro3.YGOSharp;
using UnityEngine;

namespace OmniDeck.Decks
{
    /// <summary>Ordem das listas de decks: primeiro os que podem duelar; em cada grupo, caractere especial, numero e letra.</summary>
    public static class OrdemDosDecks
    {
        public static IEnumerable<T> Ordenar<T>(IEnumerable<T> decks, Func<T, string> nome, Func<T, bool> pode) =>
            decks.OrderBy(d => !pode(d)).ThenBy(nome, Comparer<string>.Create(Comparar));

        /// <summary>Acento e maiuscula nao contam. Numeros valem pelo valor: "Deck 2" vem antes de "Deck 10".</summary>
        public static int Comparar(string a, string b)
        {
            string x = ColecaoConsulta.SemAcento(a), y = ColecaoConsulta.SemAcento(b);
            int i = 0, j = 0;
            while (i < x.Length && j < y.Length)
            {
                int tipo = Tipo(x[i]), outro = Tipo(y[j]);
                if (tipo != outro)
                    return tipo - outro;
                if (tipo != 1)
                {
                    if (x[i] != y[j])
                        return x[i] - y[j];
                    i++;
                    j++;
                    continue;
                }
                string n = Numero(x, ref i), m = Numero(y, ref j);
                var r = n.Length != m.Length ? n.Length - m.Length : string.CompareOrdinal(n, m);
                if (r != 0)
                    return r;
            }
            var sobra = x.Length - i - (y.Length - j);
            return sobra != 0 ? sobra : string.CompareOrdinal(a, b);
        }

        static int Tipo(char c) => char.IsLetter(c) ? 2 : c >= '0' && c <= '9' ? 1 : 0;

        static string Numero(string texto, ref int i)
        {
            var inicio = i;
            while (i < texto.Length && Tipo(texto[i]) == 1)
                i++;
            return texto.Substring(inicio, i - inicio).TrimStart('0');
        }
    }

    /// <summary>Importar varios, excluir e exportar decks da pasta do jogador.</summary>
    public static class PastaDeDecks
    {
        static string Caminho(string nome) => Program.deckPath + nome + Program.ydkExpansion;

        /// <summary>Apaga o arquivo e o rascunho de cada deck. Devolve quantos sairam.</summary>
        public static int Excluir(IEnumerable<string> nomes)
        {
            var foram = 0;
            var naConta = new List<string>();
            foreach (var nome in nomes.ToList())
                try
                {
                    var deck = File.Exists(Caminho(nome)) ? new Deck(Caminho(nome)) : null;
                    File.Delete(Caminho(nome));
                    TelaEditorDeck.ApagarRascunho(nome);
                    if (!string.IsNullOrEmpty(deck?.deckId))
                        naConta.Add(deck.deckId);
                    foram++;
                }
                catch (Exception erro) when (erro is IOException || erro is UnauthorizedAccessException)
                {
                    Debug.LogWarning("[Decks] excluir: " + erro.Message);
                }
            if (MyCard.account != null && naConta.Count > 0)
                _ = OnlineDeck.DeleteDecks(naConta);
            // O deck em uso nao pode ficar apontando para um arquivo que nao existe mais.
            if (!File.Exists(Caminho(Config.Get("DeckInUse", string.Empty))))
            {
                var outro = Directory.GetFiles(Program.deckPath, "*" + Program.ydkExpansion).Select(Path.GetFileNameWithoutExtension).FirstOrDefault();
                Config.Set("DeckInUse", outro ?? "@ui");
                Config.Save();
            }
            return foram;
        }

        /// <summary>Grava uma copia de cada deck, com a mesma aparencia e um nome livre. Devolve quantos deram certo.</summary>
        public static int Duplicar(IEnumerable<string> nomes)
        {
            var feitos = 0;
            foreach (var nome in nomes.ToList())
            {
                if (!File.Exists(Caminho(nome)))
                    continue;
                var deck = new Deck(Caminho(nome)) { deckId = string.Empty }; // a copia e outro deck
                if (deck.Save(ArquivoDeck.NomeLivre(nome, n => File.Exists(Caminho(n)), InterString.Get("Deck importado")), DateTime.Now))
                    feitos++;
            }
            return feitos;
        }

        public sealed class Importacao
        {
            /// <summary>Nome com que cada deck ficou.</summary>
            public readonly List<string> Feitos = new List<string>();
            /// <summary>Arquivos que nao eram deck ou nao abriram.</summary>
            public readonly List<string> Recusados = new List<string>();
            /// <summary>Codigos que o jogo nao conhece, por deck.</summary>
            public readonly List<(string deck, int quantos)> Incompletos = new List<(string, int)>();
        }

        /// <summary>Grava cada .ydk como um deck novo, com o nome do arquivo. Nenhum deck que ja existe e trocado.</summary>
        public static Importacao Importar(IEnumerable<string> arquivos, IBancoCartas banco)
        {
            var saida = new Importacao();
            Directory.CreateDirectory(Program.deckPath);
            foreach (var arquivo in arquivos)
            {
                ArquivoDeck.Lido lido = null;
                try
                {
                    // Um deck tem menos de 2 KB. Um arquivo enorme nao e deck.
                    if (new FileInfo(arquivo).Length < 1 << 20)
                        lido = ArquivoDeck.Ler(File.ReadAllText(arquivo), banco);
                }
                catch (Exception erro) when (erro is IOException || erro is UnauthorizedAccessException)
                {
                    Debug.LogWarning("[Decks] importar: " + erro.Message);
                }
                var nome = lido == null || lido.Total == 0 ? null
                    : ArquivoDeck.NomeLivre(Path.GetFileNameWithoutExtension(arquivo), n => File.Exists(Caminho(n)), InterString.Get("Deck importado"));
                if (nome == null || !new Deck(lido.Principal, lido.Adicional, lido.Side).Save(nome, DateTime.Now))
                {
                    saida.Recusados.Add(Path.GetFileName(arquivo));
                    continue;
                }
                saida.Feitos.Add(nome);
                if (lido.Desconhecidos.Count > 0)
                    saida.Incompletos.Add((nome, lido.Desconhecidos.Count));
            }
            return saida;
        }

        /// <summary>Grava um deck no arquivo escolhido, so com as cartas.</summary>
        public static void Exportar(string nome, string destino)
        {
            var lido = new Deck(Caminho(nome));
            var deck = new DeckAtual { Nome = nome };
            deck.Principal.AddRange(lido.Main);
            deck.Adicional.AddRange(lido.Extra);
            deck.Side.AddRange(lido.Side);
            ArquivoDeck.Gravar(destino, ArquivoDeck.Ydk(deck));
        }
    }
}
