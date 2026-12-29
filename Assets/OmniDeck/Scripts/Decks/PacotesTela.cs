using System;
using System.Collections.Generic;
using System.Linq;
using OmniDeck.Economia;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OmniDeck.Decks
{
    /// <summary>Vitrine do pacote. So desenha: o sorteio e o saldo vem de fora. A animacao e do AberturaPacoteController.</summary>
    public sealed class PacotesTela : MonoBehaviour
    {
        public PecasEditor pecas;
        public RectTransform fundo, barra, palco;
        public AberturaPacoteController abertura;

        Pincel p;
        EconomiaCartas economia;
        EconomiaCartas.Pacote pacote;
        IContextoEditor contexto;
        RectTransform areaBarra, areaVitrine;

        /// <summary>voltar, editor, abrir (quantidade).</summary>
        public event Action<string, int> Pediu;

        string T(string frase, params object[] valores) => contexto.Traduzir(frase, valores.Select(v => v.ToString()).ToArray());
        void Pedir(string acao, int valor = 0) => Pediu?.Invoke(acao, valor);
        static Color Cor(string hex) => Pincel.Cor(hex);
        static string Mil(long n) => Moedas.Exato(n);

        /// <param name="faltam">Pacotes ate a garantia, contando o proximo.</param>
        public void Mostrar(EconomiaCartas.Pacote novoPacote, IContextoEditor novoContexto, long moedas, int faltam)
        {
            p = new Pincel(pecas);
            economia = pecas.Economia;
            pacote = novoPacote;
            contexto = novoContexto;
            foreach (var area in new[] { barra, palco })
                p.Limpar(area);
            areaBarra = p.Caixa(barra, "conteudo", 0f, 0f, 1920f, 80f);
            areaVitrine = p.Caixa(palco, "vitrine", 0f, 0f, 1920f, 1080f);
            PintarBarra(moedas);
            PintarVitrine(moedas, faltam);
        }

        void PintarBarra(long moedas)
        {
            p.Botao(areaBarra, "voltar", "botao", 24f, 22f, 44f, "voltar", null, () => Pedir("voltar"), 46f);
            EditorTela.Essencias(p, areaBarra, economia, contexto.Essencias, null, null);
            var editor = p.Botao(areaBarra, "editor", "botao", 0f, 18f, 44f, "principal", T("Editor de deck"), () => Pedir("editor"));
            var x = 1896f - ((RectTransform)editor.transform).sizeDelta.x;
            ((RectTransform)editor.transform).anchoredPosition = new Vector2(x, -18f);
            var saldo = Mil(moedas);
            var largura = 7f + 46f + 10f + p.Largura(saldo, 21f, true) + 19f;
            var caixa = p.Forma(areaBarra, "moeda", x - 12f - largura, 18f, largura, 46f, new Color32(6, 13, 26, 217), 23f, Cor("#4f7ab0")).transform;
            p.Imagem(caixa, "moeda", 7f, 0f, 46f, 46f);
            p.Texto(caixa, "saldo", 63f, 0f, largura, 46f, saldo, 21f, p.Do("texto"), true);
        }

        /// <summary>10,0% com uma casa; abaixo disso, duas.</summary>
        public static string Porcento(double chance)
        {
            var v = chance * 100;
            return v.ToString(v >= 10 ? "0.0" : "0.00", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',') + "%";
        }

        void PintarVitrine(long moedas, int faltam)
        {
            Halo(areaVitrine, 230f, 110f, 680f, 926f);
            p.Imagem(areaVitrine, "pacote/" + pacote.id, 290f, 170f, 560f, 806f);

            const float px = 1090f, py = 112f, w = 800f, h = 944f;
            var painel = p.Caixa(areaVitrine, "info", px, py, w, h);
            p.Peca(painel, "painel", 0f, 0f, w, h);
            Color texto = p.Do("texto"), titulo = Cor("#8fb4dd");
            p.Texto(painel, "nome", 28f, 24f, w - 56f, 46f, pacote.nome, 38f, texto, true);
            p.Texto(painel, "resumo", 28f, 84f, w - 56f, 28f, T("[?] cartas. A última é sempre [?] ou melhor.", pacote.cartas, economia.De(pacote.ultimaCartaMinimo).nome), 20f, Cor("#cfe0f5"));

            const float c1 = 614.94f, c2 = 762f;
            p.Texto(painel, "chance", 38f, 130f, 300f, 22f, T("Chance por carta"), 16f, titulo, true);
            p.Texto(painel, "primeiras", c1 - 200f, 130f, 200f, 22f, T("Cartas 1 a [?]", pacote.cartas - 1), 16f, titulo, true, HorizontalAlignmentOptions.Right);
            p.Texto(painel, "ultima", c2 - 200f, 130f, 200f, 22f, T("Carta [?]", pacote.cartas), 16f, titulo, true, HorizontalAlignmentOptions.Right);
            var primeiras = economia.Chances(pacote, false);
            var ultima = economia.Chances(pacote, true);
            // Raridade desligada na economia diminui a tabela; as linhas sempre cabem.
            var linha = Mathf.Min(45f, 450f / economia.raridades.Count);
            var y = 156.5f;
            for (var i = 0; i < economia.raridades.Count; i++, y += linha)
            {
                var r = economia.raridades[i];
                p.Forma(painel, "linha", 28f, y, w - 56f, 1f, Cor("#1e3354"), 0f);
                p.Imagem(painel, "essencias/" + r.id, 38f, y + (linha - 36f) / 2f + 0.5f, 36f, 36f);
                p.Texto(painel, r.id, 86f, y, 320f, linha, r.nome, 19f, texto, true);
                Valor(c1, primeiras[i].chance);
                Valor(c2, ultima[i].chance);
                void Valor(float direita, double chance) => p.Texto(painel, "valor", direita - 160f, y, 160f, linha, chance > 0 ? Porcento(chance) : T("não vem"), 19f,
                    chance > 0 ? texto : Cor("#5f7396"), true, HorizontalAlignmentOptions.Right);
            }

            var garantia = p.Forma(painel, "garantia", 28f, y + 14f, w - 56f, 73.3f, Cor("#0c1930"), 8f, Cor("#2a4264")).transform;
            var minimo = economia.De(pacote.garantia.minimo).nome;
            if (faltam <= 1)
                p.Texto(garantia, "texto", 17f, 13f, 700f, 24.3f, T("[?] ou melhor garantida no próximo pacote", minimo), 18f, texto, true);
            else
            {
                var frase = T("[?] ou melhor garantida em até", minimo) + " ";
                p.Texto(garantia, "texto", 17f, 13f, 700f, 24.3f, frase, 18f, texto);
                p.Texto(garantia, "faltam", 17f + p.Largura(frase.TrimEnd(), 18f, false) + 18f * 0.26f, 13f, 300f, 24.3f, T("[?] pacotes", faltam), 18f, texto, true);
            }
            p.Forma(garantia, "trilho", 17f, 46.3f, w - 90f, 14f, Cor("#050c18"), 7f, Cor("#35507a"));
            var parte = 1f - faltam / (float)pacote.garantia.aCada;
            if (parte > 0f)
            {
                var barraGarantia = p.Forma(garantia, "barra", 18f, 47.3f, Mathf.Max(12f, (w - 92f) * parte), 12f, p.Do("azul"), 6f);
                barraGarantia.gameObject.AddComponent<DegradeVertical>().cima = p.Do("destaque");
                barraGarantia.GetComponent<DegradeVertical>().baixo = Cor("#1f8cff");
            }

            Comprar("um", "botao", 28f, 1);
            Comprar("dez", "primario", 28f + 364f + 16f, pacote.abrirVarios);
            void Comprar(string nome, string estilo, float x, int quantos)
            {
                var preco = (long)pacote.precoPadrao * quantos;
                ComMoeda(p, p.Vazio(painel, nome, estilo, x, 822f, 364f, 62f, () => Pedir("abrir", quantos), moedas >= preco), 364f, 62f, T("Abrir [?]", quantos), Mil(preco), 22f, 38f, moedas >= preco);
            }
            p.Texto(painel, "nota", 28f, 898f, w - 56f, 22f, T("Pago só com a moeda que se ganha jogando. Ela não é vendida."), 16f, p.Do("textoApoio"), false, HorizontalAlignmentOptions.Center);
        }

        internal static void ComMoeda(Pincel p, BotaoEditor botao, float w, float h, string rotulo, string preco, float tamanho, float moeda, bool ativo)
        {
            float a = p.Largura(rotulo, tamanho, true), b = p.Largura(preco, tamanho, true), x = (w - a - b - moeda - 18f) / 2f;
            var cor = ativo ? p.Do("texto") : Cor("#5f7396");
            p.Texto(botao.transform, "rotulo", x, 0f, a, h, rotulo, tamanho, cor, true);
            p.Imagem(botao.transform, "moeda", x + a + 9f, (h - moeda) / 2f, moeda, moeda, ativo ? 1f : 0.35f);
            p.Texto(botao.transform, "preco", x + a + 18f + moeda, 0f, b, h, preco, tamanho, cor, true);
        }

        static Sprite halo;

        internal static Sprite Radial(int lado, Func<float, Color> cor)
        {
            var textura = new Texture2D(lado, lado, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            for (var y = 0; y < lado; y++)
                for (var x = 0; x < lado; x++)
                    textura.SetPixel(x, y, cor(new Vector2((x + 0.5f) / lado * 2f - 1f, (y + 0.5f) / lado * 2f - 1f).magnitude));
            textura.Apply();
            var sprite = Sprite.Create(textura, new Rect(0f, 0f, lado, lado), Vector2.one / 2f);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        void Halo(Transform pai, float x, float y, float w, float h)
        {
            if (halo == null)
                halo = Radial(256, d => d < 0.55f ? Misturar(new Color32(255, 176, 96, 85), new Color32(58, 108, 255, 51), d / 0.55f) : Misturar(new Color32(58, 108, 255, 51), Color.clear, (d - 0.55f) / 0.45f));
            var imagem = p.Caixa(pai, "halo", x, y, w, h).gameObject.AddComponent<Image>();
            imagem.sprite = halo;
            imagem.raycastTarget = false;
        }

        // Mistura com a cor ja multiplicada pelo alfa, como o navegador faz.
        static Color Misturar(Color a, Color b, float t)
        {
            t = Mathf.Clamp01(t);
            var alfa = Mathf.Lerp(a.a, b.a, t);
            if (alfa <= 0f)
                return Color.clear;
            var c = Color.Lerp(a * a.a, b * b.a, t) / alfa;
            c.a = alfa;
            return c;
        }
    }
}
