using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MDPro3.UI 
{
    public class PopupDuelSelection : PopupDuel
    {
        [Header("Popup Duel Select Reference")]
        public ScrollRect scrollRect;
        public GameObject item;
        public RectTransform baseRect;
        public List<int> responses;
        /// <summary>Quantas opcoes o motor espera de uma vez; a resposta junta todas.</summary>
        public int quantas = 1;
        readonly List<int> marcadas = new List<int>();

        public override void InitializeSelections()
        {
            base.InitializeSelections();
            Program.instance.currentServant.returnAction = null;
            for (int i = 1; i < selections.Count; i++)
            {
                GameObject newSelection = Instantiate(item);
                newSelection.transform.SetParent(scrollRect.content, false);
                newSelection.transform.GetChild(0).GetChild(0).GetComponent<Text>().text = selections[i];
                var resposta = responses[i - 1];
                var botao = newSelection.transform.GetChild(0).GetComponent<Button>();
                botao.onClick.AddListener(() =>
                {
                    if (quantas > 1)
                        Marcar(resposta, botao);
                    else
                        Escolher(resposta);
                });
                newSelection.GetComponent<RectTransform>().anchoredPosition = new Vector2(0, -20 - 90 * (i - 1));
            }
            quantas = Mathf.Min(quantas, responses.Count);
            MostrarQuantas();
            scrollRect.content.sizeDelta = new Vector2(scrollRect.content.sizeDelta.x, 25 + (selections.Count - 1) * 90);
            baseRect.sizeDelta = new Vector2(baseRect.sizeDelta.x,
                scrollRect.content.sizeDelta.y + 50 > 800 ?
                800 :
                scrollRect.content.sizeDelta.y + 50
                );
        }

        // Vale so o primeiro clique: a janela ainda recebe cliques enquanto desce.
        bool escolheu;

        void MostrarQuantas()
        {
            if (quantas > 1)
                title.text = $"{selections[0]} ({marcadas.Count}/{quantas})";
        }

        // Clicar outra vez desmarca. Ao chegar na quantidade pedida, a resposta vai.
        void Marcar(int resposta, Button botao)
        {
            if (escolheu)
                return;
            var marcou = !marcadas.Remove(resposta);
            if (marcou)
                marcadas.Add(resposta);
            botao.transform.GetChild(0).GetComponent<Text>().color = marcou ? CorMarcada : Color.white;
            botao.targetGraphic.color = marcou ? CorMarcada : Color.white;
            MostrarQuantas();
            if (marcadas.Count < quantas)
            {
                AudioManager.PlaySE("SE_DUEL_SELECT");
                return;
            }
            var todas = 0;
            foreach (var m in marcadas)
                todas |= m;
            Escolher(todas);
        }

        static readonly Color CorMarcada = new Color(1f, 0.8f, 0.3f);

        void Escolher(int resposta)
        {
            if (escolheu)
                return;
            escolheu = true;
            AudioManager.PlaySE("SE_DUEL_DECIDE");
            if (resposta != -233) // -233: desistir de ativar
            {
                var binaryMaster = new BinaryMaster();
                binaryMaster.writer.Write(resposta);
                Program.instance.ocgcore.SendReturn(binaryMaster.Get());
            }
            Hide();
        }
    }

}

