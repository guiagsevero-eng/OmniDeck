using System;
using OmniDeck.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OmniDeck.Acesso
{
    /// <summary>Base de login e carregamento: foco em ordem fixa, Tab, setas e controle, e botoes da janela.</summary>
    public abstract class TelaAcesso : MonoBehaviour, ITelaOmni
    {
        public RectTransform palco;
        [Tooltip("Ordem do Tab.")] public Selectable[] ordem;
        public GameObject minimizar, maximizar;

        public event Action<string> Acao;

        public RectTransform Area => palco;
        public ElementoHome Ultimo { get; set; }

        FullScreenMode? modo;
        GameObject focoAnterior;

        public void Acionar(ElementoHome elemento) => Pedir(elemento.acao);

        protected void Pedir(string acao)
        {
            switch (acao)
            {
                case "janela_minimizar": JanelaWindows.Minimizar(); break;
                case "janela_maximizar": JanelaWindows.Maximizar(); break;
                case "janela_fechar": Application.Quit(); break;
                default: Acao?.Invoke(acao); break;
            }
        }

        public Selectable Vizinho(ElementoHome origem, Vector2 direcao) => Seguinte(origem, direcao.y < -0.5f || direcao.x > 0.5f ? 1 : -1);

        protected Selectable Seguinte(Selectable origem, int passo)
        {
            var inicio = Array.IndexOf(ordem, origem);
            if (inicio < 0)
                inicio = passo > 0 ? -1 : 0;
            for (var i = 1; i <= ordem.Length; i++)
            {
                var candidato = ordem[((inicio + passo * i) % ordem.Length + ordem.Length) % ordem.Length];
                if (candidato.IsActive() && candidato.IsInteractable())
                    return candidato;
            }
            return null;
        }

        public static void Focar(Selectable alvo)
        {
            if (alvo == null || EventSystem.current == null)
                return;
            EventSystem.current.SetSelectedGameObject(null);
            EventSystem.current.SetSelectedGameObject(alvo.gameObject);
        }

        protected virtual void Update()
        {
            if (modo != Screen.fullScreenMode)
            {
                modo = Screen.fullScreenMode;
                if (minimizar != null)
                {
                    minimizar.SetActive(!JanelaWindows.Exclusiva);
                    maximizar.SetActive(!JanelaWindows.Exclusiva);
                }
                JanelaWindows.AjustarBorda();
            }
            if (EventSystem.current == null)
                return;
            var focado = EventSystem.current.currentSelectedGameObject;
            var teclado = Keyboard.current;
            if (teclado != null && teclado.tabKey.wasPressedThisFrame)
            {
                ElementoHome.PorTeclado = true;
                Focar(Seguinte(focado != null ? focado.GetComponent<Selectable>() : null, teclado.shiftKey.isPressed ? -1 : 1));
            }
            // Depois de um clique no vazio, o controle e as setas precisam de um ponto de partida.
            else if ((focado == null || !focado.activeInHierarchy) && (Direcional(Gamepad.current) || teclado != null && (teclado.upArrowKey.wasPressedThisFrame || teclado.downArrowKey.wasPressedThisFrame)))
            {
                ElementoHome.PorTeclado = true;
                Focar(Seguinte(null, 1));
            }
        }

        // Em edicao, o campo de texto segura as setas. Aqui cima e baixo saem dele, com teclado ou controle.
        void LateUpdate()
        {
            var atual = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (atual != null && atual == focoAnterior && atual.TryGetComponent<TMPro.TMP_InputField>(out var campo) && campo.interactable)
            {
                var controle = Gamepad.current;
                var teclado = Keyboard.current;
                var passo = teclado != null && teclado.downArrowKey.wasPressedThisFrame || controle != null && (controle.dpad.down.wasPressedThisFrame || controle.leftStick.down.wasPressedThisFrame) ? 1
                    : teclado != null && teclado.upArrowKey.wasPressedThisFrame || controle != null && (controle.dpad.up.wasPressedThisFrame || controle.leftStick.up.wasPressedThisFrame) ? -1 : 0;
                if (passo != 0)
                {
                    ElementoHome.PorTeclado = true;
                    Focar(Seguinte(campo, passo));
                }
            }
            focoAnterior = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        }

        static bool Direcional(Gamepad controle) =>
            controle != null && (controle.dpad.up.wasPressedThisFrame || controle.dpad.down.wasPressedThisFrame || controle.leftStick.up.wasPressedThisFrame || controle.leftStick.down.wasPressedThisFrame);
    }
}
