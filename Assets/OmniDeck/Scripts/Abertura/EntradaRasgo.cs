using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OmniDeck.Decks
{
    /// <summary>
    /// Mouse e toque na cena inteira. Passar o mouse rasga, sem clicar. Entre dois quadros o caminho e preenchido, para uma passada rapida contar.
    /// Teclado e controle entram pelo AberturaPacoteController.
    /// </summary>
    [RequireComponent(typeof(Image))]
    public sealed class EntradaRasgo : MonoBehaviour, IPointerMoveHandler, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerClickHandler
    {
        const float Passo = 20f;

        Vector2? ultimo;

        /// <summary>Pacote que esta esperando o rasgo; nulo fora disso.</summary>
        public PacoteNaCena Alvo { get; private set; }
        /// <summary>O jogador esta usando o dedo.</summary>
        public bool Toque { get; private set; }
        /// <summary>Velocidade do mouse sobre a faixa, em pontos por segundo.</summary>
        public float Velocidade { get; private set; }

        public event Action Comecou;
        /// <summary>Clique ou toque, em pontos do palco de 1920 x 1080 com y para baixo.</summary>
        public event Action<Vector2> Clicou;
        /// <summary>O botao ou o dedo desceu, nos mesmos pontos.</summary>
        public event Action<Vector2> Apertou;
        /// <summary>O ponteiro andou com o botao ou o dedo apertado, nos mesmos pontos.</summary>
        public event Action<Vector2> Arrastou;

        public void Mirar(PacoteNaCena pacote)
        {
            Alvo = pacote;
            ultimo = null;
            Velocidade = 0f;
        }

        public void OnPointerEnter(PointerEventData e) => ultimo = null;
        public void OnPointerExit(PointerEventData e) => ultimo = null;

        public void OnPointerDown(PointerEventData e)
        {
            Toque = e is UnityEngine.InputSystem.UI.ExtendedPointerEventData { pointerType: UnityEngine.InputSystem.UI.UIPointerType.Touch };
            if (Toque)
                ultimo = null;
            if (e.button == PointerEventData.InputButton.Left && RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, e.position, e.pressEventCamera, out var local))
                Apertou?.Invoke(new Vector2(960f + local.x, 540f - local.y));
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left && RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, e.position, e.pressEventCamera, out var local))
                Clicou?.Invoke(new Vector2(960f + local.x, 540f - local.y));
        }

        public void OnPointerMove(PointerEventData e)
        {
            if ((Toque || UnityEngine.InputSystem.Mouse.current?.leftButton.isPressed == true)
                && RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, e.position, e.enterEventCamera, out var ponto))
                Arrastou?.Invoke(new Vector2(960f + ponto.x, 540f - ponto.y));
            if (Alvo != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(Alvo.Area, e.position, e.enterEventCamera, out var local))
                Passar(new Vector2(local.x + Alvo.Area.rect.width / 2f, Alvo.Area.rect.height / 2f - local.y));
        }

        /// <summary>O ponteiro chegou a este ponto do sprite de 500 x 720.</summary>
        public void Passar(Vector2 ponto)
        {
            if (Alvo == null)
                return;
            var de = ultimo ?? ponto;
            var distancia = Vector2.Distance(de, ponto);
            Velocidade = distancia / Mathf.Max(0.001f, Time.unscaledDeltaTime);
            var passos = Mathf.Max(1, Mathf.CeilToInt(distancia / Passo));
            for (var i = 1; i <= passos; i++)
            {
                var p = Vector2.Lerp(de, ponto, i / (float)passos);
                if (Alvo.Rasgo.Passar(p.x, p.y))
                    Comecou?.Invoke();
            }
            ultimo = ponto;
        }
    }
}
