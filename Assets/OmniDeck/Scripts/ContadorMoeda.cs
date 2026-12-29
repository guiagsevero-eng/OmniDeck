using DG.Tweening;
using OmniDeck.Economia;
using TMPro;
using UnityEngine;

namespace OmniDeck.UI
{
    /// <summary>Saldo de uma moeda. Mostra um traco enquanto o saldo nao chega, nunca zero.</summary>
    public class ContadorMoeda : MonoBehaviour
    {
        public Moeda moeda;
        public TextMeshProUGUI texto, dicaTexto;
        public RectTransform icone;
        public GameObject dica;
        public ElementoHome clique;

        long? saldo;
        double visivel;
        bool destacado;

        void Awake()
        {
            if (clique != null)
                clique.Destacou += Destacar;
        }

        void OnDisable()
        {
            // Sair da tela no meio da contagem nao pode deixar um numero intermediario.
            Parar();
            Escrever(saldo);
        }

        /// <summary>Troca o saldo; com um saldo anterior na tela, conta ate o novo.</summary>
        public void Definir(long? novo)
        {
            var anterior = saldo;
            saldo = novo;
            if (anterior == novo && texto.text.Length > 0)
                return;
            Parar();
            if (anterior == null || novo == null || !isActiveAndEnabled || JanelaWindows.MovimentoReduzido)
            {
                Escrever(novo);
                return;
            }
            var ganhou = novo > anterior;
            var tempo = ganhou ? Moedas.Tempos.ganho : Moedas.Tempos.gasto;
            DOTween.To(() => visivel, v => { visivel = v; Pintar((long)v); }, (double)novo.Value, tempo).SetEase(Ease.OutCubic)
                .SetTarget(this).SetUpdate(true).SetLink(gameObject).OnComplete(() => Escrever(novo));
            if (ganhou)
                icone.DOScale(Moedas.Tempos.escalaIcone, tempo / 2f).SetLoops(2, LoopType.Yoyo).SetEase(Ease.InOutSine).SetUpdate(true).SetLink(gameObject);
        }

        void Parar()
        {
            this.DOKill();
            icone.DOKill();
            icone.localScale = Vector3.one;
        }

        /// <summary>Mostra um valor sem animar.</summary>
        public void Escrever(long? valor)
        {
            visivel = valor ?? 0;
            if (valor.HasValue)
                Pintar(valor.Value);
            else
                texto.text = "–";
            Destacar(destacado);
        }

        void Pintar(long valor) => texto.text = Moedas.Curto(moeda, valor);

        /// <summary>Com o numero abreviado, o mouse ou o foco mostra o valor exato.</summary>
        public void Destacar(bool ligado)
        {
            destacado = ligado;
            var valor = saldo ?? (long)visivel;
            var mostrar = ligado && Moedas.Abrevia(moeda, valor);
            dica.SetActive(mostrar);
            if (mostrar)
                dicaTexto.text = Moedas.Exato(valor);
        }
    }
}
