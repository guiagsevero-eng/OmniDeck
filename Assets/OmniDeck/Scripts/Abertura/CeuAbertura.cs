using UnityEngine;
using UnityEngine.UI;

namespace OmniDeck.Decks
{
    /// <summary>Fundo vivo da abertura: clarao no meio, fumaca que passa devagar e riscos que correm para cima quando o pacote abre. Tudo desenhado aqui.</summary>
    public sealed class CeuAbertura
    {
        const int Fumacas = 7;
        static Sprite redondo;
        static Texture2D riscosTextura;

        readonly Image luz;
        readonly Image[] fumaca = new Image[Fumacas];
        readonly RawImage riscos;
        Valor brilho, tamanho, nevoa, corrida;
        Color cor = Color.white;
        float tempo;

        public bool Calmo { get; set; }

        public CeuAbertura(Transform pai, Material soma)
        {
            if (redondo == null)
                redondo = PacotesTela.Radial(256, d => new Color(1f, 1f, 1f, Mathf.Pow(Mathf.Clamp01(1f - d), 2f)));
            if (riscosTextura == null)
                riscosTextura = Riscar();
            riscos = Peca<RawImage>("riscos", new Vector2(4200f, 2200f));
            riscos.texture = riscosTextura;
            riscos.uvRect = new Rect(0f, 0f, 3f, 1f);
            for (var i = 0; i < Fumacas; i++)
            {
                fumaca[i] = Peca<Image>("fumaca", new Vector2(1300f, 720f));
                fumaca[i].sprite = redondo;
            }
            luz = Peca<Image>("luz", Vector2.one * 1000f);
            luz.sprite = redondo;
            Avancar(0f);

            T Peca<T>(string nome, Vector2 lado) where T : MaskableGraphic
            {
                var desenho = new GameObject(nome, typeof(RectTransform)) { layer = pai.gameObject.layer }.AddComponent<T>();
                desenho.rectTransform.SetParent(pai, false);
                desenho.rectTransform.sizeDelta = lado;
                desenho.material = soma;
                desenho.raycastTarget = false;
                return desenho;
            }
        }

        static Texture2D Riscar()
        {
            const int w = 256, h = 256;
            var acaso = new System.Random(88);
            var pontos = new Color[w * h];
            for (var n = 0; n < 46; n++)
            {
                int x = acaso.Next(w), y0 = acaso.Next(h), alto = 40 + acaso.Next(150);
                var forca = 0.15f + 0.6f * (float)acaso.NextDouble();
                for (var i = 0; i < alto; i++)
                {
                    var a = forca * Mathf.Sin(Mathf.PI * i / alto);
                    var lugar = (y0 + i) % h * w + x;
                    pontos[lugar] = new Color(1f, 1f, 1f, Mathf.Max(pontos[lugar].a, a));
                }
            }
            var textura = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, hideFlags = HideFlags.HideAndDontSave };
            textura.SetPixels(pontos);
            textura.Apply();
            return textura;
        }

        public void Limpar()
        {
            brilho.Ja(0f);
            tamanho.Ja(0.5f);
            nevoa.Ja(0f);
            corrida.Ja(0f);
        }

        public void Tingir(Color nova) => cor = nova;

        /// <summary>O clarao cresce atras do pacote e a fumaca chega.</summary>
        public void Nascer(float atraso, float ms)
        {
            tamanho.Ja(0.5f);
            tamanho.Ir(1.5f, ms, Curva.Frear, atraso);
            brilho.Ja(0f);
            brilho.Ir(0.5f, ms, Curva.Frear, atraso);
            nevoa.Ir(1f, 567f, Curva.Suave, 400f);
        }

        public void Pulsar(float forca, float ms)
        {
            brilho.Ja(forca);
            brilho.Ir(0.42f, ms, Curva.Frear);
        }

        public void Correr(bool ligado, float ms) => corrida.Ir(ligado ? 1f : 0f, ms, Curva.Suave);

