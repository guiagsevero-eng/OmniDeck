using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace OmniDeck.Decks
{
    /// <summary>economia.json: raridades, custos e pacotes. A tela e o sorteio leem os mesmos numeros.</summary>
    public sealed class EconomiaCartas
    {
        public sealed class Raridade
        {
            public string id, nome, icone, cor;
            public double chance;
            public int fabricar, desmontar;
            [JsonIgnore] public int Ordem;
        }
        public sealed class Garantia { public string minimo; public int aCada; }
        public sealed class Pacote
        {
            public string id, nome, arte, ultimaCartaMinimo;
            public int cartas, precoPadrao, abrirVarios;
            public bool aceitaMoedaPremium;
            public Garantia garantia;
        }

        public List<Raridade> raridades;
        public List<Pacote> pacotes;

        public Raridade De(string id) => raridades.First(r => r.id == id);

        public static EconomiaCartas Ler(string json)
        {
            var lida = JsonConvert.DeserializeObject<EconomiaCartas>(json);
            for (var i = 0; i < lida.raridades.Count; i++)
                lida.raridades[i].Ordem = i;
            return lida;
        }

        /// <summary>Chance de cada raridade em uma carta do pacote, de 0 a 1. A ultima carta redistribui as chances a partir do minimo.</summary>
        public IReadOnlyList<(Raridade raridade, double chance)> Chances(Pacote pacote, bool ultima)
        {
            var piso = ultima ? De(pacote.ultimaCartaMinimo).Ordem : 0;
            var soma = raridades.Where(r => r.Ordem >= piso).Sum(r => r.chance);
            return raridades.Select(r => (r, r.Ordem >= piso ? r.chance / soma : 0)).ToList();
        }
    }
}
