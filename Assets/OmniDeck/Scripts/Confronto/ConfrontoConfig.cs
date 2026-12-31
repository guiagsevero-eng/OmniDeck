using Newtonsoft.Json;
using UnityEngine;

namespace OmniDeck.Confronto
{
    /// <summary>confronto.json: lugares e tempos do confronto e da moeda que decide quem escolhe.</summary>
    public sealed class ConfrontoConfig
    {
        public sealed class Ponto { public float x, y, escala = 1f; public Vector2 Pos => new Vector2(x, y); }
        public sealed class DadosConfronto { public float retratoEscala, entrarMs, vsMs, esperaMs, esperaMaximaMs; public Ponto eu, ele, vs; }
        public sealed class Sorteio { public float retratoEscala, mudarMs, moedaY, girarMs, vencedorMs; public Ponto eu, ele; }
        public sealed class QuemComeca { public float oponentePensaMs, anuncioMs; }
        public sealed class Seguranca { public float claraoMaximo, claraoIntervaloMs; }
        public sealed class Escolha { public float saidaMs; }

        public Escolha escolha;
        public DadosConfronto confronto;
        public Sorteio sorteio;
        public QuemComeca quemComeca;
        public Seguranca seguranca;

        public static ConfrontoConfig Ler(string json) => JsonConvert.DeserializeObject<ConfrontoConfig>(json);
    }
}
