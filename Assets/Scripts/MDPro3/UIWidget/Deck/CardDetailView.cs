using MDPro3.YGOSharp;
using OmniDeck.Economia;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using YgomSystem.ElementSystem;

namespace MDPro3.UI
{
    public class CardDetailView : UIWidgetCardBase
    {
        #region Elements

        private const string LABEL_CG_CONTENT = "Content";
        private CanvasGroup m_Content;
        protected CanvasGroup Content =>
            m_Content = m_Content != null ? m_Content 
            : Manager.GetElement<CanvasGroup>(LABEL_CG_CONTENT);

        private const string LABEL_SBN_CARD = "CardArea/ButtonCard";
        private SelectionButton m_ButtonCard;
        protected SelectionButton ButtonCard =>
            m_ButtonCard = m_ButtonCard != null ? m_ButtonCard
            : Manager.GetNestedElement<SelectionButton>(LABEL_SBN_CARD);

        #endregion

        protected override void Awake()
        {
            base.Awake();
            pendulumTextNeedSplit = false;

            Content.alpha = 0f;
            Content.blocksRaycasts = false;

            ButtonCard.SetClickEvent(ShowCardDetail);
        }

        public void ShowCard(Card data)
        {
            Content.alpha = 1f;
            Content.blocksRaycasts = true;

            SetCardData(data);
        }

        // Clicar no card mostra em quais boosters ele sai; escolher um abre a loja nele.
        public void ShowCardDetail()
        {
            var boosters = Colecao.Onde(Card.Id);
            if (boosters.Count == 0)
            {
                MessageManager.Toast(InterString.Get("Este card ainda não sai em nenhum booster."));
                return;
            }
            var opcoes = new List<string> { InterString.Get("Boosters com [?]", Card.Name), string.Empty };
            opcoes.AddRange(boosters.Select(b => $"{b.codigo} · {b.nome}"));
            UIManager.ShowPopupSelection(opcoes, () =>
            {
                var texto = UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject.GetComponent<SelectionButton>().GetButtonText();
                var escolhido = boosters.FirstOrDefault(b => $"{b.codigo} · {b.nome}" == texto);
                if (escolhido != null)
                    Program.instance.deckEditor.IrParaLoja(escolhido);
            });
        }

        public override void SetCardCount()
        {
            base.SetCardCount();
            MostrarPosse();
        }

        private TextMeshProUGUI posse;

        private void MostrarPosse()
        {
            if (Card == null)
                return;
            var tenho = Colecao.Tenho(Card.Id);
            Colecao.Marcar(ImageCard, tenho == 0);
            if (posse == null)
            {
                var faixa = new GameObject("Posse", typeof(RectTransform), typeof(Image)) { layer = gameObject.layer };
                var rect = (RectTransform)faixa.transform;
                rect.SetParent(ImageCard.transform, false);
                rect.anchorMin = rect.anchorMax = new Vector2(1f, 0f);
                rect.pivot = Vector2.zero;
                rect.sizeDelta = new Vector2(222f, 68f);
                rect.anchoredPosition = new Vector2(14f, 0f);
                var fundo = faixa.GetComponent<Image>();
                fundo.sprite = OmniDeck.Economia.Kit.Cheio;
                fundo.type = Image.Type.Sliced;
                fundo.color = Color.white;
                var botao = faixa.AddComponent<Button>();
                var cores = botao.colors;
                cores.normalColor = cores.selectedColor = new Color(0f, 0f, 0f, 0.7f);
                cores.highlightedColor = OmniDeck.Economia.Kit.Tom(0.6f, 0.4f);
                cores.pressedColor = OmniDeck.Economia.Kit.Tom(0.7f, 0.25f);
                botao.colors = cores;
                botao.navigation = new Navigation { mode = Navigation.Mode.None };
                botao.onClick.AddListener(ShowCardDetail);
                posse = OmniDeck.Economia.Kit.Texto(rect, "Texto", 0f, 0f, 0f, 68f, string.Empty, 21f, HorizontalAlignmentOptions.Center, true);
                var area = posse.rectTransform;
                area.anchorMin = Vector2.zero;
                area.anchorMax = Vector2.one;
                area.offsetMin = area.offsetMax = Vector2.zero;
            }
            posse.text = InterString.Get("Você tem [?] · Onde conseguir", tenho.ToString()).Replace(" · ", "\n");
        }


    }
}