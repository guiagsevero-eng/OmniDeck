using System;
using DG.Tweening;
using OmniDeck.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OmniDeck.Economia
{
    /// <summary>Pecas visuais das telas de loja, missoes e colecao. Medidas em 1920x1080, a partir do canto superior esquerdo.</summary>
    public static class Kit
    {
        static Sprite cheio, contorno, disco;

        public static Sprite Cheio => cheio != null ? cheio : cheio = Desenhar(48, 14, (d, _) => Mathf.Clamp01(0.5f - d));
        public static Sprite Contorno => contorno != null ? contorno : contorno = Desenhar(48, 14, (d, _) => Mathf.Clamp01(0.5f - d) * Mathf.Clamp01(d + 2.5f));
        public static Sprite Disco => disco != null ? disco : disco = Desenhar(96, 48, (d, _) => Mathf.Clamp01(0.5f - d) * (d > -7f ? 1f : d > -10f ? 0.35f : 0.8f), false);

        static Sprite degrade;
        /// <summary>Transparente em cima, cheio embaixo.</summary>
        public static Sprite Degrade
        {
            get
            {
                if (degrade != null)
                    return degrade;
                var textura = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Degrade" };
                for (var y = 0; y < 64; y++)
                    textura.SetPixel(0, y, new Color(1f, 1f, 1f, Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(26f, 63f, y))));
                textura.Apply();
                return degrade = Sprite.Create(textura, new Rect(0f, 0f, 1f, 64f), Vector2.one / 2f);
            }
        }

        static Sprite Desenhar(int lado, float raio, Func<float, Vector2, float> alfa, bool fatiar = true)
        {
            var textura = new Texture2D(lado, lado, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Kit" };
            var meio = lado / 2f;
            for (var y = 0; y < lado; y++)
                for (var x = 0; x < lado; x++)
                {
                    var q = new Vector2(Mathf.Abs(x + 0.5f - meio) - meio + raio, Mathf.Abs(y + 0.5f - meio) - meio + raio);
                    var d = new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - raio;
                    textura.SetPixel(x, y, new Color(1f, 1f, 1f, alfa(d, q)));
                }
            textura.Apply();
            var borda = fatiar ? Vector4.one * (raio + 2f) : Vector4.zero;
            var sprite = Sprite.Create(textura, new Rect(0f, 0f, lado, lado), Vector2.one / 2f, 100f, 0, SpriteMeshType.FullRect, borda);
            sprite.name = "Kit";
            return sprite;
        }

        public static Color Tom(float saturacao, float valor, float alfa = 1f)
        {
            var cor = Color.HSVToRGB(Tema.Atual?.matiz ?? 0.58f, saturacao * (Tema.Atual?.saturacao ?? 1f), valor);
            cor.a = alfa;
            return cor;
        }

        public static readonly Color Dourado = new Color(1f, 0.82f, 0.36f);

        public static Color Cor(Raridade raridade) => raridade switch
        {
            Raridade.UR => new Color(1f, 0.45f, 0.85f),
            Raridade.SR => Dourado,
            Raridade.R => new Color(0.36f, 0.68f, 1f),
            _ => new Color(0.62f, 0.66f, 0.72f)
        };

        public static RectTransform Caixa(Transform pai, string nome, float x, float y, float w, float h)
        {
            var objeto = new GameObject(nome, typeof(RectTransform)) { layer = pai.gameObject.layer };
            var rect = (RectTransform)objeto.transform;
            rect.SetParent(pai, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }

        public static Image Imagem(Transform pai, string nome, float x, float y, float w, float h, Sprite sprite, Color cor)
        {
            var imagem = Caixa(pai, nome, x, y, w, h).gameObject.AddComponent<Image>();
            imagem.sprite = sprite;
            imagem.color = cor;
            imagem.type = sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            imagem.raycastTarget = false;
            return imagem;
        }

        public static RectTransform Painel(Transform pai, string nome, float x, float y, float w, float h)
        {
            var fundo = Imagem(pai, nome, x, y, w, h, Cheio, Tom(0.55f, 0.12f, 0.92f));
            Imagem(fundo.transform, "Borda", 0f, 0f, w, h, Contorno, Tom(0.6f, 0.55f, 0.7f));
            return fundo.rectTransform;
        }

        public static TextMeshProUGUI Texto(Transform pai, string nome, float x, float y, float w, float h, string conteudo, float tamanho,
            HorizontalAlignmentOptions lado = HorizontalAlignmentOptions.Left, bool forte = false, Color? cor = null)
        {
            var texto = Caixa(pai, nome, x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
            texto.font = forte ? EstiloOmni.Atual.forte : EstiloOmni.Atual.texto;
            texto.fontSizeMax = tamanho;
            texto.fontSizeMin = tamanho * 0.7f;
            texto.enableAutoSizing = true;
            texto.overflowMode = TextOverflowModes.Ellipsis;
            texto.horizontalAlignment = lado;
            texto.verticalAlignment = VerticalAlignmentOptions.Middle;
            texto.color = cor ?? new Color(0.93f, 0.95f, 0.98f);
            texto.raycastTarget = false;
            texto.text = conteudo;
            return texto;
        }

        public static RectTransform Moeda(Transform pai, float x, float y, float lado)
        {
            var moeda = Imagem(pai, "Moeda", x, y, lado, lado, lado > 100f ? EstiloOmni.Atual.moedaGrande : EstiloOmni.Atual.moeda, Color.white);
            moeda.preserveAspect = true;
            return moeda.rectTransform;
        }

        /// <summary>Moeda e valor, centralizados no retangulo.</summary>
        public static void Valor(Transform pai, float x, float y, float w, float h, int valor, float tamanho, Color? cor = null)
        {
            var texto = Texto(pai, "Valor", x, y, w, h, valor.ToString("N0"), tamanho, HorizontalAlignmentOptions.Left, true, cor);
            var largura = Mathf.Min(texto.GetPreferredValues(texto.text, w, h).x, w - h);
            var inicio = x + (w - largura - tamanho * 1.35f) / 2f;
            Moeda(pai, inicio, y + (h - tamanho * 1.1f) / 2f, tamanho * 1.1f);
            texto.rectTransform.anchoredPosition = new Vector2(inicio + tamanho * 1.35f, -y);
            texto.rectTransform.sizeDelta = new Vector2(largura + 4f, h);
        }

        /// <summary>Faixa com o preco no pe de um item da tela de aparencia.</summary>
        public static GameObject Etiqueta(Transform item, int preco)
        {
            var faixa = Imagem(item, "Preco", 0f, 0f, 0f, 0f, Cheio, new Color(0f, 0f, 0f, 0.82f));
            var rect = faixa.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, 4f);
            rect.sizeDelta = new Vector2(-8f, 34f);
            Moeda(rect, 8f, 5f, 24f);
            var texto = Texto(rect, "Valor", 0f, 0f, 0f, 0f, preco.ToString("N0"), 23f, HorizontalAlignmentOptions.Center, true, Dourado);
            texto.rectTransform.anchorMin = Vector2.zero;
            texto.rectTransform.anchorMax = Vector2.one;
            texto.rectTransform.offsetMin = new Vector2(30f, 0f);
            texto.rectTransform.offsetMax = Vector2.zero;
            return faixa.gameObject;
        }

        public static void Barra(Transform pai, float x, float y, float w, float h, float parte)
        {
            Imagem(pai, "BarraFundo", x, y, w, h, Cheio, new Color(1f, 1f, 1f, 0.12f)).pixelsPerUnitMultiplier = 28f / h;
            if (parte > 0f)
                Imagem(pai, "Barra", x, y, Mathf.Max(h, w * Mathf.Clamp01(parte)), h, Cheio, Tom(0.75f, 1f)).pixelsPerUnitMultiplier = 28f / h;
        }

        public static BotaoKit Botao(Transform pai, string nome, float x, float y, float w, float h, Action acao, bool destaque = false)
        {
            var fundo = Imagem(pai, nome, x, y, w, h, Cheio, Color.white);
            fundo.raycastTarget = true;
            var botao = fundo.gameObject.AddComponent<BotaoKit>();
            botao.fundo = fundo;
            botao.borda = Imagem(fundo.transform, "Borda", 0f, 0f, w, h, Contorno, Color.white);
            botao.acao = acao;
            botao.destaque = destaque;
            botao.Pintar(0, 0f);
            return botao;
        }

        /// <summary>Campo de busca de uma linha.</summary>
        public static TMP_InputField Campo(Transform pai, string nome, float x, float y, float w, float h, string valor, string dica, Action<string> mudou)
        {
            var fundo = Imagem(pai, nome, x, y, w, h, Cheio, Tom(0.55f, 0.16f, 0.92f));
            Imagem(fundo.transform, "Borda", 0f, 0f, w, h, Contorno, Tom(0.6f, 0.6f, 0.7f));
            fundo.raycastTarget = true;
            // Desligado enquanto as partes sao ligadas: o campo procura o texto ao acordar.
            fundo.gameObject.SetActive(false);
            var area = Caixa(fundo.transform, "Area", 18f, 0f, w - 36f, h);
            area.gameObject.AddComponent<RectMask2D>();
            var texto = Texto(area, "Texto", 0f, 0f, w - 36f, h, valor, 24f);
            var apagado = Texto(area, "Dica", 0f, 0f, w - 36f, h, dica, 24f, HorizontalAlignmentOptions.Left, false, new Color(1f, 1f, 1f, 0.5f));
            texto.enableAutoSizing = false;
            texto.fontSize = 24f;
            var campo = fundo.gameObject.AddComponent<TMP_InputField>();
            campo.transition = Selectable.Transition.None;
            campo.navigation = new Navigation { mode = Navigation.Mode.None };
            (campo.targetGraphic, campo.textViewport, campo.textComponent, campo.placeholder) = (fundo, area, texto, apagado);
            (campo.pointSize, campo.richText, campo.characterLimit, campo.onFocusSelectAll, campo.restoreOriginalTextOnEscape) = (24f, false, 60, false, false);
            campo.customCaretColor = true;
            campo.caretColor = Color.white;
            campo.caretWidth = 2;
            campo.SetTextWithoutNotify(valor);
            campo.onValueChanged.AddListener(t => mudou(t));
            fundo.gameObject.SetActive(true);
            return campo;
        }

        public static BotaoKit BotaoTexto(Transform pai, string nome, float x, float y, float w, float h, string rotulo, Action acao, bool destaque = false)
        {
            var botao = Botao(pai, nome, x, y, w, h, acao, destaque);
            Texto(botao.transform, "Rotulo", 14f, 0f, w - 28f, h, rotulo, 27f, HorizontalAlignmentOptions.Center, true);
            return botao;
        }
    }

    public class BotaoKit : Selectable, IPointerClickHandler, ISubmitHandler
    {
        public Image fundo, borda;
        public Action acao;
        public bool destaque;
        int visual = -1;

        protected override void Awake()
        {
            base.Awake();
            transition = Transition.None;
        }

        public void OnPointerClick(PointerEventData dados)
        {
            if (dados.button == PointerEventData.InputButton.Left)
                Acionar();
        }

        public void OnSubmit(BaseEventData dados) => Acionar();

        void Acionar()
        {
            if (!IsActive() || !IsInteractable())
                return;
            MDPro3.AudioManager.PlaySE("SE_MENU_DECIDE");
            acao?.Invoke();
        }

        public override void OnPointerEnter(PointerEventData dados)
        {
            ElementoHome.PorTeclado = false;
            base.OnPointerEnter(dados);
        }

        public override void OnMove(AxisEventData dados)
        {
            ElementoHome.PorTeclado = true;
            var vizinho = GetComponentInParent<TelaBase>()?.Vizinho(this, dados.moveVector);
            if (vizinho != null)
                vizinho.Select();
        }

        protected override void DoStateTransition(SelectionState situacao, bool imediato)
        {
            if (!Application.isPlaying || fundo == null)
                return;
            Pintar(situacao switch
            {
                SelectionState.Highlighted => 1,
                SelectionState.Selected => ElementoHome.PorTeclado || Cursor.lockState == CursorLockMode.Locked ? 1 : 0,
                SelectionState.Pressed => 2,
                SelectionState.Disabled => 3,
                _ => 0
            }, imediato ? 0f : 0.14f);
        }

        public void Destacar(bool sim)
        {
            var antes = Mathf.Max(visual, 0);
            destaque = sim;
            visual = -1;
            Pintar(antes, 0.14f);
        }

        public void Pintar(int novo, float tempo)
        {
            if (novo == visual)
                return;
            visual = novo;
            var ativo = novo == 1 || novo == 2;
            Mudar(fundo, destaque ? Kit.Tom(0.85f, ativo ? 0.85f : 0.62f, novo == 3 ? 0.35f : 0.95f) : Kit.Tom(0.55f, ativo ? 0.34f : 0.16f, novo == 3 ? 0.5f : 0.92f), tempo);
            Mudar(borda, Kit.Tom(ativo ? 0.35f : 0.6f, ativo ? 1f : 0.6f, novo == 3 ? 0.3f : ativo ? 1f : 0.7f), tempo);
        }

        void Mudar(Image imagem, Color cor, float tempo)
        {
            imagem.DOKill();
            if (tempo <= 0f)
                imagem.color = cor;
            else
                imagem.DOColor(cor, tempo).SetLink(gameObject);
        }
    }
}
