using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

namespace OmniDeck.Decks
{
    /// <summary>Listas de opcoes, perguntas e campo de nome do editor.</summary>
    public sealed partial class EditorTela
    {
        public readonly struct Opcao
        {
            public readonly string Icone, Rotulo;
            public readonly Action Acao;
            public readonly bool Ligada, Ativa;
            public Opcao(string icone, string rotulo, Action acao, bool ligada = false, bool ativa = true) => (Icone, Rotulo, Acao, Ligada, Ativa) = (icone, rotulo, acao, ligada, ativa);
        }

        /// <summary>Abre uma janela pelo nome: menu, lista, ordem, nome ou filtros.</summary>
        public void Abrir(string janela)
        {
            switch (janela)
            {
                case "menu": Menu(); break;
                case "lista": EscolherLista(); break;
                case "ordem": EscolherOrdem(); break;
                case "nome": PedirNome(); break;
                case "importar_lista": PedirLista(); break;
                case "filtros": Filtros(); break;
            }
        }

        BotaoEditor botaoMenu, botaoLista, botaoOrdem, botaoNome;

        public bool JanelaAberta => areaJanela != null && areaJanela.childCount > 0;

        void Opcoes(string nome, BotaoEditor alvo, float w, string titulo, IReadOnlyList<Opcao> itens)
        {
            const float linha = 46f, margem = 12f;
            const int visiveis = 13;
            var topo = titulo == null ? margem : margem + 34f;
            var altura = Mathf.Min(itens.Count, visiveis) * linha;
            var caixa = Janela(nome, alvo, w, topo + altura + margem);
            if (titulo != null)
                p.Texto(caixa, "titulo", 18f, 12f, w - 36f, 26f, titulo, 18f, p.Do("texto"), true);
            var lista = RolagemEditor.Criar(p, caixa, "lista", 0f, topo, w, altura, w - 14f);
            lista.Passo = linha * 2f;
            lista.Medir(altura, itens.Count * linha);
            BotaoEditor primeiro = null;
            for (var i = 0; i < itens.Count; i++)
            {
                var item = itens[i];
                var botao = p.Vazio(lista.Conteudo, item.Rotulo, null, margem, i * linha, w - margem - (itens.Count > visiveis ? 20f : margem), linha - 4f, () => { Fechar(); item.Acao(); }, item.Ativa);
                botao.Fundo(p.Forma(botao.transform, "fundo", 0f, 0f, ((RectTransform)botao.transform).sizeDelta.x, linha - 4f, Cor("#1f5cb0"), 6f), item.Ligada);
                var x = 12f;
                if (item.Icone != null)
                {
                    p.Imagem(botao.transform, "icones/" + item.Icone, x, 9f, 24f, 24f, item.Ativa ? 1f : 0.35f);
                    x += 36f;
                }
                p.Texto(botao.transform, "texto", x, 0f, w - x - 40f, linha - 4f, item.Rotulo, 17f, item.Ativa ? p.Do("texto") : Cor("#5f7396"), item.Ligada).overflowMode = TextOverflowModes.Ellipsis;
                if (item.Ativa && (primeiro == null || item.Ligada))
                    primeiro = botao;
            }
            Foco(primeiro);
        }

        /// <summary>Pergunta no meio da tela. O primeiro botao e o principal; Esc e clicar fora so fecham.</summary>
        public void Perguntar(string titulo, string texto, params (string rotulo, Action acao)[] botoes)
        {
            const float w = 720f;
            Escurecer();
            var medida = p.Paragrafo(areaJanela, "medida", 0f, 0f, w - 60f, 40f, texto, 19f, 27f, p.Do("texto"));
            var natural = medida.GetPreferredValues(texto, w - 60f, float.PositiveInfinity).y + 6f;
            p.Tirar(medida.rectTransform);
            var hTexto = Mathf.Min(natural, 480f);
            var h = 78f + hTexto + 24f + 44f + 28f;
            var caixa = p.Caixa(areaJanela, "pergunta", (1920f - w) / 2f, (1080f - h) / 2f, w, h);
            p.Peca(caixa, "painel", 0f, 0f, w, h).raycastTarget = true;
            p.Texto(caixa, "titulo", 30f, 22f, w - 60f, 40f, titulo, 27f, p.Do("texto"), true).overflowMode = TextOverflowModes.Ellipsis;
            TextoRolavel(caixa, "texto", 30f, 74f, w - 60f, hTexto, texto, 19f, 27f, Cor("#d5e3f5"));
            var x = w - 30f;
            BotaoEditor principal = null;
            for (var i = 0; i < botoes.Length; i++)
            {
                var acao = botoes[i].acao;
                var botao = p.Botao(caixa, "botao" + i, i == 0 ? "primario" : "botao", 0f, h - 72f, 44f, null, botoes[i].rotulo, () => { Fechar(); acao?.Invoke(); });
                var rect = (RectTransform)botao.transform;
                x -= rect.sizeDelta.x;
                rect.anchoredPosition = new Vector2(x, 72f - h);
                x -= 14f;
                principal ??= botao;
            }
            Foco(principal);
        }

