using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MDPro3.YGOSharp;
using UnityEngine;

namespace OmniDeck.Decks
{
    /// <summary>
    /// Uma carta pode circular com mais de um codigo: o provisorio de antes do lancamento, o oficial e o de outros sites.
    /// Cada linha do arquivo tem os codigos da mesma carta; vale o que o banco do jogo conhece.
    /// </summary>
    public static class Codigos
    {
        const string Arquivo = "Data/codigos.txt";
        static readonly Lazy<Dictionary<int, int[]>> grupos = new Lazy<Dictionary<int, int[]>>(() =>
        {
            try
            {
                return File.Exists(Arquivo) ? Ler(File.ReadAllLines(Arquivo)) : new Dictionary<int, int[]>();
            }
            catch (Exception erro) when (erro is IOException || erro is UnauthorizedAccessException)
            {
                Debug.LogWarning("[Codigos] " + erro.Message);
                return new Dictionary<int, int[]>();
            }
        });

        internal static Dictionary<int, int[]> Ler(IEnumerable<string> linhas)
        {
            var saida = new Dictionary<int, int[]>();
            foreach (var linha in linhas)
            {
                if (linha.StartsWith("#"))
                    continue;
                var grupo = linha.Split(' ').Select(n => int.TryParse(n, out var id) ? id : 0).Where(id => id > 0).ToArray();
                foreach (var id in grupo)
                    saida[id] = grupo;
            }
            return saida;
        }

        /// <summary>O codigo desta carta no banco do jogo, ou o proprio quando nao ha outro.</summary>
        public static int Atual(int id)
        {
            var cartas = CardsManager._cards;
            if (cartas.ContainsKey(id))
                return id;
            if (grupos.Value.TryGetValue(id, out var grupo))
                foreach (var outro in grupo)
                    if (cartas.ContainsKey(outro))
                        return outro;
            return ArteDoOmega(id, cartas.ContainsKey);
        }

        const string ArquivoDeArtes = "Data/artes.txt";
        // Artes internacionais que so existem no OmniDeck: codigo nosso e o da carta.
        static readonly Lazy<Dictionary<int, int>> artes = new Lazy<Dictionary<int, int>>(() =>
        {
            try
            {
                return File.Exists(ArquivoDeArtes) ? File.ReadAllLines(ArquivoDeArtes).Select(l => l.Split(' ')).Where(l => l.Length == 2 && int.TryParse(l[0], out _) && int.TryParse(l[1], out _))
                    .ToDictionary(l => int.Parse(l[0]), l => int.Parse(l[1])) : new Dictionary<int, int>();
            }
            catch (Exception erro) when (erro is IOException || erro is UnauthorizedAccessException)
            {
                Debug.LogWarning("[Codigos] " + erro.Message);
                return new Dictionary<int, int>();
            }
        });

        public static bool ArteNossa(int id) => artes.Value.ContainsKey(id);

        /// <summary>O codigo que qualquer outro programa conhece. Tudo que sai deste computador passa por aqui.</summary>
        public static int Oficial(int id) => artes.Value.TryGetValue(id, out var carta) ? carta : id;

        // O YGO Omega numera as artes alternativas dele somando dezenas ao codigo da carta: 78135091 e a arte 2 de 78135071.
        internal static int ArteDoOmega(int id, Func<int, bool> existe)
        {
            if (id < 100000000)
                for (var soma = 10; soma < 100; soma += 10)
                    if (existe(id - soma))
                        return id - soma;
            return id;
        }
    }
}
