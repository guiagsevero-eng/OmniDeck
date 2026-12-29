using System;
using System.Linq;
using OmniDeck.Decks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OmniDeck.Confronto
{
    // Painel do oponente marcado e janelas de deck e regras.
    public sealed partial class EscolhaTela
    {
        const float PX = 1350f, PY = 104f, PW = 546f, PH = 960f;

        /// <summary>Redesenha o painel com o oponente, o deck e as regras de agora.</summary>
        public void PintarPainel()
        {
            p.Limpar(areaPainel);
            var o = Escolhido == Surpresa ? null : contexto.Oponentes.De(Escolhido);
            var cor = Cor(o?.cor ?? "#2f6fc0");
            var painel = p.Caixa(areaPainel, "conteudo", PX, PY, PW, PH);
            p.Peca(painel, "painel", 0f, 0f, PW, PH).raycastTarget = true;

            var janela = p.Caixa(painel, "cena", 4f, 4f, PW - 8f, 420f);
            janela.gameObject.AddComponent<RectMask2D>();
            var clarao = p.Caixa(janela, "clarao", 0f, 0f, PW - 8f, 420f).gameObject.AddComponent<DegradeRadial>();
            (clarao.dentro, clarao.fora, clarao.centro, clarao.raio) = (cor, Cor("#0a1226"), new Vector2(0.5f, 0.42f), 268f);
            (clarao.color, clarao.raycastTarget) = (new Color(1f, 1f, 1f, 0.62f), false);
            Pincel.SemTema(p.Imagem(janela, "confronto/raios_vitoria", -181f, -240f, 900f, 900f)).color = new Color(1f, 1f, 1f, 0.28f);
            RetratoDoPainel = p.Caixa(janela, "retrato", 89f, 18f, 360f, 432f).gameObject.AddComponent<RawImage>();
            RetratoDoPainel.raycastTarget = false;
            contexto.Retrato(RetratoDoPainel, o?.retrato ?? "surpresa.png");
            var base_ = p.Forma(janela, "base", 0f, 270f, PW - 8f, 150f, Color.white, 0f);
            var degrade = base_.gameObject.AddComponent<DegradeVertical>();
            (degrade.cima, degrade.baixo) = (new Color32(8, 17, 32, 0), new Color32(8, 17, 32, 255));

            if (o != null)
            {
                var favorito = contexto.Favoritos.Contains(o.id);
                p.Botao(painel, "favorito", "botao", PW - 18f - 46f, 18f, 46f, favorito ? "favorito_ligado" : "favorito", null, () =>
                {
                    contexto.AlternarFavorito(o.id);
                    if (categoria == ListaDeOponentes.Favoritos)
                        Filtrar(grade.Valor);
                    PintarPainel();
                }, 46f, ligado: favorito);
            }
            var nome = o?.nome ?? T("Oponente surpresa");
            var nomeGrande = p.Texto(painel, "nome", 24f, 368f, 498f, 52f, nome, nome.Length > 24 ? 27f : 32f, p.Do("texto"), true);
            nomeGrande.overflowMode = TextOverflowModes.Ellipsis;

            var x = 24f;
            var estilo = o == null ? T("Sorteio") : o.estilo;
            if (o != null)
            {
                Losangos(painel, o.dificuldade, x, 423f, 22f, 20f);
                x += 112f;
                var nomes = string.Join(", ", o.categorias.Select(id => contexto.Oponentes.Categorias.FirstOrDefault(c => c.id == id)?.nome).Where(n => n != null).Select(n => T(n)));
                var w = p.Largura(nomes, 18f, false);
                p.Texto(painel, "categoria", x, 420f, w, 28f, nomes, 18f, Cor("#cfe0f5"));
                x += w + 12f;
            }
            if (!string.IsNullOrEmpty(estilo))
            {
                var w = p.Largura(estilo, 17f, true);
                p.Forma(painel, "etiqueta", x, 420f, w + 26f, 27f, Cor("#1c3560"), 13f);
                p.Texto(painel, "estilo", x + 13f, 420f, w, 27f, estilo, 17f, Color.white, true);
            }
            p.Paragrafo(painel, "texto", 24f, 462f, 498f, 58f, o == null ? T("Sorteia entre os [?] oponentes desta lista. Você só descobre no confronto.", achados.Count) : o.texto, 20f, 28f, Cor("#e3edf9"));
            p.Imagem(painel, "confronto/icones/trofeu", 24f, 528f, 24f, 24f);
            p.Texto(painel, "historico", 57f, 528f, 460f, 25f, Historico(o), 18f, Cor("#a9bddb"));

            var meu = contexto.MeuDeck;
            Linha(painel, "deck", 566f, meu?.Caixa, null, T("Seu deck"), meu?.Nome ?? T("Nenhum deck"), meu == null ? T("Crie um deck para jogar") : meu.Motivo ?? T("[?] cartas, pronto para jogar", meu.Cartas),
                meu != null && meu.Motivo == null ? "#5fe39c" : "#ff8a94", T("Trocar"), contexto.Decks.Count > 0, () => EscolherDeck(false));
            Linha(painel, "deck_dele", 650f, DeckDele?.Caixa, "bot", T("Deck do oponente"), DeckDele?.Nome ?? T("O deck dele"), null, null, T("Trocar"), o != null && contexto.Oponentes.Generico != null, () => EscolherDeck(true));
            Linha(painel, "regras", 734f, null, "regras", T("Regras"), T(Regras.Padrao ? "Padrão" : "Personalizadas"), T("Mão de [?], compra [?]", Regras.Mao, Regras.Compra), "#a3b8d6", T("Ajustar"), true, AbrirRegras);

            var pode = meu != null && meu.Motivo == null;
            var duelar = p.Vazio(painel, "duelar", "primario", 24f, 842f, 498f, 82f, () => Duelar?.Invoke(), pode);
            var rotulo = p.Texto(duelar.transform, "texto", 0f, 0f, 498f, 82f, pode ? T("DUELAR") : T("Escolha um deck válido"), pode ? 34f : 20f, pode ? Color.white : Cor("#5f7396"), true, HorizontalAlignmentOptions.Center);
            if (pode)
                rotulo.font = titulo;
        }

        string Historico(Oponente o)
        {
            if (o == null)
                return T("O resultado conta para o oponente sorteado");
            var (v, d) = contexto.Historico(o.id);
            return v + d == 0 ? T("Vocês ainda não se enfrentaram") : T(v == 1 ? "[?] vitória" : "[?] vitórias", v) + ", " + T(d == 1 ? "[?] derrota" : "[?] derrotas", d);
        }

        void Linha(Transform painel, string nome, float y, string caixa, string icone, string rotulo, string valor, string detalhe, string corDoDetalhe, string botao, bool ativo, Action acao)
        {
            p.Forma(painel, "risco", 24f, y, 498f, 1f, Cor("#24405f"), 0f);
            if (caixa != null)
                Pincel.SemTema(p.Imagem(painel, caixa, 24f + (62f - 54.7f) / 2f, y + 12f, 54.7f, 62f));
            else
                p.Imagem(painel, "confronto/icones/" + (icone ?? "bot"), 35f, y + 23f, 40f, 40f, 0.9f);
            var b = p.Botao(painel, "trocar_" + nome, "botao", 0f, y + 20f, 46f, null, botao, acao, ativo: ativo);
            var rect = (RectTransform)b.transform;
            rect.anchoredPosition = new Vector2(522f - rect.sizeDelta.x, -(y + 20f));
            var w = 522f - rect.sizeDelta.x - 12f - 98f;
            var topo = detalhe == null ? y + 19f : y + 8f;
            p.Texto(painel, "rotulo", 98f, topo, w, 22f, rotulo, 16f, Cor("#a3b8d6"));
            p.Texto(painel, "valor", 98f, topo + 18f, w, 33f, valor, 20f, p.Do("texto"), true).overflowMode = TextOverflowModes.Ellipsis;
            if (detalhe != null)
                p.Texto(painel, "detalhe", 98f, topo + 44f, w, 28f, detalhe, 16f, Cor(corDoDetalhe)).overflowMode = TextOverflowModes.Ellipsis;
        }

        // ---------------------------------------------------------------- janelas

        void Fechar()
        {
            p.Limpar(areaJanela);
            PintarPainel();
        }

        RectTransform Janela(string nome, float w, float h)
        {
            p.Limpar(areaJanela);
            Pincel.SemTema(p.Forma(p.Vazio(areaJanela, "fora", null, -2000f, -1000f, 5920f, 3080f, Fechar).transform, "escuro", 0f, 0f, 5920f, 3080f, new Color32(3, 6, 17, 200), 0f));
            var caixa = p.Caixa(areaJanela, nome, (1920f - w) / 2f, Mathf.Round((1080f - h) / 2f), w, h);
            p.Peca(caixa, "painel", 0f, 0f, w, h).raycastTarget = true;
            return caixa;
        }

        BotaoEditor NoCanto(BotaoEditor botao, float direita, float y)
        {
            var rect = (RectTransform)botao.transform;
            rect.anchoredPosition = new Vector2(direita - rect.sizeDelta.x, -y);
            return botao;
        }

        public void EscolherDeck(bool dele)
        {
            const float w = 760f, passo = 208.5f, largura = 225f;
            const int visiveis = 3;
            var decks = contexto.Decks;
            var total = decks.Count + (dele ? 1 : 0);
            var linhas = (total + 2) / 3;
            var alturaDaLista = Mathf.Min(linhas, visiveis) * passo - 12f;
            var h = 79f + alturaDaLista + (dele ? 46f : 0f) + 20f + 46f + 26f;
            var caixa = Janela("decks", w, h);
            p.Texto(caixa, "titulo", 30f, 26f, w - 60f, 38f, dele ? T("Deck do oponente") : T("Seu deck"), 27f, p.Do("texto"), true);
            var lista = RolagemEditor.Criar(p, caixa, "lista", 26f, 75f, 720f, alturaDaLista + 8f, 710f);
            lista.Passo = passo;
            lista.Medir(alturaDaLista + 8f, linhas * passo - 4f);
            BotaoEditor atual = null;
            for (var i = 0; i < total; i++)
            {
                var deck = dele ? i == 0 ? null : decks[i - 1] : decks[i];
                var marcado = dele ? deck?.Nome == DeckDele?.Nome : deck.Nome == contexto.MeuDeck?.Nome;
                var botao = p.Vazio(lista.Conteudo, "deck_" + i, null, 4f + i % 3 * 237.5f, 4f + i / 3 * passo, largura, 196f, () =>
                {
                    if (dele)
                        DeckDele = deck;
                    else
                        contexto.UsarDeck(deck.Nome);
                    Fechar();
                });
                p.Forma(botao.transform, "fundo", 0f, 0f, largura, 196f, Cor("#0c1930"), 8f, marcado ? Cor("#ffd24a") : Cor("#2a4264"), 2f);
                botao.Fundo(p.Forma(botao.transform, "sobre", 0f, 0f, largura, 196f, Cor("#1f3d6b"), 8f), false);
                if (deck == null)
                    p.Imagem(botao.transform, "confronto/icones/bot", (largura - 80f) / 2f, 26f, 80f, 80f);
                else
                    Pincel.SemTema(p.Imagem(botao.transform, deck.Caixa, (largura - 91.8f) / 2f, 14f, 91.8f, 104f));
                p.Texto(botao.transform, "nome", 10f, 128f, largura - 20f, 32f, deck?.Nome ?? T("O deck dele"), 18f, p.Do("texto"), true, HorizontalAlignmentOptions.Center).overflowMode = TextOverflowModes.Ellipsis;
                p.Paragrafo(botao.transform, "cartas", 8f, 154f, largura - 16f, 40f, deck == null ? T("Feito para esse oponente") : deck.Motivo != null && !dele ? deck.Motivo : T("[?] cartas", deck.Cartas),
                    15f, 19f, Cor(deck?.Motivo != null && !dele ? "#ff8a94" : "#a3b8d6"), false, HorizontalAlignmentOptions.Center);
                if (marcado)
                    atual = botao;
            }
            if (dele)
                p.Texto(caixa, "aviso", 30f, 79f + alturaDaLista + 12f, w - 60f, 30f, T("Com outro deck, o oponente joga de um jeito genérico, sem os combos próprios."), 17f, Cor("#cfe0f5"));
            NoCanto(p.Botao(caixa, "fechar", "botao", 0f, h - 72f, 46f, null, T("Fechar"), Fechar), w - 30f, h - 72f);
            if (atual != null)
                lista.Mostrar(-((RectTransform)atual.transform).anchoredPosition.y - 4f, -((RectTransform)atual.transform).anchoredPosition.y + 200f);
            foco.Ir(atual);
        }

        public void AbrirRegras()
        {
            const float w = 760f, h = 433f;
            var antes = foco.Atual != null && JanelaAberta ? foco.Atual.name : null;
            var caixa = Janela("regras", w, h);
            p.Texto(caixa, "titulo", 30f, 26f, w - 60f, 38f, T("Regras deste duelo"), 27f, p.Do("texto"), true);
            RectTransform Item(int i, string rotulo, string detalhe)
            {
                var y = 79f + i * 66f;
                p.Forma(caixa, "risco", 30f, y, w - 60f, 1f, Cor("#24405f"), 0f);
                p.Texto(caixa, "rotulo", 30f, y + (detalhe == null ? 1f : -10f), 400f, 66f, rotulo, 20f, p.Do("texto"));
                if (detalhe != null)
                    p.Texto(caixa, "detalhe", 30f, y + 35f, 500f, 24f, detalhe, 16f, Cor("#a3b8d6"));
                return p.Caixa(caixa, "valor", 0f, y, w, 66f);
            }
            p.Texto(Item(0, T("Pontos de vida"), null), "vida", w - 230f, 1f, 200f, 66f, RegrasDoDuelo.Vida.ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("pt-BR")), 25f, p.Do("texto"), true, HorizontalAlignmentOptions.Right);
            void Numero(int i, string nome, string rotulo, int valor, int minimo, int maximo, Action<int> mudar)
            {
                var item = Item(i, rotulo, null);
                void Por(int v) { mudar(v); AbrirRegras(); }
                p.Botao(item, nome + "_menos", "botao", w - 182f, 11f, 46f, "menos", null, () => Por(valor - 1), 46f, ativo: valor > minimo);
                p.Texto(item, nome, w - 136f, 1f, 60f, 66f, valor.ToString(), 25f, p.Do("texto"), true, HorizontalAlignmentOptions.Center);
                p.Botao(item, nome + "_mais", "botao", w - 76f, 11f, 46f, "mais", null, () => Por(valor + 1), 46f, ativo: valor < maximo);
            }
            Numero(1, "mao", T("Mão inicial"), Regras.Mao, 1, 10, v => Regras.Mao = v);
            Numero(2, "compra", T("Cartas por compra"), Regras.Compra, 1, 5, v => Regras.Compra = v);
            var chave = p.Vazio(Item(3, T("Embaralhar os decks"), T("Desligue para testar uma mão específica")), "embaralhar", null, w - 96f, 16f, 66f, 36f, () => { Regras.Embaralhar = !Regras.Embaralhar; AbrirRegras(); });
            p.Forma(chave.transform, "trilho", 0f, 0f, 66f, 36f, Cor(Regras.Embaralhar ? "#0f62c4" : "#1c2c48"), 18f, Cor(Regras.Embaralhar ? "#8fe6ff" : "#35507a"), 2f);
            p.Forma(chave.transform, "bola", Regras.Embaralhar ? 36f : 6f, 6f, 24f, 24f, Regras.Embaralhar ? Color.white : Cor("#8fa8cc"), 12f);
            var pronto = NoCanto(p.Botao(caixa, "pronto", "primario", 0f, 0f, 46f, null, T("Pronto"), Fechar), w - 30f, 362f);
            NoCanto(p.Botao(caixa, "padrao", "botao", 0f, 0f, 46f, null, T("Voltar ao padrão"), () => { Regras = new RegrasDoDuelo(); AbrirRegras(); }, ativo: !Regras.Padrao), w - 30f - ((RectTransform)pronto.transform).sizeDelta.x - 11f, 362f);
            foco.Ir(antes == null ? pronto : caixa.GetComponentsInChildren<BotaoEditor>().FirstOrDefault(b => b.name == antes && b.Ativo) ?? pronto);
        }
    }
}