        /// <summary>Em que raridade fabricar ou melhorar a carta, ou qual das copias desmontar.</summary>
        void EscolherRaridade(Carta c, bool desmontar)
        {
            const float w = 860f, linha = 66f;
            Escurecer();
            var itens = desmontar ? NaColecao(c) : Fabricaveis(c);
            var temComum = contexto.Copias(c.Id, pecas.Economia.raridades[0].id) > 0;
            var h = 118f + itens.Count * linha + 20f + 44f + 26f;
            var caixa = p.Caixa(areaJanela, "raridades", (1920f - w) / 2f, (1080f - h) / 2f, w, h);
            p.Peca(caixa, "painel", 0f, 0f, w, h).raycastTarget = true;
            p.Texto(caixa, "titulo", 30f, 20f, w - 60f, 40f, T(desmontar ? "Desmontar [?]" : "Fabricar [?]", c.Nome), 27f, p.Do("texto"), true).overflowMode = TextOverflowModes.Ellipsis;
            p.Texto(caixa, "explica", 30f, 64f, w - 60f, 28f, desmontar ? T("Escolha qual cópia vira essência.") : temComum ? T("Fabricar cria uma cópia nova. Melhorar troca uma cópia comum sua.") : T("Escolha a raridade da cópia nova."), 17f, p.Do("textoApoio"));
            BotaoEditor primeiro = null;
            for (var i = 0; i < itens.Count; i++)
            {
                var r = itens[i];
                float y = 108f + i * linha, fim = w - 42f;
                int saldo = contexto.Essencias(r.id), tenho = contexto.Copias(c.Id, r.id);
                var fundo = p.Forma(caixa, "linha_" + r.id, 30f, y, w - 60f, linha - 8f, Cor("#0c1930"), 6f, Cor("#2a4264")).transform;
                Pincel.SemTema(p.Forma(fundo, "cor", 0f, 0f, 4f, linha - 8f, Cor(r.cor), new Vector4(4f, 0f, 0f, 4f)));
                p.Imagem(fundo, "essencias/" + r.id, 14f, 7f, 44f, 44f);
                p.Texto(fundo, "nome", 70f, 6f, 300f, 26f, r.nome, 19f, p.Do("texto"), true);
                p.Texto(fundo, "tenho", 70f, 31f, 300f, 20f, tenho == 0 ? T("Você não tem") : T("Você tem [?]", tenho), 15f, p.Do("textoApoio"));
                var basta = desmontar || saldo >= r.fabricar;
                p.Texto(fundo, "saldo", 330f, 0f, 170f, linha - 8f, desmontar ? T("+[?] essências", r.desmontar) : T("[?] de [?]", saldo, r.fabricar), 18f, basta ? p.Do("texto") : p.Do("erro"), true, HorizontalAlignmentOptions.Right);
                void Botao(string acao, string estilo, string rotulo)
                {
                    var b = p.Botao(caixa, acao + "_" + r.id, estilo, 0f, y + 9f, 40f, null, rotulo, () => { Fechar(); Pedir(acao + ":" + r.id, c.Id); }, tamanho: 17f, ativo: basta);
                    var rect = (RectTransform)b.transform;
                    fim -= rect.sizeDelta.x;
                    rect.anchoredPosition = new Vector2(fim, -(y + 9f));
                    fim -= 10f;
                    if (basta)
                        primeiro ??= b;
                }
                if (desmontar)
                    Botao("desmontar", "primario", T("Desmontar"));
                else
                {
                    Botao("fabricar", "primario", T("Fabricar"));
                    if (temComum && r.Ordem > 0)
                        Botao("melhorar", "botao", T("Melhorar"));
                }
            }
            var fechar = p.Botao(caixa, "fechar", "botao", 0f, h - 70f, 44f, null, T("Fechar"), Fechar);
            ((RectTransform)fechar.transform).anchoredPosition = new Vector2(w - 30f - ((RectTransform)fechar.transform).sizeDelta.x, 70f - h);
            if (!desmontar)
                p.Botao(caixa, "ver_boosters", "botao", 30f, h - 70f, 44f, "pacote", T("Ver nos boosters"), () => { Fechar(); Pedir("boosters", c.Id); });
            Foco(primeiro ?? fechar);
            if (desmontar && primeiro != null)
                EnterConfirma();
        }

