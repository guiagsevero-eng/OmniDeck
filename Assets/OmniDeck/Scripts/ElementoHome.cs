using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OmniDeck.UI
{
    /// <summary>O que uma tela precisa oferecer aos seus elementos clicaveis.</summary>
    public interface ITelaOmni
    {
        RectTransform Area { get; }
        ElementoHome Ultimo { get; set; }
        void Acionar(ElementoHome elemento);
        Selectable Vizinho(ElementoHome origem, Vector2 direcao);
    }

    /// <summary>Elemento clicavel da home, do login e do carregamento. Mouse, teclado e controle passam pelos mesmos estados.</summary>
    public class ElementoHome : Selectable, IPointerClickHandler, ISubmitHandler, ICanvasRaycastFilter
    {
        public enum Tipo { Botao, Navegacao, Icone, Banner, Ponto, Link, Troca }

        const float Tempo = 0.16f;

        public Tipo tipo;
        public string acao;
        public bool focavel = true;
        [Tooltip("Poligono clicavel em coordenadas do Palco. Vazio: o retangulo inteiro.")]
        public Vector2[] area;
        public Sprite normal, hover, pressionado, desativado;
        public Image estado, estadoDestino, brilhoHover;
        public RectTransform icone, seta;
        [Tooltip("Texto sublinhado no hover e no foco (tipo Link).")]
        public TMPro.TextMeshProUGUI rotulo;

        /// <summary>O foco so aparece quando quem navega e o teclado ou o controle.</summary>
        public static bool PorTeclado;

        /// <summary>Avisa quando o mouse ou o foco chega (true) ou sai (false).</summary>
        public event System.Action<bool> Destacou;

        ITelaOmni tela;
        Vector2 iconeInicial, setaInicial;
        int visual = -1;

        public Vector2 Centro { get; private set; }

        protected override void Awake()
        {
            base.Awake();
            transition = Transition.None;
            if (!Application.isPlaying)
                return;
            tela = GetComponentInParent<ITelaOmni>(true);
            if (icone != null) iconeInicial = icone.anchoredPosition;
            if (seta != null) setaInicial = seta.anchoredPosition;
        }

        public void MedirCentro(RectTransform palco)
        {
            var retangulo = (RectTransform)transform;
            Centro = palco.InverseTransformPoint(retangulo.TransformPoint(retangulo.rect.center));
        }

        public bool IsRaycastLocationValid(Vector2 ponto, Camera camera)
        {
            if (area == null || area.Length < 3 || tela == null)
                return true;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(tela.Area, ponto, camera, out var local);
            var p = new Vector2(local.x + tela.Area.rect.width / 2f, tela.Area.rect.height / 2f - local.y);
            var dentro = false;
            for (int i = 0, j = area.Length - 1; i < area.Length; j = i++)
                if (area[i].y > p.y != area[j].y > p.y &&
                    p.x < (area[j].x - area[i].x) * (p.y - area[i].y) / (area[j].y - area[i].y) + area[i].x)
                    dentro = !dentro;
            return dentro;
        }

        public void OnPointerClick(PointerEventData dados)
        {
            if (dados.button == PointerEventData.InputButton.Left)
                Acionar();
        }

        public void OnSubmit(BaseEventData dados)
        {
            DoStateTransition(SelectionState.Pressed, false);
            DOVirtual.DelayedCall(Tempo, () => { if (this != null) DoStateTransition(currentSelectionState, false); });
            Acionar();
        }

        void Acionar()
        {
            if (IsActive() && IsInteractable())
                tela.Acionar(this);
        }

        public override void OnPointerEnter(PointerEventData dados)
        {
            PorTeclado = false;
            base.OnPointerEnter(dados);
        }

        public override void OnMove(AxisEventData dados)
        {
            PorTeclado = true;
            var vizinho = tela.Vizinho(this, dados.moveVector);
            if (vizinho != null)
                vizinho.Select();
        }

        public override void OnSelect(BaseEventData dados)
        {
            base.OnSelect(dados);
            if (tela != null && focavel)
                tela.Ultimo = this;
        }

        protected override void DoStateTransition(SelectionState situacao, bool imediato)
        {
            if (!Application.isPlaying || tela == null)
                return;
            var novo = situacao switch
            {
                SelectionState.Highlighted => 1,
                SelectionState.Selected => PorTeclado || Cursor.lockState == CursorLockMode.Locked ? 1 : 0,
                SelectionState.Pressed => 2,
                SelectionState.Disabled => 3,
                _ => 0
            };
            if (novo == visual)
                return;
            var primeiro = visual < 0;
            visual = novo;
            Mostrar(novo, imediato || primeiro ? 0f : Tempo);
            Destacou?.Invoke(novo == 1 || novo == 2);
        }

        void Mostrar(int novo, float tempo)
        {
            switch (tipo)
            {
                case Tipo.Botao:
                    Fundir(novo == 1 ? hover : novo == 2 ? pressionado : novo == 3 ? desativado : normal, tempo);
                    Escalar(transform, novo == 1 ? 1.015f : novo == 2 ? 0.985f : 1f, tempo);
                    Mover(seta, setaInicial + new Vector2(novo == 1 ? 6f : 0f, 0f), tempo);
                    break;
                case Tipo.Troca:
                    Fundir(novo == 1 ? hover : novo == 2 ? pressionado : novo == 3 ? desativado : normal, tempo);
                    break;
                case Tipo.Navegacao:
                    Acender(novo == 1 || novo == 2 ? 1f : 0f, tempo);
                    Mover(icone, iconeInicial + new Vector2(0f, novo == 1 ? 6f : novo == 2 ? 2f : 0f), tempo);
                    Escalar(icone, novo == 2 ? 0.97f : 1f, tempo);
                    break;
                case Tipo.Link:
                    if (rotulo != null)
                        rotulo.fontStyle = novo == 1 || novo == 2 ? TMPro.FontStyles.Underline : TMPro.FontStyles.Normal;
                    Escalar(icone, novo == 1 ? 1.15f : novo == 2 ? 0.92f : 1f, tempo);
                    break;
                case Tipo.Icone:
                    Acender(novo == 1 ? 0.35f : 0f, tempo);
                    Escalar(transform, novo == 2 ? 0.92f : 1f, tempo);
                    break;
            }
        }

        // Duas imagens sobrepostas: a de destino aparece por cima e depois assume o lugar da outra.
        void Fundir(Sprite sprite, float tempo)
        {
            estadoDestino.DOKill();
            if (estadoDestino.color.a > 0.5f)
                estado.sprite = estadoDestino.sprite;
            estadoDestino.color = new Color(1f, 1f, 1f, 0f);
            if (estado.sprite == sprite)
                return;
            if (tempo <= 0f)
            {
                estado.sprite = sprite;
                return;
            }
            estadoDestino.sprite = sprite;
            estadoDestino.DOFade(1f, tempo).SetEase(Ease.OutCubic).SetLink(gameObject).OnComplete(() =>
            {
                estado.sprite = sprite;
                estadoDestino.color = new Color(1f, 1f, 1f, 0f);
            });
        }

        void Acender(float alfa, float tempo)
        {
            if (brilhoHover == null)
                return;
            brilhoHover.DOKill();
            brilhoHover.DOFade(alfa, tempo).SetLink(gameObject);
        }

        void Escalar(Transform alvo, float escala, float tempo)
        {
            if (alvo == null)
                return;
            DOTween.Kill(alvo, "escala");
            alvo.DOScale(escala, tempo).SetEase(Ease.OutCubic).SetId("escala").SetTarget(alvo).SetLink(gameObject);
        }

        void Mover(RectTransform alvo, Vector2 posicao, float tempo)
        {
            if (alvo == null)
                return;
            DOTween.Kill(alvo, "posicao");
            alvo.DOAnchorPos(posicao, tempo).SetEase(Ease.OutCubic).SetId("posicao").SetTarget(alvo).SetLink(gameObject);
        }
    }
}
