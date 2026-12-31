using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OmniDeck.Decks
{
    /// <summary>Exportar Cartas: escolher as cartas, o formato e ver as folhas antes de gerar. Gravar os arquivos e com quem abriu a tela.</summary>
    public sealed partial class EditorTela
    {
        /// <summary>O que o jogador escolheu para o PDF. Vale ate fechar o editor.</summary>
        public sealed class OpcoesPdf
        {
            public bool Versos = true, BordaLonga = true, Marcas = true, ProtetorNoVerso;
        }

        public SelecaoDeCartas Exportacao { get; private set; }
        public OpcoesPdf Pdf { get; private set; } = new OpcoesPdf();
        /// <summary>Verso das cartas nas folhas. O do deck e nulo enquanto nao carrega ou quando o deck nao tem.</summary>
        public Texture VersoComum { get; set; }
        public Texture VersoDoDeck { get; set; }
        /// <summary>Largura e altura da imagem de cada carta, em pontos.</summary>
        public Vector2Int TamanhoDaImagem { get; set; }

        /// <summary>Quem abre a tela diz quais fichas estas cartas criam, e o nome de cada ficha: o banco do editor so tem cartas de deck.</summary>
        public Func<IEnumerable<int>, IReadOnlyList<int>> FichasDe { get; set; }
        public Func<int, string> NomeDaFicha { get; set; }

        int folhaVista;
        bool vendoVersos;

        public void ExportarCartas()
        {
            if (!Editor.Deck.Todas.Any())
            {
                Recado(T("Ponha cartas no deck para exportar."));
                return;
            }
            Exportacao = new SelecaoDeCartas(Editor.Deck, FichasDe?.Invoke(Editor.Deck.Todas));
            Pedir("verso_do_deck");
            EscolherCartas();
        }

        RectTransform JanelaNoMeio(string nome, float w, float h, string titulo)
        {
            Escurecer();
            var caixa = p.Caixa(areaJanela, nome, (1920f - w) / 2f, (1080f - h) / 2f, w, h);
            p.Peca(caixa, "painel", 0f, 0f, w, h).raycastTarget = true;
            p.Texto(caixa, "titulo", 30f, 22f, w - 60f, 40f, titulo, 27f, p.Do("texto"), true);
            return caixa;
        }

        /// <summary>Encosta o botao no lado direito e devolve onde o proximo, a esquerda dele, termina.</summary>
        static float ADireita(BotaoEditor botao, float fim)
        {
            var rect = (RectTransform)botao.transform;
            rect.anchoredPosition = new Vector2(fim - rect.sizeDelta.x, rect.anchoredPosition.y);
            return fim - rect.sizeDelta.x - 14f;
        }

        // ---------------------------------------------------------------- 1. cartas

        void EscolherCartas()
        {
            const float w = 1560f, h = 960f, topo = 128f, passoX = 148f, larguraCarta = 120f, passoY = 270f;
            const int colunas = 10;
            var s = Exportacao;
            var caixa = JanelaNoMeio("exportar_cartas", w, h, T("Exportar Cartas"));
            p.Texto(caixa, "explica", 30f, 72f, 900f, 40f, T(s.Fichas > 0 ? "Clique para tirar ou devolver uma carta. O deck não muda. As fichas estão no fim da lista." : "Clique para tirar ou devolver uma carta. O deck não muda."), 17f, p.Do("textoApoio"));
            var contagem = p.Texto(caixa, "contagem", w - 630f, 22f, 600f, 40f, string.Empty, 20f, p.Do("texto"), true, HorizontalAlignmentOptions.Right);
            var marcas = new List<GameObject[]>();
            BotaoEditor tirarFichas = null, porFichas = null;
            var rodape = p.Caixa(caixa, "rodape", 0f, h - 72f, w, 44f);
            var fim = ADireita(p.Botao(caixa, "desmarcar_todas", "botao", 0f, 72f, 40f, null, T("Desmarcar todas"), () => Marcar(false), tamanho: 17f), w - 30f);
            ADireita(p.Botao(caixa, "selecionar_todas", "botao", 0f, 72f, 40f, null, T("Selecionar todas"), () => Marcar(true), tamanho: 17f), fim);

            var lista = RolagemEditor.Criar(p, caixa, "cartas", 30f, topo, w - 60f, h - topo - 92f, w - 72f);
            lista.Passo = passoY / 2f;
            var hCarta = larguraCarta / L.medidas.proporcaoCarta;
            var y = 0f;
            for (var i = 0; i < s.Total;)
            {
                var zona = s.Itens[i].Zona;
                var quantas = s.Itens.Count(x => x.Zona == zona);
                if (zona is Zona parte)
                    p.Texto(lista.Conteudo, "parte", 4f, y, 600f, 34f, T("[?]: [?] cartas", Editor.NomeDa(parte), quantas), 18f, p.Do("texto"), true);
                else
                {
                    p.Texto(lista.Conteudo, "parte", 4f, y, 300f, 34f, T("Fichas: [?]", quantas), 18f, p.Do("texto"), true);
                    p.Texto(lista.Conteudo, "explica_fichas", 160f, y, 900f, 34f, T("O máximo que as cartas deste deck põem em campo. Só vão para o PDF."), 16f, p.Do("textoApoio"));
                    var yFichas = y;
                    BotaoEditor DasFichas(string nome, string texto, bool marcar)
                    {
                        var b = p.Botao(lista.Conteudo, nome, "botao", 0f, yFichas - 2f, 36f, null, T(texto), () => { s.MarcarFichas(marcar); Contar(); }, tamanho: 16f);
                        ADireita(b, w - 90f);
                        b.Passou = dentro =>
                        {
                            if (dentro && PorTeclado)
                                lista.Mostrar(yFichas - 8f, yFichas + passoY);
                        };
                        return b;
                    }
                    tirarFichas = DasFichas("tirar_fichas", "Tirar as fichas", false);
                    porFichas = DasFichas("por_fichas", "Pôr as fichas", true);
                }
                y += 42f;
                for (var n = 0; n < quantas; n++, i++)
                    Carta(i, 10f + n % colunas * passoX, y + n / colunas * passoY);
                y += Mathf.CeilToInt(quantas / (float)colunas) * passoY;
            }
            lista.Medir(h - topo - 92f, y);

            Contar();
            Foco(rodape.GetComponentsInChildren<BotaoEditor>().First(b => b.name == "confirmar"));

            void Carta(int lugar, float x, float yCarta)
            {
                var id = s.Itens[lugar].Id;
                var botao = p.Vazio(lista.Conteudo, "exportar_" + lugar, null, x, yCarta, passoX - 8f, passoY - 10f, () =>
                {
                    s.Alternar(lugar);
                    Contar();
                });
                botao.Passou = dentro =>
                {
                    if (dentro && PorTeclado)
                        lista.Mostrar(yCarta - 42f, yCarta + passoY);
                };
                const float margem = (passoX - 8f - larguraCarta) / 2f;
                var arte = Arte(botao.transform, larguraCarta, hCarta, pecas.carta, margem, 4f);
                contexto.Arte(arte, id);
                var moldura = p.Peca(botao.transform, "carta_selecionada", margem, 4f, larguraCarta, hCarta);
                moldura.fillCenter = false;
                var baixo = hCarta + 14f;
                p.Forma(botao.transform, "caixinha", margem, baixo, 24f, 24f, Cor("#050c18"), 5f, Cor("#4a6a96"), 2f);
                var cheia = p.Forma(botao.transform, "marcada", margem, baixo, 24f, 24f, Cor("#2f9cff"), 5f);
                p.Imagem(cheia.transform, "icones/certo", 3f, 3f, 18f, 18f);
                p.Paragrafo(botao.transform, "nome", 2f, baixo + 28f, passoX - 12f, 40f, NomeNaExportacao(id), 13f, 17f, p.Do("texto"));
                p.Texto(botao.transform, "codigo", margem + 32f, baixo, larguraCarta - 32f, 24f, ArquivoDeck.Oficial(id).ToString("D8"), 13f, p.Do("textoApoio"));
                marcas.Add(new[] { moldura.gameObject, cheia.gameObject });
            }

            void Marcar(bool todas)
            {
                s.Todas(todas);
                Contar();
            }

            void Contar()
            {
                for (var i = 0; i < marcas.Count; i++)
                    foreach (var marca in marcas[i])
                        marca.SetActive(s.Marcada(i));
                contagem.text = Contagem();
                if (tirarFichas != null)
                {
                    tirarFichas.gameObject.SetActive(s.FichasMarcadas > 0);
                    porFichas.gameObject.SetActive(s.FichasMarcadas == 0);
                }
                p.Limpar(rodape);
                var x = ADireita(p.Botao(rodape, "confirmar", "primario", 0f, 0f, 44f, null, T("Confirmar seleção"), EscolherFormato, ativo: s.Quantas > 0), w - 30f);
                ADireita(p.Botao(rodape, "cancelar", "botao", 0f, 0f, 44f, null, T("Cancelar"), Fechar), x);
                if (s.Quantas == 0)
                    p.Texto(rodape, "aviso", 30f, 0f, 700f, 44f, T("Selecione pelo menos uma carta."), 17f, p.Do("aviso"));
            }
        }

        string Contagem() => T("[?] de [?] cartas selecionadas", Exportacao.CartasMarcadas, Exportacao.CartasDoDeck)
            + (Exportacao.Fichas > 0 ? " · " + T("[?] de [?] fichas", Exportacao.FichasMarcadas, Exportacao.Fichas) : string.Empty);

        bool EhFicha(int id) => Exportacao.Itens.Any(i => i.EhFicha && i.Id == id);
        /// <summary>Nome da carta ou da ficha que esta na selecao.</summary>
        public string NomeNaExportacao(int id) => banco.De(id) == null && EhFicha(id) && NomeDaFicha != null ? NomeDaFicha(id) : Ficha(id).Nome;

        // ---------------------------------------------------------------- 2. formato

        public void EscolherFormato()
        {
            const float w = 1120f, h = 500f, coluna = 515f, hColuna = 300f;
            var caixa = JanelaNoMeio("exportar_formato", w, h, T("Escolha o formato"));
            p.Texto(caixa, "contagem", 30f, 64f, w - 60f, 28f, Contagem(), 17f, p.Do("textoApoio"));
            var avisos = AvisosDoYdk();
            var temCarta = Exportacao.CartasMarcadas > 0;
            Formato(30f, "exportar_ydk", "lista", T("Exportar YDK"), ".ydk", T("Arquivo de deck que os simuladores de Yu-Gi-Oh! abrem. Guarda o código e a ordem das cartas."), !temCarta ? T("Só há fichas na seleção, e elas não fazem parte do deck.") : avisos.Count > 0 ? T("Algumas cartas pedem atenção. Você vê quais antes de salvar.") : Exportacao.FichasMarcadas > 0 ? T("As fichas não vão para este arquivo: elas não fazem parte do deck.") : null, temCarta, () =>
            {
                if (avisos.Count == 0)
                    Pedir("exportar_selecao");
                else
                    Perguntar(T("Antes de salvar o YDK"), string.Join("\n\n", avisos), (T("Exportar mesmo assim"), () => { EscolherFormato(); Pedir("exportar_selecao"); }), (T("Voltar"), EscolherFormato));
            });
            Formato(w - 30f - coluna, "exportar_pdf", "ampliar", T("Exportar PDF para impressão"), ".pdf", T("Folhas A4 com as cartas no tamanho oficial, 59 × 86 mm, com frente, verso e marcas de corte."), null, true, VerFolhas);
            p.Botao(caixa, "voltar_selecao", "botao", 30f, h - 72f, 44f, "voltar", T("Voltar à seleção"), EscolherCartas);
            ADireita(p.Botao(caixa, "cancelar", "botao", 0f, h - 72f, 44f, null, T("Cancelar"), Fechar), w - 30f);
            Foco(caixa.GetComponentsInChildren<BotaoEditor>().First(b => b.name == "exportar_pdf"));

            void Formato(float x, string nome, string icone, string titulo, string extensao, string texto, string aviso, bool ativo, Action acao)
            {
                var fundo = p.Forma(caixa, "formato", x, 106f, coluna, hColuna, Cor("#0c1930"), 8f, Cor("#2a4264")).transform;
                p.Imagem(fundo, "icones/" + icone, 24f, 24f, 36f, 36f);
                p.Texto(fundo, "titulo", 74f, 20f, coluna - 150f, 44f, titulo, 22f, p.Do("texto"), true);
                p.Texto(fundo, "extensao", coluna - 104f, 20f, 80f, 44f, extensao, 18f, p.Do("textoApoio"), false, HorizontalAlignmentOptions.Right);
                p.Paragrafo(fundo, "texto", 24f, 80f, coluna - 48f, 84f, texto, 18f, 26f, Cor("#d5e3f5"));
                if (aviso != null)
                    p.Paragrafo(fundo, "aviso", 24f, 168f, coluna - 48f, 48f, aviso, 16f, 22f, p.Do("aviso"));
                p.Botao(fundo, nome, "primario", 24f, hColuna - 68f, 44f, "exportar", titulo, acao, coluna - 48f, ativo: ativo);
            }
        }

        /// <summary>O que o .ydk nao consegue representar igual. Nenhum codigo e inventado.</summary>
        public List<string> AvisosDoYdk()
        {
            var ids = Exportacao.EscolhidasDoDeck().Distinct().ToList();
            var avisos = new List<string>();
            void Por(string frase, IEnumerable<string> quais)
            {
                var lista = quais.ToList();
                if (lista.Count > 0)
                    avisos.Add(T(frase, string.Join(", ", lista)));
            }
            Por("Têm arte que só existe no OmniDeck. No arquivo vai o código oficial, e outro programa mostra a arte comum: [?].", ids.Where(id => banco.De(id) != null && ArquivoDeck.Oficial(id) != id).Select(id => Ficha(id).Nome));
            Por("Ainda não têm código oficial, só um provisório. Outros programas podem não reconhecer: [?].", ids.Where(id => banco.De(id) != null && ArquivoDeck.Oficial(id) > MaiorCodigoOficial).Select(id => Ficha(id).Nome));
            Por("O jogo não conhece estes códigos. Eles vão para o arquivo como estão no deck: [?].", ids.Where(id => banco.De(id) == null).Select(id => id.ToString()));
            return avisos;
        }

        // O codigo impresso na carta tem 8 algarismos.
        const int MaiorCodigoOficial = 99999999;

        List<int> Desconhecidas() => Exportacao.EscolhidasDoDeck().Distinct().Where(id => banco.De(id) == null).ToList();

        // ---------------------------------------------------------------- 3. folhas

        /// <summary>As folhas como vao sair, e as opcoes de impressao.</summary>
        public void VerFolhas()
        {
            var faltam = Desconhecidas();
            if (faltam.Count > 0)
            {
                Perguntar(T("Cartas que o jogo não consegue desenhar"), T("O jogo não conhece estes códigos, então não há imagem para imprimir: [?].", string.Join(", ", faltam)),
                    (T("Tirar da seleção"), () =>
                    {
                        Exportacao.Desmarcar(faltam);
                        if (Exportacao.Quantas > 0)
                            VerFolhas();
                        else
                            EscolherCartas();
                    }), (T("Voltar"), EscolherFormato));
                return;
            }
            folhaVista = 0;
            vendoVersos = false;
            DesenharFolhas(null);
        }

        internal bool VendoFolhas => areaJanela != null && areaJanela.Find("exportar_pdf_folhas") != null;

        /// <summary>O verso do deck chegou depois de a janela abrir.</summary>
        internal void AtualizarFolhas()
        {
            if (VendoFolhas)
                DesenharFolhas(foco != null ? foco.name : null);
        }

        void DesenharFolhas(string focar)
        {
            const float w = 1560f, h = 960f, escala = 2.72f, xFolha = 60f, yFolha = 82f, xOpcoes = 700f, wOpcoes = w - xOpcoes - 40f;
            var ids = Exportacao.Escolhidas();
            var folhas = FolhasDeImpressao.Folhas(ids.Count);
            folhaVista = Mathf.Clamp(folhaVista, 0, folhas - 1);
            vendoVersos &= Pdf.Versos;
            if (VersoDoDeck == null)
                Pdf.ProtetorNoVerso = false;
            var caixa = JanelaNoMeio("exportar_pdf_folhas", w, h, T("Folhas para impressão"));

            // A folha, em escala.
            var folha = p.Forma(caixa, "folha", xFolha, yFolha, (float)FolhasDeImpressao.LarguraFolha * escala, (float)FolhasDeImpressao.AlturaFolha * escala, Color.white, 0f);
            Pincel.SemTema(folha);
            var lugares = new List<int>();
            for (var i = 0; i < FolhasDeImpressao.PorFolha && folhaVista * FolhasDeImpressao.PorFolha + i < ids.Count; i++)
            {
                var lugar = vendoVersos ? FolhasDeImpressao.LugarDoVerso(i, Pdf.BordaLonga) : i;
                lugares.Add(lugar);
                var (x, y) = FolhasDeImpressao.Canto(lugar);
                var carta = Arte(folha.transform, (float)FolhasDeImpressao.LarguraCarta * escala, (float)FolhasDeImpressao.AlturaCarta * escala, null, (float)x * escala, (float)y * escala);
                if (!vendoVersos)
                    contexto.Arte(carta, ids[folhaVista * FolhasDeImpressao.PorFolha + i]);
                else
                {
                    carta.texture = Pdf.ProtetorNoVerso ? VersoDoDeck : VersoComum;
                    if (!Pdf.BordaLonga)
                        carta.uvRect = new Rect(1f, 1f, -1f, -1f); // meia volta, como vai no papel
                }
            }
            if (Pdf.Marcas)
                foreach (var (x0, y0, x1, y1) in FolhasDeImpressao.Marcas(lugares))
                    Pincel.SemTema(p.Forma(folha.transform, "marca", (float)x0 * escala, (float)y0 * escala, Mathf.Max(1f, (float)(x1 - x0) * escala), Mathf.Max(1f, (float)(y1 - y0) * escala), Color.black, 0f));

            var yFolhas = yFolha + (float)FolhasDeImpressao.AlturaFolha * escala + 12f;
            p.Botao(caixa, "folha_antes", "botao", xFolha, yFolhas, 40f, null, T("Anterior"), () => Trocar("folha_antes", () => folhaVista--), tamanho: 16f, ativo: folhaVista > 0);
            p.Texto(caixa, "qual", xFolha, yFolhas, folha.rectTransform.sizeDelta.x, 40f, T(vendoVersos ? "Verso da folha [?] de [?]" : "Frente da folha [?] de [?]", folhaVista + 1, folhas), 17f, p.Do("texto"), true, HorizontalAlignmentOptions.Center);
            ADireita(p.Botao(caixa, "folha_depois", "botao", 0f, yFolhas, 40f, null, T("Próxima"), () => Trocar("folha_depois", () => folhaVista++), tamanho: 16f, ativo: folhaVista < folhas - 1), xFolha + folha.rectTransform.sizeDelta.x);

            // Opcoes, a direita.
            var yLinha = 84f;
            Linha("Ver", ("ver_frentes", "Frentes", !vendoVersos, true, () => vendoVersos = false), ("ver_versos", "Versos", vendoVersos, Pdf.Versos, () => vendoVersos = true));
            Linha("Impressão", ("com_versos", "Frente e verso", Pdf.Versos, true, () => Pdf.Versos = true), ("so_frentes", "Só as frentes", !Pdf.Versos, true, () => Pdf.Versos = false));
            Linha("Virar a folha", ("borda_longa", "Pela borda longa", Pdf.BordaLonga, Pdf.Versos, () => Pdf.BordaLonga = true), ("borda_curta", "Pela borda curta", !Pdf.BordaLonga, Pdf.Versos, () => Pdf.BordaLonga = false));
            Linha("Marcas de corte", ("marcas_sim", "Ativadas", Pdf.Marcas, true, () => Pdf.Marcas = true), ("marcas_nao", "Desativadas", !Pdf.Marcas, true, () => Pdf.Marcas = false));
            Linha("Verso", ("verso_padrao", "Padrão", !Pdf.ProtetorNoVerso, Pdf.Versos, () => Pdf.ProtetorNoVerso = false), ("verso_protetor", "Protetor do deck", Pdf.ProtetorNoVerso, Pdf.Versos && VersoDoDeck != null, () => Pdf.ProtetorNoVerso = true));

            yLinha += 8f;
            p.Forma(caixa, "traco", xOpcoes, yLinha, wOpcoes, 1f, Cor("#22385a"), 0f);
            yLinha += 14f;
            Dado("Cartas selecionadas", Exportacao.FichasMarcadas == 0 ? ids.Count.ToString() : T("[?], sendo [?] fichas", ids.Count, Exportacao.FichasMarcadas));
            Dado("Páginas de frente", folhas.ToString());
            Dado("Páginas de verso", (Pdf.Versos ? folhas : 0).ToString());
            Dado("Papel", T("A4 em retrato, 3 colunas × 3 linhas"));
            Dado("Margens", T("Automáticas: [?] mm nos lados, [?] mm em cima e embaixo", FolhasDeImpressao.MargemX.ToString("0.#"), FolhasDeImpressao.MargemY.ToString("0.#")));
            Dado("Resolução das frentes", T("[?] DPI ([?] × [?])", Mathf.FloorToInt((float)(TamanhoDaImagem.x / FolhasDeImpressao.LarguraCarta * 25.4)), TamanhoDaImagem.x, TamanhoDaImagem.y));
            p.Texto(caixa, "tamanho", xOpcoes, yLinha + 10f, wOpcoes, 34f, T("Tamanho final de cada carta: 59 × 86 mm"), 20f, p.Do("destaque"), true);
            p.Paragrafo(caixa, "dica", xOpcoes, yLinha + 52f, wOpcoes, 84f, T(!Pdf.Versos ? "Na impressora, use papel A4 e Tamanho real (100%). Ajustar à página muda o tamanho das cartas."
                : Pdf.BordaLonga ? "Na impressora, use papel A4 e Tamanho real (100%) e frente e verso virando na borda longa. Ajustar à página muda o tamanho das cartas."
                : "Na impressora, use papel A4 e Tamanho real (100%) e frente e verso virando na borda curta. Ajustar à página muda o tamanho das cartas."), 17f, 25f, p.Do("textoApoio"));

            p.Botao(caixa, "voltar_selecao", "botao", xOpcoes, h - 72f, 44f, "voltar", T("Voltar à seleção"), EscolherCartas);
            var fim = ADireita(p.Botao(caixa, "gerar_pdf", "primario", 0f, h - 72f, 44f, "exportar", T("Gerar PDF"), () => Pedir("exportar_pdf")), w - 40f);
            ADireita(p.Botao(caixa, "formato", "botao", 0f, h - 72f, 44f, null, T("Outro formato"), EscolherFormato), fim);
            var botoes = caixa.GetComponentsInChildren<BotaoEditor>();
            Foco(botoes.FirstOrDefault(b => b.name == focar && b.Ativo) ?? botoes.First(b => b.name == "gerar_pdf"));

            void Trocar(string nome, Action mudar)
            {
                mudar();
                DesenharFolhas(nome);
            }

            void Linha(string rotulo, params (string nome, string texto, bool ligado, bool ativo, Action mudar)[] opcoes)
            {
                p.Texto(caixa, "rotulo", xOpcoes, yLinha, 200f, 40f, T(rotulo), 18f, p.Do("texto"), true);
                var x = xOpcoes + 210f;
                foreach (var o in opcoes)
                {
                    var b = p.Botao(caixa, o.nome, "chip", x, yLinha, 40f, null, T(o.texto), () => Trocar(o.nome, o.mudar), tamanho: 17f, ativo: o.ativo, ligado: o.ligado && o.ativo);
                    if (!o.ativo)
                        b.gameObject.AddComponent<CanvasGroup>().alpha = 0.4f;
                    x += ((RectTransform)b.transform).sizeDelta.x + 12f;
                }
                yLinha += 54f;
            }

            void Dado(string rotulo, string valor)
            {
                p.Texto(caixa, "rotulo", xOpcoes, yLinha, 200f, 32f, T(rotulo), 17f, p.Do("textoApoio"));
                p.Texto(caixa, "valor", xOpcoes + 210f, yLinha, wOpcoes - 210f, 32f, valor, 17f, p.Do("texto"));
                yLinha += 34f;
            }
        }

        // ---------------------------------------------------------------- 4. gerando

        /// <summary>Barra de progresso. Fechar a janela, com o botao ou com Esc, cancela.</summary>
        public sealed class Andamento
        {
            internal RectTransform Caixa, Barra;
            internal TextMeshProUGUI Texto;
            internal float Largura;
            internal Func<int, string> Frase;
            public bool Cancelado => Caixa == null;

            public void Por(int feitas, int total)
            {
                if (Cancelado)
                    return;
                Barra.sizeDelta = new Vector2(Mathf.Max(12f, Largura * feitas / Mathf.Max(1, total)), Barra.sizeDelta.y);
                Texto.text = Frase(feitas);
            }
        }

        public Andamento MostrarAndamento(int total)
        {
            const float w = 640f, h = 240f;
            var caixa = JanelaNoMeio("exportar_andamento", w, h, T("Preparando o PDF"));
            p.Forma(caixa, "trilho", 30f, 122f, w - 60f, 12f, Cor("#050c18"), 6f, Cor("#2a4264"));
            var andamento = new Andamento
            {
                Caixa = caixa, Largura = w - 60f, Barra = p.Forma(caixa, "barra", 30f, 122f, 12f, 12f, Cor("#2f9cff"), 6f).rectTransform,
                Texto = p.Texto(caixa, "texto", 30f, 76f, w - 60f, 34f, string.Empty, 18f, p.Do("textoApoio")), Frase = n => T("[?] de [?] imagens de carta", n, total)
            };
            andamento.Por(0, total);
            var cancelar = p.Botao(caixa, "cancelar", "botao", 0f, h - 72f, 44f, null, T("Cancelar"), VerFolhas);
            ADireita(cancelar, w - 30f);
            Foco(cancelar);
            return andamento;
        }
    }
}
