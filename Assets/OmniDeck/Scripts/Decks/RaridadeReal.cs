using System.Collections.Generic;

namespace OmniDeck.Decks
{
    /// <summary>Raridade de cada carta: a maior com que ela ja foi impressa, convertida para os ids de economia.json.</summary>
    public static class RaridadeReal
    {
        public const string SemRegistro = "comum";

        // Do menor para o maior; a posicao decide qual impressao vale.
        static readonly string[] ordem = { "comum", "rara", "super", "ultra", "ultimate", "secreta", "prismatica", "quarter_century", "starlight", "grand_master" };

        static readonly Dictionary<string, string> siglas = new Dictionary<string, string>
        {
            ["N"] = "comum", ["C"] = "comum", ["P"] = "comum", ["KC"] = "comum", ["M"] = "comum",
            ["R"] = "rara", ["KC+R"] = "rara", ["SR"] = "super", ["P+SR"] = "super",
            ["UR"] = "ultra", ["P+UR"] = "ultra", ["KC+UR"] = "ultra", ["M+UR"] = "ultra", ["GR"] = "ultra", ["M+GR"] = "ultra", ["UL"] = "ultimate",
            ["SE"] = "secreta", ["P+SE"] = "secreta", ["M+SE"] = "secreta", ["GSE"] = "secreta", ["EXSE"] = "secreta", ["PSE"] = "prismatica",
            ["CR"] = "quarter_century", ["HR"] = "quarter_century", ["QCSE"] = "quarter_century", ["20th SE"] = "starlight", ["10000 SE"] = "grand_master"
        };

        /// <summary>Le o campo do banco de produtos, como "N,P" ou "SR,20th SE". Nulo quando nenhuma sigla e conhecida.</summary>
        public static string Ler(string impressoes)
        {
            string melhor = null;
            foreach (var sigla in (impressoes ?? string.Empty).Split(','))
                if (siglas.TryGetValue(sigla.Trim(), out var id))
                    melhor = Maior(melhor, id);
            return melhor;
        }

        public static string Maior(string a, string b) => System.Array.IndexOf(ordem, a) >= System.Array.IndexOf(ordem, b) ? a : b;
    }
}
