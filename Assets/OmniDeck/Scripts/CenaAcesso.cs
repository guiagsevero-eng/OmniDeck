using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OmniDeck.UI
{
    /// <summary>
    /// Encaixa o Palco (interface, sempre inteiro) e o Cenario (cobre a tela) no espaco disponivel.
    /// O cenario tem sempre a altura de referencia e a largura da tela; as camadas seguem a ancora de cada uma.
    /// </summary>
    [ExecuteAlways]
    public class CenaAcesso : MonoBehaviour
    {
        public RectTransform palco, cenario;
        [Tooltip("Janela e versao: acompanham a borda direita da tela.")]
        public RectTransform direita;
        public enum Movimento { Nenhum, Girar, Balancar, Cintilar, Pulsar }

        [Serializable]
        public class Camada
        {
            public RectTransform alvo;
            public Movimento movimento;
            [Tooltip("Quanto acompanha o mouse, em pixels.")] public float mouse;
            [NonSerialized] public Vector2 lugar;
        }

        public Camada[] camadas = new Camada[0];
        public CanvasGroup grupoCenario;
        Vector2 tamanho, mouse;
        bool parado;

        void Start()
        {
            if (!Application.isPlaying)
                return;
            parado = JanelaWindows.MovimentoReduzido;
            foreach (var camada in camadas)
                camada.lugar = camada.alvo.anchoredPosition;
        }

        void Update()
        {
            Ajustar();
            if (!Application.isPlaying || parado)
                return;
            var agora = Time.unscaledTime;
            if (Mouse.current != null && Screen.width > 0)
            {
                var p = Mouse.current.position.ReadValue();
                var alvo = new Vector2(Mathf.Clamp(p.x / Screen.width * 2f - 1f, -1f, 1f), Mathf.Clamp(p.y / Screen.height * 2f - 1f, -1f, 1f));
                mouse = Vector2.Lerp(mouse, alvo, 1f - Mathf.Exp(-6f * Time.unscaledDeltaTime));
            }
            foreach (var camada in camadas)
            {
                if (camada.mouse != 0f)
                    camada.alvo.anchoredPosition = camada.lugar - mouse * camada.mouse;
                switch (camada.movimento)
                {
                    case Movimento.Girar: camada.alvo.localEulerAngles = new Vector3(0f, 0f, -360f * Mathf.Repeat(agora / 90f, 1f)); break;
                    case Movimento.Balancar: camada.alvo.localEulerAngles = new Vector3(0f, 0f, Mathf.Lerp(-0.7f, 0.9f, Onda(agora, 5.5f))); break;
                    case Movimento.Cintilar: Opacidade(camada, Mathf.Lerp(1f, 0.62f, Onda(agora, 3.4f))); break;
                    case Movimento.Pulsar: Opacidade(camada, Mathf.Lerp(0.82f, 1f, Onda(agora, 2.6f))); break;
                }
            }
        }

        static float Onda(float agora, float ciclo) => (1f - Mathf.Cos(agora / ciclo * 2f * Mathf.PI)) * 0.5f;

        static void Opacidade(Camada camada, float alfa) => camada.alvo.GetComponent<Graphic>().color = new Color(1f, 1f, 1f, alfa);

        public void Ajustar()
        {
            var espaco = ((RectTransform)transform).rect.size;
            if (espaco == tamanho || espaco.x <= 0f || espaco.y <= 0f || palco == null)
                return;
            tamanho = espaco;
            palco.localScale = Vector3.one * Mathf.Min(espaco.x / palco.rect.width, espaco.y / palco.rect.height);
            if (direita != null)
                direita.anchoredPosition = new Vector2((espaco.x / palco.localScale.x - palco.rect.width) / 2f, 0f);
            var escala = espaco.y / palco.rect.height;
            cenario.localScale = Vector3.one * escala;
            cenario.sizeDelta = new Vector2(espaco.x / escala, palco.rect.height);
        }
    }
}
