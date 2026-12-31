using TMPro;
using UnityEngine;

namespace OmniDeck.UI
{
    /// <summary>Fontes e icones das telas do OmniDeck montadas por codigo. Fica em Resources/Estilo.</summary>
    public class EstiloOmni : ScriptableObject
    {
        public TMP_FontAsset titulo, forte, texto;
        public Sprite simbolo, cartas, seta;
        [Tooltip("OmniCoins: a pequena serve ate 100 px na tela de 1080p.")] public Sprite moeda, moedaGrande;

        static EstiloOmni atual;
        public static EstiloOmni Atual => atual != null ? atual : atual = Resources.Load<EstiloOmni>("Estilo");
    }
}
