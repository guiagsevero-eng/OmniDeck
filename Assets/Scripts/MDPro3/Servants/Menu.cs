using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using System.IO;
using MDPro3.Net;
using MDPro3.UI;
using UnityEngine.EventSystems;
using TMPro;
using DG.Tweening;
using OmniDeck.UI;
using UnityEngine.AddressableAssets;

namespace MDPro3
{
    public class Menu : Servant
    {
        [HideInInspector] public SelectionButton_MainMenu lastSelectedButton;
        private HomeTela home;
        public HomeTela Home => home;

        #region Servant
        public override void Initialize()
        {
            depth = 0;
            showLine = false;
            needExit = false;
            base.Initialize();
            
            showing = true;
            cg.alpha = 1f;
            cg.blocksRaycasts = true;
            CreateHome();

            UIManager.HideExitButton(0f);
            UIManager.HideLine(0f);
            Program.instance.currentServant = this;
            Program.instance.depth = 0;
            UIManager.ShowFPSHome();
            home.Mostrar();
        }
        protected override void ApplyShowArrangement(int preDepth)
        {
            base.ApplyShowArrangement(preDepth);
            home.Mostrar();
            UIManager.ShowFPSHome();
        }

        // A home ocupa a tela inteira: aparece e some sem deslizar, para nao mostrar a borda do fundo.
        protected override void Show_Uncover(int preDepth)
        {
            var window = transform.GetChild(0).GetComponent<RectTransform>();
            window.anchoredPosition3D = Vector3.zero;
            window.localEulerAngles = Vector3.zero;
            cg.alpha = 0f;
            cg.DOFade(1f, transitionTime);
        }
        protected override void Hide_Cover(int nextDepth)
        {
            cg.blocksRaycasts = false;
            cg.DOFade(0f, 0.2f);
        }

        private void CreateHome()
        {
            var window = transform.GetChild(0);
            foreach (Transform old in window)
                old.gameObject.SetActive(false);
            var prefab = Addressables.LoadAssetAsync<GameObject>("HomeOmniDeck").WaitForCompletion();
            home = HomeTela.Criar(prefab, window);
        }
        protected override void ApplyHideArrangement(int preDepth)
        {
            UIManager.ShowFPSRight();
            base.ApplyHideArrangement(preDepth);
            DOTween.To(v => { }, 0, 0, transitionTime).OnComplete(() =>
            {
                if (showing)
                    return;
                transform.GetChild(0).gameObject.SetActive(false);
                home.Ocultar();
            });
        }
        public override void PerFrameFunction()
        {
            if (showing)
            {
                if(NeedResponseInput())
                {
                    if (UserInput.WasCancelPressed)
                        OnReturn();

                    if (UserInput.WasLeftShoulderPressed)
                        home.Carrossel.Ir(home.Carrossel.Atual - 1);
                    else if (UserInput.WasRightShoulderPressed)
                        home.Carrossel.Ir(home.Carrossel.Atual + 1);
                }
            }
        }
        public override void SelectLastSelectable()
        {
            home.Focar();
        }

        #endregion

        #region Button Function
        public void OnSolo()
        {
            if(Program.exitOnReturn) 
                return;

            Program.instance.ShiftToServant(Program.instance.contraIA);
        }
        public void OnOnline()
        {
            if (Program.exitOnReturn)
                return;

            Program.instance.ShiftToServant(Program.instance.online);
        }
        public void OnPuzzle()
        {
            if (Program.exitOnReturn)
                return;

            Program.instance.ShiftToServant(Program.instance.puzzle);
        }
        public void OnReplay()
        {
            if (Program.exitOnReturn)
                return;

            Program.instance.ShiftToServant(Program.instance.replay);
        }
        public void OnCutin()
        {
            if (Program.exitOnReturn)
                return;

            Program.instance.ShiftToServant(Program.instance.cutin);
        }
        public void OnMate()
        {
            if (Program.exitOnReturn)
                return;

            Program.instance.ShiftToServant(Program.instance.mate);
        }
        public void OnEditDeck()
        {
            if (Program.exitOnReturn)
                return;

            Program.instance.selectDeck.SwitchCondition(SelectDeck.Condition.ForEdit);
            Program.instance.ShiftToServant(Program.instance.selectDeck);
        }
        public void OnSetting()
        {
            if (Program.exitOnReturn)
                return;

            Program.instance.ShiftToServant(Program.instance.setting);
        }
        public override void OnExit()
        {
            if (Program.exitOnReturn)
                return;

            List<string> selections = new ()
            {
                InterString.Get("确认退出"),
                InterString.Get("即将退出应用程序，@n是否确认？"),
                InterString.Get("确认"),
                InterString.Get("取消"),
                Config.stringYes
            };
            UIManager.ShowPopupYesOrNo(selections, Program.GameQuit, null);
        }
        #endregion
    }
}
