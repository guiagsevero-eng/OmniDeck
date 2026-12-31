using System.Linq;
using MDPro3;
using OmniDeck.Economia;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OmniDeck.Online
{
    /// <summary>Faixa no alto da tela: codigo da sala para convidar, conexao caindo e espera por quem caiu.</summary>
    public sealed class FaixaOnline : MonoBehaviour
    {
        RectTransform faixa;
        TextMeshProUGUI texto;
        BotaoKit copiar;

        void Montar()
        {
            var tela = new GameObject("FaixaOnline", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            tela.transform.SetParent(Program.instance.transform, false);
            var quadro = tela.GetComponent<Canvas>();
            quadro.renderMode = RenderMode.ScreenSpaceOverlay;
            quadro.sortingOrder = 500;
            var escala = tela.GetComponent<CanvasScaler>();
            escala.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            escala.referenceResolution = new Vector2(1920f, 1080f);
            escala.matchWidthOrHeight = 1f;
            faixa = Kit.Painel(tela.transform, "Faixa", 0f, 0f, 760f, 64f);
            faixa.anchorMin = faixa.anchorMax = faixa.pivot = new Vector2(0.5f, 1f);
            faixa.anchoredPosition = new Vector2(0f, -14f);
            texto = Kit.Texto(faixa, "Texto", 20f, 0f, 720f, 64f, string.Empty, 27f, HorizontalAlignmentOptions.Center, true);
            texto.richText = false;
            copiar = Kit.BotaoTexto(faixa, "Copiar", 548f, 6f, 200f, 52f, InterString.Get("Copiar código"), () =>
            {
                GUIUtility.systemCopyBuffer = Nuvem.Codigo;
                MessageManager.Toast(InterString.Get("Código copiado."));
            });
        }

        void Update()
        {
            var (dizer, comBotao) = Agora();
            if (faixa == null)
            {
                if (dizer == null)
                    return;
                Montar();
            }
            faixa.gameObject.SetActive(dizer != null);
            if (dizer == null)
                return;
            if (texto.text != dizer)
                texto.text = dizer;
            if (copiar.gameObject.activeSelf != comBotao)
            {
                copiar.gameObject.SetActive(comBotao);
                texto.rectTransform.sizeDelta = new Vector2(comBotao ? 520f : 720f, 64f);
            }
        }

        static (string, bool) Agora()
        {
            if (!Nuvem.NaSala)
                return (null, false);
            if (Nuvem.Reconectando)
                return (InterString.Get("Conexão perdida. Voltando... [?] s", Nuvem.Restam.ToString()), false);
            if (Program.instance.room.showing)
                return (InterString.Get("Código da sala: [?]", Nuvem.Codigo), true);
            if (Nuvem.Ausentes.Count == 0 || Program.instance.room.duelEnded)
                return (null, false);
            var (nome, ate) = Nuvem.Ausentes.Values.First();
            return (InterString.Get("[?] caiu. Esperando a volta: ", nome) + Mathf.Max(0, Mathf.CeilToInt(ate - Time.realtimeSinceStartup)) + " s", false);
        }
    }
}
