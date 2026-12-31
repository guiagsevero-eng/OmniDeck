using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OmniDeck.Decks
{
    /// <summary>Desenha as pecas do editor. Medidas em 1920x1080, a partir do canto superior esquerdo do pai.</summary>
    public sealed class Pincel
    {
        // Quanto o desenho de cada peca passa do retangulo do elemento (brilho).
        static readonly Dictionary<string, float> Brilho = new Dictionary<string, float>
            { ["painel"] = 8f, ["botao"] = 8f, ["primario"] = 8f, ["campo"] = 8f, ["chip"] = 6f, ["aba"] = 2f, ["dica"] = 6f, ["zona"] = 6f, ["carta"] = 8f };
        // Altura da linha das fontes Noto Sans, em partes do tamanho.
        const float Linha = 1.362f;
        // A fonte em atlas sai 0,4% mais larga que no navegador.
        const float Espacamento = -0.4f;

        static readonly Dictionary<string, Color> lidas = new Dictionary<string, Color>();
        static readonly Dictionary<(Vector4, float), Sprite> formas = new Dictionary<(Vector4, float), Sprite>();

        public readonly PecasEditor Pecas;
        TextMeshProUGUI regua;

        public Pincel(PecasEditor pecas) => Pecas = pecas;

        public static Color Cor(string hex)
        {
            if (!lidas.TryGetValue(hex, out var cor))
            {
                ColorUtility.TryParseHtmlString(hex, out cor);
                lidas[hex] = cor;
            }
            return cor;
        }

        public Color Do(string nome) => Cor(Pecas.Layout.cores[nome]);

        public RectTransform Caixa(Transform pai, string nome, float x, float y, float w, float h)
        {
            var rect = (RectTransform)new GameObject(nome, typeof(RectTransform)) { layer = pai.gameObject.layer }.transform;
            rect.SetParent(pai, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }

        public Image Imagem(Transform pai, string nome, float x, float y, float w, float h, float alfa = 1f)
        {
            var imagem = Caixa(pai, nome.Substring(nome.LastIndexOf('/') + 1), x, y, w, h).gameObject.AddComponent<Image>();
            imagem.sprite = Pecas[nome];
            imagem.raycastTarget = false;
            imagem.color = new Color(1f, 1f, 1f, alfa);
            return imagem;
        }

        /// <summary>Peca fatiada em 9, com o brilho para fora do retangulo.</summary>
        public Image Peca(Transform pai, string peca, float x, float y, float w, float h)
        {
            Brilho.TryGetValue(peca.Split('_')[0], out var fora);
            var dados = Pecas.Layout.pecas[peca];
            var minimo = dados.fatia * 2f; // menor que isso, os cantos se deformam
            var imagem = Caixa(pai, peca, x - fora, y - fora, Mathf.Max(w + fora * 2f, minimo), Mathf.Max(h + fora * 2f, minimo)).gameObject.AddComponent<PecaFatiada>();
            imagem.sprite = Pecas["pecas/" + peca];
            imagem.raycastTarget = false;
            imagem.type = Image.Type.Sliced;
            imagem.material = peca.StartsWith("zona") || peca == "carta_selecionada" ? null : Pecas.tema;
            return imagem;
        }

        /// <summary>Retangulo com cantos redondos, em cor lisa. Raios: superior esquerdo, superior direito, inferior direito, inferior esquerdo.</summary>
        public Image Forma(Transform pai, string nome, float x, float y, float w, float h, Color cor, Vector4 raios, Color? borda = null, float largura = 1f)
        {
            var fundo = Caixa(pai, nome, x, y, w, h).gameObject.AddComponent<Image>();
            fundo.color = cor;
            fundo.raycastTarget = false;
            fundo.material = Pecas.tema;
            Fatiar(fundo, raios, 0f);
            if (borda.HasValue)
            {
                var traco = Caixa(fundo.transform, "borda", 0f, 0f, w, h).gameObject.AddComponent<Image>();
                traco.color = borda.Value;
                traco.raycastTarget = false;
                traco.material = Pecas.tema;
                Fatiar(traco, raios, largura);
            }
            return fundo;
        }

        public Image Forma(Transform pai, string nome, float x, float y, float w, float h, Color cor, float raio, Color? borda = null, float largura = 1f) =>
            Forma(pai, nome, x, y, w, h, cor, Vector4.one * raio, borda, largura);

        /// <summary>Cores que tem significado (raridade, tipo de carta, "no deck") nao acompanham o papel de parede.</summary>
        public static Image SemTema(Image imagem)
        {
            foreach (var parte in imagem.GetComponentsInChildren<Image>())
                parte.material = null;
            return imagem;
        }

        static void Fatiar(Image imagem, Vector4 raios, float borda)
        {
            imagem.sprite = Desenhar(raios, borda);
            imagem.type = Image.Type.Sliced;
        }

        // Quadro de cantos redondos em 3x, com 1 ponto transparente em volta para a borda ficar suave.
        static Sprite Desenhar(Vector4 raios, float borda)
        {
            if (formas.TryGetValue((raios, borda), out var pronto) && pronto != null)
                return pronto;
            const int escala = 3;
            var maior = Mathf.Max(raios.x, raios.y, raios.z, raios.w, borda) + 1f;
            var lado = Mathf.CeilToInt(maior * 2f + 2f) * escala;
            var textura = new Texture2D(lado, lado, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Forma", hideFlags = HideFlags.HideAndDontSave };
            var meio = lado / 2f;
            for (var py = 0; py < lado; py++)
                for (var px = 0; px < lado; px++)
                {
                    float cx = px + 0.5f - meio, cy = py + 0.5f - meio;
                    var raio = (cy > 0f ? cx < 0f ? raios.x : raios.y : cx > 0f ? raios.z : raios.w) * escala;
                    var q = new Vector2(Mathf.Abs(cx) - meio + raio, Mathf.Abs(cy) - meio + raio);
                    var d = new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - raio;
                    var alfa = Mathf.Clamp01(0.5f - d);
                    if (borda > 0f)
                        alfa *= Mathf.Clamp01(d + borda * escala + 0.5f);
                    textura.SetPixel(px, py, new Color(1f, 1f, 1f, alfa));
                }
            textura.Apply();
            var fatia = Vector4.one * Mathf.Ceil(maior) * escala;
            var sprite = Sprite.Create(textura, new Rect(0f, 0f, lado, lado), Vector2.one / 2f, 100f * escala, 0, SpriteMeshType.FullRect, fatia);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return formas[(raios, borda)] = sprite;
        }

        /// <summary>Luz em volta de um retangulo de cantos redondos.</summary>
        public Image Luz(Transform pai, float x, float y, float w, float h, float raio, float espalha, float borrao, Color cor)
        {
            var fora = espalha + borrao;
            var imagem = Caixa(pai, "luz", x - fora, y - fora, w + fora * 2f, h + fora * 2f).gameObject.AddComponent<Image>();
            imagem.color = cor;
            imagem.raycastTarget = false;
            imagem.type = Image.Type.Sliced;
            var chave = (new Vector4(raio, espalha, borrao, -1f), 0f);
            if (!formas.TryGetValue(chave, out var sprite) || sprite == null)
            {
                var canto = Mathf.CeilToInt(fora + borrao + raio + espalha) + 2;
                var lado = canto * 2;
                var textura = new Texture2D(lado, lado, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Luz", hideFlags = HideFlags.HideAndDontSave };
                float meio = lado / 2f - borrao, r = raio + espalha, sigma = borrao / 2f;
                for (var py = 0; py < lado; py++)
                    for (var px = 0; px < lado; px++)
                    {
                        var q = new Vector2(Mathf.Abs(px + 0.5f - lado / 2f) - meio + r, Mathf.Abs(py + 0.5f - lado / 2f) - meio + r);
                        var d = new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
                        textura.SetPixel(px, py, new Color(1f, 1f, 1f, Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(-2f * sigma, 2f * sigma, d))));
                    }
                textura.Apply();
                sprite = Sprite.Create(textura, new Rect(0f, 0f, lado, lado), Vector2.one / 2f, 100f, 0, SpriteMeshType.FullRect, Vector4.one * (canto - 1));
                sprite.hideFlags = HideFlags.HideAndDontSave;
                formas[chave] = sprite;
            }
            imagem.sprite = sprite;
            return imagem;
        }

        // ---------------------------------------------------------------- texto

        public TextMeshProUGUI Texto(Transform pai, string nome, float x, float y, float w, float h, string conteudo, float tamanho, Color cor, bool forte = false,
            HorizontalAlignmentOptions alinhamento = HorizontalAlignmentOptions.Left)
        {
            var texto = Caixa(pai, nome, x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
            texto.font = forte ? Pecas.semibold : Pecas.regular;
            texto.fontSize = tamanho;
            texto.color = cor;
            texto.horizontalAlignment = alinhamento;
            texto.verticalAlignment = VerticalAlignmentOptions.Middle;
            texto.textWrappingMode = TextWrappingModes.NoWrap;
            texto.overflowMode = TextOverflowModes.Overflow;
            texto.raycastTarget = false;
            texto.richText = false;
            texto.characterSpacing = Espacamento;
            texto.text = conteudo;
            Assentar(texto.rectTransform, tamanho, h);
            return texto;
        }

        /// <summary>Texto de varias linhas, com a altura de linha pedida. O que nao couber termina em reticencias.</summary>
        public TextMeshProUGUI Paragrafo(Transform pai, string nome, float x, float y, float w, float h, string conteudo, float tamanho, float linha, Color cor, bool forte = false,
            HorizontalAlignmentOptions alinhamento = HorizontalAlignmentOptions.Left, bool aoMeio = false)
        {
            var sobra = (linha - Linha * tamanho) / 2f;
            var texto = Texto(pai, nome, x, y + (aoMeio ? 0f : sobra), w, aoMeio ? h : Linha * tamanho, conteudo, tamanho, cor, forte, alinhamento);
            if (!aoMeio)
                texto.rectTransform.sizeDelta = new Vector2(w, h - sobra);
            texto.verticalAlignment = aoMeio ? VerticalAlignmentOptions.Middle : VerticalAlignmentOptions.Top;
            texto.textWrappingMode = TextWrappingModes.Normal;
            texto.overflowMode = TextOverflowModes.Ellipsis;
            texto.lineSpacing = (linha / tamanho - Linha) * 100f;
            return texto;
        }

        // As letras do modelo assentam em pixel inteiro. Aqui tambem: alem de casar, o texto fica mais nitido.
        static void Assentar(RectTransform caixa, float tamanho, float h)
        {
            float topo = 0f, sobe = Mathf.Round(1.069f * tamanho), desce = Mathf.Round(0.293f * tamanho);
            for (var t = caixa; t != null && t.pivot == new Vector2(0f, 1f); t = t.parent as RectTransform)
                topo -= t.anchoredPosition.y;
            var certa = Mathf.Round(topo + (h - sobe - desce) / 2f + sobe);
            var atual = topo + (h - Linha * tamanho) / 2f + 1.069f * tamanho;
            caixa.anchoredPosition += Vector2.up * (atual - certa);
        }

        public float Largura(string conteudo, float tamanho, bool forte)
        {
            if (regua == null)
            {
                regua = new GameObject("regua", typeof(RectTransform)) { hideFlags = HideFlags.HideAndDontSave }.AddComponent<TextMeshProUGUI>();
                regua.textWrappingMode = TextWrappingModes.NoWrap;
                regua.richText = false;
                regua.characterSpacing = Espacamento;
            }
            regua.font = forte ? Pecas.semibold : Pecas.regular;
            regua.fontSize = tamanho;
            return regua.GetPreferredValues(conteudo, float.PositiveInfinity, float.PositiveInfinity).x;
        }

        // ---------------------------------------------------------------- botoes

        /// <summary>Botao com icone e texto centrados. Sem largura, usa a do conteudo.</summary>
        public BotaoEditor Botao(Transform pai, string nome, string estilo, float x, float y, float h, string icone, string rotulo, Action acao, float w = 0f, float tamanho = 18f,
            float margem = 16f, float ladoIcone = 26f, float vao = 9f, bool ativo = true, bool ligado = false, string final = null, float ladoFinal = 16f, bool forte = true)
        {
            var texto = string.IsNullOrEmpty(rotulo) ? 0f : Largura(rotulo, tamanho, forte);
            var conteudo = (icone != null ? ladoIcone : 0f) + (icone != null && texto > 0f ? vao : 0f) + texto + (final != null ? vao + ladoFinal : 0f);
            if (w <= 0f)
                w = conteudo + margem * 2f;
            var botao = Vazio(pai, nome, estilo, x, y, w, h, acao, ativo, ligado);
            var cor = !ativo ? Cor("#5f7396") : estilo == "chip" && !ligado ? Cor("#cfe0f5") : estilo == "aba" ? ligado ? Color.white : Cor("#a9bfde") : Do("texto");
            var cx = (w - conteudo) / 2f;
            if (icone != null)
            {
                Imagem(botao.transform, "icones/" + icone, cx, (h - ladoIcone) / 2f, ladoIcone, ladoIcone, ativo ? 1f : 0.35f);
                cx += ladoIcone + vao;
            }
            if (texto > 0f)
                Texto(botao.transform, "texto", cx, 0f, texto, h, rotulo, tamanho, cor, forte);
            if (final != null)
                Imagem(botao.transform, "icones/" + final, w - (w - conteudo) / 2f - ladoFinal, (h - ladoFinal) / 2f, ladoFinal, ladoFinal);
            return botao;
        }

        /// <summary>So a peca e o clique; quem chama desenha o conteudo.</summary>
        public BotaoEditor Vazio(Transform pai, string nome, string estilo, float x, float y, float w, float h, Action acao, bool ativo = true, bool ligado = false, Action apagado = null)
        {
            var rect = Caixa(pai, nome, x, y, w, h);
            var alvo = rect.gameObject.AddComponent<Image>();
            alvo.color = Color.clear;
            var botao = rect.gameObject.AddComponent<BotaoEditor>();
            var normal = estilo == null ? null : ativo ? estilo + (estilo == "chip" || estilo == "aba" ? ligado ? "_ligado" : "_desligado" : ligado ? "_hover" : "_normal") : estilo == "chip" ? "chip_desligado" : estilo + "_desativado"; // o chip nao tem desenho proprio de desativado: muda so a cor da letra
            if (estilo == "aba")
                normal = ligado ? "aba_ligada" : "aba_desligada";
            botao.Preparar(this, normal, estilo == null || !ativo || ligado && estilo != "botao" ? null : estilo + "_hover",
                ativo && (estilo == "botao" || estilo == "primario") ? estilo + "_pressionado" : null, w, h, ativo ? acao : apagado);
            return botao;
        }

        public void Limpar(Transform pai)
        {
            for (var i = pai.childCount - 1; i >= 0; i--)
                Tirar(pai.GetChild(i));
        }

        public void Tirar(Transform filho)
        {
            if (filho == null)
                return;
            filho.SetParent(null, false); // Destroy so age no fim do quadro
            if (Application.isPlaying)
                UnityEngine.Object.Destroy(filho.gameObject);
            else
                UnityEngine.Object.DestroyImmediate(filho.gameObject);
        }
    }

    /// <summary>Clique com os desenhos de normal, mouse em cima e pressionado.</summary>
    public sealed class BotaoEditor : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
    {
        Image peca;
        Sprite normal, hover, pressionado;
        Action acao;
        bool dentro, apertado;

        public bool Ativo => acao != null;
        /// <summary>Acao do botao direito do mouse, quando existe.</summary>
        public Action Direito { get; set; }
        /// <summary>Qualquer botao do mouse segurado: faz isto uma vez, ainda apertado, e o clique que vem ao soltar nao vale.</summary>
        public Action Segurado { get; set; }
        /// <summary>Tempo ate valer. Maior que o de um clique calmo, para quem aperta e logo arrasta nao ganhar uma copia.</summary>
        public const float TempoSegurando = 0.45f;
        Coroutine contagem;
        /// <summary>Este aperto ja fez a acao de segurar.</summary>
        internal bool Segurou { get; private set; }

        internal void PararDeSegurar()
        {
            if (contagem != null)
                StopCoroutine(contagem);
            contagem = null;
        }

        System.Collections.IEnumerator Contar()
        {
            yield return new WaitForSecondsRealtime(TempoSegurando);
            contagem = null;
            Segurou = true;
            Segurado?.Invoke();
        }
        /// <summary>O mouse entrou (verdadeiro) ou saiu.</summary>
        public Action<bool> Passou { get; set; }
        /// <summary>A carta que este botao mostra, quando e uma.</summary>
        internal EditorTela.CartaNaTela Carta { get; set; }

        Image fundo;
        bool fundoLigado;

        /// <summary>Fundo que aparece com o mouse em cima ou quando a opcao esta ligada.</summary>
        internal void Fundo(Image imagem, bool ligado)
        {
            (fundo, fundoLigado) = (imagem, ligado);
            Pintar();
        }

        internal void Preparar(Pincel pincel, string desenho, string comMouse, string apertando, float w, float h, Action aoClicar)
        {
            acao = aoClicar;
            if (desenho == null)
                return;
            peca = pincel.Peca(transform, desenho, 0f, 0f, w, h);
            if (desenho.StartsWith("primario"))
                peca.color = TomLegivel();
            normal = peca.sprite;
            hover = comMouse == null ? normal : pincel.Pecas["pecas/" + comMouse];
            pressionado = apertando == null ? hover : pincel.Pecas["pecas/" + apertando];
        }

        // Cor do papel de parede clara demais (amarelo, verde-limao) apaga o texto branco: escurece o botao ate dar para ler.
        static Color TomLegivel()
        {
            var tema = Shader.GetGlobalVector("_OmniTema");
            if (tema.z < 0.5f)
                return Color.white;
            var cor = Color.HSVToRGB(Mathf.Repeat(tema.x, 1f), Mathf.Clamp01(0.85f * tema.y), 1f).linear;
            var luz = 0.2126f * cor.r + 0.7152f * cor.g + 0.0722f * cor.b;
            var tom = luz <= 0.25f ? 1f : Mathf.Pow(0.25f / luz, 1f / 2.2f);
            return new Color(tom, tom, tom, 1f);
        }

        void Pintar()
        {
            if (peca != null && Ativo)
                peca.sprite = apertado && dentro ? pressionado : dentro ? hover : normal;
            if (fundo != null)
                fundo.color = new Color(fundo.color.r, fundo.color.g, fundo.color.b, fundoLigado ? 1f : dentro && Ativo ? 0.45f : 0f);
        }

        public void Focar(bool ligado)
        {
            if (dentro != ligado)
                Passou?.Invoke(ligado);
            dentro = ligado;
            Pintar();
        }

        public void Acionar() => acao?.Invoke();

        public void OnPointerEnter(PointerEventData e) => Focar(true);
        public void OnPointerExit(PointerEventData e) { PararDeSegurar(); Focar(false); }
        public void OnPointerDown(PointerEventData e) 
        {
            apertado = e.button == PointerEventData.InputButton.Left;
            Pintar();
            PararDeSegurar();
            Segurou = false;
            if (Segurado != null && e.button != PointerEventData.InputButton.Middle)
                contagem = StartCoroutine(Contar());
        }
        public void OnPointerUp(PointerEventData e) { PararDeSegurar(); apertado = false; Pintar(); }
        public void OnPointerClick(PointerEventData e)
        {
            PararDeSegurar();
            if (Segurou)
            {
                Segurou = false;
                return;
            }
            if (e.button == PointerEventData.InputButton.Left)
                Acionar();
            else if (e.button == PointerEventData.InputButton.Right)
                Direito?.Invoke();
        }
    }

    /// <summary>Degrade vertical sobre a cor da imagem.</summary>
    [RequireComponent(typeof(Graphic))]
    public sealed class DegradeVertical : BaseMeshEffect
    {
        public Color cima = Color.white, baixo = Color.white;

        public override void ModifyMesh(VertexHelper malha)
        {
            var altura = ((RectTransform)transform).rect;
            var v = new UIVertex();
            for (var i = 0; i < malha.currentVertCount; i++)
            {
                malha.PopulateUIVertex(ref v, i);
                v.color = Color.Lerp(baixo, cima, Mathf.InverseLerp(altura.yMin, altura.yMax, v.position.y));
                malha.SetUIVertex(v, i);
            }
        }
    }

    /// <summary>
    /// Imagem em nove fatias que nao espreme o meio. Em um botao estreito, a Image comum le o meio de uma versao borrada da textura
    /// e a borda some; aqui, se falta espaco, usa so um pedaco do meio.
    /// </summary>
    public sealed class PecaFatiada : Image
    {
        protected override void OnPopulateMesh(VertexHelper malha)
        {
            malha.Clear();
            if (sprite == null)
                return;
            var r = GetPixelAdjustedRect();
            var fora = UnityEngine.Sprites.DataUtility.GetOuterUV(sprite);
            var dentro = UnityEngine.Sprites.DataUtility.GetInnerUV(sprite);
            var borda = sprite.border * (100f / sprite.pixelsPerUnit);
            var tamanho = sprite.rect.size * (100f / sprite.pixelsPerUnit);
            var (xs, us) = Cortes(r.xMin, r.xMax, borda.x, borda.z, tamanho.x, fora.x, dentro.x, dentro.z, fora.z);
            var (ys, vs) = Cortes(r.yMin, r.yMax, borda.y, borda.w, tamanho.y, fora.y, dentro.y, dentro.w, fora.w);
            for (var i = 0; i < 3; i++)
                for (var j = 0; j < 3; j++)
                {
                    if (i == 1 && j == 1 && !fillCenter || xs[i * 2 + 1] <= xs[i * 2] || ys[j * 2 + 1] <= ys[j * 2])
                        continue;
                    var n = malha.currentVertCount;
                    foreach (var (a, b) in new[] { (0, 0), (0, 1), (1, 1), (1, 0) })
                        malha.AddVert(new Vector3(xs[i * 2 + a], ys[j * 2 + b]), color, new Vector2(us[i * 2 + a], vs[j * 2 + b]));
                    malha.AddTriangle(n, n + 1, n + 2);
                    malha.AddTriangle(n, n + 2, n + 3);
                }
        }

        // Inicio e fim de cada uma das tres fatias, na tela e na textura.
        static (float[], float[]) Cortes(float de, float ate, float antes, float depois, float natural, float u0, float u1, float u2, float u3)
        {
            var meio = Mathf.Max(0f, ate - de - antes - depois);
            var parte = Mathf.Min(1f, meio / Mathf.Max(0.01f, natural - antes - depois)) / 2f;
            var centro = (u1 + u2) / 2f;
            return (new[] { de, de + antes, de + antes, ate - depois, ate - depois, ate },
                new[] { u0, u1, centro - (u2 - u1) * parte, centro + (u2 - u1) * parte, u2, u3 });
        }
    }
}
