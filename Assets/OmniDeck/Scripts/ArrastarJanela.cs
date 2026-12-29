using UnityEngine;
using UnityEngine.EventSystems;

namespace OmniDeck.UI
{
    /// <summary>Area livre da barra do topo: arrasta a janela sem borda.</summary>
    public class ArrastarJanela : MonoBehaviour, IPointerDownHandler
    {
        public void OnPointerDown(PointerEventData dados)
        {
            if (dados.button == PointerEventData.InputButton.Left)
                JanelaWindows.Arrastar();
        }
    }
}
