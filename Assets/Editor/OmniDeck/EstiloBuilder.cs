using OmniDeck.UI;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace OmniDeck.EditorTools
{
    /// <summary>Reune fontes e icones usados pelas telas montadas por codigo.</summary>
    public static class EstiloBuilder
    {
        const string Caminho = "Assets/OmniDeck/Resources/Estilo.asset";
        const string Fontes = "Assets/OmniDeck/UI/Fontes/";
        const string Icones = "Assets/OmniDeck/UI/Home/Sprites/";

        public static void Build()
        {
            var estilo = AssetDatabase.LoadAssetAtPath<EstiloOmni>(Caminho);
            if (estilo == null)
            {
                estilo = ScriptableObject.CreateInstance<EstiloOmni>();
                AssetDatabase.CreateAsset(estilo, Caminho);
            }
            estilo.titulo = Carregar<TMP_FontAsset>(Fontes + "Saira-ExpandedExtraBoldItalic SDF.asset");
            estilo.forte = Carregar<TMP_FontAsset>(Fontes + "NotoSans-SemiBold SDF.asset");
            estilo.texto = Carregar<TMP_FontAsset>(Fontes + "NotoSans-Regular SDF.asset");
            estilo.simbolo = Carregar<Sprite>(Icones + "02_topo/logo_simbolo.png");
            estilo.cartas = Carregar<Sprite>(Icones + "05_navegacao/ic_decks.png");
            estilo.seta = Carregar<Sprite>(Icones + "03_botoes/ic_seta.png");
            estilo.moeda = Carregar<Sprite>(HomeImporter.MoedasPath + "moeda_padrao.png");
            estilo.moedaGrande = Carregar<Sprite>(HomeImporter.MoedasPath + "Grande/moeda_padrao.png");
            EditorUtility.SetDirty(estilo);
            AssetDatabase.SaveAssets();
            Debug.Log("[Estilo] pronto");
        }

        static T Carregar<T>(string caminho) where T : Object
        {
            var recurso = AssetDatabase.LoadAssetAtPath<T>(caminho);
            if (recurso == null)
                throw new System.IO.FileNotFoundException(caminho);
            return recurso;
        }
    }
}
