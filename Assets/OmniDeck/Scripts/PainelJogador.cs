using MDPro3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OmniDeck.UI
{
    /// <summary>Nome, avatar e saldo do perfil. O jogo nao tem nivel nem XP.</summary>
    public class PainelJogador : MonoBehaviour
    {
        public TextMeshProUGUI nome, nivel;
        public Image xpFundo, xp, foto;

        public void Atualizar()
        {
            nome.text = Config.Get("DuelPlayerName0", "@ui");
            if (string.IsNullOrWhiteSpace(nome.text))
                nome.text = InterString.Get("Duelista");
            xpFundo.enabled = xp.enabled = false;
            nivel.text = InterString.Get("[?] Omnis", Economia.Conta.Atual.moedas.ToString("N0"));
            nivel.color = Economia.Kit.Dourado;
            foto.sprite = Perfil.Personagens.Rosto(Perfil.Personagens.Atual);
            foto.enabled = foto.sprite != null;
        }
    }
}
