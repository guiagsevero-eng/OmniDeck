using System;
using System.Collections.Generic;
using System.Linq;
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
        readonly RectTransform[] camadas = new RectTransform[6];
        Image corEu, corEle, raio, clarao, barra, faixa;
        CanvasGroup grupoArena, grupoVs, grupoNomes, grupoFaixa, grupoLados, escolhaPalco, escolhaBarra;
        RectTransform retratoEu;
        RawImage retratoDele;
        Material cinzaEu, cinzaDele;
        RectTransform raiosEu, raiosDele;
        ParticulasUI.Grupo particulas;
        GameObject palavra;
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
            eu.texture = Resources.Load<Texture2D>("Oponentes/jogador");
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
            for (var i = 0; i < camadas.Length; i++)
                camadas[i] = Meio(areaMesa, "camada" + i);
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

            p.Limpar(areaNomes);
            Sombreado(areaNomes, 90f, 846f, 760f, 66f, dados.Eu, dados.Eu.Length > 16 ? 42f : 58f, 4f, HorizontalAlignmentOptions.Left);
            if (dados.MeuDeck != null)
            {
                Pincel.SemTema(p.Imagem(areaNomes, dados.MinhaCaixa, 90f, 912f, 45.9f, 52f));
                p.Texto(areaNomes, "deck", 146f, 912f, 690f, 52f, dados.MeuDeck, 23f, Cor("#e3edf9")).overflowMode = TextOverflowModes.Ellipsis;
            }
            var o = dados.Ele;
            Sombreado(areaNomes, 1070f, 846f, 760f, 66f, o.nome, o.nome.Length > 16 ? 42f : 58f, 4f, HorizontalAlignmentOptions.Right);
            if (dados.DeckDele != null)
                p.Texto(areaNomes, "deck_dele", 1070f, 912f, 760f, 32f, dados.DeckDele, 23f, Cor("#e3edf9"), false, HorizontalAlignmentOptions.Right);
            else
            {
                for (var i = 0; i < 5; i++)
                    p.Imagem(areaNomes, "confronto/nivel_" + (i < o.dificuldade ? "ligado" : "desligado"), 1720f + i * 22f, 916f, 24f, 24f);
                p.Texto(areaNomes, "estilo", 1070f, 912f, 640f, 32f, o.estilo, 23f, Cor("#e3edf9"), false, HorizontalAlignmentOptions.Right);
            }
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
            var j = config.jokenpo;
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
            foreach (var camada in camadas)
                p.Limpar(camada);
            cartas.Clear();
            palavra = null;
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

        async Awaitable Batida(string qual, Carta minha, Carta dele, float ms, System.Threading.CancellationToken sinal)
        {
            Palavra(T(qual));
            Soar("batida");
            if (!Calmo)
            {
                animacoes.Tocar(palavra.GetComponent<RectTransform>(), ms, new[] { new Quadro(960f, 210f, 1.5f, o: 0f), new Quadro(960f, 210f, em: 0.35f), new Quadro(960f, 210f) });
                minha.Bater(-5f, ms);
                dele.Bater(5f, ms);
            }
            await Esperar(ms, sinal);
        }

        void Palavra(string qual)
        {
            if (palavra != null)
                p.Tirar(palavra.transform);
            palavra = null;
            if (qual == null)
                return;
            var caixa = p.Caixa(camadas[5], "palavra", 0f, 0f, 1920f, 120f);
            Centrar(caixa, new Vector2(960f, 210f));
            Grupo(caixa);
            Sombreado(caixa, 0f, 0f, 1920f, 120f, qual, 104f, 6f, HorizontalAlignmentOptions.Center);
            palavra = caixa.gameObject;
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
            faixaTopo.Ja(400f);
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

            foreach (var carta in cartas)
                carta.Avancar(ms);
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

        // ---------------------------------------------------------------- carta

        readonly List<Carta> cartas = new List<Carta>();

        /// <summary>Carta de jogada: anda, bate e vira.</summary>
        sealed class Carta
        {
            const float W = 270f, H = 394f;
            readonly ConfrontoTela tela;
            readonly RectTransform raiz, salto, dentro, rotulo;
            readonly Image verso, frente, luz;
            readonly CanvasGroup grupo;
            Movimento lugar;
            Valor virada, visivel, subida;

            public BotaoEditor Botao { get; private set; }
            public Vector2 Centro => lugar.Pos;

            public Carta(ConfrontoTela tela, string nome)
            {
                this.tela = tela;
                var p = tela.p;
                raiz = CentroPara(p.Caixa(tela.camadas[1], "jogada_" + nome, 0f, 0f, W, H));
                grupo = raiz.gameObject.AddComponent<CanvasGroup>();
                salto = CentroPara(p.Caixa(raiz, "salto", 0f, 0f, W, H));
                p.Luz(salto, 6f, 14f, W - 12f, H - 8f, 14f, 0f, 24f, new Color(0f, 0f, 0f, 0.5f));
                luz = p.Forma(salto, "luz", -4f, -4f, W + 8f, H + 8f, Color.clear, 18f, Cor("#ffd24a"), 4f);
                p.Luz(luz.transform, 0f, 0f, W + 8f, H + 8f, 18f, 0f, 30f, new Color(1f, 0.69f, 0.16f, 0.55f)).transform.SetAsFirstSibling();
                luz.gameObject.SetActive(false);
                dentro = CentroPara(p.Caixa(salto, "dentro", 0f, 0f, W, H));
                verso = Pincel.SemTema(p.Imagem(dentro, "verso_carta", 0f, 0f, W, H));
                frente = Pincel.SemTema(p.Imagem(dentro, "confronto/jogada_pedra", 0f, 0f, W, H));
                rotulo = CentroPara(p.Caixa(raiz, "rotulo", 0f, 0f, W + 80f, 60f));
                rotulo.pivot = new Vector2(0.5f, 1f);
                rotulo.anchoredPosition = new Vector2(0f, H / 2f - 404f);
                visivel.Ja(1f);
                tela.cartas.Add(this);
                Avancar(0f);
            }

            public void Frente(string jogada, bool aberta)
            {
                frente.sprite = tela.p.Pecas["confronto/jogada_" + jogada];
                if (aberta)
                    virada.Ja(180f);
            }

            public void Clicar(Action acao)
            {
                Botao = tela.p.Vazio(salto, "carta", null, 0f, 0f, W, H, acao);
                Botao.Passou = Destacar;
            }

            void Destacar(bool sim)
            {
                luz.gameObject.SetActive(sim);
                subida.Ir(sim ? 16f : 0f, 160f, Curva.Carta);
            }

            public void Travar()
            {
                if (Botao != null)
                    tela.p.Tirar(Botao.transform);
                Botao = null;
                luz.gameObject.SetActive(false);
                subida.Ja(0f);
            }

            public void Por(Vector2 pos, float escala) { lugar.Ja(pos, escala); Avancar(0f); }
            public void Ir(Vector2 pos, float escala, float ms, float atraso = 0f) => lugar.Ir(pos, escala, tela.Calmo ? 0f : ms, Curva.Carta, tela.Calmo ? 0f : atraso);
            public void Virar(bool aberta, float ms) => virada.Ir(aberta ? 180f : 0f, tela.Calmo ? 0f : ms, Curva.Virada);
            public void Sair(Vector2 pos, float escala, float ms) { Ir(pos, escala, ms); visivel.Ir(0f, 220f, Curva.Suave); }
            public void Bater(float giro, float ms) => tela.animacoes.Tocar(salto, ms, new[] { new Quadro(0f, 0f), new Quadro(0f, -46f, r: giro, em: 0.4f), new Quadro(0f, 0f) }, local: true);

            public void Rotulo(string grande, string pequeno, float escala = 1f, string tecla = null)
            {
                var p = tela.p;
                p.Limpar(rotulo);
                rotulo.localScale = Vector3.one * escala;
                var y = 0f;
                if (!string.IsNullOrEmpty(grande))
                {
                    var w = p.Largura(grande, 26f, true);
                    var x = (W + 80f - w - (tecla != null ? 36f : 0f)) / 2f;
                    if (tecla != null)
                    {
                        tela.Tecla(rotulo, x, 4f, tecla, 16f, 27f, 24f);
                        x += 36f;
                    }
                    p.Texto(rotulo, "nome", x, 0f, w, 32f, grande, 26f, Color.white, true);
                    y = 32f;
                }
                if (!string.IsNullOrEmpty(pequeno))
                    p.Texto(rotulo, "de", -200f, y, W + 480f, 24f, pequeno, 18f, Cor("#cfe0f5"), false, HorizontalAlignmentOptions.Center);
            }

            public void Avancar(float ms)
            {
                lugar.Avancar(ms);
                virada.Avancar(ms);
                visivel.Avancar(ms);
                subida.Avancar(ms);
                if (raiz == null)
                    return;
                lugar.Aplicar(raiz);
                if (Botao != null)
                    salto.anchoredPosition = new Vector2(0f, subida.Atual);
                grupo.alpha = visivel.Atual;
                dentro.localScale = new Vector3(Mathf.Max(0.001f, Mathf.Abs(Mathf.Cos(virada.Atual * Mathf.Deg2Rad))), 1f, 1f);
                frente.enabled = virada.Atual > 90f;
                verso.enabled = !frente.enabled;
            }
        }
    }

    /// <summary>Clique em qualquer lugar sem botao.</summary>
    public sealed class CliqueFora : MonoBehaviour, UnityEngine.EventSystems.IPointerClickHandler
    {
        public Action Acao { get; set; }
        public void OnPointerClick(UnityEngine.EventSystems.PointerEventData e) => Acao?.Invoke();
    }
}
