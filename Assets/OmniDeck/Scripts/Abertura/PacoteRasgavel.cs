using System;
using UnityEngine;
using UnityEngine.UI;

namespace OmniDeck.Decks
{
    /// <summary>Um dos quatro quadros da folha do pacote, em um retangulo de 500 x 720.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public abstract class QuadroPacote : MaskableGraphic
    {
        protected const float W = 500f, H = 720f;
        protected const int Dentro = 0, Corpo = 1, Inteiro = 2, Tira = 3;

        Texture2D folha;
        protected AberturaConfig.DadosRasgo dados;
        protected int direcao;
        protected float ponta;

        public override Texture mainTexture => folha == null ? s_WhiteTexture : folha;

        public void Preparar(Texture2D novaFolha, AberturaConfig.DadosRasgo novosDados)
        {
            folha = novaFolha;
            dados = novosDados;
            raycastTarget = false;
            SetAllDirty();
        }

        public void Rasgar(int novaDirecao, float novaPonta)
        {
            if (novaDirecao == direcao && novaPonta == ponta)
                return;
            direcao = novaDirecao;
            ponta = novaPonta;
            SetVerticesDirty();
        }

        const float Distancia = 1500f;
        const int Colunas = 10;
        float graus, seno, cosseno = 1f;

        /// <summary>Giro em torno do eixo vertical, com perspectiva.</summary>
        public float Graus
        {
            set
            {
                if (graus == value)
                    return;
                graus = value;
                (seno, cosseno) = (Mathf.Sin(value * Mathf.Deg2Rad), Mathf.Cos(value * Mathf.Deg2Rad));
                SetVerticesDirty();
            }
        }

        protected Vector3 Lugar(Vector2 p)
        {
            float x = p.x - W / 2f, y = H / 2f - p.y;
            if (graus == 0f)
                return new Vector3(x, y);
            var perto = Distancia / (Distancia + x * seno);
            return new Vector3(x * cosseno * perto, y * perto);
        }
        protected static Vector2 Uv(int quadro, float u, float v) => new Vector2((quadro + u / W) / 4f, 1f - v / H);

        protected void Parte(VertexHelper vh, int quadro, float x0, float x1, float y0, float y1)
        {
            if (x1 <= x0)
                return;
            // Girando, a imagem e dividida em colunas para a perspectiva nao entortar.
            if (graus != 0f && x1 - x0 > W / Colunas + 1f)
            {
                for (var c = 0; c < Colunas; c++)
                    Parte(vh, quadro, Mathf.Lerp(x0, x1, c / (float)Colunas), Mathf.Lerp(x0, x1, (c + 1f) / Colunas), y0, y1);
                return;
            }
            var i = vh.currentVertCount;
            vh.AddVert(Lugar(new Vector2(x0, y0)), color, Uv(quadro, x0, y0));
            vh.AddVert(Lugar(new Vector2(x1, y0)), color, Uv(quadro, x1, y0));
            vh.AddVert(Lugar(new Vector2(x1, y1)), color, Uv(quadro, x1, y1));
            vh.AddVert(Lugar(new Vector2(x0, y1)), color, Uv(quadro, x0, y1));
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i, i + 2, i + 3);
        }
    }

    /// <summary>Interior do pacote, atras das cartas. So aparece na parte ja rasgada.</summary>
    public sealed class PacoteInterior : QuadroPacote
    {
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (direcao != 0)
                Parte(vh, Dentro, direcao > 0 ? 0f : ponta, direcao > 0 ? ponta : W, 0f, H);
        }
    }

    /// <summary>Frente do pacote e tira solta, na frente das cartas.</summary>
    public sealed class PacoteRasgavel : QuadroPacote
    {
        // O corte serrilhado do quadro "corpo" acaba 18 abaixo da linha do rasgo; dai para baixo os quadros sao iguais.
        const float AbaixoDaLinha = 18f, SobraDaTira = 32f;

        Vector2 voo;
        float giro, alfaTira = 1f;

        /// <summary>Tira ja solta: deslocamento e giro a partir da ponta do rasgo.</summary>
        public void Voar(Vector2 deslocamento, float radianos, float alfa)
        {
            (voo, giro, alfaTira) = (deslocamento, radianos, alfa);
            SetVerticesDirty();
        }

        float Angulo(float s)
        {
            var u = Mathf.Clamp01(s / dados.curvaComprimento);
            return dados.curvaAnguloMax * Mathf.Deg2Rad * u * u * (3f - 2f * u);
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (dados == null)
                return;
            var corte = dados.linhaY + AbaixoDaLinha;
            Parte(vh, Corpo, 0f, W, corte, H);
            if (direcao == 0)
            {
                Parte(vh, Inteiro, 0f, W, 0f, corte);
                return;
            }
            var fim = direcao > 0 ? dados.fimX : dados.inicioX;
            var aberto = Mathf.Abs(ponta - fim) < 0.5f;
            if (aberto)
                Parte(vh, Corpo, 0f, W, 0f, corte);
            else if (direcao > 0)
            {
                Parte(vh, Corpo, 0f, ponta, 0f, corte);
                Parte(vh, Inteiro, ponta, W, 0f, corte);
            }
            else
            {
                Parte(vh, Corpo, ponta, W, 0f, corte);
                Parte(vh, Inteiro, 0f, ponta, 0f, corte);
            }
            if (alfaTira > 0f)
                DesenharTira(vh);
        }

        // Cada coluna gira conforme a distancia ate a ponta do rasgo, e a tira sai enrolada.
        void DesenharTira(VertexHelper vh)
        {
            var inicio = direcao > 0 ? dados.inicioX : dados.fimX;
            var total = Mathf.Abs(ponta - inicio) + dados.inicioX;
            if (total <= dados.inicioX + 0.5f)
                return;
            var ds = W / dados.colunas;
            var senoMax = Mathf.Sin(dados.curvaAnguloMax * Mathf.Deg2Rad);
            var sombra = new Color(0.04f, 0.07f, 0.19f, 1f);
            var p = new Vector2(ponta, dados.linhaY);
            var pivo = p;
            float cos = Mathf.Cos(giro), sen = Mathf.Sin(giro);
            Vector2 Solta(Vector2 q)
            {
                q -= pivo;
                return pivo + voo + new Vector2(q.x * cos - q.y * sen, q.x * sen + q.y * cos);
            }
            var primeira = true;
            for (var s = 0f; ;)
            {
                var a = Angulo(s);
                var u = ponta - direcao * s;
                var acima = new Vector2(Mathf.Sin(a) * direcao, -Mathf.Cos(a));
                var cor = Color.Lerp(Color.white, sombra, 0.34f * Mathf.Sin(a) / senoMax);
                cor.a = color.a * alfaTira;
                var i = vh.currentVertCount;
                vh.AddVert(Lugar(Solta(p + acima * dados.linhaY)), cor, Uv(Tira, u, 0f));
                vh.AddVert(Lugar(Solta(p - acima * SobraDaTira)), cor, Uv(Tira, u, dados.linhaY + SobraDaTira));
                if (!primeira)
                {
                    vh.AddTriangle(i - 2, i, i + 1);
                    vh.AddTriangle(i - 2, i + 1, i - 1);
                }
                primeira = false;
                var passo = Mathf.Min(ds, total - s);
                if (passo <= 0.01f)
                    break;
                var m = Angulo(s + passo / 2f);
                p += new Vector2(-direcao * Mathf.Cos(m), -Mathf.Sin(m)) * passo;
                s += passo;
            }
        }
    }

    /// <summary>Um pacote na cena: interior atras das cartas; frente, luz do corte, ponta e guia na frente.</summary>
    public sealed class PacoteNaCena
    {
        static readonly Vector2 TamanhoGuia = new Vector2(440f, 16f);

        readonly AberturaConfig config;
        readonly RectTransform raizAtras, raizFrente;
        readonly PacoteInterior interior;
        readonly PacoteRasgavel frente;
        readonly Image luzCorte, luzPonta, tracejado, seta;
        Valor entrada, alfa, queda, luz, giro, lugarX, lugarY, tamanho, recuo;
        Vector2 vooPos, vooVel;
        float vooT, tempo, tremorT, papeis, pulsoT;
        float[][] pulso;
        bool voando, tremendo, calmo;
        Color cor;

        public readonly Rasgo Rasgo;
        public RectTransform Area => raizFrente;
        Vector2 centro => new Vector2(lugarX.Atual, lugarY.Atual);
        float escala => tamanho.Atual;
        public Vector2 Centro => centro;
        public float Escala => escala;
        public bool Visivel => raizFrente.gameObject.activeSelf;
        public bool Guia { get; set; }
        /// <summary>Pedacos de papel que sairam neste quadro, no ponto do rasgo.</summary>
        public Action<Vector2, int, float, Color> Papel;

        public PacoteNaCena(PecasEditor pecas, Transform atras, Transform naFrente)
        {
            config = pecas.Abertura;
            Rasgo = new Rasgo(config.rasgo);
            var tamanho = new Vector2(config.pacote.spriteLargura, config.pacote.spriteAltura);
            raizAtras = Peca(atras, "interior", tamanho);
            interior = raizAtras.gameObject.AddComponent<PacoteInterior>();
            raizFrente = Peca(naFrente, "pacote", tamanho);
            luzCorte = Luz("luz_rasgo", Vector2.zero);
            frente = Peca(raizFrente, "frente", tamanho).gameObject.AddComponent<PacoteRasgavel>();
            luzPonta = Luz("ponta_rasgo", Vector2.zero);
            tracejado = Desenho("guia_tracejado", TamanhoGuia);
            seta = Desenho("guia_seta", Vector2.one * 72f);
            foreach (var quadro in new QuadroPacote[] { interior, frente })
                quadro.Preparar(pecas.folhaPacote, config.rasgo);
            Esconder();

            Image Desenho(string nome, Vector2 lado)
            {
                var imagem = Peca(raizFrente, nome, lado).gameObject.AddComponent<Image>();
                imagem.sprite = pecas["abertura/" + nome];
                imagem.raycastTarget = false;
                return imagem;
            }
            Image Luz(string nome, Vector2 lado)
            {
                var imagem = Desenho(nome, lado);
                imagem.material = pecas.soma;
                return imagem;
            }
        }

        static RectTransform Peca(Transform pai, string nome, Vector2 tamanho)
        {
            var rect = (RectTransform)new GameObject(nome, typeof(RectTransform)) { layer = pai.gameObject.layer }.transform;
            rect.SetParent(pai, false);
            rect.sizeDelta = tamanho;
            return rect;
        }

        public void Mostrar(Vector2 novoCentro, float novaEscala, Color corDaMelhor, float entradaMs, bool semMovimento)
        {
            (cor, calmo, pulso) = (corDaMelhor, semMovimento, null);
            lugarY.Ja(novoCentro.y);
            lugarX.Ja(novoCentro.x);
            tamanho.Ja(novaEscala);
            giro.Ja(0f);
            recuo.Ja(0f);
            Rasgo.Fechar();
            entrada.Ja(calmo ? 1f : 0.8f);
            entrada.Ir(1f, calmo ? 0f : entradaMs, Curva.Frear);
            alfa.Ja(0f);
            alfa.Ir(1f, calmo ? 0f : entradaMs * 0.6f, Curva.Frear);
            queda.Ja(0f);
            luz.Ja(0f);
            (tempo, vooT, papeis) = (0f, 0f, 0f);
            voando = tremendo = Guia = false;
            frente.Voar(Vector2.zero, 0f, 1f);
            raizAtras.gameObject.SetActive(true);
            raizFrente.gameObject.SetActive(true);
            Avancar(0f);
        }

        public void Esconder()
        {
            raizAtras.gameObject.SetActive(false);
            raizFrente.gameObject.SetActive(false);
        }

        public void Tremer() => (tremendo, tremorT) = (!calmo, 0f);

        /// <summary>Entra de perfil e vira para a frente.</summary>
        public void Girar(float deGraus, float ms, float atraso)
        {
            if (calmo)
                return;
            entrada.Ja(1f);
            alfa.Ja(1f);
            giro.Ja(deGraus);
            giro.Ir(0f, ms, Curva.Frear, atraso);
            Avancar(0f);
        }

        public void Ir(float x, float novaEscala, float ms, Curva curva, float atraso = 0f)
        {
            lugarX.Ir(x, calmo ? 0f : ms, curva, atraso);
            tamanho.Ir(novaEscala, calmo ? 0f : ms, curva, atraso);
        }

        public void Subir(float y, float ms) => lugarY.Ir(y, calmo ? 0f : ms, Curva.Frear);

        /// <summary>Encolhe, estoura e volta ao tamanho normal, seguindo as chaves.</summary>
        public void Pulsar(float[][] chaves) => (pulso, pulsoT) = (calmo ? null : chaves, 0f);
        public void Descer(float px, float ms) => queda.Ir(px, calmo ? 0f : ms, Curva.IrEVoltar);
        public void Recuar(float px)
        {
            recuo.Ja(px);
            recuo.Ir(0f, 80f, Curva.Frear);
        }

        /// <summary>Pula a entrada: parado, de frente e no tamanho certo.</summary>
        public void Firmar()
        {
            pulso = null;
            giro.Assentar();
            lugarX.Assentar();
            lugarY.Assentar();
            tamanho.Assentar();
            entrada.Assentar();
            Avancar(0f);
        }

        /// <summary>Troca a imagem do pacote.</summary>
        public void Vestir(Texture2D folha)
        {
            interior.Preparar(folha, config.rasgo);
            frente.Preparar(folha, config.rasgo);
        }

        public void Cair(float ms)
        {
            luz.Ir(0f, 200f, Curva.Frear);
            queda.Ir(config.pacote.spriteAltura * 1.055f, calmo ? 0f : ms, Curva.Acelerar);
            alfa.Ir(0f, calmo ? 0f : ms, Curva.Acelerar);
        }

        public void Apagar(float ms)
        {
            luz.Ir(0f, 200f, Curva.Frear);
            alfa.Ir(0f, calmo ? 0f : ms, Curva.Frear);
        }

        /// <summary>Devolve verdadeiro no quadro em que o rasgo termina.</summary>
        public bool Avancar(float ms)
        {
            if (!Visivel)
                return false;
            tempo += ms;
            entrada.Avancar(ms);
            alfa.Avancar(ms);
            queda.Avancar(ms);
            luz.Avancar(ms);
            giro.Avancar(ms);
            lugarX.Avancar(ms);
            lugarY.Avancar(ms);
            tamanho.Avancar(ms);
            recuo.Avancar(ms);
            var d = config.rasgo;
            var antes = Rasgo.Ponta;
            var terminou = Rasgo.Avancar(ms);
            if (Rasgo.Estado != Rasgo.Situacao.Fechado && Rasgo.Ponta != antes)
            {
                luz.Ja(Mathf.Min(1f, luz.Atual + ms * 0.003f));
                papeis += calmo ? 0f : d.papeisPorSegundo * ms / 1000f * (escala < 0.6f ? 0.4f : 1f);
                if (papeis >= 1f)
                {
                    Papel?.Invoke(PontoDaCena(new Vector2(Rasgo.Ponta, d.linhaY)), (int)papeis, escala, cor);
                    papeis -= (int)papeis;
                }
            }
            if (terminou)
            {
                (voando, vooPos, vooVel, vooT) = (true, Vector2.zero, new Vector2(d.voo.vx * Rasgo.Direcao, d.voo.vy), 0f);
                if (calmo)
                    vooT = d.voo.vidaMs;
            }
            if (voando)
            {
                vooT += ms;
                vooVel.y += d.voo.gravidade * ms / 1000f;
                vooPos += vooVel * (ms / 1000f);
                var parte = vooT / d.voo.vidaMs;
                frente.Voar(vooPos, d.voo.giro * Rasgo.Direcao * vooT / 1000f, Mathf.Max(0f, 1f - parte * parte));
                voando = parte < 1f;
            }
            var lado = 0f;
            if (tremendo)
            {
                tremorT += ms;
                var j = (int)(tremorT / 36f);
                float Ponto(int i) => i < 0 || i > 5 ? 0f : (i % 2 == 0 ? 1f : -1f) * (5 - i) * 1.4f;
                lado = Mathf.Lerp(Ponto(j - 1), Ponto(j), tremorT / 36f - j);
                tremendo = j < 7;
            }
            var k = escala * entrada.Atual;
            if (pulso != null)
            {
                pulsoT += ms;
                k *= Trilha.Em(pulso, pulsoT);
                if (pulsoT >= Trilha.Fim(pulso))
                    pulso = null;
            }
            raizAtras.anchoredPosition = raizFrente.anchoredPosition = Movimento.NoPalco(centro + new Vector2(lado, queda.Atual + recuo.Atual));
            raizAtras.localScale = raizFrente.localScale = new Vector3(k, k, 1f);
            interior.Graus = frente.Graus = giro.Atual;
            interior.Rasgar(Rasgo.Direcao, Rasgo.Ponta);
            frente.Rasgar(Rasgo.Direcao, Rasgo.Ponta);
            var branco = new Color(1f, 1f, 1f, alfa.Atual);
            interior.color = frente.color = branco;
            Luzes(d);
            if (alfa.Atual <= 0.001f && Rasgo.Estado == Rasgo.Situacao.Aberto)
                Esconder();
            return terminou;
        }

        void Luzes(AberturaConfig.DadosRasgo d)
        {
            var largura = Mathf.Abs(Rasgo.Ponta - Rasgo.Inicio);
            var tinta = Tingir(cor);
            var acesa = Rasgo.Direcao != 0 && largura > 4f && luz.Atual * alfa.Atual > 0.003f;
            luzCorte.enabled = acesa;
            if (acesa)
            {
                Por(luzCorte.rectTransform, Mathf.Min(Rasgo.Inicio, Rasgo.Ponta) - largura * 0.08f, d.linhaY - 176f, largura * 1.16f, 220f);
                luzCorte.color = new Color(tinta.r, tinta.g, tinta.b, luz.Atual * alfa.Atual);
            }
            luzPonta.enabled = Rasgo.Estado == Rasgo.Situacao.Rasgando;
            if (luzPonta.enabled)
            {
                var z = (120f + (calmo ? 0f : 20f * Mathf.Sin(tempo / 60f))) * (escala < 0.6f ? 1.5f : 1f);
                Por(luzPonta.rectTransform, Rasgo.Ponta - z / 2f, d.linhaY - z / 2f, z, z);
                luzPonta.color = tinta;
            }
            tracejado.enabled = seta.enabled = Guia && Rasgo.Estado == Rasgo.Situacao.Fechado;
            if (!seta.enabled)
                return;
            var t = calmo ? 0f : tempo % 1700f / 1700f;
            Por(tracejado.rectTransform, 30f, d.linhaY - 8f, TamanhoGuia.x, TamanhoGuia.y);
            tracejado.color = new Color(1f, 1f, 1f, 0.9f * alfa.Atual);
            Por(seta.rectTransform, d.inicioX - 58f + t * (d.fimX - d.inicioX), d.linhaY - 104f, 72f, 72f);
            seta.color = new Color(1f, 1f, 1f, alfa.Atual * (calmo ? 1f : Mathf.Min(1f, 5f * t, 5f * (1f - t))));
        }

        // Retangulo no espaco do sprite.
        void Por(RectTransform peca, float x, float y, float w, float h)
        {
            peca.anchoredPosition = new Vector2(x + w / 2f - config.pacote.spriteLargura / 2f, config.pacote.spriteAltura / 2f - y - h / 2f);
            peca.sizeDelta = new Vector2(w, h);
        }

        /// <summary>Do espaco do sprite para o palco.</summary>
        public Vector2 PontoDaCena(Vector2 p) => centro + new Vector2(p.x - config.pacote.spriteLargura / 2f, p.y - config.pacote.spriteAltura / 2f) * escala;

        /// <summary>Desenho branco com 80% da cor.</summary>
        public static Color Tingir(Color cor) => Color.Lerp(Color.white, cor, 0.8f);
    }
}
