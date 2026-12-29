using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OmniDeck.Acesso
{
    /// <summary>Desenho do campo de texto nos estados normal, hover, foco e erro.</summary>
    public class CampoAcesso : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        const float Tempo = 0.12f;

        public TMP_InputField entrada;
        public Image estado, estadoDestino;
        public Sprite normal, hover, foco, erro;

        bool sobre;
        public bool Erro { get; set; }

        public void OnPointerEnter(PointerEventData dados) => sobre = true;
        public void OnPointerExit(PointerEventData dados) => sobre = false;

        void Update()
        {
            var alvo = Erro ? erro : entrada.isFocused ? foco : sobre && entrada.interactable ? hover : normal;
            var alfa = estadoDestino.color.a;
            if (estadoDestino.sprite != alvo)
            {
                if (alfa > 0.5f)
                    estado.sprite = estadoDestino.sprite;
                estadoDestino.sprite = alvo;
                alfa = estado.sprite == alvo ? 1f : 0f;
            }
            estadoDestino.color = new Color(1f, 1f, 1f, Mathf.MoveTowards(alfa, 1f, Time.unscaledDeltaTime / Tempo));
        }
    }
}
