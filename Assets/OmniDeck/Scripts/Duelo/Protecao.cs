using System;
using System.Collections;
using MDPro3;
using UnityEngine;

namespace OmniDeck.Duelo
{
    /// <summary>Um efeito visual que falta nao pode parar o duelo.</summary>
    public static class Protecao
    {
        /// <summary>O carregador devolve um objeto vazio quando o pacote falta.</summary>
        public static bool Montado(this GameObject efeito, int filhos = 1) => efeito != null && efeito.transform.childCount >= filhos;

        public static void TirarFilho(this Transform pai, int indice)
        {
            if (pai != null && indice < pai.childCount)
                UnityEngine.Object.Destroy(pai.GetChild(indice).gameObject);
        }

        /// <summary>Uma excecao encerra a corrotina em silencio; aqui ela avisa quem depende do fim dela.</summary>
        public static IEnumerator Rodar(IEnumerator corrotina, Action<Exception> falhou)
        {
            while (true)
            {
                object passo;
                try
                {
                    if (!corrotina.MoveNext())
                        yield break;
                    passo = corrotina.Current;
                }
                catch (Exception e)
                {
                    falhou(e);
                    yield break;
                }
                yield return passo;
            }
        }
    }
}
