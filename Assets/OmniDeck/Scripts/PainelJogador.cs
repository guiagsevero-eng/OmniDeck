using System.Collections;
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
            Program.instance.StartCoroutine(CarregarFoto());
        }

        IEnumerator CarregarFoto()
        {
            var personagem = Perfil.Personagens.Rosto(Economia.Conta.Atual.personagem);
            if (personagem != null)
            {
                foto.sprite = personagem;
                foto.enabled = true;
                yield break;
            }
            var carga = Program.items.LoadConcreteItemIconAsync(Config.Get("DuelFace0", Program.items.faces[0].id.ToString()), Items.ItemType.Face, 0);
            while (carga.MoveNext())
                yield return null;
            if (foto == null)
                yield break;
            foto.sprite = carga.Current;
            foto.enabled = carga.Current != null;
        }
    }
}
