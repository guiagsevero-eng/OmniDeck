using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using MDPro3;
using MDPro3.Utility;
using Newtonsoft.Json;

namespace OmniDeck.Perfil
{
    /// <summary>
    /// Regras do nome. A lista vem de Data/nomes.json, gerado junto com as regras do servidor por tools/gerar-nomes.mjs:
    /// o jogo avisa na hora, e o servidor confere de novo.
    /// </summary>
    public static class NomeDeJogador
    {
        sealed class Regras
        {
            public int minimo = 3, maximo = 16;
            public string formato, proibido, palavra, inteiro, livre;
            public string[][] trocas, dobras;
        }

        static Regras regras;
        static HashSet<string> doJogo;

        static Regras Lidas => regras ??= JsonConvert.DeserializeObject<Regras>(File.ReadAllText(Program.dataPath + "nomes.json"));
        public static int Maximo => Lidas.maximo;

        /// <summary>Forma usada para comparar nomes: sem maiusculas, acentos, separadores nem numeros no lugar de letras.</summary>
        public static string Chave(string nome)
        {
            var texto = Trocar(nome.ToLowerInvariant(), Lidas.trocas);
            return Trocar(Regex.Replace(texto, "[^a-z0-9]", string.Empty), Lidas.dobras);
        }

        static string Trocar(string texto, string[][] pares) => pares.Aggregate(texto, (t, par) => Regex.Replace(t, par[0], par[1]));

        /// <summary>Motivo da recusa, para mostrar ao jogador. Nulo quando o nome serve.</summary>
        public static string Recusar(string nome)
        {
            nome ??= string.Empty;
            if (nome.Length < Lidas.minimo || nome.Length > Lidas.maximo)
                return InterString.Get("Use de [?] caracteres.", $"{Lidas.minimo} a {Lidas.maximo}");
            if (!Regex.IsMatch(nome, Lidas.formato))
                return InterString.Get("Comece com uma letra. Use só letras, números e um espaço, ponto, hífen ou _ entre eles.");
            var chave = Chave(nome);
            if (chave.Length < Lidas.minimo)
                return InterString.Get("Use de [?] caracteres.", $"{Lidas.minimo} a {Lidas.maximo}");
            if (DoJogo.Contains(chave))
                return InterString.Get("Esse nome já existe no jogo. Escolha outro.");
            return Inteiro(chave, Lidas.inteiro) || Regex.IsMatch(Regex.Replace(chave, Lidas.livre, "#"), Lidas.proibido) || TemPalavra(nome)
                ? InterString.Get("Esse nome não é permitido. Escolha outro.")
                : null;
        }

        static bool Inteiro(string chave, string lista) => Regex.IsMatch(chave, $"^({lista})$");

        // Palavras vizinhas tambem contam juntas.
        static bool TemPalavra(string nome)
        {
            var partes = Regex.Split(nome, @"[ ._-]|(?<=\p{Ll})(?=\p{Lu})").Select(Chave).ToArray();
            for (var i = 0; i < partes.Length; i++)
                for (var j = i; j < partes.Length; j++)
                    if (Inteiro(string.Concat(partes.Skip(i).Take(j - i + 1)), Lidas.palavra))
                        return true;
            return false;
        }

        // Os adversarios controlados pelo jogo, nos nomes do idioma atual.
        static HashSet<string> DoJogo
        {
            get
            {
                if (doJogo != null)
                    return doJogo;
                doJogo = new HashSet<string>();
                var caminho = Program.localesPath + Language.GetConfig() + "/bot.conf";
                if (File.Exists(caminho))
                    foreach (var linha in File.ReadLines(caminho).Where(l => l.StartsWith("!")))
                        doJogo.Add(Chave(linha));
                doJogo.Remove(string.Empty);
                return doJogo;
            }
        }

        static readonly string[] quem = { "Mago", "Dragão", "Guardião", "Cavaleiro", "Lobo", "Falcão", "Tigre", "Titã", "Corvo", "Arqueiro", "Mestre", "Leão" };
        static readonly string[] como = { "Azul", "Rubro", "Sombrio", "Veloz", "Lunar", "Solar", "Real", "Eterno", "Dourado", "Oculto", "Astral", "Místico" };

        public static string Sugerir()
        {
            string nome;
            do
                nome = $"{quem[UnityEngine.Random.Range(0, quem.Length)]} {como[UnityEngine.Random.Range(0, como.Length)]}{UnityEngine.Random.Range(10, 1000)}";
            while (Recusar(nome) != null);
            return nome;
        }
    }
}
