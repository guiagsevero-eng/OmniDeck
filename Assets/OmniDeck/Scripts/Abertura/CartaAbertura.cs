using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OmniDeck.Decks
{
    /// <summary>Uma carta da abertura: verso, frente, virada, contorno de luz, peliculas e legenda. Fica guardada e e reusada.</summary>
    public sealed class CartaAbertura
    {
        // Opacidade das peliculas somadas, ajustada nas referencias.
        const float Faixa = 0.22f, Desenhos = 0.28f, Estrelas = 0.5f, Prisma = 0.14f, Contorno = 0.25f, ContornoSozinho = 0.6f, FaixaMs = 4500f, FaixaEspera = 250f, PrismaMs = 5000f, EstrelasMs = 1900f, SuspenseMs = 360f;

        readonly PecasEditor pecas;
        readonly Pincel p;
        readonly IContextoEditor contexto;
        readonly float w, h;
        readonly RectTransform raiz, giro, mascara;
        readonly Image verso, contorno;
        readonly RawImage frente;
        readonly Image[] prisma = new Image[2];
        readonly Image relevo, cruzada, estrelas, faixa;
        readonly CanvasGroup legenda;
        readonly RectTransform pilula;
        readonly Image icone;
        readonly TextMeshProUGUI nome, situacao;
        readonly GameObject nova;
        readonly GiroCarta giroVerso, giroFrente;
        readonly bool pequena;

        Movimento lugar;
        Valor virada, luz, texto;
        AberturaConfig.Raridade efeito;
        Color cor;
        float tempo;
        bool suspense, calmo, destacada, tremendo;
        AberturaConfig.DadosEspecial especial;
        float especialT, tremorT;

        public CartaRevelada Dados { get; private set; }
        /// <summary>Ja virou ou esta virando.</summary>
        public bool Aberta { get; private set; }
        /// <summary>A frente ja apareceu e a raridade foi mostrada.</summary>
        public bool Vista { get; set; }
        public bool Visivel => raiz.gameObject.activeSelf;
        public BrilhoRaridade.Halo Halo;
        public Vector2 Casa;
        public float EscalaCasa = 1f;
        public RectTransform Raiz => raiz;
        public Vector2 Pos => lugar.Pos;
        public bool FrenteVisivel => frente.gameObject.activeSelf;

        public CartaAbertura(PecasEditor pecas, Pincel p, IContextoEditor contexto, Transform pai, bool pequena)
        {
            (this.pecas, this.p, this.contexto, this.pequena) = (pecas, p, contexto, pequena);
            (w, h) = (pecas.Abertura.cartas.largura, pecas.Abertura.cartas.altura);
            raiz = Centro(pai, "carta", w, h);
            // Tudo dentro da carta parte do canto superior esquerdo dela.
            contorno = p.Imagem(raiz, "abertura/contorno_carta", -70f, -70f, w + 140f, h + 140f);
            contorno.material = pecas.soma;
            giro = Centro(raiz, "giro", w, h);
            verso = p.Imagem(giro, "verso_carta", 0f, 0f, w, h);
            frente = p.Caixa(giro, "frente", 0f, 0f, w, h).gameObject.AddComponent<RawImage>();
            frente.material = pecas.carta;
            frente.raycastTarget = false;
            giroVerso = verso.gameObject.AddComponent<GiroCarta>();
            giroFrente = frente.gameObject.AddComponent<GiroCarta>();
            mascara = p.Caixa(giro, "peliculas", 0f, 0f, w, h);
            mascara.gameObject.AddComponent<RectMask2D>();
            for (var i = 0; i < 2; i++)
                prisma[i] = Pelicula("prisma", w);
            relevo = Pelicula("relevo", w);
            cruzada = Pelicula("cruzada", w);
            estrelas = Pelicula("estrelas", w);
            faixa = Pelicula("faixa", 260f);

            var grupo = p.Caixa(raiz, "legenda", 0f, 0f, w, h);
            legenda = grupo.gameObject.AddComponent<CanvasGroup>();
            legenda.blocksRaycasts = false;
            if (pequena)
                nova = EditorTela.BalaoNova(p, grupo, w, 50f).gameObject;
            else
            {
                pilula = Pincel.SemTema(p.Forma(grupo, "pilula", 0f, 410f, 100f, 42f, new Color32(3, 6, 17, 166), 21f)).rectTransform;
                icone = p.Imagem(pilula, "essencias/comum", 10f, 0f, 42f, 42f);
                nome = p.Texto(pilula, "raridade", 60f, 0f, 260f, 42f, string.Empty, 21f, Color.white, true);
                situacao = p.Texto(grupo, "situacao", -20f, 453f, w + 40f, 23f, string.Empty, 17f, Color.white, false, HorizontalAlignmentOptions.Center);
                nova = EditorTela.BalaoNova(p, grupo, w, 26f).gameObject;
            }
            Guardar();

            Image Pelicula(string qual, float largura)
            {
                var imagem = p.Imagem(mascara, "abertura/pelicula_" + qual, 0f, 0f, largura, h);
                imagem.material = pecas.somaPelicula;
                return imagem;
            }
        }

        static RectTransform Centro(Transform pai, string nome, float w, float h)
        {
            var rect = (RectTransform)new GameObject(nome, typeof(RectTransform)) { layer = pai.gameObject.layer }.transform;
            rect.SetParent(pai, false);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }

        public void Guardar()
        {
            raiz.gameObject.SetActive(false);
            Halo = null;
            Dados = null;
        }

        /// <summary>Recebe a carta, virada para baixo. A imagem ja comeca a carregar aqui.</summary>
        /// <param name="alta">Rara o bastante para ter peliculas na grade.</param>
        public void Preparar(CartaRevelada dados, EconomiaCartas.Raridade raridade, bool alta, bool semMovimento, string textoExtra = null)
        {
            Dados = dados;
            calmo = semMovimento;
            destacada = alta; // na grade, so estas tem brilho atras; as outras contam com o contorno
            efeito = pecas.Abertura.De(dados.RaridadeId);
            cor = Pincel.Cor(efeito.cor);
            Aberta = Vista = suspense = tremendo = false;
            especial = null;
            tempo = 0f;
            Halo = null;
            virada.Ja(0f);
            luz.Ja(0f);
            texto.Ja(0f);
            contexto.Arte(frente, dados.CartaId);
            bool Tem(string qual) => pecas.Abertura.peliculasLigadas && (!pequena || alta) && efeito.peliculas.Contains(qual);
            prisma[0].gameObject.SetActive(Tem("prisma"));
            prisma[1].gameObject.SetActive(Tem("prisma"));
            relevo.gameObject.SetActive(Tem("relevo"));
            cruzada.gameObject.SetActive(Tem("cruzada"));
            estrelas.gameObject.SetActive(Tem("estrelas"));
            faixa.gameObject.SetActive(Tem("faixa"));
            nova.SetActive(dados.Nova);
            if (!pequena)
            {
                nome.text = raridade.nome;
                nome.color = cor;
                icone.sprite = pecas["essencias/" + dados.RaridadeId];
                var largura = 76f + p.Largura(raridade.nome, 21f, true);
                pilula.sizeDelta = new Vector2(largura, 42f);
                pilula.anchoredPosition = new Vector2((w - largura) / 2f, pilula.anchoredPosition.y);
                situacao.text = textoExtra ?? (dados.Nova ? contexto.Traduzir("Nova na coleção") : dados.Essencias > 0 ? contexto.Traduzir("Virou [?] essências", dados.Essencias.ToString()) : contexto.Traduzir("Agora você tem [?]", dados.Copias.ToString()));
                situacao.color = dados.Nova ? Pincel.Cor("#3fe08a") : Pincel.Cor("#cfe0f5");
                situacao.font = dados.Nova ? pecas.semibold : pecas.regular;
            }
            raiz.gameObject.SetActive(true);
            Pintar();
        }

        public void Por(Vector2 pos, float escala, float inclinacao = 0f)
        {
            lugar.Ja(pos, escala, inclinacao);
            lugar.Aplicar(raiz);
        }

        public void Ir(Vector2 pos, float escala, float ms, float atraso = 0f, Curva? curva = null, float inclinacao = 0f) =>
            lugar.Ir(pos, escala, calmo ? 0f : ms, curva ?? Curva.Carta, atraso, inclinacao);

        /// <summary>Treme e acende na cor da raridade, ainda virada.</summary>
        public void Suspense(bool ligado)
        {
            suspense = ligado;
            if (ligado)
                tempo = 0f;
            luz.Ir(ligado ? 1f : 0f, 250f, Curva.Suave);
        }

        /// <summary>Uma luz fraca no verso conta que ali tem coisa boa.</summary>
        public void Insinuar() => luz.Ir(0.5f, 350f, Curva.Suave);

        /// <summary>Onde a carta ampliada fica: no meio da altura e um pouco mais perto do centro da tela.</summary>
        public Vector2 NoAlto(float cresce) => new Vector2(Mathf.LerpUnclamped(Casa.x, 960f, (cresce - 1f) * 0.25f), Mathf.Lerp(Casa.y, 540f, (cresce - 1f) * 1.4f));

        /// <summary>Escolhida, espera a vez balancando.</summary>
        public void Tremer(bool ligado)
        {
            if (tremendo != ligado)
                tremorT = 0f;
            tremendo = ligado;
        }

        /// <summary>Virada das raridades altas: cresce, gira seguindo as chaves e volta ao lugar.</summary>
        public void Apresentar(AberturaConfig.DadosEspecial chaves)
        {
            Tremer(false);
            Virar(0f);
            virada.Ja(1f);
            if (!calmo)
                (especial, especialT) = (chaves, 0f);
            Pintar();
        }

        public void Virar(float ms)
        {
            Tremer(false);
            Suspense(false);
            if (efeito.brilho != null)
                luz.Ir(pequena && !destacada ? ContornoSozinho : Contorno, 250f, Curva.Suave);
            if (Aberta)
                return;
            Aberta = true;
            tempo = 0f;
            virada.Ir(1f, ms, Curva.Virada);
        }

        /// <summary>Contorno forte na cor pedida: e a carta que o jogador veio buscar.</summary>
        public void Evidenciar(Color destaque)
        {
            cor = destaque;
            luz.Ir(1f, 250f, Curva.Suave);
        }

        public void MostrarLegenda() => texto.Ir(1f, 250f, Curva.Suave);

        /// <summary>Entra ja aberta, sem animacao.</summary>
        public void AbrirJa()
        {
            Virar(0f);
            Vista = true;
            Assentar();
            texto.Ja(1f);
        }

        /// <summary>Leva tudo ao fim: usado quando o jogador pede para mostrar de uma vez.</summary>
        public void Assentar()
        {
            especial = null;
            tremendo = false;
            lugar.Assentar();
            virada.Assentar();
            luz.Assentar();
            texto.Assentar();
            Pintar();
        }

        public void Avancar(float ms)
        {
            if (!Visivel)
                return;
            tempo += ms;
            tremorT += ms;
            if (especial != null && (especialT += ms) >= especial.totalMs)
                especial = null;
            lugar.Avancar(ms);
            virada.Avancar(ms);
            luz.Avancar(ms);
            texto.Avancar(ms);
            Pintar();
        }

        void Pintar()
        {
            lugar.Aplicar(raiz);
            if (tremendo && !calmo)
            {
                var s = pecas.Abertura.sequencia;
                var volta = tremorT % (s.tremorMs + s.tremorPausaMs);
                if (volta < s.tremorMs)
                    raiz.localEulerAngles += new Vector3(0f, 0f, s.tremorGraus * Mathf.Sin(volta / s.tremorMs * Mathf.PI * 5f));
            }
            if (especial != null)
            {
                var cresce = Trilha.Em(especial.escala, especialT);
                raiz.localScale *= cresce;
                raiz.anchoredPosition = Movimento.NoPalco(NoAlto(cresce));
            }
            // 0 a 90 graus mostra o verso; de 90 em diante, a frente, sem espelhar.
            var graus = especial != null ? Trilha.Em(especial.giro, especialT) : virada.Atual * 180f;
            var deFrente = graus >= 90f;
            (deFrente ? giroFrente : giroVerso).Graus = deFrente ? graus - 180f : graus;
            giro.anchoredPosition = suspense && !calmo ? new Vector2(Mathf.PingPong(tempo / 90f, 1f) * 3f - 1.5f, 0f) : Vector2.zero;
            if (verso.gameObject.activeSelf == deFrente)
            {
                verso.gameObject.SetActive(!deFrente);
                frente.gameObject.SetActive(deFrente);
            }
            else if (frente.gameObject.activeSelf != deFrente)
                frente.gameObject.SetActive(deFrente);
            var forca = luz.Atual;
            if (suspense && !calmo)
                forca *= Mathf.Lerp(0.45f, 1f, Curva.IrEVoltar.Em(Mathf.PingPong(tempo / SuspenseMs, 1f)));
            contorno.enabled = forca > 0.003f;
            contorno.color = new Color(cor.r, cor.g, cor.b, forca);
            legenda.alpha = texto.Atual;
            // O recorte das peliculas so vale com a carta reta.
            var peliculas = especial == null && virada.Atual >= 1f && efeito != null && efeito.peliculas.Length > 0;
            if (mascara.gameObject.activeSelf != peliculas)
                mascara.gameObject.SetActive(peliculas);
            if (peliculas)
                Peliculas();
        }

        void Peliculas()
        {
            var parte = Mathf.PingPong(tempo / (PrismaMs / 2f), 1f);
            var ida = calmo ? 0f : Curva.IrEVoltar.Em(parte);
            for (var i = 0; i < 2; i++)
            {
                prisma[i].rectTransform.anchoredPosition = new Vector2(ida * w / 2f - i * w, 0f);
                prisma[i].color = new Color(1f, 1f, 1f, Mathf.Lerp(Prisma, Prisma * 0.6f, ida));
            }
            relevo.color = cruzada.color = new Color(1f, 1f, 1f, Desenhos);
            var pulso = calmo ? 0f : Curva.IrEVoltar.Em(Mathf.PingPong(tempo / (EstrelasMs / 2f), 1f));
            estrelas.color = new Color(1f, 1f, 1f, Estrelas * Mathf.Lerp(1f, 0.86f, pulso));
            var volta = Mathf.Max(0f, tempo - FaixaEspera) % FaixaMs / (FaixaMs * 0.24f);
            faixa.rectTransform.anchoredPosition = new Vector2(calmo ? -300f : Mathf.Lerp(-300f, 330f, Curva.IrEVoltar.Em(volta)), 0f);
            faixa.color = new Color(1f, 1f, 1f, Faixa);
        }
    }

    /// <summary>Gira a imagem em torno do eixo vertical, com perspectiva. A camera da tela nao tem profundidade, entao a conta e feita na malha.</summary>
    public sealed class GiroCarta : BaseMeshEffect
    {
        const float Distancia = 1500f;
        const int Colunas = 10;
        float graus;

        public float Graus
        {
            set
            {
                if (graus == value)
                    return;
                graus = value;
                graphic.SetVerticesDirty();
            }
        }

        public override void ModifyMesh(VertexHelper malha)
        {
            if (Mathf.Abs(graus) < 0.01f || malha.currentVertCount < 4)
                return;
            UIVertex a = default, b = default;
            malha.PopulateUIVertex(ref a, 0); // canto de baixo, a esquerda
            malha.PopulateUIVertex(ref b, 2); // canto de cima, a direita
            float seno = Mathf.Sin(graus * Mathf.Deg2Rad), cosseno = Mathf.Cos(graus * Mathf.Deg2Rad);
            Vector2 meio = (a.position + b.position) / 2f, metade = (b.position - a.position) / 2f;
            malha.Clear();
            for (var i = 0; i <= Colunas; i++)
            {
                var parte = i / (float)Colunas;
                var x = Mathf.Lerp(-metade.x, metade.x, parte);
                var perto = Distancia / (Distancia + x * seno);
                var u = Mathf.Lerp(a.uv0.x, b.uv0.x, parte);
                malha.AddVert(new Vector3(meio.x + x * cosseno * perto, meio.y - metade.y * perto), a.color, new Vector2(u, a.uv0.y));
                malha.AddVert(new Vector3(meio.x + x * cosseno * perto, meio.y + metade.y * perto), a.color, new Vector2(u, b.uv0.y));
                if (i == 0)
                    continue;
                var n = i * 2;
                malha.AddTriangle(n - 2, n - 1, n + 1);
                malha.AddTriangle(n - 2, n + 1, n);
            }
        }
    }
}
