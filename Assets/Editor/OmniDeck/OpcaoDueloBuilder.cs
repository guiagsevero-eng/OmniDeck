using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace OmniDeck.EditorTools
{
    /// <summary>Monta o botao da janela de escolha de efeito. A janela apontava para um prefab que nao existe no projeto base.</summary>
    public static class OpcaoDueloBuilder
    {
        const string Janela = "Assets/Prefabs/PopupDuelSelection.prefab", Modelo = "Assets/Prefabs/PopupDuelYesOrNo.prefab", Item = "Assets/Prefabs/PopupDuelSelectionItem.prefab";

        public static void Build()
        {
            var origem = PrefabUtility.LoadPrefabContents(Modelo);
            var raiz = new GameObject("PopupDuelSelectionItem", typeof(RectTransform)) { layer = 9 };
            GameObject item;
            try
            {
                Colocar((RectTransform)raiz.transform, new Vector2(.5f, 1f), new Vector2(.5f, 1f), new Vector2(.5f, 1f), new Vector2(860f, 80f));
                Transform achado = null;
                foreach (var t in origem.GetComponentsInChildren<Transform>(true))
                    if (t.name == "ButtonCancel")
                        achado = t;
                var botao = Object.Instantiate(achado.gameObject, raiz.transform, false);
                botao.name = "Button";
                botao.GetComponent<Button>().onClick = new Button.ButtonClickedEvent();
                Colocar((RectTransform)botao.transform, Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero);
                var texto = botao.transform.GetChild(0).GetComponent<Text>();
                texto.text = string.Empty;
                texto.resizeTextForBestFit = true; // descricoes longas diminuem ate caber em duas linhas
                texto.resizeTextMinSize = 14;
                texto.resizeTextMaxSize = 25;
                Colocar(texto.rectTransform, Vector2.zero, Vector2.one, new Vector2(.5f, .5f), new Vector2(-70f, -14f));
                item = PrefabUtility.SaveAsPrefabAsset(raiz, Item);
            }
            finally
            {
                Object.DestroyImmediate(raiz);
                PrefabUtility.UnloadPrefabContents(origem);
            }

            var janela = PrefabUtility.LoadPrefabContents(Janela);
            janela.GetComponent<MDPro3.UI.PopupDuelSelection>().item = item;
            PrefabUtility.SaveAsPrefabAsset(janela, Janela);
            PrefabUtility.UnloadPrefabContents(janela);
            AssetDatabase.SaveAssets();
            Debug.Log("[Home] opcao do duelo montada: " + (AssetDatabase.LoadAssetAtPath<GameObject>(Janela).GetComponent<MDPro3.UI.PopupDuelSelection>().item != null));
        }

        static void Colocar(RectTransform r, Vector2 min, Vector2 max, Vector2 pivo, Vector2 tamanho)
        {
            r.anchorMin = min;
            r.anchorMax = max;
            r.pivot = pivo;
            r.anchoredPosition = Vector2.zero;
            r.sizeDelta = tamanho;
        }
    }
}
