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
                Nivel(painel, o.dificuldade, x, 419f, 30f, 24f);
                x += 128f;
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
                x += w + 38f;
            }
            if (o?.serie != null)
                p.Texto(painel, "serie", x, 420f, 522f - x, 28f, o.serie, 17f, Cor("#a9bddb")).overflowMode = TextOverflowModes.Ellipsis;
            p.Paragrafo(painel, "texto", 24f, 462f, 498f, 58f, o == null ? T("Sorteia entre todos os [?] oponentes. Você só descobre no confronto.", contexto.Oponentes.Todos.Count) : o.texto, 20f, 28f, Cor("#e3edf9"));
            p.Imagem(painel, "confronto/icones/trofeu", 24f, 528f, 24f, 24f);
            p.Texto(painel, "historico", 57f, 528f, 460f, 25f, Historico(o), 18f, Cor("#a9bddb"));

            MeuDeck(painel, 580f);
            Linha(painel, "regras", 732f, "regras", T("Regras"), T(Regras.Padrao ? "Padrão" : "Personalizadas"), T("Banimentos [?], mão de [?], compra [?]", contexto.Lista, Regras.Mao, Regras.Compra), T("Ajustar"), AbrirRegras);

            var duelar = p.Vazio(painel, "duelar", "primario", 24f, 854f, 498f, 82f, () => Duelar?.Invoke(), Pode);
            var rotulo = p.Texto(duelar.transform, "texto", 0f, 0f, 498f, 82f, Pode ? T("DUELAR") : contexto.Decks.Count == 0 ? T("Crie um deck para jogar") : T("Seu deck não está pronto"), Pode ? 34f : 20f,
                Pode ? Color.white : Cor("#5f7396"), true, HorizontalAlignmentOptions.Center);
            if (Pode)
                rotulo.font = titulo;
        }

        // O deck do jogador: a previa, o nome que abre o editor e, se ele nao pode duelar, o motivo em vermelho.
        void MeuDeck(Transform painel, float y)
        {
            var meu = contexto.MeuDeck;
            var nenhum = contexto.Decks.Count == 0;
            p.Forma(painel, "risco", 24f, y, 498f, 1f, Cor("#24405f"), 0f);
            var trocar = p.Botao(painel, "trocar_deck", "botao", 0f, y + 43f, 46f, null, nenhum ? T("Criar") : T("Trocar"), () => { if (nenhum) contexto.EditarDeck(null, false); else EscolherDeck(); });
            NoCanto(trocar, 522f, y + 43f);
            var w = 522f - ((RectTransform)trocar.transform).sizeDelta.x - 10f - 20f;
            var pronto = meu != null && meu.Motivo == null;
            const float h = 122f;
            if (!pronto)
                p.Forma(painel, "alerta", 20f, y + 5f, w, h, Cor("#3a1420"), 10f, Cor("#ff5a6a"), 2f);
            var nome = p.Vazio(painel, "editar_deck", null, 20f, y + 5f, w, h, () => contexto.EditarDeck(meu?.Nome, false));
            nome.Fundo(p.Forma(nome.transform, "sobre", 0f, 0f, w, h, Cor("#1f3d6b"), 10f), false);
            if (meu != null)
                PreviaDoDeck(nome.transform, meu, 6f, 8f, 106f);
            else
                p.Imagem(nome.transform, "icones/alerta", 48f, 35f, 52f, 52f);
            const float x = 156f;
            p.Texto(nome.transform, "rotulo", x, 17f, 100f, 22f, T("Seu deck"), 16f, Cor("#a3b8d6"));
            p.Imagem(nome.transform, "icones/editar", x + p.Largura(T("Seu deck"), 16f, false) + 9f, 19f, 18f, 18f);
            p.Texto(nome.transform, "valor", x, 37f, w - x - 8f, 33f, meu?.Nome ?? T(nenhum ? "Nenhum deck" : "Escolha um deck"), 20f, p.Do("texto"), true).overflowMode = TextOverflowModes.Ellipsis;
            p.Paragrafo(nome.transform, "detalhe", x, 68f, w - x - 8f, 42f, meu == null ? T(nenhum ? "Clique para montar o primeiro" : "Clique em Trocar") : meu.Motivo ?? T("[?] cartas, pronto para jogar", meu.Cartas),
                16f, 20f, Cor(pronto ? "#5fe39c" : "#ff8a94"), !pronto);
        }

        /// <summary>A mesma peca da lista de decks: a caixa e as 3 cartas. Apagada quando o deck nao pode duelar, como na lista.</summary>
        void PreviaDoDeck(Transform pai, DeckGuardado deck, float x, float y, float altura)
        {
            var (caixa, cartas) = PecaDoDeck.Criar(contexto.ItemDaListaDeDecks, p.Caixa(pai, "previa", x, y, PecaDoDeck.LarguraPara(altura), altura), altura);
            if (deck.Motivo != null)
                caixa.material = Resources.Load<Material>("DeckApagado");
            contexto.Previa(deck, caixa, cartas);
        }

        /// <summary>So a caixa do deck, para o confronto.</summary>
        internal void PorCaixa(Transform pai, DeckGuardado deck, float x, float y, float w, float h) => contexto.Previa(deck, CaixaDoDeck(pai, x, y, w, h), Array.Empty<RawImage>());

        Image CaixaDoDeck(Transform pai, float x, float y, float w, float h)
        {
            var caixa = p.Caixa(pai, "caixa", x, y, w, h).gameObject.AddComponent<Image>();
            (caixa.preserveAspect, caixa.raycastTarget, caixa.enabled) = (true, false, false);
            return caixa;
        }

        string Historico(Oponente o)
        {
            if (o == null)
                return T("O resultado conta para o oponente sorteado");
            var (v, d) = contexto.Historico(o.id);
            return v + d == 0 ? T("Vocês ainda não se enfrentaram") : T(v == 1 ? "[?] vitória" : "[?] vitórias", v) + ", " + T(d == 1 ? "[?] derrota" : "[?] derrotas", d);
        }

        void Linha(Transform painel, string nome, float y, string icone, string rotulo, string valor, string detalhe, string botao, Action acao)
        {
            p.Forma(painel, "risco", 24f, y, 498f, 1f, Cor("#24405f"), 0f);
            var w = 424f - ((RectTransform)NoCanto(p.Botao(painel, "trocar_" + nome, "botao", 0f, y + 20f, 46f, null, botao, acao), 522f, y + 20f).transform).sizeDelta.x - 12f;
            p.Imagem(painel, "confronto/icones/" + icone, 35f, y + 23f, 40f, 40f, 0.9f);
            var topo = y + 8f;
            p.Texto(painel, "rotulo", 98f, topo, w, 22f, rotulo, 16f, Cor("#a3b8d6"));
            p.Texto(painel, "valor", 98f, topo + 18f, w, 33f, valor, 20f, p.Do("texto"), true).overflowMode = TextOverflowModes.Ellipsis;
            p.Texto(painel, "detalhe", 98f, topo + 44f, w, 28f, detalhe, 16f, Cor("#a3b8d6")).overflowMode = TextOverflowModes.Ellipsis;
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

        public void EscolherDeck()
        {
            const float w = 760f, passo = 208.5f, largura = 225f;
            const int visiveis = 3;
            // Na ordem de OrdemDosDecks; o em uso tem contorno dourado e a lista abre rolada ate ele.
            var decks = contexto.Decks.ToList();
            var linhas = Mathf.Max(1, (decks.Count + 2) / 3);
            var alturaDaLista = Mathf.Min(linhas, visiveis) * passo - 12f;
            var h = 79f + alturaDaLista + 20f + 46f + 26f;
            var caixa = Janela("decks", w, h);
            p.Texto(caixa, "titulo", 30f, 26f, w - 60f, 38f, T("Seu deck"), 27f, p.Do("texto"), true);
            var lista = RolagemEditor.Criar(p, caixa, "lista", 26f, 75f, 720f, alturaDaLista + 8f, 710f);
            lista.Passo = passo;
            lista.Medir(alturaDaLista + 8f, linhas * passo - 4f);
            BotaoEditor atual = null;
            for (var i = 0; i < decks.Count; i++)
            {
                var deck = decks[i];
                var marcado = deck.Nome == contexto.MeuDeck?.Nome;
                float x = 4f + i % 3 * 237.5f, y = 4f + i / 3 * passo;
                var botao = p.Vazio(lista.Conteudo, "deck_" + i, null, x, y, largura, 196f, () =>
                {
                    contexto.UsarDeck(deck.Nome);
                    Fechar();
                });
                p.Forma(botao.transform, "fundo", 0f, 0f, largura, 196f, Cor("#0c1930"), 8f, Cor(marcado ? "#ffd24a" : deck.Motivo != null ? "#8a3040" : "#2a4264"), 2f);
                botao.Fundo(p.Forma(botao.transform, "sobre", 0f, 0f, largura, 196f, Cor("#1f3d6b"), 8f), false);
                PreviaDoDeck(botao.transform, deck, (largura - PecaDoDeck.LarguraPara(110f)) / 2f, 12f, 110f);
                p.Texto(botao.transform, "nome", 10f, 128f, largura - 20f, 32f, deck.Nome, 18f, p.Do("texto"), true, HorizontalAlignmentOptions.Center).overflowMode = TextOverflowModes.Ellipsis;
                p.Paragrafo(botao.transform, "cartas", 8f, 154f, largura - 16f, 40f, deck.Motivo ?? T("[?] cartas", deck.Cartas), 15f, 19f, Cor(deck.Motivo != null ? "#ff8a94" : "#a3b8d6"), false, HorizontalAlignmentOptions.Center);
                p.Botao(lista.Conteudo, "editar_" + i, "botao", x + largura - 46f, y + 6f, 40f, "editar", null, () => contexto.EditarDeck(deck.Nome, true), 40f, ladoIcone: 22f);
                if (marcado)
                    atual = botao;
            }
            var fechar = NoCanto(p.Botao(caixa, "fechar", "botao", 0f, h - 72f, 46f, null, T("Fechar"), Fechar), w - 30f, h - 72f);
            p.Botao(caixa, "novo", "botao", 30f, h - 72f, 46f, "mais", T("Criar deck"), () => contexto.EditarDeck(null, true));
            if (atual != null)
                lista.Mostrar(-((RectTransform)atual.transform).anchoredPosition.y - 4f, -((RectTransform)atual.transform).anchoredPosition.y + 200f);
            foco.Ir(atual != null ? atual : fechar);
        }

        public void AbrirRegras()
        {
            const float w = 760f, h = 499f;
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
                void Por(int v) { mudar(v); contexto.GuardarRegras(); AbrirRegras(); }
                p.Botao(item, nome + "_menos", "botao", w - 182f, 11f, 46f, "menos", null, () => Por(valor - 1), 46f, ativo: valor > minimo);
                p.Texto(item, nome, w - 136f, 1f, 60f, 66f, valor.ToString(), 25f, p.Do("texto"), true, HorizontalAlignmentOptions.Center);
                p.Botao(item, nome + "_mais", "botao", w - 76f, 11f, 46f, "mais", null, () => Por(valor + 1), 46f, ativo: valor < maximo);
            }
            var listas = Item(1, T("Lista de banimentos"), contexto.DataDaLista == null ? T("Todas as cartas liberadas, até 3 cópias de cada.") : T("Edição [?]. Vale para o seu deck e o do oponente.", contexto.DataDaLista));
            for (var i = 0; i < contexto.Listas.Count; i++)
            {
                var regiao = contexto.Listas[i];
                p.Botao(listas, "lista_" + regiao, "chip", w - 30f - (contexto.Listas.Count - i) * 96f + 8f, 11f, 46f, null, regiao, () => { contexto.Lista = regiao; AbrirRegras(); }, 88f, ligado: regiao == contexto.Lista);
            }
            Numero(2, "mao", T("Mão inicial"), Regras.Mao, 1, 10, v => Regras.Mao = v);
            Numero(3, "compra", T("Cartas por compra"), Regras.Compra, 1, 5, v => Regras.Compra = v);
            var chave = p.Vazio(Item(4, T("Embaralhar os decks"), T("Desligue para testar uma mão específica")), "embaralhar", null, w - 96f, 16f, 66f, 36f, () => { Regras.Embaralhar = !Regras.Embaralhar; contexto.GuardarRegras(); AbrirRegras(); });
            p.Forma(chave.transform, "trilho", 0f, 0f, 66f, 36f, Cor(Regras.Embaralhar ? "#0f62c4" : "#1c2c48"), 18f, Cor(Regras.Embaralhar ? "#8fe6ff" : "#35507a"), 2f);
            p.Forma(chave.transform, "bola", Regras.Embaralhar ? 36f : 6f, 6f, 24f, 24f, Regras.Embaralhar ? Color.white : Cor("#8fa8cc"), 12f);
            var pronto = NoCanto(p.Botao(caixa, "pronto", "primario", 0f, 0f, 46f, null, T("Pronto"), Fechar), w - 30f, 428f);
            NoCanto(p.Botao(caixa, "padrao", "botao", 0f, 0f, 46f, null, T("Voltar ao padrão"), () => { contexto.Regras = new RegrasDoDuelo(); AbrirRegras(); }, ativo: !Regras.Padrao), w - 30f - ((RectTransform)pronto.transform).sizeDelta.x - 11f, 428f);
            foco.Ir(antes == null ? pronto : caixa.GetComponentsInChildren<BotaoEditor>().FirstOrDefault(b => b.name == antes && b.Ativo) ?? pronto);
        }
    }
}
