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
            if (cartas.ContainsKey(id) || !grupos.Value.TryGetValue(id, out var grupo))
                return id;
            foreach (var outro in grupo)
                if (cartas.ContainsKey(outro))
                    return outro;
            return id;
        }
    }
}