        void Escurecer()
        {
            Fechar();
            p.Forma(p.Vazio(areaJanela, "fora", null, -2000f, -1000f, 5920f, 3080f, Fechar).transform, "escuro", 0f, 0f, 5920f, 3080f, new Color32(3, 8, 19, 208), 0f);
        }

        /// <summary>Texto que rola quando nao cabe. Devolve a janela que rola, ou nulo se coube.</summary>
        RolagemEditor TextoRolavel(Transform pai, string nome, float x, float y, float w, float h, string conteudo, float tamanho, float linha, Color cor)
        {
            var texto = p.Paragrafo(pai, nome, x, y, w, h, conteudo, tamanho, linha, cor);
            if (texto.GetPreferredValues(conteudo, w, float.PositiveInfinity).y <= h + 2f)
                return null;
            p.Tirar(texto.rectTransform);
            var janela = RolagemEditor.Criar(p, pai, nome, x, y, w + 6f, h, w - 2f);
            janela.Passo = linha * 2f;
            texto = p.Paragrafo(janela.Conteudo, "linhas", 0f, 0f, w - 14f, h, conteudo, tamanho, linha, cor);
            var total = texto.GetPreferredValues(conteudo, w - 14f, float.PositiveInfinity).y + linha * 0.5f;
            texto.overflowMode = TextOverflowModes.Overflow;
            texto.rectTransform.sizeDelta = new Vector2(w - 14f, total);
            janela.Medir(h, total);
            return janela;
        }

        /// <param name="depois">Quando salvar depende do nome: segue assim que ele for valido.</param>
        public void PedirNome(Action depois = null)
        {
            const float w = 520f;
            var caixa = Janela("nome", botaoNome, w, 146f);
            p.Texto(caixa, "titulo", 18f, 10f, w - 36f, 28f, T("Nome"), 18f, p.Do("texto"), true);
            var campo = CampoEditor.Criar(p, caixa, "campo", 14f, 42f, w - 28f, 46f, 16f, 16f, 0f, Editor.Deck.Nome, string.Empty, 19f);
            campo.characterLimit = 60;
            var aviso = p.Texto(caixa, "aviso", 18f, 98f, w - 170f, 36f, string.Empty, 15f, p.Do("erro"));
            var botao = p.Botao(caixa, "trocar", "primario", 0f, 96f, 40f, null, depois != null ? T("Salvar") : T("Trocar nome"), Trocar);
            ((RectTransform)botao.transform).anchoredPosition = new Vector2(w - 14f - ((RectTransform)botao.transform).sizeDelta.x, -96f);
            campo.onSubmit.AddListener(_ => Trocar());
            Foco(botao);
            if (Application.isPlaying)
                campo.ActivateInputField();
            void Trocar()
            {
                var novo = campo.text.Trim();
                if (!ArquivoDeck.NomeValido(novo))
                    aviso.text = novo.Length == 0 ? T("Escreva um nome.") : T("Tire estes sinais: \\ / : * ? \" < > |");
                else if (NomeOcupado != null && NomeOcupado(novo))
                    aviso.text = T("Você já tem um deck com esse nome.");
                else
                {
                    Fechar();
                    Editor.Renomear(novo);
                    depois?.Invoke();
                }
            }
        }

