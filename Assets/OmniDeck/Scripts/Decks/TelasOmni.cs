using UnityEngine;

namespace OmniDeck.Decks
{
    /// <summary>Telas que o jogo carrega so quando precisa. Fica em Resources; montado por EditorDeckBuilder.</summary>
    public sealed class TelasOmni : ScriptableObject
    {
        public const string Nome = "TelasOmni";
        public GameObject editorDeck, abertura;
    }
}
