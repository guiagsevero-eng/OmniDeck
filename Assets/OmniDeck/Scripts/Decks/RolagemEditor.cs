using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OmniDeck.Decks
{
    /// <summary>Janela com roda do mouse e barra. O conteudo anda dentro dela; quem usa desenha o conteudo.</summary>
    public sealed class RolagemEditor : MonoBehaviour, IScrollHandler, IBeginDragHandler, IDragHandler
    {
        public RectTransform Conteudo { get; private set; }
        /// <summary>Quanto uma volta da roda anda.</summary>
        public float Passo = 90f;
        public event Action Mudou;

        RectTransform barra;
        float altura, total, alvo, pegou, yBarra, hBarra;

        public float Valor { get; private set; }
        public float Maximo => Mathf.Max(0f, total - altura);

        /// <param name="xBarra">Lugar da barra, na mesma caixa da janela.</param>
        public static RolagemEditor Criar(Pincel p, Transform pai, string nome, float x, float y, float w, float h, float xBarra)
        {
            var janela = p.Caixa(pai, nome, x, y, w, h);
            janela.gameObject.AddComponent<RectMask2D>();
            var alvo = janela.gameObject.AddComponent<Image>();
            alvo.color = Color.clear;
            var r = janela.gameObject.AddComponent<RolagemEditor>();
            r.Conteudo = p.Caixa(janela, "conteudo", 0f, 0f, w, h);
            r.barra = p.Forma(janela, "barra", xBarra, 0f, 8f, 40f, Pincel.Cor("#4a8cd8"), 4f).rectTransform;
            r.barra.GetComponent<Image>().raycastTarget = true;
            r.barra.gameObject.AddComponent<PuxadorRolagem>().dono = r;
            r.Medir(h, h);
            return r;
        }

        public void Medir(float novaAltura, float novoTotal)
        {
            (altura, total) = (novaAltura, novoTotal);
            ((RectTransform)transform).sizeDelta = new Vector2(((RectTransform)transform).sizeDelta.x, altura);
            barra.gameObject.SetActive(Maximo > 1f);
            hBarra = Mathf.Max(48f, altura * altura / Mathf.Max(1f, total));
            barra.sizeDelta = new Vector2(8f, hBarra);
            Ir(alvo, true);
        }

        public void Ir(float valor, bool ja = false)
        {
            alvo = Mathf.Clamp(valor, 0f, Maximo);
            if (ja)
                Por(alvo);
        }

        /// <summary>Anda so o necessario para o trecho aparecer inteiro.</summary>
        public void Mostrar(float de, float ate) => Ir(de < Valor ? de : ate > Valor + altura ? ate - altura : Valor, true);

        void Por(float valor)
        {
            Valor = valor;
            Conteudo.anchoredPosition = new Vector2(0f, valor);
            barra.anchoredPosition = new Vector2(barra.anchoredPosition.x, -(Maximo > 0f ? valor / Maximo * (altura - hBarra) : 0f));
            Mudou?.Invoke();
        }

        void Update()
        {
            if (!Mathf.Approximately(Valor, alvo))
                Por(Mathf.Abs(alvo - Valor) < 0.5f ? alvo : Mathf.Lerp(Valor, alvo, 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime)));
        }

        public void OnScroll(PointerEventData e) => Ir(alvo - Mathf.Clamp(e.scrollDelta.y, -3f, 3f) * Passo);

        // Arrastar o fundo da lista, como em tela de toque.
        public void OnBeginDrag(PointerEventData e) => pegou = Local(e) + Valor;
        public void OnDrag(PointerEventData e) => Ir(pegou - Local(e), true);

        internal void Pegar(PointerEventData e) => (pegou, yBarra) = (Local(e), -barra.anchoredPosition.y);
        internal void Puxar(PointerEventData e)
        {
            var livre = altura - hBarra;
            if (livre > 0f)
                Ir((yBarra + Local(e) - pegou) / livre * Maximo, true);
        }

        // Distancia do topo da janela, para baixo.
        float Local(PointerEventData e)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, e.position, e.pressEventCamera, out var ponto);
            return -ponto.y;
        }
    }

    public sealed class PuxadorRolagem : MonoBehaviour, IInitializePotentialDragHandler, IBeginDragHandler, IDragHandler
    {
        internal RolagemEditor dono;
        public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;
        public void OnBeginDrag(PointerEventData e) => dono.Pegar(e);
        public void OnDrag(PointerEventData e) => dono.Puxar(e);
    }

    /// <summary>Campo de digitar com os desenhos do editor.</summary>
    public static class CampoEditor
    {
        public static TMP_InputField Criar(Pincel p, Transform pai, string nome, float x, float y, float w, float h, float xTexto, float sobraDireita, float dyTexto, string valor, string dica, float tamanho)
        {
            var peca = p.Peca(pai, "campo_normal", x, y, w, h);
            var caixa = p.Caixa(peca.transform, nome, 8f, 8f, w, h);
            caixa.gameObject.SetActive(false);
            var alvo = caixa.gameObject.AddComponent<Image>();
            alvo.color = Color.clear;
            var area = p.Caixa(caixa, "area", xTexto, 0f, w - xTexto - sobraDireita, h);
            area.gameObject.AddComponent<RectMask2D>();
            var texto = p.Texto(area, "texto", 0f, dyTexto, w - xTexto - sobraDireita, h, valor, tamanho, p.Do("texto"));
            var apagado = p.Texto(area, "dica", 0f, dyTexto, w - xTexto - sobraDireita, h, dica, tamanho, Pincel.Cor("#7f95b8"));
            apagado.overflowMode = TextOverflowModes.Ellipsis;
            var campo = caixa.gameObject.AddComponent<TMP_InputField>();
            campo.transition = Selectable.Transition.None;
            campo.navigation = new Navigation { mode = Navigation.Mode.None };
            campo.targetGraphic = alvo;
            campo.textViewport = area;
            campo.textComponent = texto;
            campo.placeholder = apagado;
            campo.pointSize = tamanho;
            campo.richText = false;
            campo.lineType = TMP_InputField.LineType.SingleLine;
            campo.restoreOriginalTextOnEscape = false;
            campo.customCaretColor = true;
            campo.caretColor = p.Do("destaque");
            campo.caretWidth = 2;
            campo.selectionColor = new Color32(47, 156, 255, 120);
            campo.SetTextWithoutNotify(valor);
            campo.onSelect.AddListener(_ => peca.sprite = p.Pecas["pecas/campo_foco"]);
            campo.onDeselect.AddListener(_ => peca.sprite = p.Pecas["pecas/campo_normal"]);
            caixa.gameObject.SetActive(true);
            return campo;
        }
    }
}
