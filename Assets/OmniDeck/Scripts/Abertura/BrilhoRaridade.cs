using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace OmniDeck.Decks
{
    /// <summary>Luzes da cena: brilho atras de cada carta (gira ou pulsa), escurecer, clarao com limite de seguranca e tremor.</summary>
    public sealed class BrilhoRaridade
    {
        const float Lado = 640f, ClaraoMs = 620f, /* somada, a luz pesa mais que no modelo */ Forca = 0.95f, TremorMs = 420f, PulsoMs = 2600f;

        public sealed class Halo
        {
            readonly RectTransform raiz;
            readonly Image imagem;
            Movimento lugar;
            Valor forca;
            float girosPorMinuto, tempo;
            bool calmo;

            public bool EmUso => raiz.gameObject.activeSelf;
            public RectTransform Raiz => raiz;

            internal Halo(PecasEditor pecas, Transform pai)
            {
                raiz = (RectTransform)new GameObject("brilho", typeof(RectTransform)) { layer = pai.gameObject.layer }.transform;
                raiz.SetParent(pai, false);
                raiz.sizeDelta = Vector2.one * Lado;
                imagem = new GameObject("desenho", typeof(RectTransform)) { layer = pai.gameObject.layer }.AddComponent<Image>();
                imagem.rectTransform.SetParent(raiz, false);
                imagem.rectTransform.sizeDelta = Vector2.one * Lado;
                imagem.material = pecas.soma;
                imagem.raycastTarget = false;
                Guardar();
            }

            internal void Usar(Sprite desenho, float giros, bool semMovimento)
            {
                imagem.sprite = desenho;
                (girosPorMinuto, calmo, tempo) = (giros, semMovimento, 0f);
                forca.Ja(0f);
                raiz.gameObject.SetActive(true);
            }

            public void Guardar() => raiz.gameObject.SetActive(false);

            /// <summary>Nasce pequeno no lugar e cresce ate o tamanho pedido, em pontos.</summary>
            public void Acender(Vector2 pos, float tamanho, float comeco, float opacidade, float ms)
            {
                lugar.Ja(pos, comeco / Lado);
                forca.Ja(0f);
                Ir(pos, tamanho, opacidade, ms);
            }

            public void Ir(Vector2 pos, float tamanho, float opacidade, float ms)
            {
                lugar.Ir(pos, tamanho / Lado, calmo ? 0f : ms, Curva.Brilho);
                forca.Ir(opacidade, 350f, Curva.Suave);
            }

            public void Apagar() => forca.Ir(0f, 350f, Curva.Suave);

            public void Assentar()
            {
                lugar.Assentar();
                forca.Assentar();
                Avancar(0f);
            }

            internal void Avancar(float ms)
            {
                if (!EmUso)
                    return;
                tempo += ms;
                lugar.Avancar(ms);
                forca.Avancar(ms);
                lugar.Aplicar(raiz);
                var pulso = girosPorMinuto == 0f && !calmo ? Curva.IrEVoltar.Em(Mathf.PingPong(tempo / (PulsoMs / 2f), 1f)) : 0f;
                imagem.rectTransform.localScale = Vector3.one * (1f + 0.05f * pulso);
                imagem.rectTransform.localEulerAngles = new Vector3(0f, 0f, calmo ? 0f : -girosPorMinuto * 6f * tempo / 1000f);
                imagem.color = new Color(1f, 1f, 1f, Forca * forca.Atual * (1f - 0.14f * pulso));
            }
        }

        readonly PecasEditor pecas;
        readonly Transform camada;
        readonly RectTransform tremido;
        readonly Image escuro, clarao;
        readonly List<Halo> halos = new List<Halo>();
        readonly System.Random acaso = new System.Random();
        Valor sombra;
        float claraoT = ClaraoMs, claraoForca, desdeClarao = float.PositiveInfinity, tremorT = TremorMs, tremorPx;

        public bool Calmo { get; set; } = MovimentoReduzido.Ligado;
        public float Sombra => sombra.Atual;
        public bool Tremendo => tremorT < TremorMs;
        public float Clareando => clarao.color.a;

        /// <param name="tremido">O que balanca no tremor.</param>
        public BrilhoRaridade(PecasEditor pecas, Transform camada, RectTransform tremido, Image escuro, Image clarao)
        {
            (this.pecas, this.camada, this.tremido, this.escuro, this.clarao) = (pecas, camada, tremido, escuro, clarao);
            Avancar(0f);
        }

        /// <summary>Cria antes da cena os brilhos que ela vai usar.</summary>
        public void Reservar(int quantos)
        {
            while (halos.Count < quantos)
                halos.Add(new Halo(pecas, camada));
        }

        /// <summary>Nulo para a raridade sem brilho.</summary>
        public Halo Pegar(AberturaConfig.Raridade raridade)
        {
            if (raridade.brilho == null)
                return null;
            var halo = halos.Find(h => !h.EmUso);
            if (halo == null)
                halos.Add(halo = new Halo(pecas, camada));
            halo.Raiz.SetParent(camada, false);
            halo.Usar(pecas["abertura/" + raridade.brilho], raridade.brilhoGirosPorMinuto, Calmo);
            return halo;
        }

        public void Escurecer(float quanto) => sombra.Ir(quanto, 280f, Curva.Suave);

        public void Clarear(float forca, Color cor)
        {
            var limite = pecas.Abertura.seguranca;
            if (forca <= 0f || Calmo || desdeClarao < limite.claraoIntervaloMs)
                return;
            (claraoT, desdeClarao, claraoForca) = (0f, 0f, Mathf.Min(forca, limite.claraoMaximo));
            clarao.color = new Color(cor.r, cor.g, cor.b, 0f);
        }

        public void Tremer(float px)
        {
            if (px > 0f && !Calmo)
                (tremorT, tremorPx) = (0f, px);
        }

        /// <summary>Apaga tudo, na hora.</summary>
        public void Limpar()
        {
            foreach (var halo in halos)
                halo.Guardar();
            (claraoT, tremorT) = (ClaraoMs, TremorMs);
            sombra.Ja(0f);
            Avancar(0f);
        }

        public void Assentar()
        {
            (claraoT, tremorT) = (ClaraoMs, TremorMs);
            sombra.Assentar();
            foreach (var halo in halos)
                halo.Assentar();
            Avancar(0f);
        }

        public void Avancar(float ms)
        {
            for (var i = 0; i < halos.Count; i++)
                halos[i].Avancar(ms);
            sombra.Avancar(ms);
            escuro.enabled = sombra.Atual > 0.003f;
            escuro.color = new Color(1f / 255f, 3f / 255f, 12f / 255f, sombra.Atual);

            desdeClarao += ms;
            claraoT = Mathf.Min(ClaraoMs, claraoT + ms);
            var parte = claraoT / ClaraoMs;
            var cor = clarao.color;
            cor.a = claraoForca * (parte < 0.18f ? parte / 0.18f : 1f - Curva.Frear.Em((parte - 0.18f) / 0.82f));
            clarao.color = cor;
            clarao.enabled = parte < 1f;

            tremorT = Mathf.Min(TremorMs, tremorT + ms);
            var resta = tremorPx * (1f - tremorT / TremorMs);
            tremido.anchoredPosition = resta <= 0f ? Vector2.zero : new Vector2(((float)acaso.NextDouble() * 2f - 1f) * resta, ((float)acaso.NextDouble() * 2f - 1f) * resta);
        }
    }
}