        /// <summary>Importar de um texto colado: nomes de cartas, conteudo de .ydk ou codigo ydke.</summary>
        public void PedirLista(string inicial = "")
        {
            const float w = 760f, h = 640f;
            Escurecer();
            var caixa = p.Caixa(areaJanela, "importar_lista", (1920f - w) / 2f, (1080f - h) / 2f, w, h);
            p.Peca(caixa, "painel", 0f, 0f, w, h).raycastTarget = true;
            p.Texto(caixa, "titulo", 30f, 22f, w - 60f, 40f, T("Importar lista"), 27f, p.Do("texto"), true);
            p.Texto(caixa, "ajuda", 30f, 64f, w - 60f, 26f, T("Uma carta por linha, como: 3 Dragão Branco de Olhos Azuis"), 17f, p.Do("textoApoio"));
            var campo = CampoEditor.Criar(p, caixa, "campo", 30f, 102f, w - 60f, h - 200f, 16f, 16f, 0f, string.Empty, T("Cole aqui os nomes das cartas ou um código ydke://"), 18f);
            campo.lineType = TMP_InputField.LineType.MultiLineNewline;
            foreach (var texto in new[] { campo.textComponent, (TMP_Text)campo.placeholder })
            {
                texto.verticalAlignment = VerticalAlignmentOptions.Top;
                texto.margin = new Vector4(0f, 12f, 0f, 12f);
            }
            campo.scrollSensitivity = 20f;
            campo.text = inicial;
            var aviso = p.Texto(caixa, "aviso", 30f, h - 72f, w - 360f, 44f, string.Empty, 16f, p.Do("erro"));
            var importar = p.Botao(caixa, "importar", "primario", 0f, h - 72f, 44f, "importar", T("Importar"), () =>
            {
                if (campo.text.Trim().Length == 0)
                    aviso.text = T("Cole ou escreva a lista.");
                else
                {
                    var texto = campo.text;
                    Fechar();
                    ListaEscrita?.Invoke(texto);
                }
            });
            var x = w - 30f - ((RectTransform)importar.transform).sizeDelta.x;
            ((RectTransform)importar.transform).anchoredPosition = new Vector2(x, 72f - h);
            var cancelar = p.Botao(caixa, "cancelar", "botao", 0f, h - 72f, 44f, null, T("Cancelar"), Fechar);
            ((RectTransform)cancelar.transform).anchoredPosition = new Vector2(x - 14f - ((RectTransform)cancelar.transform).sizeDelta.x, 72f - h);
            Foco(importar);
            if (Application.isPlaying)
                campo.ActivateInputField();
        }

        /// <summary>O jogador confirmou o texto de uma lista para importar.</summary>
        public event Action<string> ListaEscrita;

        /// <summary>Verdadeiro quando outro deck ja usa o nome.</summary>
        public Func<string, bool> NomeOcupado { get; set; }

        void Menu() => Opcoes("menu", botaoMenu, 380f, null, new[]
        {
            new Opcao("importar", T("Importar .ydk"), () => Pedir("importar")),
            new Opcao("lista", T("Importar lista de nomes"), () => Pedir("importar_lista")),
            new Opcao("exportar", T("Exportar .ydk"), () => Pedir("exportar")),
            new Opcao("exportar", T("Exportar Cartas"), ExportarCartas, false, Editor.Deck.Todas.Any()),
            new Opcao("copiar", T("Copiar lista em texto"), () => Pedir("copiar_lista")),
            new Opcao("desmontar", T("Desmontar excedentes"), () => Pedir("excedentes")),
            new Opcao("limpar", T("Esvaziar deck"), Editor.Esvaziar, false, Editor.Deck.Todas.Any())
        });

        void EscolherLista() => Opcoes("lista", botaoLista, 340f, T("Lista de banimentos"), listas.Select(l => new Opcao(null, l.Periodo == null ? l.Nome : l.Nome + " · " + l.Periodo, () =>
        {
            Editor.Lista = l;
            Pedir("lista");
            if (Filtro.Limites.Count > 0)
                Buscar();
        }, l == Editor.Lista)).ToList());

        void EscolherOrdem() => Opcoes("ordem", botaoOrdem, 240f, null, Ordens.Select(o => new Opcao(null, T(o.Value), () => { Filtro.Ordem = o.Key; Procurar(); }, Filtro.Ordem == o.Key)).ToList());

        // ---------------------------------------------------------------- testar mao

        public void TestarMao()
        {
            var monte = Editor.Deck.Principal.ToList();
            if (monte.Count == 0)
            {
                Recado(T("Ponha cartas no principal para testar a mão."));
                return;
            }
            for (var i = monte.Count - 1; i > 0; i--)
            {
                var j = UnityEngine.Random.Range(0, i + 1);
                (monte[i], monte[j]) = (monte[j], monte[i]);
            }
            Mostrar(Mathf.Min(L.regras.mao, monte.Count));
            // Mais que 8 cartas nao cabem na largura da tela.
            void Mostrar(int quantas) => MostrarMao(monte.GetRange(0, quantas), quantas < monte.Count && quantas < 8, TestarMao, () => Mostrar(quantas + 1));
        }
    }
}
