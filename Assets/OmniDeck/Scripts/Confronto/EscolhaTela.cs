using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using OmniDeck.Decks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OmniDeck.Confronto
{
    /// <summary>Um deck que o jogador tem.</summary>
    public sealed class DeckGuardado
    {
        public string Nome;
        public int Cartas;
        /// <summary>Por que nao pode duelar. Nulo quando pode.</summary>
        public string Motivo;
    }

    public sealed class RegrasDoDuelo
    {
        public const int Vida = 8000;
        public int Mao = 5, Compra = 1;
        public bool Embaralhar = true;
        [JsonIgnore] public bool Padrao => Mao == 5 && Compra == 1 && Embaralhar;
    }

    /// <summary>O que a tela precisa do jogo.</summary>
    public interface IContextoEscolha
    {
        ListaDeOponentes Oponentes { get; }
        ICollection<string> Favoritos { get; }
        void AlternarFavorito(string id);
        /// <summary>Duelos gravados contra o oponente.</summary>
        (int vitorias, int derrotas) Historico(string id);
        IReadOnlyList<DeckGuardado> Decks { get; }
        /// <summary>O deck com que o jogador vai duelar. Nulo se ele nao tem nenhum.</summary>
        DeckGuardado MeuDeck { get; }
        void UsarDeck(string nome);
        /// <summary>Abre o editor e volta para esta tela ao sair dele. Sem nome, comeca um deck novo.</summary>
        /// <param name="pelaJanela">Na volta, abre de novo a janela de trocar o deck.</param>
        void EditarDeck(string nome, bool pelaJanela);
        /// <summary>Poe a caixa escolhida para o deck e as 3 cartas da previa, na hora ou quando terminarem de carregar.</summary>
        void Previa(DeckGuardado deck, Image caixa, RawImage[] cartas);
        /// <summary>O prefab de um deck na lista de decks, de onde sai a peca com a caixa e as 3 cartas.</summary>
        GameObject ItemDaListaDeDecks { get; }
        /// <summary>As regras do ultimo duelo. Quem muda chama GuardarRegras.</summary>
        RegrasDoDuelo Regras { get; set; }
        void GuardarRegras();
        /// <summary>As listas de limites que o jogador pode seguir, como OCG e TCG.</summary>
        IReadOnlyList<string> Listas { get; }
        /// <summary>A lista em uso. Mudar confere os decks de novo.</summary>
        string Lista { get; set; }
        /// <summary>Data da lista em uso, como 2026.10.</summary>
        string DataDaLista { get; }
        /// <summary>Poe o retrato grande, na hora ou quando terminar de carregar.</summary>
        void Retrato(RawImage destino, string arquivo);
        string Traduzir(string frase, params string[] valores);
    }

    /// <summary>Tela "Contra a IA": grade de oponentes, filtros e painel do escolhido.</summary>
    public sealed partial class EscolhaTela : MonoBehaviour
    {
        public const string Surpresa = "?";
        /// <summary>Nome do prefab em Resources.</summary>
        public const string Recurso = "EscolhaIA";
        const int Colunas = 7;
        const float Passo = 222f, TopoDaGrade = 156f, AlturaDaGrade = 924f;

        public PecasEditor pecas;
        /// <summary>Fonte do botao Duelar.</summary>
        public TMP_FontAsset titulo;
        [Tooltip("oponentes.json")] public TextAsset oponentes;
        [Tooltip("confronto.json")] public TextAsset confronto;
        [Tooltip("Tira a cor do retrato de quem perdeu.")] public Material cinza;
        public RectTransform fundo, barra, palco;

        Pincel p;
        IContextoEscolha contexto;
        RectTransform areaBarra, areaFiltros, areaGrade, areaPainel, areaJanela;
        TMP_InputField busca;
        RolagemEditor grade;
        TextMeshProUGUI quantos, vazio;
        readonly List<CartaoOponente> cartoes = new List<CartaoOponente>();
        List<Oponente> achados = new List<Oponente>();
        NavegacaoFoco foco;
        string categoria = string.Empty;

        /// <summary>Id do oponente marcado, ou Surpresa.</summary>
        public string Escolhido { get; private set; } = Surpresa;
        public RegrasDoDuelo Regras => contexto.Regras;
        /// <summary>Ha um deck escolhido e ele pode duelar.</summary>
        public bool Pode => contexto.MeuDeck != null && contexto.MeuDeck.Motivo == null;
        public IReadOnlyList<Oponente> Achados => achados;
        public bool JanelaAberta => areaJanela != null && areaJanela.childCount > 0;
        /// <summary>O retrato do painel: no confronto ele sai daqui.</summary>
        public RawImage RetratoDoPainel { get; private set; }

        public event Action Voltar, Duelar;

        bool ComSurpresa => achados.Count > 1;
        int Itens => achados.Count + (ComSurpresa ? 1 : 0);

        string T(string frase, params object[] valores) => contexto.Traduzir(frase, valores.Select(v => v.ToString()).ToArray());
        static Color Cor(string hex) => Pincel.Cor(hex);

        /// <summary>Monta a tela. Filtro, busca, posicao e escolhido ficam como estavam.</summary>
        public void Abrir(IContextoEscolha novo)
        {
            contexto = novo;
            var posicao = grade != null ? grade.Valor : 0f;
            var procura = busca != null ? busca.text : string.Empty;
            p ??= new Pincel(pecas);
            cartoes.Clear();
            foreach (var area in new[] { barra, palco })
                p.Limpar(area);
            areaBarra = p.Caixa(barra, "conteudo", 0f, 0f, 1920f, 96f);
            areaGrade = Camada("grade");
            areaFiltros = Camada("filtros");
            areaPainel = Camada("painel");
            areaJanela = Camada("janelas");
            foco = new NavegacaoFoco(p, palco, () => JanelaAberta ? new Transform[] { areaJanela } : new Transform[] { areaBarra, areaFiltros, areaGrade, areaPainel });

            p.Botao(areaBarra, "voltar", "botao", 24f, 22f, 46f, "voltar", null, () => Voltar?.Invoke(), 46f);
            p.Texto(areaBarra, "titulo", 92f, 20f, 180f, 48f, T("Contra a IA"), 30f, p.Do("texto"), true);
            quantos = p.Texto(areaBarra, "quantos", 290f, 22f, 300f, 48f, string.Empty, 18f, Cor("#a3b8d6"));

            busca = CampoEditor.Criar(p, areaFiltros, "busca", 24f, 104f, 310f, 46f, 50f, 14f, 0f, procura, T("Buscar personagem"), 19f);
            p.Imagem(areaFiltros, "icones/buscar", 38f, 115f, 24f, 24f);
            busca.onValueChanged.AddListener(_ => Filtrar());

            grade = RolagemEditor.Criar(p, areaGrade, "grade", 14f, TopoDaGrade, 1330f, AlturaDaGrade, 1320f);
            grade.Passo = Passo;
            grade.Mudou += Reciclar;
            vazio = p.Texto(grade.Conteudo, "vazio", 10f, 128f, 1306f, 40f, T("Nenhum oponente encontrado. Limpe a busca ou escolha outra dificuldade."), 21f, Cor("#a9bddb"), false, HorizontalAlignmentOptions.Center);
            for (var i = 0; i < Colunas * (Mathf.CeilToInt(AlturaDaGrade / Passo) + 1); i++)
                cartoes.Add(new CartaoOponente(this, grade.Conteudo));

            if (Escolhido != Surpresa && contexto.Oponentes.De(Escolhido) == null)
                Escolhido = Surpresa;
            PintarFiltros();
            Filtrar(posicao);
            PintarPainel();
        }

        RectTransform Camada(string nome)
        {
            var rect = p.Caixa(palco, nome, 0f, 0f, 1920f, 1080f);
            rect.gameObject.AddComponent<Canvas>().additionalShaderChannels = GetComponent<Canvas>().additionalShaderChannels;
            rect.gameObject.AddComponent<GraphicRaycaster>();
            return rect;
        }

        // ---------------------------------------------------------------- filtros

        void PintarFiltros()
        {
            foreach (var antigo in areaFiltros.GetComponentsInChildren<BotaoEditor>())
                p.Tirar(antigo.transform);
            var x = 348f;
            foreach (var (id, nome) in new[] { (string.Empty, T("Todos")) }.Concat(contexto.Oponentes.Categorias.Select(c => (c.id, T(c.nome)))).Append((ListaDeOponentes.Favoritos, T("Favoritos"))))
            {
                var chip = p.Botao(areaFiltros, "filtro_" + id, "chip", x, 110f, 36f, null, nome, () => Categoria(id), 0f, 17f, 12f, ligado: categoria == id);
                x += ((RectTransform)chip.transform).sizeDelta.x + 7f;
            }
        }

        public void Categoria(string id)
        {
            categoria = id;
            PintarFiltros();
            Filtrar();
            PintarPainel(); // o texto da surpresa conta os oponentes da lista
        }

        void Filtrar() => Filtrar(0f);

        void Filtrar(float posicao)
        {
            achados = contexto.Oponentes.Filtrar(categoria, busca.text, contexto.Favoritos);
            quantos.text = T(achados.Count == 1 ? "[?] oponente" : "[?] oponentes", achados.Count);
            vazio.gameObject.SetActive(Itens == 0);
            grade.Medir(AlturaDaGrade, (Itens + Colunas - 1) / Colunas * Passo + 22f);
            grade.Ir(posicao, true);
            Reciclar();
            if (Escolhido == Surpresa)
                PintarPainel();
        }

        // ---------------------------------------------------------------- grade

        /// <summary>So existem os cartoes que cabem na janela; ao rolar, os que saem por um lado entram pelo outro.</summary>
        void Reciclar()
        {
            var primeira = Mathf.Max(0, Mathf.FloorToInt((grade.Valor - 8f) / Passo)) * Colunas;
            for (var i = 0; i < cartoes.Count; i++)
            {
                // Cada lugar da lista cai sempre no mesmo cartao: rolar uma linha so troca uma linha.
                var lugar = primeira + ((i - primeira) % cartoes.Count + cartoes.Count) % cartoes.Count;
                cartoes[i].Mostrar(lugar, lugar >= Itens ? null : ComSurpresa ? lugar == 0 ? Surpresa : achados[lugar - 1].id : achados[lugar].id);
            }
        }

        public void Marcar(string id)
        {
            Escolhido = id;
            foreach (var cartao in cartoes)
                cartao.Pintar();
            PintarPainel();
        }

        /// <summary>Marca o oponente e rola ate ele. Falso se ele nao esta na lista filtrada.</summary>
        public bool Mostrar(string id)
        {
            var lugar = id == Surpresa ? ComSurpresa ? 0 : -1 : achados.FindIndex(o => o.id == id);
            if (lugar < 0)
                return false;
            if (id != Surpresa && ComSurpresa)
                lugar++;
            var topo = 8f + lugar / Colunas * Passo;
            grade.Mostrar(topo - 8f, topo + Passo);
            Marcar(id);
            foco.Ir(cartoes.FirstOrDefault(c => c.Id == id)?.Botao);
            return true;
        }

        void Andar(Vector2 direcao)
        {
            var atual = foco.PorTeclado && !JanelaAberta ? cartoes.FirstOrDefault(c => c.Botao == foco.Atual && c.Id != null) : null;
            if (atual != null)
            {
                var novo = atual.Lugar + (int)direcao.x - (int)direcao.y * Colunas;
                var mesmaLinha = direcao.x == 0f || novo / Colunas == atual.Lugar / Colunas;
                if (novo >= 0 && novo < Itens && mesmaLinha)
                {
                    Mostrar(ComSurpresa ? novo == 0 ? Surpresa : achados[novo - 1].id : achados[novo].id);
                    return;
                }
                if (direcao.y < 0f)
                    return;
            }
            else if (!foco.PorTeclado && foco.Atual == null && !JanelaAberta)
                foco.Ir(cartoes.FirstOrDefault(c => c.Id == Escolhido)?.Botao);
            foco.Andar(direcao);
        }

        /// <summary>Um quadro de teclado e controle.</summary>
        /// <param name="livre">Falso quando outra janela do jogo esta na frente.</param>
        public void Controles(bool livre)
        {
            if (!livre || busca == null)
                return;
            var digitando = busca.isFocused;
            if (MDPro3.UserInput.WasCancelPressed)
            {
                if (JanelaAberta)
                    Fechar();
                else if (digitando || digitava)
                    UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
                else
                    Voltar?.Invoke();
                digitava = false;
                return;
            }
            // Enter no campo so fecha o campo.
            var noCampo = digitando || digitava;
            digitava = digitando;
            var direcao = foco.Direcao();
            if (noCampo)
                return;
            if (direcao != Vector2.zero)
                Andar(direcao);
            else if (NavegacaoFoco.Confirmou && foco.PorTeclado && foco.Atual != null)
            {
                var cartao = cartoes.FirstOrDefault(c => c.Botao == foco.Atual);
                if (cartao != null)
                    Pedir(cartao.Id);
                else
                    foco.Atual.Acionar();
            }
        }

        bool digitava;

        void LateUpdate() => foco?.Pintar();

        void Pedir(string id)
        {
            if (Escolhido != id)
                Marcar(id);
            if (Pode)
                Duelar?.Invoke();
        }

        /// <summary>Dificuldade em 5 versos de carta: normais ate o nivel, apagados no resto.</summary>
        internal void Nivel(Transform pai, int dificuldade, float x, float y, float h, float passo)
        {
            for (var i = 0; i < 5; i++)
                Pincel.SemTema(p.Imagem(pai, "confronto/nivel_" + (i < dificuldade ? "ligado" : "desligado"), x + i * passo, y, h * VersoLargura, h));
        }

        const float VersoLargura = 480f / 700f, NivelAltura = 23f;

        /// <summary>Um lugar da grade. O objeto fica; o oponente muda.</summary>
        sealed class CartaoOponente
        {
            const float W = 178f, H = 212f;
            readonly EscolhaTela tela;
            readonly RectTransform rect;
            readonly Image cor, normal, hover, marcado, trofeu, sombra;
            readonly Image retrato;
            readonly Image[] niveis = new Image[5];
            readonly TextMeshProUGUI nome;
            bool dentro;
            float ultimoClique = -1f;

            public BotaoEditor Botao { get; }
            public int Lugar { get; private set; }
            public string Id { get; private set; }

            public CartaoOponente(EscolhaTela tela, Transform pai)
            {
                this.tela = tela;
                var p = tela.p;
                Botao = p.Vazio(pai, "oponente", null, 0f, 0f, W, H, Clicar);
                Botao.Passou = sim => { dentro = sim; Pintar(); };
                rect = (RectTransform)Botao.transform;
                Pincel.SemTema(p.Imagem(rect, "confronto/cartao_fundo", 0f, 0f, W, H)).color = Cor("#0a1226");
                cor = Pincel.SemTema(p.Imagem(rect, "confronto/cartao_fundo", 0f, 0f, W, H));
                var janela = p.Caixa(rect, "retrato", 4f, 4f, 170f, 204f);
                janela.gameObject.AddComponent<RectMask2D>();
                retrato = Pincel.SemTema(p.Imagem(janela, "mini/surpresa", 0f, 0f, 170f, 204f));
                retrato.rectTransform.pivot = new Vector2(0.5f, 0.7f);
                retrato.rectTransform.anchoredPosition = new Vector2(85f, -61.2f);
                sombra = Pincel.SemTema(p.Forma(rect, "sombra", 2f, 0f, W - 4f, 10f, Color.white, 0f));
                var degrade = sombra.gameObject.AddComponent<DegradeVertical>();
                (degrade.cima, degrade.baixo) = (new Color32(5, 11, 26, 0), new Color32(5, 11, 26, 240));
                for (var i = 0; i < 5; i++)
                    niveis[i] = Pincel.SemTema(p.Imagem(rect, "confronto/nivel_ligado", 0f, 0f, NivelAltura * VersoLargura, NivelAltura));
                trofeu = p.Imagem(rect, "confronto/icones/trofeu", W - 31f, 0f, 22f, 22f);
                nome = p.Paragrafo(rect, "nome", 11f, 0f, W - 21f, 50f, string.Empty, 17f, 20f, p.Do("texto"), true);
                nome.maxVisibleLines = 2;
                normal = Moldura("cartao_normal");
                hover = Moldura("cartao_hover");
                marcado = Moldura("cartao_selecionado");
                foreach (var g in rect.GetComponentsInChildren<Graphic>())
                    g.raycastTarget = g.gameObject == rect.gameObject;
            }

            Image Moldura(string peca)
            {
                var imagem = tela.p.Imagem(rect, "confronto/" + peca, -8f, -8f, W + 16f, H + 16f);
                imagem.type = Image.Type.Sliced;
                return Pincel.SemTema(imagem);
            }

            public void Mostrar(int lugar, string id)
            {
                rect.anchoredPosition = new Vector2(10f + lugar % Colunas * 188f, -(8f + lugar / Colunas * Passo));
                Lugar = lugar;
                if (Id == id && id != null)
                {
                    Pintar();
                    return;
                }
                Id = id;
                rect.gameObject.SetActive(id != null);
                if (id == null)
                    return;
                var o = tela.contexto.Oponentes.De(id);
                cor.color = Cor(o?.cor ?? "#2f6fc0") * new Color(1f, 1f, 1f, 0.42f);
                var mini = "mini/" + System.IO.Path.GetFileNameWithoutExtension(o?.retrato ?? "surpresa.png");
                if (!tela.pecas.Tem(mini))
                {
                    Debug.LogError("[Contra a IA] miniatura ausente: " + mini);
                    mini = "mini/reserva";
                }
                retrato.sprite = tela.pecas[mini];
                nome.text = o?.nome ?? tela.T("Surpresa");
                var linhas = nome.GetPreferredValues(nome.text, W - 21f, float.PositiveInfinity).y > 30f ? 2 : 1;
                var topoDoNome = H - 9f - linhas * 20f;
                nome.rectTransform.anchoredPosition = new Vector2(11f, -topoDoNome + (17f * 1.362f - 20f) / 2f);
                var topo = topoDoNome - (o == null ? 0f : NivelAltura + 3f) - 34f;
                sombra.rectTransform.anchoredPosition = new Vector2(2f, -topo);
                sombra.rectTransform.sizeDelta = new Vector2(W - 4f, H - topo - 2f);
                for (var i = 0; i < 5; i++)
                {
                    niveis[i].gameObject.SetActive(o != null);
                    if (o == null)
                        continue;
                    niveis[i].sprite = tela.pecas["confronto/nivel_" + (i < o.dificuldade ? "ligado" : "desligado")];
                    niveis[i].rectTransform.anchoredPosition = new Vector2(11f + i * 18f, -(topoDoNome - NivelAltura - 2f));
                }
                trofeu.gameObject.SetActive(o != null && tela.contexto.Historico(id).vitorias > 0);
                trofeu.rectTransform.anchoredPosition = new Vector2(W - 31f, -(topo + 30f));
                Pintar();
            }

            public void Pintar()
            {
                if (Id == null)
                    return;
                var escolhido = Id == tela.Escolhido;
                marcado.enabled = escolhido;
                hover.enabled = dentro && !escolhido;
                normal.enabled = !dentro && !escolhido && tela.contexto.Oponentes.De(Id)?.serie == null && Id != Surpresa; // personagem fica sem moldura; so o destaque o envolve
                retrato.rectTransform.localScale = Vector3.one * (dentro || escolhido ? 1.07f : 1f);
            }

            void Clicar()
            {
                var duplo = Id == tela.Escolhido && Time.unscaledTime - ultimoClique < 0.35f;
                ultimoClique = Time.unscaledTime;
                if (duplo)
                    tela.Pedir(Id);
                else
                    tela.Marcar(Id);
                tela.foco.Ir(Botao);
            }
        }
    }
}
