using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;

namespace OmniDeck.Economia
{
    public enum Moeda { Padrao, Premium }

    /// <summary>Le moedas.json, fonte unica de nomes, limites de abreviacao e tempos.</summary>
    public static class Moedas
    {
        public class Definicao { public string id, nome; public long abreviarAPartirDe, saldoExemplo; }
        public class Abreviacao { public long de; public string sufixo; public int casas; }
        public class Animacao { public float ganho, gasto, escalaIcone; }
        class Arquivo
        {
            public bool apoioAtivo;
            public List<Definicao> moedas;
            public List<Abreviacao> abreviacoes;
            public Animacao animacao;
        }

        static Arquivo lido;
        static Arquivo Lido => lido ??= JsonConvert.DeserializeObject<Arquivo>(Resources.Load<TextAsset>("moedas").text);

        public static bool ApoioAtivo => Lido.apoioAtivo;
        public static Animacao Tempos => Lido.animacao;
        public static Definicao De(Moeda moeda) => Lido.moedas.First(m => m.id == (moeda == Moeda.Padrao ? "padrao" : "premium"));

        /// <summary>12.450</summary>
        public static string Exato(long valor)
        {
            var texto = valor.ToString(System.Globalization.CultureInfo.InvariantCulture);
            for (var i = texto.Length - 3; i > (valor < 0 ? 1 : 0); i -= 3)
                texto = texto.Insert(i, ".");
            return texto;
        }

        /// <summary>Abrevia so a partir do limite da moeda e sempre para baixo: nunca mostra mais do que existe.</summary>
        public static string Curto(Moeda moeda, long valor)
        {
            if (!Abrevia(moeda, valor))
                return Exato(valor);
            var faixa = Lido.abreviacoes.OrderByDescending(a => a.de).First(a => valor >= a.de);
            var decimos = faixa.casas > 0 ? valor % faixa.de / (faixa.de / 10) : 0;
            return Exato(valor / faixa.de) + (decimos > 0 ? "," + decimos : string.Empty) + " " + faixa.sufixo;
        }

        public static bool Abrevia(Moeda moeda, long valor) => valor >= De(moeda).abreviarAPartirDe;
    }
}
