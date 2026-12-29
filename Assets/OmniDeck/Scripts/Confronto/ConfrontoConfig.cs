using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;

namespace OmniDeck.Confronto
{
    /// <summary>confronto.json: lugares e tempos do confronto e do pedra, papel e tesoura.</summary>
    public sealed class ConfrontoConfig
    {
        public sealed class Ponto { public float x, y, escala = 1f; public Vector2 Pos => new Vector2(x, y); }
        public sealed class Opcao { public string id; public float x; }
        public sealed class Mesa { public float[] eu, ele; }
        public sealed class DadosConfronto { public float retratoEscala, entrarMs, vsMs, esperaMs, esperaMaximaMs; public Ponto eu, ele, vs; }
        public sealed class Jokenpo
        {
            public float retratoEscala, mudarMs, opcaoY, opcaoEscala, irMs, batidaMs, virarMs, mostrarMs, vencedorMs, empateMs;
            public Ponto eu, ele, fechadaDele;
            public List<Opcao> opcoes;
            public Mesa mesa;
            public string[] palavras;
            public Dictionary<string, float> efeitoMs;
            public Dictionary<string, int> valores;
            public Dictionary<string, string> vence, frases;
        }
        public sealed class QuemComeca { public float oponentePensaMs, anuncioMs; }
        public sealed class Seguranca { public float claraoMaximo, claraoIntervaloMs; }
        public sealed class Escolha { public float saidaMs; }

        public Escolha escolha;
        public DadosConfronto confronto;
        public Jokenpo jokenpo;
        public QuemComeca quemComeca;
        public Seguranca seguranca;

        public static ConfrontoConfig Ler(string json) => JsonConvert.DeserializeObject<ConfrontoConfig>(json);
    }
}
