using System;
using System.Collections.Generic;
using System.Linq;

namespace OmniDeck.Decks
{
    /// <summary>Raridades com que cada carta ja foi impressa, convertidas para os ids de economia.json.</summary>
    public static class RaridadeReal
    {
        public const string SemRegistro = "comum";

        // Do menor para o maior; a posicao decide qual impressao vale.
        static readonly string[] ordem = { "comum", "rara", "super", "ultra", "ultimate", "secreta", "prismatica", "quarter_century", "starlight", "grand_master" };

        static readonly Dictionary<string, string> siglas = new Dictionary<string, string>
        {
            ["N"] = "comum", ["NR"] = "comum", ["C"] = "comum", ["P"] = "comum", ["KC"] = "comum", ["M"] = "comum",
            ["R"] = "rara", ["KC+R"] = "rara", ["SR"] = "super", ["P+SR"] = "super",
            ["UR"] = "ultra", ["P+UR"] = "ultra", ["KC+UR"] = "ultra", ["M+UR"] = "ultra", ["GR"] = "ultra", ["M+GR"] = "ultra", ["UL"] = "ultimate",
            ["SE"] = "secreta", ["P+SE"] = "secreta", ["M+SE"] = "secreta", ["GSE"] = "secreta", ["EXSE"] = "secreta", ["P+EXSE"] = "secreta", ["PSE"] = "prismatica",
            ["H"] = "comum", ["ST"] = "comum", ["SH"] = "comum", ["MR"] = "comum", ["M+SR"] = "super", ["PG"] = "ultra", ["PGR"] = "ultra", ["P+HR"] = "quarter_century",
            ["GH"] = "quarter_century", ["PL"] = "secreta", ["PS"] = "secreta", ["UR (PR)"] = "ultra", ["STAR"] = "starlight", ["GMR"] = "grand_master",
            ["CR"] = "quarter_century", ["HR"] = "quarter_century", ["QCSE"] = "quarter_century", ["20th SE"] = "starlight", ["10000 SE"] = "grand_master"
        };

        /// <summary>As raridades conhecidas de um campo como "N,P" ou "SR,20th SE", da menor para a maior.</summary>
        public static List<string> Separar(string impressoes) => Ordenar((impressoes ?? string.Empty).Split(',').Select(s => siglas.TryGetValue(s.Trim(), out var id) ? id : null).Where(id => id != null));

        public static List<string> Ordenar(IEnumerable<string> ids) => ids.Distinct().OrderBy(id => Array.IndexOf(ordem, id)).ToList();

        /// <summary>Com que raridade a carta sai do pacote. Impressa em varias, cada degrau acima e metade do anterior: escolha nossa, os produtos nao publicam essa conta.</summary>
        /// <param name="sorte">De 0 a menos de 1.</param>
        public static string Sortear(string impressoes, double sorte)
        {
            var ids = Separar(impressoes);
            if (ids.Count == 0)
                return SemRegistro;
            double Peso(string id) => Math.Pow(0.5, Array.IndexOf(ordem, id));
            var resto = sorte * ids.Sum(Peso);
            foreach (var id in ids)
                if ((resto -= Peso(id)) < 0)
                    return id;
            return ids[0];
        }

        /// <summary>Le o campo do banco de produtos, como "N,P" ou "SR,20th SE". Nulo quando nenhuma sigla e conhecida.</summary>
        public static string Ler(string impressoes)
        {
            string melhor = null;
            foreach (var sigla in (impressoes ?? string.Empty).Split(','))
                if (siglas.TryGetValue(sigla.Trim(), out var id))
                    melhor = Maior(melhor, id);
            return melhor;
        }

        public static bool UltraOuMelhor(string id) => Array.IndexOf(ordem, id) >= Array.IndexOf(ordem, "ultra");

        public static string Maior(string a, string b) => Array.IndexOf(ordem, a) >= Array.IndexOf(ordem, b) ? a : b;
    }
}
