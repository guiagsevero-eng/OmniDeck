using MDPro3.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MDPro3.UI
{
    public class SelectionToggle_Setting : SelectionToggle
    {
        [SerializeField] private ScrollRect scrollRect;

        // Item da lista que abre outra tela em vez de mostrar uma pagina de opcoes.
        private System.Action atalho;
        public RectTransform Conteudo => scrollRect.content;

        public void SetTexto(string texto)
        {
            foreach (var rotulo in GetComponentsInChildren<TMPro.TMP_Text>(true))
                rotulo.text = texto;
        }

        public void SetAtalho(string texto, System.Action acao)
        {
            atalho = acao;
            toggleWhenSelected = false;
            SetTexto(texto);
        }

        protected override void OnClick()
        {
            if (atalho == null)
                base.OnClick();
            else
            {
                AudioManager.PlaySE(SoundLabelClick);
                atalho();
            }
        }

        protected override void Awake()
        {
            base.Awake();

            exclusiveToggle = true;
            canToggleOffSelf = false;
            toggleWhenSelected = true;
        }

        protected override void CallToggleOnEvent()
        {
            base.CallToggleOnEvent();
            if (!scrollRect.gameObject.activeSelf)
            {
                scrollRect.gameObject.SetActive(true);
                ScrollRectToTop();
            }

            Program.instance.setting.lastSelectedToggle = this;
        }

        protected override void CallToggleOffEvent()
        {
            base.CallToggleOffEvent();
            scrollRect.gameObject.SetActive(false);
        }

        protected override void OnSubmit()
        {
            if (atalho != null)
            {
                OnClick();
                return;
            }
            base.OnSubmit();
            EventSystem.current.SetSelectedGameObject(scrollRect.content.GetChild(0).gameObject);
        }

        public void ScrollRectToTop()
        {
            scrollRect.verticalScrollbar.value = 1f;
        }
    }
}
