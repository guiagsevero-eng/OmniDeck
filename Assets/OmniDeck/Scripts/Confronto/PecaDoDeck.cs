using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace OmniDeck.Confronto
{
    /// <summary>
    /// A peca da lista de decks, tirada do proprio item da lista: a caixa com as 3 cartas ja levantadas, como fica no deck selecionado.
    /// </summary>
    public static class PecaDoDeck
    {
        // Levantada, a carta do meio comeca 22 abaixo do topo do item, e a caixa termina em 226.
        const float Largura = 264f, Altura = 204f, Topo = 22f, Subida = 10f;

        /// <summary>Monta a peca com esta altura, no alto e a esquerda da area. Devolve a caixa e as 3 cartas, ainda sem imagem.</summary>
        public static (Image caixa, RawImage[] cartas) Criar(GameObject itemDaLista, RectTransform area, float altura)
        {
            var escala = altura / Altura;
            // Longe da lista, os componentes dela nao podem ligar: a copia nasce desligada e fica so com as imagens.
            var ligada = area.gameObject.activeSelf;
            area.gameObject.SetActive(false);
            var peca = (RectTransform)Object.Instantiate(itemDaLista.transform.Find("Body/DeckCaseIcon"), area);
            foreach (var parte in peca.GetComponentsInChildren<MonoBehaviour>(true).Where(m => !(m is Graphic)))
                Object.DestroyImmediate(parte);
            peca.name = "peca";
            (peca.anchorMin, peca.anchorMax, peca.pivot) = (new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 1f));
            peca.anchoredPosition = new Vector2(Largura / 2f, Topo) * escala;
            peca.localScale = Vector3.one * escala;

            foreach (var grafico in peca.GetComponentsInChildren<Graphic>(true))
                grafico.raycastTarget = false;
            var cartas = new RawImage[3];
            for (var i = 0; i < cartas.Length; i++)
            {
                var lugar = peca.Find("CardPos" + i);
                lugar.GetComponent<CanvasGroup>().alpha = 1f;
                cartas[i] = lugar.Find("CardImage" + i).GetComponent<RawImage>();
                cartas[i].rectTransform.anchoredPosition3D = new Vector3(0f, Subida, 0f);
                cartas[i].rectTransform.localRotation = Quaternion.identity;
            }
            var caixa = peca.Find("DeckImageGroup/DeckImage").GetComponent<Image>();
            caixa.enabled = false;
            area.gameObject.SetActive(ligada);
            return (caixa, cartas);
        }

        public static float LarguraPara(float altura) => altura * Largura / Altura;
    }
}
