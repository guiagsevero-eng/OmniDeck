using MDPro3;
using TMPro;
using UnityEngine;

namespace OmniDeck.UI
{
    /// <summary>Texto fixo da home. A chave no sistema de idiomas e o proprio texto em pt-BR, que tambem e o padrao.</summary>
    [RequireComponent(typeof(TextMeshProUGUI))]
    public class TextoHome : MonoBehaviour
    {
        public string chave;
        public bool corDoTema;

        void OnEnable()
        {
            Tema.Mudou += Atualizar;
            Atualizar();
        }

        void OnDisable() => Tema.Mudou -= Atualizar;

        public void Atualizar()
        {
            if (!Application.isPlaying)
                return;
            var texto = GetComponent<TextMeshProUGUI>();
            if (!string.IsNullOrEmpty(chave))
                texto.text = InterString.Get(chave);
            if (corDoTema)
                Pintar(texto);
        }

        public static void Pintar(TextMeshProUGUI texto)
        {
            if (Tema.Atual == null)
                return;
            if (!texto.enableVertexGradient)
                texto.color = Tema.Realce(0.75f);
            else
                texto.colorGradient = new VertexGradient(Tema.Realce(0.14f), Tema.Realce(0.14f), Tema.Realce(0.67f), Tema.Realce(0.67f));
        }
    }
}
