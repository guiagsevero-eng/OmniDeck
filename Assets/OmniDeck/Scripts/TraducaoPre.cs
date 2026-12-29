using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using MDPro3;
using Newtonsoft.Json;
using UnityEngine;

namespace OmniDeck
{
    /// <summary>
    /// Traducao nao oficial das cartas que so existem no pacote de pre-lancamento, que vem em chines.
    /// Cada texto guarda a marca do original: se o pacote mudar a carta, a traducao velha deixa de valer.
    /// </summary>
    public static class TraducaoPre
    {
        public sealed class Texto
        {
            public string origem;
            public string nome;
            public string texto;
            public Dictionary<int, string> opcoes;
        }

        sealed class Arquivo
        {
            public Dictionary<int, Texto> cartas;
        }

        static readonly Dictionary<string, Dictionary<int, Texto>> porIdioma = new();

        public static Texto Buscar(string idioma, int id, string nome, string texto)
        {
            if (!porIdioma.TryGetValue(idioma, out var cartas))
                porIdioma[idioma] = cartas = Ler(idioma);
            return cartas.TryGetValue(id, out var t) && t.origem == Marca(nome, texto) ? t : null;
        }

        static Dictionary<int, Texto> Ler(string idioma)
        {
            var caminho = Program.localesPath + idioma + "/pre-lancamento.json";
            try
            {
                if (File.Exists(caminho))
                    return JsonConvert.DeserializeObject<Arquivo>(File.ReadAllText(caminho))?.cartas ?? new();
            }
            catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
            {
                Debug.LogWarning($"[Traducao] {caminho} ilegivel: {e.Message}");
            }
            return new();
        }

        static string Marca(string nome, string texto)
        {
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(nome + "\n" + texto)), 0, 8).Replace("-", "").ToLowerInvariant();
        }
    }
}