        public void Avancar(float ms)
        {
            tempo += Calmo ? 0f : ms;
            brilho.Avancar(ms);
            tamanho.Avancar(ms);
            nevoa.Avancar(ms);
            corrida.Avancar(ms);
            luz.enabled = brilho.Atual > 0.003f;
            luz.color = new Color(cor.r, cor.g, cor.b, brilho.Atual * 0.7f);
            luz.rectTransform.localScale = Vector3.one * tamanho.Atual;
            for (var i = 0; i < Fumacas; i++)
            {
                fumaca[i].enabled = nevoa.Atual > 0.003f;
                if (!fumaca[i].enabled)
                    continue;
                var lado = Mathf.Repeat(i * 560f + tempo * (0.018f + 0.006f * (i % 3)), 3920f) - 1960f;
                fumaca[i].rectTransform.anchoredPosition = new Vector2(lado, -330f + 110f * Mathf.Sin(i * 2.1f + tempo / 5200f));
                // Some nas pontas do caminho para nao aparecer de repente.
                fumaca[i].color = new Color(cor.r * 0.55f + 0.2f, cor.g * 0.55f + 0.25f, cor.b * 0.55f + 0.4f, 0.13f * nevoa.Atual * Mathf.Clamp01((1960f - Mathf.Abs(lado)) / 500f));
            }
            riscos.enabled = corrida.Atual > 0.003f && !Calmo;
            if (riscos.enabled)
            {
                riscos.uvRect = new Rect(0f, -tempo / 900f % 1f, 3f, 1f);
                riscos.color = new Color(cor.r * 0.6f + 0.3f, cor.g * 0.6f + 0.3f, cor.b * 0.6f + 0.35f, 0.4f * corrida.Atual);
            }
        }
    }

    /// <summary>Raios desenhados na hora: um caminho quebrado do alto da tela ate o pacote, com galhos, que pisca e some.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class RaiosUI : MaskableGraphic
    {
        const int Lances = 5, Pontos = (1 << Lances) + 1;
        const float VidaMs = 340f;

        struct Raio { public Vector2[] caminho; public float largura, idade; }

        readonly System.Collections.Generic.List<Raio> vivos = new System.Collections.Generic.List<Raio>();
        readonly System.Random acaso = new System.Random();

        public int Total => vivos.Count;
        float Entre(float a, float b) => a + (float)acaso.NextDouble() * (b - a);

        /// <summary>Pontos no palco de 1920 x 1080, com y para baixo.</summary>
        public void Cair(Vector2 alvo)
        {
            var de = new Vector2(alvo.x + Entre(-420f, 420f), -60f);
            var tronco = Quebrar(de, alvo, 120f);
            vivos.Add(new Raio { caminho = tronco, largura = 13f });
            for (var i = 0; i < 3; i++)
            {
                var inicio = tronco[acaso.Next(Pontos / 4, Pontos * 3 / 4)];
                vivos.Add(new Raio { caminho = Quebrar(inicio, inicio + new Vector2(Entre(-330f, 330f), Entre(130f, 330f)), 60f), largura = 6f });
            }
            SetVerticesDirty();
        }

        Vector2[] Quebrar(Vector2 a, Vector2 b, float desvio)
        {
            var p = new Vector2[Pontos];
            (p[0], p[Pontos - 1]) = (a, b);
            var normal = new Vector2(b.y - a.y, a.x - b.x).normalized;
            for (var passo = Pontos - 1; passo > 1; passo /= 2, desvio *= 0.55f)
                for (var i = passo / 2; i < Pontos; i += passo)
                    p[i] = (p[i - passo / 2] + p[i + passo / 2]) / 2f + normal * Entre(-desvio, desvio);
            return p;
        }

        public void Limpar()
        {
            vivos.Clear();
            SetVerticesDirty();
        }

        public void Avancar(float ms)
        {
            if (vivos.Count == 0)
                return;
            for (var i = vivos.Count - 1; i >= 0; i--)
            {
                var r = vivos[i];
                r.idade += ms;
                if (r.idade >= VidaMs) vivos.RemoveAt(i); else vivos[i] = r;
            }
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            foreach (var r in vivos)
            {
                var parte = r.idade / VidaMs;
                // Pisca duas vezes antes de sumir.
                var forca = (1f - parte) * (parte > 0.22f && parte < 0.34f ? 0.25f : 1f);
                Faixa(vh, r.caminho, r.largura * 3.4f, new Color(color.r, color.g, color.b, 0.32f * forca));
                Faixa(vh, r.caminho, r.largura * (1f - 0.5f * parte), new Color(1f, 1f, 1f, forca));
            }
        }

        static void Faixa(VertexHelper vh, Vector2[] p, float largura, Color cor)
        {
            var fora = cor;
            fora.a = 0f;
            for (var i = 0; i < p.Length; i++)
            {
                var sentido = (p[Mathf.Min(i + 1, p.Length - 1)] - p[Mathf.Max(i - 1, 0)]).normalized;
                var lado = new Vector2(sentido.y, -sentido.x) * (largura / 2f * (1f - 0.55f * i / p.Length));
                var n = vh.currentVertCount;
                vh.AddVert(Movimento.NoPalco(p[i] - lado), fora, Vector2.zero);
                vh.AddVert(Movimento.NoPalco(p[i]), cor, Vector2.zero);
                vh.AddVert(Movimento.NoPalco(p[i] + lado), fora, Vector2.zero);
                if (i == 0)
                    continue;
                vh.AddTriangle(n - 3, n - 2, n + 1);
                vh.AddTriangle(n - 3, n + 1, n);
                vh.AddTriangle(n - 2, n - 1, n + 2);
                vh.AddTriangle(n - 2, n + 2, n + 1);
            }
        }
    }
}
