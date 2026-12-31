using System;
using System.Collections.Generic;
using DG.Tweening;
using MDPro3;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OmniDeck.UI
{
    /// <summary>Carrossel de noticias da home, com a bola que salta entre os pontos.</summary>
    public class CarrosselNoticias : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        const int Maximo = 5;
        const float Validade = 30f * 60f;

        public float intervalo = 6f, transicao = 0.35f;
        public RawImage imagem, destino;
        public TextMeshProUGUI linha1, linha2, contador;
        public RectTransform[] pontos;
        public RectTransform bola;
        public Texture reserva;

        public IFonteNoticias Fonte = new FonteYgoprodeck();

        readonly List<Noticia> noticias = new List<Noticia>();
        float largura, parado, obtidas, centroX, passo;
        bool mouseEmCima, carregando;

        public int Atual { get; private set; }
        public int Total => noticias.Count;
        public string AcaoAtual => noticias.Count > 0 ? noticias[Atual].acao : string.Empty;

        void Awake()
        {
            largura = imagem.rectTransform.rect.width;
            passo = pontos.Length > 1 ? pontos[1].anchoredPosition.x - pontos[0].anchoredPosition.x : 0f;
            centroX = pontos[pontos.Length / 2].anchoredPosition.x;
        }

        public async void Carregar()
        {
            if (carregando)
                return;
            carregando = true;
            if (noticias.Count == 0)
                Usar(new List<Noticia> { BoasVindas() });
            try
            {
                var novas = await Fonte.ObterAsync(Maximo);
                obtidas = Time.unscaledTime;
                if (this != null && isActiveAndEnabled && novas.Count > 0)
                    Usar(novas);
                else
                    Liberar(novas);
            }
            catch (Exception erro)
            {
                Debug.LogWarning("[Home] noticias indisponiveis: " + erro.Message);
            }
            finally
            {
                carregando = false;
            }
        }

        public void Descarregar()
        {
            imagem.texture = destino.texture = reserva;
            Liberar(noticias);
        }

        Noticia BoasVindas() => new Noticia { imagem = reserva, titulo = InterString.Get("Bem-vindo ao OmniDeck!"), acao = "abrir_decks" };

        void Usar(List<Noticia> novas)
        {
            Liberar(noticias);
            noticias.AddRange(novas);
            Atual = 0;
            parado = 0f;
            for (var i = 0; i < pontos.Length; i++)
            {
                pontos[i].gameObject.SetActive(noticias.Count > 1 && i < noticias.Count);
                pontos[i].anchoredPosition = new Vector2(PosicaoPonto(i), pontos[i].anchoredPosition.y);
            }
            bola.gameObject.SetActive(noticias.Count > 1);
            bola.DOKill();
            bola.anchoredPosition = new Vector2(PosicaoPonto(0), pontos[0].anchoredPosition.y);
            Mostrar(imagem, 0);
            imagem.rectTransform.anchoredPosition = new Vector2(0f, imagem.rectTransform.anchoredPosition.y);
            destino.enabled = false;
            Escrever();
        }

        static void Liberar(List<Noticia> lista)
        {
            foreach (var noticia in lista)
                if (noticia.propria && noticia.imagem != null)
                    Destroy(noticia.imagem);
            lista.Clear();
        }

        float PosicaoPonto(int i) => centroX + (i - (noticias.Count - 1) / 2f) * passo;

        void Update()
        {
            if (noticias.Count == 0 || mouseEmCima)
                return;
            parado += Time.unscaledDeltaTime;
            if (parado < intervalo)
                return;
            if (Time.unscaledTime - obtidas > Validade)
            {
                obtidas = Time.unscaledTime;
                Carregar();
            }
            Ir(Atual + 1);
        }

        public void OnPointerEnter(PointerEventData dados) => mouseEmCima = true;
        public void OnPointerExit(PointerEventData dados) => mouseEmCima = false;
        void OnDisable() => mouseEmCima = false;

        /// <summary>Vai para a noticia pedida; passar do ultimo volta ao primeiro, e vice-versa.</summary>
        public void Ir(int alvo)
        {
            parado = 0f;
            if (noticias.Count < 2)
                return;
            var direcao = alvo >= Atual ? 1f : -1f;
            alvo = (alvo % noticias.Count + noticias.Count) % noticias.Count;
            if (alvo == Atual)
                return;

            var distancia = Mathf.Abs(alvo - Atual);
            Mostrar(imagem, Atual);
            Mostrar(destino, alvo);
            destino.enabled = true;
            Atual = alvo;
            Escrever();

            var y = imagem.rectTransform.anchoredPosition.y;
            imagem.rectTransform.DOKill();
            destino.rectTransform.DOKill();
            imagem.rectTransform.anchoredPosition = new Vector2(0f, y);
            destino.rectTransform.anchoredPosition = new Vector2(largura * direcao, y);
            imagem.rectTransform.DOAnchorPosX(-largura * direcao, transicao).SetEase(Ease.OutCubic).SetLink(gameObject);
            destino.rectTransform.DOAnchorPosX(0f, transicao).SetEase(Ease.OutCubic).SetLink(gameObject).OnComplete(() =>
            {
                if (Atual < noticias.Count) // a lista pode ter mudado durante o movimento
                    Mostrar(imagem, Atual);
                imagem.rectTransform.anchoredPosition = new Vector2(0f, y);
                destino.enabled = false;
            });

            bola.DOKill();
            bola.DOJumpAnchorPos(new Vector2(PosicaoPonto(alvo), pontos[0].anchoredPosition.y), distancia > 1 ? 26f : 14f, 1, distancia > 1 ? 0.6f : transicao)
                .SetEase(Ease.InOutSine).SetTarget(bola).SetLink(gameObject);
        }

        void Mostrar(RawImage quadro, int indice)
        {
            var noticia = noticias[indice];
            var textura = noticia.imagem != null ? noticia.imagem : reserva;
            quadro.texture = textura;
            var proporcao = (float)textura.width / textura.height;
            var alvo = quadro.rectTransform.rect.width / quadro.rectTransform.rect.height;
            if (proporcao > alvo)
            {
                var visivel = alvo / proporcao;
                quadro.uvRect = new Rect((1f - visivel) * noticia.foco.x, 0f, visivel, 1f);
            }
            else
            {
                var visivel = proporcao / alvo;
                quadro.uvRect = new Rect(0f, (1f - visivel) * (1f - noticia.foco.y), 1f, visivel);
            }
        }

        // O titulo vem em uma frase so: preenche a primeira linha e passa o resto para a segunda.
        void Escrever()
        {
            var titulo = noticias[Atual].titulo ?? string.Empty;
            var limite = linha1.rectTransform.rect.width;
            var corte = titulo.Length;
            while (corte > 0 && linha1.GetPreferredValues(titulo.Substring(0, corte)).x > limite)
                corte = titulo.LastIndexOf(' ', corte - 1);
            if (corte <= 0)
                corte = titulo.Length;
            var cabe = corte == titulo.Length;
            linha1.text = cabe ? string.Empty : titulo.Substring(0, corte);
            linha2.text = cabe ? titulo : titulo.Substring(corte + 1);
            contador.text = noticias.Count > 1 ? $"{Atual + 1}/{noticias.Count}" : string.Empty;
        }
    }
}
