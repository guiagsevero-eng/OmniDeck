using System;
using System.Collections.Generic;
using System.Linq;
using MDPro3;
using OmniDeck.Decks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OmniDeck.Confronto
{
    // Pecas da cena: arena, retratos, cartas, faixa e avisos.
    public sealed partial class ConfrontoTela
    {
        const float LR = 620f, AR = 744f; // retrato

        RectTransform arena, palco, areaVs, areaNomes, areaMesa, areaAvisos, areaFaixa, areaOrdem, areaAnuncio, vs, ladoEu, ladoEle, titulo;
        Image corEu, corEle, raio, clarao, barra, faixa;
        CanvasGroup grupoArena, grupoVs, grupoNomes, grupoFaixa, grupoLados, escolhaPalco, escolhaBarra;
        RectTransform retratoEu;
        RawImage retratoDele;
        Material cinzaEu, cinzaDele;
        RectTransform raiosEu, raiosDele;
        ParticulasUI.Grupo particulas;
        RectTransform moeda, faceEu, faceDele;
        Valor giroDaMoeda;
        float tremor, tremorT, ultimoClarao, claraoForca, claraoT, girar;
        bool? coroado;
        Movimento lugarEu, lugarDele;
        Valor escolhaVisivel, entrada, lados, vsTamanho, vsVisivel, raioVisivel, conjunto, faixaAltura, faixaTopo, faixaVisivel, apagado, coroa;

        void Montar()
        {
            RectTransform Cheio(Transform pai, string nome)
            {
                var rect = p.Caixa(pai, nome, 0f, 0f, 0f, 0f);
                (rect.anchorMin, rect.anchorMax, rect.pivot, rect.offsetMin, rect.offsetMax) = (Vector2.zero, Vector2.one, Vector2.one / 2f, Vector2.zero, Vector2.zero);
                return rect;
            }
            RectTransform Meio(Transform pai, string nome, float w = 1920f, float h = 1080f)
            {
                var rect = p.Caixa(pai, nome, 0f, 0f, w, h);
                (rect.anchorMin, rect.anchorMax, rect.pivot, rect.anchoredPosition) = (Vector2.one / 2f, Vector2.one / 2f, Vector2.one / 2f, Vector2.zero);
                return rect;
            }
            escolhaPalco = Grupo(escolha.palco);
            escolhaBarra = Grupo((RectTransform)escolha.barra.parent);

            // Clique fora dos botoes adianta a espera.
            var fora = Cheio(transform, "clique").gameObject.AddComponent<Image>();
            fora.color = Color.clear;
            fora.gameObject.AddComponent<CliqueFora>().Acao = Adiantar;

            arena = Meio(transform, "arena");
            grupoArena = Grupo(arena);
            Pincel.SemTema(p.Imagem(arena, "confronto/fundo_confronto", 0f, 0f, 1920f, 1080f));
            var doisLados = Meio(arena, "lados");
            grupoLados = Grupo(doisLados);
            corEu = Pincel.SemTema(p.Imagem(doisLados, "confronto/lado_esquerdo", 0f, 0f, 1100f, 1080f));
            corEle = Pincel.SemTema(p.Imagem(doisLados, "confronto/lado_direito", 820f, 0f, 1100f, 1080f));
            corEu.color = Cor("#2f8cf0");
            (ladoEu, ladoEle) = (corEu.rectTransform, corEle.rectTransform);
            raio = Pincel.SemTema(p.Imagem(arena, "confronto/raio_central", 750f, 0f, 420f, 1080f));

            palco = Meio(transform, "palco");
            RectTransform Raios(string nome) { var r = Pincel.SemTema(p.Imagem(palco, "confronto/raios_vitoria", 0f, 0f, 900f, 900f)).rectTransform; r.name = nome; Centrar(r); return r; }
            (raiosEu, raiosDele) = (Raios("raios_eu"), Raios("raios_dele"));
            raiosEu.GetComponent<Image>().color = Cor("#7fd0ff");
            var eu = Meio(palco, "eu", LR, AR).gameObject.AddComponent<RawImage>();
            eu.raycastTarget = false;
            eu.material = cinzaEu = new Material(escolha.cinza);
            retratoEu = eu.rectTransform;

            areaVs = Meio(palco, "vs");
            grupoVs = Grupo(areaVs);
            var sombra = p.Forma(areaVs, "base", -960f, 660f, 3840f, 420f, Color.white, 0f);
            Pincel.SemTema(sombra);
            var degrade = sombra.gameObject.AddComponent<DegradeVertical>();
            (degrade.cima, degrade.baixo) = (new Color32(3, 10, 28, 0), new Color32(3, 10, 28, 235));
            vs = Pincel.SemTema(p.Imagem(areaVs, "confronto/vs", 600f, 222f, 720f, 480f)).rectTransform;
            Centrar(vs, new Vector2(960f, 462f));
            areaNomes = Meio(areaVs, "nomes");
            grupoNomes = Grupo(areaNomes);

            areaMesa = Meio(palco, "mesa");
            titulo = Meio(palco, "titulo");
            particulas = new ParticulasUI.Grupo(p.Pecas, Meio(palco, "particulas"), new[] { "particula_papel", "particula_cristal", "particula_estrela" });
            areaFaixa = Meio(palco, "faixa", 1920f, 240f);
            grupoFaixa = Grupo(areaFaixa);
            areaOrdem = Meio(palco, "ordem");
            areaAnuncio = Meio(palco, "anuncio");
            areaAvisos = Meio(palco, "avisos");
            clarao = Cheio(transform, "clarao").gameObject.AddComponent<Image>();
            clarao.raycastTarget = false;
            clarao.color = Color.clear;
            var voltar = Meio(palco, "voltar");
            p.Botao(voltar, "voltar", "botao", 24f, 22f, 46f, "voltar", null, () => Sair?.Invoke(), 46f);
            foco = new NavegacaoFoco(p, palco, () => new Transform[] { areaMesa, areaOrdem, areaAvisos });
        }

        CanvasGroup Grupo(RectTransform rect) => rect.TryGetComponent<CanvasGroup>(out var g) ? g : rect.gameObject.AddComponent<CanvasGroup>();

        static void Centrar(RectTransform rect, Vector2? pos = null)
        {
            (rect.anchorMin, rect.anchorMax, rect.pivot) = (Vector2.one / 2f, Vector2.one / 2f, Vector2.one / 2f);
            rect.anchoredPosition = pos.HasValue ? Movimento.NoPalco(pos.Value) : Vector2.zero;
        }

        void MostrarEscolha()
        {
            foreach (var g in new[] { escolhaPalco, escolhaBarra })
            {
                g.alpha = escolhaVisivel.Atual;
                g.blocksRaycasts = g.interactable = !Aberto;
            }
            var x = -60f * (1f - escolhaVisivel.Atual);
            escolha.palco.anchoredPosition = new Vector2(x * escolha.palco.localScale.x, escolha.palco.anchoredPosition.y);
        }

        // ---------------------------------------------------------------- confronto

        void Preparar(RawImage retrato)
        {
            LimparMesa();
            LimparOrdem();
            p.Limpar(areaAnuncio);
            p.Limpar(areaAvisos);
            coroado = null;
            coroa.Ja(0f);
            apagado.Ja(0f);
            faixaVisivel.Ja(0f);

            corEle.color = Cor(dados.Ele.cor);
            raiosDele.GetComponent<Image>().color = Cor(dados.Ele.cor);
            // O mesmo objeto que estava no painel. O lugar de partida e onde ele ja aparece.
            retratoDele = retrato;
            var rect = retrato.rectTransform;
            rect.SetParent(palco, false);
            rect.SetSiblingIndex(retratoEu.GetSiblingIndex() + 1);
            Centrar(rect);
            rect.sizeDelta = new Vector2(LR, AR);
            retrato.material = cinzaDele = cinzaDele != null ? cinzaDele : new Material(escolha.cinza);
            var c = config.confronto;
            lugarDele.Ja(new Vector2(1623f, 338f), 0.58f);
            lugarEu.Ja(new Vector2(-420f, c.eu.y), c.retratoEscala);
            escolhaVisivel.Ja(1f);
            entrada.Ja(0f);
            lados.Ja(0f);
            conjunto.Ja(1f);
            vsVisivel.Ja(0f);
            raioVisivel.Ja(0f);
            grupoLados.alpha = 1f;

            retratoEu.GetComponent<RawImage>().texture = dados.MeuRetrato != null ? dados.MeuRetrato : Resources.Load<Texture2D>("Oponentes/jogador");
            p.Limpar(areaNomes);
            Sombreado(areaNomes, 90f, 846f, 760f, 66f, dados.Eu, dados.Eu.Length > 16 ? 42f : 58f, 4f, HorizontalAlignmentOptions.Left);
            if (dados.MeuDeck != null)
            {
                escolha.PorCaixa(areaNomes, dados.MeuDeck, 86f, 910f, 54f, 56f);
                p.Texto(areaNomes, "deck", 146f, 912f, 690f, 52f, dados.MeuDeck.Nome, 23f, Cor("#e3edf9")).overflowMode = TextOverflowModes.Ellipsis;
            }
            var o = dados.Ele;
            Sombreado(areaNomes, 1070f, 846f, 760f, 66f, o.nome, o.nome.Length > 16 ? 42f : 58f, 4f, HorizontalAlignmentOptions.Right);
            escolha.Nivel(areaNomes, o.dificuldade, 1682f, 910f, 38f, 30f);
            p.Texto(areaNomes, "estilo", 1070f, 912f, 598f, 32f, o.estilo, 23f, Cor("#e3edf9"), false, HorizontalAlignmentOptions.Right);
            p.Limpar(areaAvisos);
            p.Texto(areaAvisos, "preparando", 660f, 974f, 600f, 26f, T("Preparando o duelo"), 19f, Cor("#cfe0f5"), false, HorizontalAlignmentOptions.Center);
            Pincel.SemTema(p.Forma(areaAvisos, "trilho", 750f, 1009f, 420f, 6f, new Color32(14, 26, 48, 204), 3f));
            barra = p.Forma(areaAvisos, "progresso", 750f, 1009f, 0f, 6f, Cor("#6cc4ff"), 3f);
            if (!dados.Regras.Padrao)
                p.Texto(areaAvisos, "regras", 660f, 1020f, 600f, 26f, T("Mão de [?], compra [?]", dados.Regras.Mao, dados.Regras.Compra), 19f, Cor("#cfe0f5"), false, HorizontalAlignmentOptions.Center);
        }

        void EntrarNaArena()
        {
            var c = config.confronto;
            var ms = Calmo ? 0f : c.entrarMs;
            escolhaVisivel.Ir(0f, config.escolha.saidaMs, Curva.Suave);
            entrada.Ir(1f, 260f, Curva.Suave);
            lados.Ir(1f, ms, Curva.Carta);
            conjunto.Ir(1f, 0f, Curva.Suave);
            raioVisivel.Ir(1f, 200f, Curva.Suave, 250f);
            lugarEu.Ir(c.eu.Pos, c.retratoEscala, ms, Curva.Carta);
            lugarDele.Ir(c.ele.Pos, c.retratoEscala, ms, Curva.Carta);
            vsTamanho.Ja(2.4f);
        }

        void BaterVs()
        {
            vsTamanho.Ir(1f, Calmo ? 0f : config.confronto.vsMs, new Curva(0.3f, 1.6f, 0.5f, 1f));
            vsVisivel.Ir(1f, 150f, Curva.Suave);
        }

        void Progresso(float parte)
        {
            // Passado o tempo minimo, a barra quase para: ela so termina quando o oponente entra.
            if (barra != null)
                barra.rectTransform.sizeDelta = new Vector2(420f * (pediuMao ? Quadro.Chegar.Em(Mathf.Clamp01(parte)) : Mathf.Min(0.95f, Quadro.Chegar.Em(Mathf.Clamp01(parte)))), 6f);
        }

        void MostrarFalha(string motivo)
        {
            LimparMesa();
            LimparOrdem();
            Titulo(string.Empty, string.Empty);
            faixaVisivel.Ja(0f);
            p.Limpar(areaAnuncio);
            p.Limpar(areaAvisos);
            barra = null;
            p.Texto(areaAvisos, "motivo", 360f, 934f, 1200f, 34f, motivo, 23f, Color.white, true, HorizontalAlignmentOptions.Center);
            p.Botao(areaAvisos, "sair", "botao", 742f, 984f, 50f, null, T("Voltar"), () => Sair?.Invoke(), 150f);
            var denovo = p.Botao(areaAvisos, "denovo", "primario", 904f, 984f, 50f, null, T("Tentar de novo"), Repetir, 274f);
            foco.Ir(denovo);
        }

        void Repetir()
        {
            var retrato = retratoDele;
            retratoDele = null; // continua sendo o mesmo objeto
            var d = dados;
            fechar?.Cancel();
            fechar = null;
            relogio.Conferir();
            animacoes.Limpar();
            Abrir(d, retrato);
            TentarDeNovo?.Invoke();
        }

        // ---------------------------------------------------------------- mesa

        void IrParaMesa()
        {
            var j = config.sorteio;
            var ms = Calmo ? 0f : j.mudarMs;
            p.Limpar(areaAvisos);
            barra = null;
            conjunto.Ir(0f, 260f, Curva.Suave);
            raioVisivel.Ir(0f, 200f, Curva.Suave);
            coroado = null;
            coroa.Ir(0f, 300f, Curva.Suave);
            apagado.Ir(0f, 400f, Curva.Suave);
            lugarEu.Ir(j.eu.Pos, j.retratoEscala, ms, Curva.Carta);
            lugarDele.Ir(j.ele.Pos, j.retratoEscala, ms, Curva.Carta);
        }

        void LimparCartas()
        {
            p.Limpar(areaMesa);
            moeda = null;
        }

        void LimparMesa()
        {
            LimparCartas();
            particulas.Limpar();
            p.Limpar(areaFaixa);
            faixa = null;
            faixaVisivel.Ja(0f);
            teclas = null;
        }

        void Titulo(string grande, string pequeno)
        {
            p.Limpar(titulo);
            if (grande.Length > 0)
                Sombreado(titulo, 360f, 66f, 1200f, 56f, grande, 44f, 3f, HorizontalAlignmentOptions.Center);
            if (pequeno.Length > 0)
                p.Texto(titulo, "frase", 360f, 122f, 1200f, 28f, pequeno, 20f, Cor("#cfe0f5"), false, HorizontalAlignmentOptions.Center);
        }

        // Letra branca com a sombra dura do modelo por baixo.
        TextMeshProUGUI Sombreado(Transform pai, float x, float y, float w, float h, string conteudo, float tamanho, float desce, HorizontalAlignmentOptions alinhamento)
        {
            var baixo = p.Texto(pai, "sombra", x, y + desce, w, h, conteudo, tamanho, Cor("#050914"), true, alinhamento);
            var cima = p.Texto(pai, "letra", x, y, w, h, conteudo, tamanho, Color.white, true, alinhamento);
            baixo.font = cima.font = escolha.titulo;
            return cima;
        }

        void PorMoeda()
        {
            const float w = 270f;
            moeda = CentroPara(p.Caixa(areaMesa, "moeda", 0f, 0f, w, w));
            Grupo(moeda);
            p.Luz(moeda, 8f, 14f, w - 16f, w - 8f, w / 2f, 0f, 30f, new Color(1f, 0.72f, 0.2f, 0.45f));
            RectTransform Face(string nome, Texture rosto, Color cor)
            {
                var face = CentroPara(p.Caixa(moeda, nome, 0f, 0f, w, w));
                Pincel.SemTema(p.Forma(face, "ouro", 0f, 0f, w, w, Cor("#c98a1a"), w / 2f, Cor("#ffe28a"), 5f));
                Pincel.SemTema(p.Forma(face, "aro", 13f, 13f, w - 26f, w - 26f, Cor("#7a4d08"), w / 2f - 13f));
                var fundo = Pincel.SemTema(p.Forma(face, "fundo", 18f, 18f, w - 36f, w - 36f, Color.Lerp(cor, Color.black, 0.25f), w / 2f - 18f));
                fundo.gameObject.AddComponent<Mask>();
                var retrato = p.Caixa(fundo.transform, "rosto", 0f, 0f, w - 36f, w - 36f).gameObject.AddComponent<RawImage>();
                retrato.raycastTarget = false;
                retrato.texture = rosto;
                retrato.uvRect = new Rect(0.14f, 0.38f, 0.72f, 0.72f * LR / AR);
                return face;
            }
            faceDele = Face("dele", retratoDele.texture, Cor(dados.Ele.cor));
            faceEu = Face("eu", retratoEu.GetComponent<RawImage>().texture, Cor("#2f8cf0"));
            giroDaMoeda.Ja(0f);
            Tools.ChangeLayer(moeda.gameObject, areaMesa.gameObject.layer);
            var y = config.sorteio.moedaY;
            animacoes.Tocar(moeda, Calmo ? 1f : 220f, new[] { new Quadro(960f, y - 40f, 0.6f, o: 0f, e: Quadro.Chegar), new Quadro(960f, y) });
        }

        // Voltas inteiras param no meu lado; meia volta a mais, no dele.
        void Girar(bool eu)
        {
            var ms = Calmo ? 1f : config.sorteio.girarMs;
            var y = config.sorteio.moedaY;
            giroDaMoeda.Ir(eu ? 1440f : 1620f, Calmo ? 0f : ms, Curva.Frear);
            animacoes.Tocar(moeda, ms, new[] { new Quadro(960f, y, e: Quadro.Chegar), new Quadro(960f, y - 120f, 1.08f, em: 0.4f, e: Quadro.Entrar), new Quadro(960f, y, em: 0.85f), new Quadro(960f, y) });
        }

        void MoverMoeda(float ms)
        {
            if (moeda == null)
                return;
            giroDaMoeda.Avancar(ms);
            var lado = Mathf.Cos(giroDaMoeda.Atual * Mathf.Deg2Rad);
            faceEu.gameObject.SetActive(lado >= 0f);
            faceDele.gameObject.SetActive(lado < 0f);
            faceEu.localScale = faceDele.localScale = new Vector3(Mathf.Max(0.04f, Mathf.Abs(lado)), 1f, 1f);
        }

        // ---------------------------------------------------------------- resultado

        void Faixa(string grande, string pequeno, Color cor)
        {
            UltimaFrase = grande + " / " + pequeno;
            p.Limpar(areaFaixa);
            faixa = Pincel.SemTema(p.Imagem(areaFaixa, "confronto/faixa_resultado", 0f, 0f, 1920f, 240f));
            faixa.color = new Color(cor.r, cor.g, cor.b, 0.94f);
            Sombreado(areaFaixa, 0f, 52f, 1920f, 96f, grande, 80f, 5f, HorizontalAlignmentOptions.Center);
            p.Texto(areaFaixa, "frase", 0f, 148f, 1920f, 40f, pequeno, 27f, Color.white, true, HorizontalAlignmentOptions.Center);
            faixaTopo.Ja(560f);
            faixaAltura.Ja(0.2f);
            faixaAltura.Ir(1f, 240f, new Curva(0.3f, 1.5f, 0.5f, 1f));
            faixaVisivel.Ir(1f, 160f, Curva.Suave);
        }

        void FraseDaFaixa(string frase)
        {
            UltimaFrase = frase;
            areaFaixa.Find("frase").GetComponent<TextMeshProUGUI>().text = frase;
        }

        void SubirFaixa() => faixaTopo.Ir(120f, 320f, Curva.Suave);

        void Coroar(bool eu)
        {
            coroado = eu;
            coroa.Ir(0.95f, 300f, Curva.Suave);
            apagado.Ir(1f, 400f, Curva.Suave);
            girar = 0f;
        }

        void MostrarOrdem(Action<bool> escolher)
        {
            LimparOrdem();
            void Uma(int n, float x, string icone, string nome, string texto)
            {
                var botao = p.Vazio(areaOrdem, "ordem_" + n, null, x, 470f, 440f, 250f, () => escolher(n == 1));
                var rect = (RectTransform)botao.transform;
                var normal = p.Peca(rect, "painel", 0f, 0f, 440f, 250f);
                var luz = p.Forma(rect, "luz", -3f, -3f, 446f, 256f, Color.clear, 14f, Cor("#ffd24a"), 3f);
                luz.gameObject.SetActive(false);
                botao.Passou = dentro => { luz.gameObject.SetActive(dentro); normal.color = dentro ? Color.white : new Color(0.92f, 0.95f, 1f, 1f); };
                p.Imagem(rect, "confronto/icones/" + icone, 30f, 44f, 52f, 52f);
                Tecla(rect, 380f, 26f, n.ToString(), 17f, 34f, 29f);
                var t = p.Texto(rect, "nome", 30f, 108f, 390f, 44f, nome, 31f, Color.white, true);
                t.font = escolha.titulo;
                p.Paragrafo(rect, "texto", 30f, 152f, 384f, 84f, texto, 19f, 27f, Cor("#e3edf9"));
                Grupo(rect);
                animacoes.Tocar(CentroPara(rect), Calmo ? 1f : 280f, new[] { new Quadro(x + 220f, 635f, o: 0f, e: Curva.Carta), new Quadro(x + 220f, 595f) }, (n - 1) * 70f);
                if (n == 1)
                    foco.Ir(botao);
            }
            Uma(1, 500f, "primeiro", T("Eu começo"), T("Você joga primeiro, mas não compra carta nem ataca no primeiro turno."));
            Uma(2, 980f, "segundo", T("Oponente começa"), T("Você joga depois, já compra uma carta e pode atacar no seu primeiro turno."));
        }

        static RectTransform CentroPara(RectTransform rect)
        {
            Centrar(rect);
            return rect;
        }

        void LimparOrdem() => p.Limpar(areaOrdem);

        void Tecla(Transform pai, float x, float y, string letra, float tamanho, float w, float h)
        {
            p.Forma(pai, "tecla", x, y, w, h, Cor("#0c1930"), 5f, Cor("#4a78b4"), 1f);
            p.Texto(pai, "letra_tecla", x, y, w, h, letra, tamanho, Color.white, true, HorizontalAlignmentOptions.Center);
        }

        void Anunciar(string frase)
        {
            UltimaFrase = frase;
            faixaVisivel.Ir(0f, 160f, Curva.Suave);
            Pincel.SemTema(p.Forma(areaAnuncio, "escuro", -960f, -540f, 3840f, 2160f, new Color32(3, 6, 17, 217), 0f));
            Sombreado(areaAnuncio, 0f, 400f, 1920f, 100f, frase, 84f, 5f, HorizontalAlignmentOptions.Center);
            p.Texto(areaAnuncio, "frase", 0f, 500f, 1920f, 34f, T("O duelo vai abrir"), 24f, Cor("#cfe0f5"), false, HorizontalAlignmentOptions.Center);
        }

        // ---------------------------------------------------------------- movimento

        void Clarear(float forca)
        {
            if (Calmo || tempo - ultimoClarao < config.seguranca.claraoIntervaloMs && ultimoClarao > 0f)
                return;
            (ultimoClarao, claraoT, claraoForca) = (tempo, 0f, Mathf.Min(forca, config.seguranca.claraoMaximo));
        }

        void Tremer(float forca)
        {
            if (!Calmo)
                (tremor, tremorT) = (forca, 0f);
        }

        void Soltar(string desenho, string[] cores, int quantas, float x, float y, float velocidade, float gravidade = 900f, float vida = 0.8f, float dx = 10f, float dy = 10f)
        {
            if (!Calmo)
                particulas.Soltar(desenho, cores.Select(Pincel.Cor).ToArray(), quantas, new Vector2(x, y), velocidade, gravidade, vida, new Vector2(dx, dy));
        }

        void MoverCena(float ms)
        {
            var area = ((RectTransform)transform).rect.size;
            palco.localScale = Vector3.one * Mathf.Min(area.x / 1920f, area.y / 1080f);
            arena.localScale = Vector3.one * Mathf.Max(area.x / 1920f, area.y / 1080f); // o fundo cobre a tela toda
            escolhaVisivel.Avancar(ms);
            MostrarEscolha();
            entrada.Avancar(ms);
            grupoArena.alpha = entrada.Atual;
            lados.Avancar(ms);
            ladoEu.anchoredPosition = new Vector2(-1100f * (1f - lados.Atual), 0f);
            ladoEle.anchoredPosition = new Vector2(820f + 1100f * (1f - lados.Atual), 0f);
            raioVisivel.Avancar(ms);
            raio.color = new Color(1f, 1f, 1f, raioVisivel.Atual);
            conjunto.Avancar(ms);
            grupoLados.alpha = Mathf.Lerp(0.42f, 1f, conjunto.Atual);
            grupoVs.alpha = conjunto.Atual * entrada.Atual;
            vsTamanho.Avancar(ms);
            vsVisivel.Avancar(ms);
            vs.localScale = Vector3.one * vsTamanho.Atual;
            vs.GetComponent<Image>().color = new Color(1f, 1f, 1f, vsVisivel.Atual);
            areaNomes.anchoredPosition = Vector2.zero;
            grupoNomes.alpha = lados.Atual;

            lugarEu.Avancar(ms);
            lugarDele.Avancar(ms);
            lugarEu.Aplicar(retratoEu);
            if (retratoDele != null)
                lugarDele.Aplicar(retratoDele.rectTransform);
            coroa.Avancar(ms);
            apagado.Avancar(ms);
            girar += Calmo ? 0f : ms * 360f / 24000f;
            Coroa(raiosEu, retratoEu, coroado == true, cinzaEu, coroado == false);
            if (retratoDele != null)
                Coroa(raiosDele, retratoDele.rectTransform, coroado == false, cinzaDele, coroado == true);

            MoverMoeda(ms);
            particulas.Avancar(ms);
            faixaVisivel.Avancar(ms);
            faixaAltura.Avancar(ms);
            faixaTopo.Avancar(ms);
            grupoFaixa.alpha = faixaVisivel.Atual;
            areaFaixa.localScale = new Vector3(1f, faixaAltura.Atual, 1f);
            areaFaixa.anchoredPosition = Movimento.NoPalco(new Vector2(960f, faixaTopo.Atual + 120f));

            claraoT += ms;
            var c = claraoT / 480f;
            clarao.color = new Color(1f, 1f, 1f, c >= 1f ? 0f : claraoForca * (c < 0.15f ? c / 0.15f : 1f - (c - 0.15f) / 0.85f));
            tremorT += ms;
            var t = Mathf.Max(0f, 1f - tremorT / 360f) * tremor;
            var salto = new Vector2(UnityEngine.Random.Range(-t, t), UnityEngine.Random.Range(-t, t));
            arena.anchoredPosition = areaMesa.anchoredPosition = salto;
        }

        void Coroa(RectTransform raios, RectTransform retrato, bool ganhou, Material cinza, bool perdeu)
        {
            raios.gameObject.SetActive(ganhou && coroa.Atual > 0f);
            raios.anchoredPosition = retrato.anchoredPosition + new Vector2(0f, 12f) * retrato.localScale.x;
            raios.localScale = retrato.localScale;
            raios.localEulerAngles = new Vector3(0f, 0f, -girar);
            var imagem = raios.GetComponent<Image>();
            imagem.color = new Color(imagem.color.r, imagem.color.g, imagem.color.b, coroa.Atual);
            cinza.SetFloat("_Apagado", perdeu ? apagado.Atual : 0f);
        }
    }

    /// <summary>Clique em qualquer lugar sem botao.</summary>
    public sealed class CliqueFora : MonoBehaviour, UnityEngine.EventSystems.IPointerClickHandler
    {
        public Action Acao { get; set; }
        public void OnPointerClick(UnityEngine.EventSystems.PointerEventData e) => Acao?.Invoke();
    }
}
