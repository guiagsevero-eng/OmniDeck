using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OmniDeck.Decks
{
    /// <summary>O que o editor mostra e nao faz parte do deck: colecao, essencias, favoritas e imagens.</summary>
    public interface IContextoEditor : IColecao
    {
        /// <summary>Copias que o jogador tem desta arte, nesta raridade.</summary>
        int Copias(int id, string raridadeId);
        /// <summary>Copias que o jogador tem desta arte, em qualquer raridade.</summary>
        int Artes(int id);
        /// <summary>Booster em que esta arte mais sai. Nulo quando nao sai em nenhum.</summary>
        string OndeSai(int id);
        int Essencias(string raridadeId);
        bool Favorita(int raiz);
        void AlternarFavorita(int raiz);
        DadosConsulta Dados { get; }
        /// <summary>Poe a imagem da carta, na hora ou quando terminar de carregar.</summary>
        void Arte(RawImage destino, int cartaId);
        string Traduzir(string frase, params string[] valores);
        /// <summary>O jogador abriu esta carta: entra em "Recentes".</summary>
        void Vista(int id);
        /// <summary>Saiu de um booster e o jogador ainda nao abriu: ganha o balao "New".</summary>
        bool Nova(int id);
        /// <summary>Duelos ja jogados com o deck, do mais antigo ao mais novo.</summary>
        IReadOnlyList<DueloJogado> Duelos(string deck);
        /// <summary>Por raiz, quantas copias pede o deck salvo que mais usa a carta.</summary>
        IReadOnlyDictionary<int, int> NosDecks { get; }
    }

    /// <summary>Editor de deck. So desenha o estado e envia comandos; as regras ficam em EditorDeck e ColecaoConsulta.</summary>
    public sealed partial class EditorTela : MonoBehaviour
    {
        public PecasEditor pecas;
        public RectTransform fundo, barra, palco;

        Pincel p;
        LayoutEditor L;
        IContextoEditor contexto;
        ColecaoConsulta consulta;
        IBancoCartas banco;
        IReadOnlyList<ListaLimites> listas;
        RectTransform areaBarra, areaCarta, areaDeck, areaColecao, areaJanela;
        BotaoEditor botaoSituacao, botaoFiltros;
        (Zona zona, string chave)? destaque;
        public EditorDeck Editor { get; private set; }
        public FiltroColecao Filtro { get; } = new FiltroColecao();
        public int Selecionada { get; private set; }
        /// <summary>Nulo quando a selecao esta na colecao.</summary>
        public Zona? ZonaSelecionada { get; private set; }
        int lugarClicado;
        /// <summary>Qual das copias iguais esta marcada: a que foi clicada ou, se ela saiu do lugar, a primeira.</summary>
        internal int LugarSelecionado
        {
            get
            {
                if (!ZonaSelecionada.HasValue)
                    return -1;
                var ids = Editor.Deck.Da(ZonaSelecionada.Value);
                return lugarClicado >= 0 && lugarClicado < ids.Count && ids[lugarClicado] == Selecionada ? lugarClicado : ids.IndexOf(Selecionada);
            }
        }
        public int Colunas { get; set; }
        /// <summary>O deck ainda nao tem arquivo: nao ha o que excluir.</summary>
        public bool Novo { get; set; }

        /// <summary>Pedidos que saem do editor: voltar, salvar, importar, exportar, copiar_lista, excedentes, ampliar, desmontar:raridade, fabricar:raridade, melhorar:raridade, fabricar_faltam, fabricar_tudo, aparencia, excluir, lista.</summary>
        public event Action<string, int> Pediu;

        public void Abrir(EditorDeck editor, ColecaoConsulta novaConsulta, IBancoCartas novoBanco, IReadOnlyList<ListaLimites> novasListas, IContextoEditor novoContexto, int selecionada)
        {
            p = new Pincel(pecas);
            L = pecas.Layout;
            Editor = editor;
            consulta = novaConsulta;
            banco = novoBanco;
            listas = novasListas;
            contexto = novoContexto;
            RaridadeVista = null;
            arteNoDeck = null;
            Selecionada = selecionada;
            ZonaSelecionada = editor.Contar(selecionada) > 0 ? banco.De(selecionada)?.ZonaPropria : null;
            Colunas = L.medidas.colunasColecaoPadrao;
            foreach (var area in new[] { barra, palco })
                p.Limpar(area);
            NoRelatorio = false;
            destaque = null;
            Filtro.Limpar();
            Filtro.Aba = AbaColecao.Colecao;
            areaBarra = p.Caixa(barra, "conteudo", 0f, 0f, 1920f, L.paineis["barra"].h);
            areaCarta = Painel("carta");
            areaDeck = Painel("deck");
            areaColecao = Painel("colecao");
            areaRelatorio = Painel("relatorio", new LayoutEditor.Painel { x = 20f, y = L.paineis["deck"].y, w = 1880f, h = L.paineis["deck"].h });
            areaRelatorio.parent.gameObject.SetActive(false);
            areaJanela = Camada("janelas");
            areaArraste = Camada("arraste");
            aro = null;
            foco = null;
            MontarDeck();
            MontarColecao();
            Editor.Mudou += AoMudar;
            Pintar();
        }

        /// <summary>Solta o deck aberto. A tela pode abrir outro depois.</summary>
        public void Encerrar()
        {
            if (Editor != null)
                Editor.Mudou -= AoMudar;
            PararBusca();
            CancelarArraste();
            Editor = null;
        }

        void OnDestroy() => Encerrar();

        RectTransform Camada(string nome)
        {
            var rect = p.Caixa(palco, nome, 0f, 0f, 1920f, 1080f);
            rect.gameObject.AddComponent<Canvas>().additionalShaderChannels = GetComponent<Canvas>().additionalShaderChannels;
            rect.gameObject.AddComponent<GraphicRaycaster>();
            return rect;
        }

        // Um Canvas por painel: mudar um nao refaz a malha dos outros.
        RectTransform Painel(string nome, LayoutEditor.Painel medida = null)
        {
            var m = medida ?? L.paineis[nome];
            var rect = p.Caixa(palco, nome, m.x, m.y, m.w, m.h);
            rect.gameObject.AddComponent<Canvas>().additionalShaderChannels = GetComponent<Canvas>().additionalShaderChannels;
            rect.gameObject.AddComponent<GraphicRaycaster>();
            p.Peca(rect, "painel", 0f, 0f, m.w, m.h);
            return p.Caixa(rect, "conteudo", L.medidas.respiroPainel, L.medidas.respiroPainel, m.w - 2f * L.medidas.respiroPainel, m.h - 2f * L.medidas.respiroPainel);
        }

        /// <summary>Redesenha tudo e refaz a busca.</summary>
        public void Pintar()
        {
            AoMudar();
            PintarControles();
            Buscar();
        }

        // Mudar o deck nao muda o resultado da busca: a colecao so atualiza os selos.
        void AoMudar()
        {
            if (ZonaSelecionada.HasValue && !Editor.Deck.Da(ZonaSelecionada.Value).Contains(Selecionada))
                ZonaSelecionada = null;
            PintarBarra();
            PintarCarta();
            PintarDeck();
            PintarGrade();
            PintarRelatorio();
        }

        /// <summary>Um codigo que o banco nao tem ainda aparece no deck, para poder ser tirado.</summary>
        Carta Ficha(int id)
        {
            var carta = banco.De(id);
            if (carta != null || desconhecidas.TryGetValue(id, out carta))
                return carta;
            return desconhecidas[id] = new Carta { Id = id, Raiz = id, Nome = id.ToString(), Raridade = pecas.Economia.raridades[0].id, Texto = T("A carta [?] não existe no banco do jogo.", id) };
        }

        readonly Dictionary<int, Carta> desconhecidas = new Dictionary<int, Carta>();

        string T(string frase, params object[] valores) => contexto.Traduzir(frase, valores.Select(v => v.ToString()).ToArray());
        string Copias(int n) => n == 1 ? T("1 cópia") : T("[?] cópias", n);
        void Pedir(string acao, int carta = 0) => Pediu?.Invoke(acao, carta);
        static Color Cor(string hex) => Pincel.Cor(hex);

        /// <summary>Raridade do quadro clicado na colecao. Nula mostra todas as da carta.</summary>
        internal string RaridadeVista { get; private set; }
        // A arte que esta no deck, enquanto o jogador olha outras que ainda nao tem.
        (int id, Zona? zona)? arteNoDeck;

        public void Ver(int cartaId, Zona? zona, string raridade = null)
        {
            RaridadeVista = zona.HasValue ? null : raridade;
            arteNoDeck = null;
            Selecionada = cartaId;
            ZonaSelecionada = zona;
            if (banco.De(cartaId) != null)
                contexto.Vista(cartaId);
            PintarCarta();
            Marcar();
        }

        void Marcar()
        {
            foreach (var carta in zonas.Values.SelectMany(z => z.Cartas).Concat(naGrade.Values))
                carta.Marcar();
            foreach (var z in zonas.Values)
                Empilhar(z);
        }

        // Com muitas cartas na linha elas se sobrepoem: a da direita fica por cima, e a escolhida acima de todas.
        void Empilhar(ZonaNaTela z)
        {
            foreach (var carta in z.Cartas)
                carta.Rect.SetAsLastSibling();
            foreach (var carta in z.Cartas)
                if (carta.Escolhida)
                    carta.Rect.SetAsLastSibling();
        }

        void Favoritar(int raiz)
        {
            contexto.AlternarFavorita(raiz);
            PintarCarta();
            if (Filtro.Aba == AbaColecao.Favoritas)
                Buscar();
        }

        // O par de cliques e reconhecido aqui: adicionar uma carta pode trocar o objeto que esta debaixo do mouse.
        const float DoisCliques = 0.35f;
        (int id, Zona? zona, float quando) ultimoClique;

        void Clicar(CartaNaTela carta)
        {
            var (id, zona) = (carta.Id, carta.Zona);
            lugarClicado = zona.HasValue ? carta.Lugar : -1;
            var teclado = UnityEngine.InputSystem.Keyboard.current;
            if (teclado != null && teclado.shiftKey.isPressed)
            {
                AoSide(id, zona);
                return;
            }
            var agora = Time.unscaledTime;
            var segundo = ultimoClique.id == id && ultimoClique.zona == zona && agora - ultimoClique.quando <= DoisCliques;
            ultimoClique = segundo ? default : (id, zona, agora);
            if (segundo)
                PorOuTirar(id, zona, carta.Lugar);
            else
                Ver(id, zona, carta.Raridade);
        }

        /// <summary>Dois cliques ou botao direito: na colecao, poe uma copia no deck; no deck, tira uma.</summary>
        public void PorOuTirar(int id, Zona? zona, int? lugar = null)
        {
            if (zona.HasValue)
                Editor.Remover(NoDeck(Ficha(id), zona.Value), zona.Value, lugar);
            else
                Mexer(Editor.MotivoRecusa(id, Ficha(id).ZonaPropria), () => Editor.Adicionar(id, Ficha(id).ZonaPropria));
        }

        /// <summary>Segurar uma carta: mais uma copia, na mesma parte do deck ou na parte propria dela. O limite da lista vale, e o aviso diz qual e.</summary>
        public void PorMaisUma(int id, Zona? zona)
        {
            var destino = zona ?? Ficha(id).ZonaPropria;
            Mexer(Editor.MotivoRecusa(id, destino), () => Editor.Adicionar(id, destino));
        }

        void Mexer(string recusa, Action fazer)
        {
            if (recusa == null)
                fazer();
            else
                Recado(recusa);
        }

        /// <summary>Aviso curto no pe da tela; some sozinho.</summary>
        public void Recado(string texto)
        {
            CancelInvoke(nameof(TirarRecado));
            TirarRecado();
            var largura = p.Largura(texto, 18f, true) + 48f;
            var caixa = p.Forma(palco, "recado", (1920f - largura) / 2f, 990f, largura, 48f, Cor("#0c1930"), 8f, p.Do("aviso"));
            p.Texto(caixa.transform, "texto", 0f, 0f, largura, 48f, texto, 18f, p.Do("texto"), true, HorizontalAlignmentOptions.Center);
            recado = caixa.gameObject;
            Invoke(nameof(TirarRecado), 3f);
        }

        GameObject recado;

        void TirarRecado()
        {
            if (recado != null)
                p.Tirar((RectTransform)recado.transform);
            recado = null;
        }

        // ---------------------------------------------------------------- barra do topo

        void PintarBarra()
        {
            p.Limpar(areaBarra);
            p.Botao(areaBarra, "voltar", "botao", 24f, 22f, 44f, "voltar", null, () => { if (NoRelatorio) MostrarRelatorio(false); else Pedir("voltar"); }, 46f);
            Essencias(p, areaBarra, pecas.Economia, contexto.Essencias, Filtro.Raridades.Contains, id =>
            {
                if (!Filtro.Raridades.Remove(id))
                    Filtro.Raridades.Add(id);
                Filtro.Aba = AbaColecao.Colecao;
                PintarBarra();
                Procurar();
            });
            var x = 1896f;
            BotaoEditor Direita(string nome, string estilo, string icone, string rotulo, Action acao, bool ativo = true, string final = null)
            {
                var b = p.Botao(areaBarra, nome, estilo, 0f, 18f, 44f, icone, rotulo, acao, rotulo == null ? 46f : 0f, ativo: ativo, final: final);
                var rect = (RectTransform)b.transform;
                x -= rect.sizeDelta.x + (final != null ? -2f : 0f);
                rect.anchoredPosition = new Vector2(x, -18f);
                x -= 12f;
                return b;
            }
            botaoMenu = Direita("menu", "botao", "menu", null, Menu);
            Direita("salvar", "primario", "salvar", T("Salvar"), () => Pedir("salvar"), Editor.TemAlteracoes);
            botaoLista = Direita("lista", "botao", "lista", Editor.Lista.Nome, EscolherLista, true, "seta_baixo");
            Direita("aparencia", "botao", "aparencia", T("Aparência"), () => Pedir("aparencia"));
            Direita("excluir", "botao", "limpar", T("Excluir"), () => Pedir("excluir"), !Novo);
        }

        /// <summary>Saldo das essencias, igual no editor e na tela de pacotes.</summary>
        internal static void Essencias(Pincel p, Transform pai, EconomiaCartas economia, Func<string, int> saldo, Func<string, bool> ligada, Action<string> clicar)
        {
            const float passo = 99f;
            var quantas = economia.raridades.Count;
            var caixa = p.Forma(pai, "essencias", 90f, 16f, quantas * passo + 12f, 52f, new Color32(6, 13, 26, 217), 8f, Cor("#2a4a78"));
            for (var i = 0; i < quantas; i++)
            {
                var r = economia.raridades[i];
                var item = p.Vazio(caixa.transform, r.id, null, 7f + i * passo, 1f, 97f, 50f, clicar == null ? null : () => clicar(r.id));
                if (ligada != null && ligada(r.id))
                    p.Forma(item.transform, "ligada", 0f, 0f, 97f, 50f, Cor("#1f5cb0"), 6f);
                p.Imagem(item.transform, "essencias/" + r.id, 6f, 5f, 40f, 40f);
                p.Texto(item.transform, "saldo", 51f, 12f, 46f, 26f, saldo(r.id).ToString(), 19f, p.Do("texto"), true);
                var x = 90f + 7f + i * passo - 70f;
                Image nome = null;
                item.Passou = dentro =>
                {
                    if (nome == null && dentro)
                    {
                        nome = p.Forma(pai, "nome_" + r.id, x, 74f, 237f, 34f, new Color32(6, 13, 26, 245), 6f, Cor("#2a4a78"));
                        nome.raycastTarget = false;
                        p.Texto(nome.transform, "texto", 0f, 0f, 237f, 34f, MDPro3.InterString.Get(r.nome), 18f, p.Do("texto"), true).alignment = TextAlignmentOptions.Center;
                    }
                    if (nome == null)
                        return;
                    nome.gameObject.SetActive(dentro);
                    nome.transform.SetAsLastSibling();
                };
            }
        }

        // ---------------------------------------------------------------- carta selecionada

        static string Desenho(Carta c)
        {
            if (c.Categoria != Categoria.Monstro)
                return c.Categoria == Categoria.Magia ? "magia" : "armadilha";
            foreach (var (tipo, nome) in new[] { (Subtipo.Fusao, "fusao"), (Subtipo.Sincro, "sincro"), (Subtipo.Xyz, "xyz"), (Subtipo.Link, "link"), (Subtipo.Ritual, "ritual") })
                if ((c.Subtipos & tipo) != 0)
                    return nome;
            return "monstro";
        }

        static readonly Dictionary<string, string> CorDoTipo = new Dictionary<string, string>
        {
            ["monstro"] = "#7a4322", ["magia"] = "#12594e", ["armadilha"] = "#6d2150", ["fusao"] = "#50297a",
            ["sincro"] = "#596274", ["xyz"] = "#262a38", ["link"] = "#1c447e", ["ritual"] = "#2c4a80"
        };

        void PintarCarta()
        {
            p.Limpar(areaCarta);
            if (Selecionada == 0)
                return;
            var c = Ficha(Selecionada);
            float w = areaCarta.sizeDelta.x, h = areaCarta.sizeDelta.y;
            Color texto = p.Do("texto"), apoio = p.Do("textoApoio");

            Titulo(areaCarta, c.Nome, w - 56f);
            // Botao direito copia. O clique comum nao faz nada aqui.
            p.Vazio(areaCarta, "copiar_nome", null, 0f, 0f, w - 56f, 62f, null).Direito = () => Copiar(c.Nome, T("Nome copiado."));
            if (c.Categoria != Categoria.Monstro || c.Atributo != Atributo.Nenhum)
                p.Imagem(areaCarta, "atributos/" + (c.Categoria == Categoria.Monstro ? c.Atributo.ToString().ToLowerInvariant() : Desenho(c)), w - 46f, 8f, 46f, 46f);

            var arte = p.Vazio(areaCarta, "imagem", null, 0f, 72f, 192f, 280f, () => Pedir("ampliar", c.Id));
            arte.Segurado = () => PorMaisUma(c.Id, ZonaSelecionada);
            contexto.Arte(Arte(arte.transform, 192f, 280f, pecas.carta), c.Id);
            var artes = banco.Todas.Where(x => x.Raiz == c.Raiz).OrderBy(x => x.Id).Select(x => x.Id).ToList();
            var qual = artes.IndexOf(c.Id);

            var y = 72f;
            void Dado(string icone, string valor, string rotulo, Color? cor = null)
            {
                p.Imagem(areaCarta, "icones/" + icone, 204f, y, 26f, 26f);
                if (rotulo == null)
                    p.Texto(areaCarta, icone, 236f, y, 108f, 26f, valor, 16f, cor ?? Cor("#d5e3f5"));
                else
                {
                    p.Texto(areaCarta, icone, 236f, y, 60f, 26f, valor, 22f, texto, true);
                    p.Texto(areaCarta, icone + "_rotulo", 242f + p.Largura(valor, 22f, true), y + 6f, 60f, 20f, rotulo, 15f, apoio);
                }
                y += 35f;
            }
            string Valor(int n) => n == Carta.SemValor ? "?" : n.ToString();
            if (c.Categoria == Categoria.Monstro)
            {
                var link = (c.Subtipos & Subtipo.Link) != 0;
                Dado((c.Subtipos & Subtipo.Xyz) != 0 ? "estrela_xyz" : "estrela", c.Nivel.ToString(), link ? "Link" : (c.Subtipos & Subtipo.Xyz) != 0 ? T("Classe") : T("Nível"));
                Dado("ataque", Valor(c.Atk), "ATK");
                if (!link)
                    Dado("defesa", Valor(c.Def), "DEF");
            }
            int limite = Editor.Limite(c.Id), tenho = contexto.Artes(c.Id);
            Dado("copiar", limite == 0 ? T("Proibida") : T("Até [?]", Copias(limite)), null, limite == 0 ? p.Do("erro") : (Color?)null);
            Dado("colecao", tenho > 0 ? T("Você tem [?]", tenho) : T("Você não tem"), null, tenho > 0 ? (Color?)null : p.Do("aviso"));
            if (!c.DoAdicional)
                p.Botao(areaCarta, "iniciadora", "chip", 204f, y, 36f, null, T("Iniciadora"), () => Editor.AlternarIniciadora(c.Id), tamanho: 17f, margem: 12f, ligado: Editor.Iniciadora(c.Id));
            if (Editor.Contar(c.Id) > 0)
                p.Botao(areaCarta, "previa", "chip", 204f, c.DoAdicional ? y : y + 40f, 36f, null, T("Prévia do deck"), () => NaPrevia(c.Id), tamanho: 16f, margem: 10f, ligado: Editor.NaCapa(c.Id));

            var desenho = Desenho(c);
            var faixa = Pincel.SemTema(p.Forma(areaCarta, "tipo", 0f, 362f, w, 36f, Cor(CorDoTipo[desenho]), 0f));
            p.Imagem(faixa.transform, "tipos/" + desenho, 12f, 4f, 20.36f, 28f);
            p.Texto(faixa.transform, "texto", 42.36f, 0f, w - 54f, 36f, c.Descricao, 17f, texto, true).overflowMode = TextOverflowModes.Ellipsis;

            // De baixo para cima; o texto da carta fica com o que sobrar.
            var rarY = h - 126f;
            var acoesY = rarY - 10f - 58f;
            var fim = acoesY - 50f;
            p.Botao(areaCarta, "boosters", "botao", 0f, fim, 40f, "pacote", T("Ver nos boosters"), () => Pedir("boosters", c.Id), w, tamanho: 17f, ladoIcone: 22f);
            var topo = 410f;
            if (c.Arquetipos.Length > 0)
            {
                Arquetipos(c, 404f, w);
                topo = 440f;
            }
            var rolavel = TextoRolavel(areaCarta, "texto", 4f, topo, w - 8f, fim - 10f - topo, c.Texto, 19f, 27f, texto);
            // Na janela que rola, o botao fica nela mesma: por cima, ele tomaria a roda do mouse.
            var descricao = rolavel != null ? rolavel.gameObject.AddComponent<BotaoEditor>() : p.Vazio(areaCarta, "copiar_texto", null, 0f, topo - 8f, w, fim + 6f - topo, null);
            descricao.Direito = () => Copiar(c.Texto, T("Descrição copiada."));

            var terco = (w - 24f) / 3f;
            var favorita = contexto.Favorita(c.Raiz);
            Acao(0, "favoritar", favorita ? "favorito_ligado" : "favorito", favorita ? T("Favorita") : T("Favoritar"), () => Favoritar(c.Raiz), favorita);
            Acao(1, "relacionadas", "relacionadas", T("Relacionadas"), () => Relacionadas(c));
            // Clicar na carta ja amplia: com outras artes, este lugar e da troca. O botao direito volta uma arte.
            if (artes.Count > 1)
                Acao(2, "trocar_arte", "embaralhar", T("Outra arte"), () => TrocarArte(c.Id, artes[(qual + 1) % artes.Count])).Direito = () => TrocarArte(c.Id, artes[(qual + artes.Count - 1) % artes.Count]);
            else
                Acao(2, "ampliar", "ampliar", T("Ampliar"), () => Pedir("ampliar", c.Id));
            BotaoEditor Acao(int i, string nome, string icone, string rotulo, Action acao, bool ligado = false)
            {
                var b = p.Vazio(areaCarta, nome, "botao", i * (terco + 12f), acoesY, terco, 58f, acao, true, ligado);
                p.Imagem(b.transform, "icones/" + icone, (terco - 24f) / 2f, 6.5f, 24f, 24f);
                p.Texto(b.transform, "texto", 0f, 32.5f, terco, 19f, rotulo, 14f, texto, false, HorizontalAlignmentOptions.Center);
                return b;
            }

            PintarRaridade(c, rarY, w);
        }

        // "Arquétipo: Anjoléquia". Cada nome mostra as cartas dele; os que nao cabem na linha ficam de fora.
        void Arquetipos(Carta c, float y, float w)
        {
            var titulo = T(c.Arquetipos.Length > 1 ? "Arquétipos:" : "Arquétipo:");
            p.Texto(areaCarta, "arquetipo_titulo", 4f, y, w, 28f, titulo, 17f, p.Do("textoApoio"));
            var x = 4f + p.Largura(titulo, 17f, false) + 7f;
            for (var i = 0; i < c.Arquetipos.Length; i++)
            {
                var nome = c.Arquetipos[i];
                var texto = i < c.Arquetipos.Length - 1 ? nome + "," : nome;
                var largura = p.Largura(texto, 17f, true) + 1f;
                if (i > 0 && x + largura > w)
                    return;
                largura = Mathf.Min(largura, w - x);
                var botao = p.Vazio(areaCarta, "arquetipo", null, x, y, largura, 28f, () => Filtrar(f => f.Arquetipos.Add(nome)));
                p.Texto(botao.transform, "texto", 0f, 0f, largura, 28f, texto, 17f, p.Do("destaque"), true).overflowMode = TextOverflowModes.Ellipsis;
                x += largura + 7f;
            }
        }

        // No deck, todas as copias com esta arte trocam juntas.
        void TrocarArte(int de, int para)
        {
            var (origem, zona) = arteNoDeck ?? (de, ZonaSelecionada);
            var c = Ficha(para);
            // Sem nenhuma copia da carta, a arte comum continua valendo para montar o deck.
            var livres = c.Id == c.Raiz && contexto.Copias(c.Raiz) == 0 ? int.MaxValue : contexto.Artes(para) - Exatas(para);
            if (origem == para || livres > 0)
            {
                Editor.TrocarArte(origem, para, livres);
                Ver(para, zona);
                return;
            }
            Ver(para, null);
            arteNoDeck = (origem, zona);
            Recado(MotivoDaArte(para));
        }

        int Exatas(int id) => Editor.Deck.Todas.Count(x => x == id);

        string MotivoDaArte(int id) => contexto.Artes(id) > 0 ? T("Todas as suas cópias desta arte já estão no deck.") : T("Você ainda não tem esta arte. Ela sai em um booster.");

        void NaPrevia(int id)
        {
            if (!Editor.AlternarCapa(id))
                Recado(T("A prévia já tem 3 cartas. Tire uma antes."));
            else
                Recado(Editor.Deck.Capa.Count == 0 ? T("Prévia automática.") : T("[?] de 3 escolhidas. As outras são automáticas.", Editor.Deck.Capa.Count));
        }

        void Copiar(string texto, string aviso)
        {
            GUIUtility.systemCopyBuffer = texto;
            Recado(aviso);
        }

        // Duas linhas, depois fonte menor, depois reticencias.
        void Titulo(Transform pai, string nome, float w)
        {
            var (tamanho, linha) = nome.Length > 30 ? (22f, 27f) : (25f, 30f);
            var titulo = p.Paragrafo(pai, "nome", 0f, -2f, w, 66f, nome, tamanho, linha, p.Do("texto"), true, aoMeio: true);
            while (tamanho > 17f && titulo.GetPreferredValues(nome, w, float.PositiveInfinity).y > linha * 2f + 6f)
            {
                titulo.fontSize = tamanho -= 1f;
                linha = tamanho * 1.2f;
            }
        }

        // A copia no deck pode ser uma arte alternativa da carta selecionada.
        int NoDeck(Carta c, Zona zona) => Editor.Deck.Da(zona).LastOrDefault(id => id == c.Id) is var igual && igual != 0 ? igual
            : Editor.Deck.Da(zona).LastOrDefault(id => banco.De(id)?.Raiz == c.Raiz);

        /// <summary>Raridades em que da para fabricar a carta. A comum vale para todas.</summary>
        List<EconomiaCartas.Raridade> Fabricaveis(Carta c) => pecas.Economia.raridades.Where(r => r.Ordem == 0 || c.Raridades.Contains(r.id)).ToList();
        List<EconomiaCartas.Raridade> NaColecao(Carta c) => pecas.Economia.raridades.Where(r => contexto.Copias(c.Id, r.id) > 0).ToList();

        // Mostra as copias do jogador; sem nenhuma, a comum, que e a que se fabrica direto.
        void PintarRaridade(Carta c, float y, float w)
        {
            var minhas = NaColecao(c);
            if (minhas.All(m => m.id != RaridadeVista))
                RaridadeVista = null;
            else
                minhas.RemoveAll(m => m.id != RaridadeVista);
            var alternativa = c.Id != c.Raiz;
            var fabricaveis = Fabricaveis(c);
            var comum = pecas.Economia.raridades[0];
            var r = minhas.LastOrDefault() ?? comum;
            var caixa = p.Forma(areaCarta, "raridade", 0f, y, w, 126f, Cor("#0c1930"), 6f, Cor("#2a4264")).transform;
            Pincel.SemTema(p.Forma(caixa, "cor", 0f, 0f, 4f, 126f, Cor(r.cor), new Vector4(4f, 0f, 0f, 4f)));
            p.Imagem(caixa, "essencias/" + r.id, 16f, 10f, 52f, 52f);
            var nome = minhas.Count < 2 ? r.nome : string.Join(" · ", minhas.AsEnumerable().Reverse().Select(m => contexto.Copias(c.Id, m.id) + " " + m.nome));
            p.Texto(caixa, "nome", 78f, 11.5f, w - 90f, 28f, nome, minhas.Count < 2 ? 19f : 16f, p.Do("texto"), true).overflowMode = TextOverflowModes.Ellipsis;
            var saldo = contexto.Essencias(comum.id);
            p.Texto(caixa, "saldo", 78f, 34.5f, w - 90f, 26f, alternativa ? (contexto.OndeSai(c.Id) is string onde ? T("Sai em: [?]", onde) : T("Esta carta não sai em nenhum booster.")) : fabricaveis.Count > 1 ? T("Existe em [?] raridades", fabricaveis.Count) : saldo == 1 ? T("1 essência") : T("[?] essências", saldo), 15f, p.Do("textoApoio")).overflowMode = TextOverflowModes.Ellipsis;
            // Metade para cada um; quem nao cabe na metade toma espaco do outro.
            // Mais de uma raridade: o preco e o saldo de cada uma aparecem na janela da escolha.
            var escolhe = fabricaveis.Count > 1;
            string preco = escolhe || alternativa ? string.Empty : "−" + comum.fabricar, ganho = "+" + r.desmontar, desmontar = T("Desmontar"), qual = null;
            float total = w - 41f, b = Conteudo(preco, T(alternativa ? "Ver no booster" : "Fabricar")) + 8f;
            if (minhas.Count == 1)
            {
                // "Desmontar Comum" em uma linha; nome comprido vai para a linha de baixo.
                if (Conteudo(ganho, T("Desmontar [?]", r.nome)) + 8f + b <= total)
                    desmontar = T("Desmontar [?]", r.nome);
                else
                    qual = r.nome;
            }
            var a = Mathf.Max(Conteudo(ganho, desmontar), qual == null ? 0f : Conteudo(ganho, string.Empty) + p.Largura(qual, 12f, false)) + 8f;
            a = Mathf.Max(Mathf.Min(total / 2f, total - b), a);
            Troca("desmontar", "botao", 16f, a, ganho, desmontar, minhas.Count > 0, minhas.Count > 1 ? () => EscolherRaridade(c, true) : (Action)(() => Pedir("desmontar:" + r.id, c.Id)), qual);
            // A arte alternativa nao se fabrica: ela sai no booster dela.
            if (alternativa)
                Troca("pacote", "primario", 28f + a, total - a, preco, T("Ver no booster"), true, () => Pedir("boosters", c.Id));
            else
                Troca("fabricar", "primario", 28f + a, total - a, preco, T("Fabricar"), escolhe || saldo >= comum.fabricar, escolhe ? () => EscolherRaridade(c, false) : (Action)(() => Pedir("fabricar:" + comum.id, c.Id)));
            float Conteudo(string valor, string rotulo) => 22f + 6f + (valor.Length == 0 ? 0f : p.Largura(valor, 19f, true) + 6f) + p.Largura(rotulo, 15f, false);
            void Troca(string acao, string estilo, float x, float largura, string valor, string rotulo, bool ativo, Action aoClicar, string embaixo = null)
            {
                var botao = p.Vazio(caixa, acao, estilo, x, 70f, largura, 46f, aoClicar, ativo, apagado: acao == "fabricar" ? aoClicar : null); // sem essencia, o clique mostra onde conseguir
                var cor = ativo ? p.Do("texto") : Cor("#5f7396");
                var cx = (largura - Mathf.Max(Conteudo(valor, rotulo), embaixo == null ? 0f : Conteudo(valor, string.Empty) + p.Largura(embaixo, 12f, false))) / 2f;
                p.Imagem(botao.transform, "icones/" + acao, cx, 12f, 22f, 22f, ativo ? 1f : 0.35f);
                if (valor.Length > 0)
                    p.Texto(botao.transform, "valor", cx + 28f, 0f, 40f, 46f, valor, 19f, cor, true);
                var depois = cx + 28f + (valor.Length == 0 ? 0f : p.Largura(valor, 19f, true) + 6f);
                p.Texto(botao.transform, "rotulo", depois, embaixo == null ? 0f : -7f, largura, 46f, rotulo, 15f, cor);
                if (embaixo != null)
                    p.Texto(botao.transform, "qual", depois, 9f, largura, 46f, embaixo, 12f, cor);
            }
        }

        void Relacionadas(Carta c) => Filtrar(f =>
        {
            f.Limpar();
            if (c.Arquetipos.Length > 0)
                f.Arquetipos.Add(c.Arquetipos[0]);
            else
                f.ParecidasCom = c.Raiz;
        });

        void Filtrar(Action<FiltroColecao> mudar)
        {
            mudar(Filtro);
            Filtro.Aba = AbaColecao.Colecao;
            PintarBarra();
            Procurar();
        }

        // ---------------------------------------------------------------- deck

        sealed class ZonaNaTela
        {
            public RectTransform Area, Vazia;
            /// <summary>Distancia de uma carta para a seguinte e de uma linha para a outra.</summary>
            public Vector2 Passo;
            public int Colunas = 1;
            public readonly List<CartaNaTela> Cartas = new List<CartaNaTela>();
        }

        readonly Dictionary<Zona, ZonaNaTela> zonas = new Dictionary<Zona, ZonaNaTela>();
        RectTransform areaCabecalho;

        void MontarDeck()
        {
            areaCabecalho = p.Caixa(areaDeck, "cabecalho", 0f, 0f, areaDeck.sizeDelta.x, areaDeck.sizeDelta.y);
            zonas.Clear();
            foreach (var zona in new[] { Zona.Principal, Zona.Adicional, Zona.Side })
                zonas[zona] = new ZonaNaTela { Area = p.Caixa(areaDeck, "zona_" + zona, 0f, 0f, 10f, 10f) };
        }

        void PintarDeck()
        {
            p.Limpar(areaCabecalho);
            var M = L.medidas;
            float w = areaDeck.sizeDelta.x, h = areaDeck.sizeDelta.y;
            const float vao = 6f;
            var problemas = Editor.Validar(Editor.Lista, contexto);
            var erros = problemas.Count(x => x.Erro);
            if (destaque is (Zona, string) ligado && !Editor.Deck.Da(ligado.zona).Any(id => DoTipo(banco.De(id), ligado.chave)))
                destaque = null;

            // Cabecalho
            botaoNome = p.Vazio(areaCabecalho, "trocar_nome", null, 0f, 2f, 272f, 44f, () => PedirNome());
            var nome = p.Texto(areaCabecalho, "nome", 2f, 5f, 240f, 40f, Editor.Deck.Nome.Length > 0 ? Editor.Deck.Nome : T("Nome"), 25f, Editor.Deck.Nome.Length > 0 ? p.Do("texto") : Cor("#7f95b8"), true);
            nome.overflowMode = TextOverflowModes.Ellipsis;
            p.Forma(areaCabecalho, "linha", 0f, 45f, 272f, 2f, Cor("#2a4a78"), 0f);
            p.Imagem(areaCabecalho, "icones/editar", 248f, 15f, 22f, 22f, 0.6f);
            p.Texto(areaCabecalho, "salvo", 284f, 16f, 74f, 20f, Editor.TemAlteracoes ? T("Não salvo") : T("Salvo"), 15f, Editor.TemAlteracoes ? p.Do("aviso") : Cor("#8fb4dd"));
            var situacao = erros > 0 ? T("Deck inválido") : problemas.Count == 0 ? T("Deck válido") : problemas.Count == 1 ? T("Válido, 1 aviso") : T("Válido, [?] avisos", problemas.Count);
            var corSituacao = erros > 0 ? p.Do("erro") : problemas.Count > 0 ? p.Do("aviso") : p.Do("ok");
            botaoSituacao = p.Botao(areaCabecalho, "situacao", "chip", 370f, 8f, 36f, problemas.Count > 0 ? "alerta" : "certo", situacao, () => Avisos(), tamanho: 17f, margem: 15f, ladoIcone: 20f);
            botaoSituacao.GetComponentInChildren<TextMeshProUGUI>().color = corSituacao;
            var testar = p.Botao(areaCabecalho, "testar", "botao", 0f, 4f, 44f, "mao", T("Testar mão"), TestarMao);
            var x = w - ((RectTransform)testar.transform).sizeDelta.x;
            ((RectTransform)testar.transform).anchoredPosition = new Vector2(x, -4f);
            p.Botao(areaCabecalho, "refazer", "botao", x - 58f, 4f, 44f, "refazer", null, Editor.Refazer, 46f, ativo: Editor.PodeRefazer);
            p.Botao(areaCabecalho, "desfazer", "botao", x - 116f, 4f, 44f, "desfazer", null, Editor.Desfazer, 46f, ativo: Editor.PodeDesfazer);

            // Partes do deck
            var y = M.alturaCabecalhoDeck + vao;
            // Um tamanho so para as tres partes, que nao depende de quantas cartas ha no deck.
            float sobra = M.deslocamentoPilha * 2f, entre = M.espacoEntreCartas;
            var linha = (h - y - 3f * M.alturaFaixa - 5f * vao - (M.linhasPrincipal - 1) * entre) / (M.linhasPrincipal + 2);
            var largura = Mathf.Min((linha - sobra) * M.proporcaoCarta, (w - 4f - (M.cartasPorLinha - 1) * entre) / M.cartasPorLinha - sobra);
            var principal = M.linhasPrincipal * linha + (M.linhasPrincipal - 1) * entre;
            // As primeiras copias sao as que o jogador tem; as que passarem disso ficam apagadas.
            var usadas = new Dictionary<int, int>();
            foreach (var (zona, altura) in new[] { (Zona.Principal, principal), (Zona.Adicional, linha), (Zona.Side, linha) })
            {
                Faixa(zona, y, w);
                y += M.alturaFaixa + vao;
                PintarZona(zona, y, w, altura, largura, usadas);
                y += altura + vao;
            }
        }

        void Faixa(Zona zona, float y, float w)
        {
            var faixa = p.Peca(areaCabecalho, "faixa_secao", 0f, y, w, L.medidas.alturaFaixa).transform;
            var regra = L.regras.Da(zona);
            var n = Editor.Deck.Da(zona).Count;
            p.Imagem(faixa, "icones/" + zona.ToString().ToLowerInvariant(), 14f, 8f, 24f, 24f);
            var x = 48f;
            float Escrever(string texto, float tamanho, bool forte, Color cor, float dy = 0f)
            {
                var largura = p.Largura(texto, tamanho, forte);
                p.Texto(faixa, "texto", x, dy, largura, 40f, texto, tamanho, cor, forte);
                return largura;
            }
            x += Escrever(Editor.NomeDa(zona), 20f, true, p.Do("texto")) + 10f;
            x += Escrever(n.ToString(), 20f, true, n < regra.min || n > regra.max ? p.Do("erro") : Color.white) + 20f * 0.26f;
            x += Escrever(regra.min > 0 ? T("de [?] a [?]", regra.min, regra.max) : T("até [?]", regra.max), 15f, false, Cor("#8fa8cc"), 1.5f) + 10f;

            foreach (var tipo in TiposDaFaixa)
            {
                var total = Editor.Deck.Da(zona).Count(id => DoTipo(banco.De(id), tipo));
                if (total == 0)
                    continue;
                var quantas = total.ToString();
                var largura = 9f + 18.91f + 6f + p.Largura(quantas, 18f, true) + 9f;
                var ligado = destaque == (zona, tipo);
                var botao = p.Vazio(faixa, tipo, null, x, 4f, largura, 32f, () => { destaque = ligado ? ((Zona, string)?)null : (zona, tipo); PintarDeck(); });
                if (ligado)
                    p.Forma(botao.transform, "ligado", 0f, 0f, largura, 32f, Cor("#1f5cb0"), 5f);
                p.Imagem(botao.transform, "tipos/" + tipo, 9f, 3f, 18.91f, 26f);
                p.Texto(botao.transform, "quantas", 33.91f, 0f, largura, 32f, quantas, 18f, p.Do("texto"), true);
                x += largura + 10f;
            }
            if (zona != Zona.Principal)
                return;
            var organizar = p.Botao(faixa, "organizar", "chip", 0f, 4f, 32f, "ordenar", T("Organizar"), Editor.Organizar, tamanho: 15f, margem: 12f, ladoIcone: 20f);
            x = w - 6f - ((RectTransform)organizar.transform).sizeDelta.x;
            ((RectTransform)organizar.transform).anchoredPosition = new Vector2(x, -4f);
            var relatorios = p.Botao(faixa, "relatorios", "chip", 0f, 4f, 32f, "grafico", T("Relatórios"), () => MostrarRelatorio(), tamanho: 15f, margem: 12f, ladoIcone: 20f);
            ((RectTransform)relatorios.transform).anchoredPosition = new Vector2(x - 10f - ((RectTransform)relatorios.transform).sizeDelta.x, -4f);
        }

        static readonly string[] TiposDaFaixa = { "monstro", "ritual", "magia", "armadilha", "fusao", "sincro", "xyz", "link" };

        static bool DoTipo(Carta c, string tipo) => c != null && Desenho(c) == tipo;

        /// <summary>Testa de 1 a n colunas e fica com a carta mais larga que cabe sem rolagem.</summary>
        public static (float largura, int colunas) Encaixe(int n, float w, float h, float vao, float sobra, LayoutEditor.Medidas m)
        {
            var melhor = (largura: 0f, colunas: 1);
            for (var c = 1; c <= n; c++)
            {
                var linhas = (n + c - 1) / c;
                var largura = Mathf.Min((w - vao * (c - 1)) / c - sobra, ((h - vao * (linhas - 1)) / linhas - sobra) * m.proporcaoCarta, m.larguraMaximaCartaDeck);
                if (largura > melhor.largura)
                    melhor = (largura, c);
            }
            return melhor;
        }

        void PintarZona(Zona zona, float y, float w, float h, float largura, Dictionary<int, int> usadas)
        {
            var z = zonas[zona];
            z.Area.anchoredPosition = new Vector2(0f, -y);
            z.Area.sizeDelta = new Vector2(w, h);
            p.Tirar(z.Vazia);
            z.Vazia = null;
            var ids = Editor.Deck.Da(zona);
            if (ids.Count == 0)
            {
                foreach (var carta in z.Cartas)
                    carta.Guardar();
                var area = z.Vazia = p.Caixa(z.Area, "sem_cartas", 0f, 0f, w, h);
                Tracejado(area, w, h, Cor("#35507a"));
                p.Texto(area, "vazio", 0f, 0f, w, h, zona == Zona.Principal ? T("Arraste cartas da coleção para montar o deck principal")
                    : zona == Zona.Adicional ? T("Fusão, Sincro, Xyz e Link entram aqui") : T("Arraste para cá ou adicione com Shift"), 16f, Cor("#8fa8cc"), false, HorizontalAlignmentOptions.Center);
                return;
            }
            var M = L.medidas;
            float sobra = M.deslocamentoPilha * 2f, vao = M.espacoEntreCartas;
            // Passou do que cabe na linha: as cartas chegam mais perto uma da outra, sem mudar de tamanho.
            var linhas = zona == Zona.Principal ? M.linhasPrincipal : 1;
            var colunas = z.Colunas = Mathf.Max(M.cartasPorLinha, (ids.Count + linhas - 1) / linhas);
            var passo = z.Passo = new Vector2(Mathf.Min(largura + sobra + vao, (w - 4f - largura) / (colunas - 1)), largura / M.proporcaoCarta + sobra + vao);
            while (z.Cartas.Count < ids.Count)
                z.Cartas.Add(new CartaNaTela(this, z.Area, largura));
            for (var i = 0; i < ids.Count; i++)
            {
                var raiz = Ficha(ids[i]).Raiz;
                usadas.TryGetValue(raiz, out var antes);
                usadas[raiz] = antes + 1;
                z.Cartas[i].Lugar = i;
                z.Cartas[i].Coberta = (i + 1) % colunas == 0 || i == ids.Count - 1 ? 0f : Mathf.Max(0f, largura - passo.x);
                z.Cartas[i].Por(ids[i], 2f + i % colunas * passo.x, sobra + i / colunas * passo.y, zona, antes >= contexto.Copias(raiz));
            }
            for (var i = ids.Count; i < z.Cartas.Count; i++)
                z.Cartas[i].Guardar();
            Empilhar(z);
        }

        void Tracejado(Transform pai, float w, float h, Color cor)
        {
            const float traco = 3f, passo = 6f;
            var linha = p.Caixa(pai, "tracejado", 0f, 0f, w, h).gameObject.AddComponent<LinhaTracejada>();
            linha.color = cor;
            linha.raycastTarget = false;
            linha.traco = traco;
            linha.passo = passo;
        }

        // ---------------------------------------------------------------- carta em miniatura

        RawImage Arte(Transform pai, float w, float h, Material material, float x = 0f, float y = 0f)
        {
            var imagem = p.Caixa(pai, "arte", x, y, w, h).gameObject.AddComponent<RawImage>();
            imagem.material = material;
            imagem.raycastTarget = false;
            return imagem;
        }

        internal static Image SeloRaridade(Pincel p, Transform carta, string raridade, float w, float lado)
        {
            var selo = p.Imagem(carta, "selos/raridade", w + 5f - lado, -6f, lado, lado).transform;
            var icone = lado * 0.82f;
            return p.Imagem(selo, "essencias/" + raridade, (lado - icone) / 2f, (lado - icone) / 2f, icone, icone);
        }

        // Azul e TCG, vermelho e OCG. Fica no canto de cima, a direita; carta que saiu nos dois nao tem selo.
        Image SeloRegiao(Transform carta, string regiao, float tamanho, float w)
        {
            float largura = p.Largura(regiao, tamanho, true) + tamanho * 0.75f, altura = Mathf.Round(tamanho * 1.45f);
            var selo = p.Forma(carta, "so_" + regiao, w - largura, 0f, largura, altura, regiao == "TCG" ? new Color32(22, 92, 200, 245) : new Color32(186, 40, 52, 245), new Vector4(0f, 5f, 0f, 5f));
            Pincel.SemTema(selo);
            p.Texto(selo.transform, "texto", 0f, 0f, largura, altura, regiao, tamanho, Color.white, true, HorizontalAlignmentOptions.Center);
            return selo;
        }

        RectTransform SeloTenho(Transform carta, float w, float h, string n, bool nenhuma)
        {
            var largura = Mathf.Max(28f, p.Largura(n, 18f, true) + 12f);
            var selo = p.Forma(carta, "tenho", w - largura, h - 28f, largura, 28f, new Color32(5, 9, 20, 230), new Vector4(7f, 0f, 5f, 0f));
            p.Texto(selo.transform, "n", 0f, 0f, largura, 28f, n, 18f, nenhuma ? Cor("#ff9aa4") : p.Do("texto"), true, HorizontalAlignmentOptions.Center);
            return selo.rectTransform;
        }

        /// <summary>Balao "New", com a ponta virada para a carta. Sai um pouco pelo canto de cima, a direita.</summary>
        internal static Image BalaoNova(Pincel p, Transform carta, float w, float tamanho)
        {
            float altura = Mathf.Round(tamanho * 1.5f), largura = p.Largura("New", tamanho, true) + tamanho * 0.9f, raio = altura / 2f;
            var balao = p.Forma(carta, "nova", w - largura + tamanho * 0.45f, -tamanho * 0.5f, largura, altura, Pincel.Cor("#f0324b"), new Vector4(raio, raio, raio, tamanho * 0.12f), Color.white, Mathf.Max(1f, tamanho * 0.09f));
            Pincel.SemTema(balao);
            p.Texto(balao.transform, "texto", 0f, 0f, largura, altura, "New", tamanho, Color.white, true, HorizontalAlignmentOptions.Center);
            return balao;
        }

        // ---------------------------------------------------------------- analise

        void Analise(Transform pai, IReadOnlyList<Problema> problemas, int erros, float y, float w, float h)
        {
            var parte = (w - 24f) / 3.25f;
            RectTransform Caixa(string nome, float x, float largura, string titulo)
            {
                var caixa = p.Forma(pai, nome, x, y, largura, h, Cor("#0c1930"), 6f, Cor("#2a4264")).rectTransform;
                p.Texto(caixa, "titulo", 13f, 9f, largura - 26f, 20f, titulo, 15f, Cor("#8fb4dd"), true);
                return caixa;
            }

            var a = Caixa("situacao_analise", 0f, parte, T("Situação"));
            if (problemas.Count == 0)
            {
                p.Texto(a, "estado", 13f, 29f, parte, 21f, T("Pronto para jogar"), 16f, p.Do("ok"), true);
                p.Texto(a, "detalhe", 13f, 50f, parte, 21f, T("Nenhum problema encontrado."), 16f, Cor("#d5e3f5"));
            }
            else
            {
                var estado = erros == 1 ? T("Inválido, 1 problema") : erros > 1 ? T("Inválido, [?] problemas", erros)
                    : problemas.Count == 1 ? T("Válido, 1 aviso") : T("Válido, [?] avisos", problemas.Count);
                p.Texto(a, "estado", 13f, 29f, parte, 21f, estado, 16f, p.Do(erros > 0 ? "erro" : "aviso"), true);
                p.Paragrafo(a, "detalhe", 13f, 50f, parte - 30f, 44f, problemas[0].Texto, 16f, 21f, Cor("#d5e3f5"));
                var corrigir = p.Botao(a, "corrigir", "botao", 0f, 9f, 32f, null, T("Corrigir"), () => { MostrarRelatorio(false); Avisos(); }, tamanho: 15f, margem: 13f);
                ((RectTransform)corrigir.transform).anchoredPosition = new Vector2(parte - 13f - ((RectTransform)corrigir.transform).sizeDelta.x, -9f);
            }

            var b = Caixa("niveis", parte + 12f, parte * 1.25f, T("Monstros por nível"));
            var niveis = new int[13];
            foreach (var c in Editor.Deck.Principal.Select(banco.De).Where(c => c != null && c.Categoria == Categoria.Monstro))
                niveis[Mathf.Clamp(c.Nivel, 0, 12)]++;
            const float passo = 25f;
            float maior = Mathf.Max(1, niveis.Max()), inicio = (parte * 1.25f - 300f) / 2f - 0.6f;
            for (var nivel = 1; nivel <= 12; nivel++)
            {
                float x = inicio + (nivel - 1) * passo, altura = niveis[nivel] / maior * 42f;
                if (niveis[nivel] > 0)
                {
                    p.Forma(b, "barra" + nivel, x + 3f, 29f + 58f - altura, passo - 6f, altura, Cor("#3fa8ff"), 2f);
                    p.Texto(b, "n" + nivel, x, 29f + 53f - altura - 13.9f, passo, 17.7f, niveis[nivel].ToString(), 13f, Color.white, true, HorizontalAlignmentOptions.Center);
                }
                p.Texto(b, "nivel" + nivel, x, 29f + 73f - 12.83f, passo, 16.34f, nivel.ToString(), 12f, Cor("#8fa8cc"), false, HorizontalAlignmentOptions.Center);
            }

            var d = Caixa("mao", parte * 2.25f + 24f, parte, T("Mão inicial com iniciadora"));
            var iniciadoras = Editor.Deck.Principal.Count(Editor.Iniciadora);
            p.Texto(d, "chance", 13f, 29f, parte, 40f, Mathf.RoundToInt((float)Editor.ChanceIniciadora(L.regras.mao) * 100f) + "%", 34f, p.Do("destaque"), true);
            p.Texto(d, "quantas", 13f, 69f, parte, 21f, iniciadoras == 1 ? T("1 iniciadora em [?]", Editor.Deck.Principal.Count) : T("[?] iniciadoras em [?]", iniciadoras, Editor.Deck.Principal.Count), 16f, Cor("#d5e3f5"));
            var testar = p.Botao(d, "testar", "botao", 0f, h - 49f, 36f, null, T("Testar"), TestarMao, tamanho: 16f, margem: 13f);
            ((RectTransform)testar.transform).anchoredPosition = new Vector2(parte - 13f - ((RectTransform)testar.transform).sizeDelta.x, -(h - 49f));
        }

        // ---------------------------------------------------------------- janelas

        static readonly Dictionary<Atributo, string> NomeAtributo = new Dictionary<Atributo, string>
            { [Atributo.Luz] = "Luz", [Atributo.Trevas] = "Trevas", [Atributo.Fogo] = "Fogo", [Atributo.Agua] = "Água", [Atributo.Terra] = "Terra", [Atributo.Vento] = "Vento", [Atributo.Divino] = "Divino" };
        static readonly Dictionary<Subtipo, string> NomeSubtipo = new Dictionary<Subtipo, string>
        {
            [Subtipo.Efeito] = "Efeito", [Subtipo.Normal] = "Normal", [Subtipo.Regulador] = "Regulador", [Subtipo.Ritual] = "Ritual", [Subtipo.Fusao] = "Fusão", [Subtipo.Sincro] = "Sincro",
            [Subtipo.Xyz] = "Xyz", [Subtipo.Link] = "Link", [Subtipo.Pendulo] = "Pêndulo", [Subtipo.Continua] = "Contínua", [Subtipo.Rapida] = "Rápida", [Subtipo.Campo] = "Campo",
            [Subtipo.Equipamento] = "Equipamento", [Subtipo.Marcador] = "Marcador"
        };

        public void Fechar()
        {
            enterDaJanela = null;
            p.Limpar(areaJanela);
        }

        // Caixa logo abaixo de um botao; clicar fora fecha.
        RectTransform Janela(string nome, BotaoEditor alvo, float w, float h)
        {
            Fechar();
            p.Vazio(areaJanela, "fora", null, 0f, 0f, 1920f, 1080f, Fechar);
            var rect = (RectTransform)alvo.transform;
            var canto = areaJanela.InverseTransformPoint(rect.TransformPoint(new Vector3(0f, -rect.sizeDelta.y)));
            var caixa = p.Caixa(areaJanela, nome, Mathf.Clamp(canto.x, 20f, 1900f - w), -canto.y + 10f, w, h);
            p.Peca(caixa, "dica", 0f, 0f, w, h).raycastTarget = true;
            return caixa;
        }

        public void Avisos()
        {
            var problemas = Editor.Validar(Editor.Lista, contexto);
            // O que falta para o deck se fabrica em comum, a mais barata.
            var custos = problemas.Where(x => x.Tipo == TipoProblema.FaltaNaColecao).GroupBy(_ => pecas.Economia.raridades[0])
                .Select(g => (raridade: g.Key, custo: g.Sum(x => x.Quantidade) * g.Key.fabricar)).ToList();
            const float w = 600f;
            // Lista longa: mostra o que cabe; o resto aparece ao corrigir os primeiros.
            var visiveis = problemas.Take(12).ToList();
            var h = 14f + 24.3f + 10f + visiveis.Count * 55f - (visiveis.Count > 0 ? 1f : 0f) + (custos.Count > 0 ? 55f : 0f) + (visiveis.Count < problemas.Count ? 28f : 0f) + 14f;
            var caixa = Janela("avisos", botaoSituacao, w, h);
            p.Texto(caixa, "titulo", 14f, 14f, w, 24.3f, problemas.Count > 0 ? T("O que precisa de atenção") : T("Tudo certo com este deck"), 18f, p.Do("texto"), true);
            var y = 48.3f;
            BotaoEditor primeiro = null;
            BotaoEditor Direita(string nome, string estilo, string rotulo, float topo, Action acao, bool ativo = true)
            {
                var b = p.Botao(caixa, nome, estilo, 0f, topo, 36f, null, rotulo, acao, tamanho: 16f, ativo: ativo);
                ((RectTransform)b.transform).anchoredPosition = new Vector2(w - 18f - ((RectTransform)b.transform).sizeDelta.x, -topo);
                return b;
            }
            for (var i = 0; i < visiveis.Count; i++)
            {
                var problema = visiveis[i];
                if (i > 0)
                    p.Forma(caixa, "linha", 14f, y++, w - 28f, 1f, Cor("#22385a"), 0f);
                p.Imagem(caixa, "icones/alerta", 18f, y + 14f, 26f, 26f);
                p.Paragrafo(caixa, "texto", 56f, y + 5f, w - 220f, 44f, problema.Texto, 17f, 22f, problema.Erro ? p.Do("erro") : p.Do("texto"), aoMeio: true);
                BotaoEditor botao = null;
                if (problema.Tipo == TipoProblema.FaltaNaColecao)
                    botao = Direita("fabricar", "botao", T("Fabricar [?]", problema.Quantidade), y + 9f, () => { Fechar(); Pedir("fabricar_faltam", problema.CartaId); });
                else if (problema.Tipo == TipoProblema.AcimaDoLimite)
                    botao = Direita("remover", "botao", T("Remover [?]", problema.Quantidade), y + 9f, () => { Fechar(); Editor.RemoverExcesso(problema.CartaId); });
                primeiro ??= botao;
                y += 54f;
            }
            if (visiveis.Count < problemas.Count)
            {
                p.Texto(caixa, "mais", 56f, y, w, 28f, T("E mais [?].", problemas.Count - visiveis.Count), 16f, p.Do("textoApoio"));
                y += 28f;
            }
            if (custos.Count > 0)
            {
                p.Forma(caixa, "linha", 14f, y++, w - 28f, 1f, Cor("#22385a"), 0f);
                p.Imagem(caixa, "icones/fabricar", 18f, y + 14f, 26f, 26f);
                var x = 56f;
                foreach (var (raridade, custo) in custos)
                {
                    var saldo = contexto.Essencias(raridade.id);
                    var texto = T("[?] de [?]", custo, saldo);
                    p.Imagem(caixa, "essencias/" + raridade.id, x, y + 12f, 30f, 30f);
                    p.Texto(caixa, "custo", x + 35f, y + 12f, 100f, 30f, texto, 17f, saldo < custo ? p.Do("erro") : p.Do("texto"), true);
                    x += 35f + p.Largura(texto, 17f, true) + 14f;
                }
                Direita("fabricar_tudo", "primario", T("Fabricar tudo"), y + 9f, () => { Fechar(); Pedir("fabricar_tudo"); }, custos.All(c => contexto.Essencias(c.raridade.id) >= c.custo));
            }
            Foco(primeiro);
        }

        public void Filtros()
        {
            const float w = 508f;
            var caixa = Janela("filtros", botaoFiltros, w, 100f);
            float x = 14f, y = 14f;
            void Titulo(string nome)
            {
                p.Texto(caixa, "titulo", 14f, y, w, 22f, T(nome), 16f, Cor("#8fb4dd"), true);
                x = 14f;
                y += 29f;
            }
            void Alternar<V>(HashSet<V> filtro, V valor)
            {
                if (!filtro.Remove(valor))
                    filtro.Add(valor);
                Procurar();
                Filtros();
            }
            void Etiqueta<V>(HashSet<V> filtro, V valor, string nome)
            {
                var largura = p.Largura(nome, 17f, true) + 30f;
                if (x > 14f && x + largura > w - 14f + 0.01f)
                {
                    x = 14f;
                    y += 45f;
                }
                p.Botao(caixa, nome, "chip", x, y, 36f, null, nome, () => Alternar(filtro, valor), tamanho: 17f, margem: 15f, ligado: filtro.Contains(valor));
                x += largura + 9f;
            }

            Titulo("Atributo");
            foreach (var atributo in new[] { Atributo.Luz, Atributo.Trevas, Atributo.Fogo, Atributo.Agua, Atributo.Terra, Atributo.Vento }.Concat(temDivino ? new[] { Atributo.Divino } : Array.Empty<Atributo>()))
            {
                var ligado = Filtro.Atributos.Contains(atributo);
                var botao = p.Vazio(caixa, atributo.ToString(), null, x + 6f, y + 1f, 46f, 46f, () => Alternar(Filtro.Atributos, atributo));
                if (ligado)
                {
                    p.Luz(botao.transform, 0f, 0f, 46f, 46f, 23f, 0f, 14f, new Color32(63, 168, 255, 110));
                    p.Forma(botao.transform, "aro", -3f, -3f, 52f, 52f, Color.clear, 26f, p.Do("destaque"), 2.5f);
                }
                p.Imagem(botao.transform, "atributos/" + atributo.ToString().ToLowerInvariant(), 0f, 0f, 46f, 46f, ligado ? 1f : 0.5f);
                x += 55f;
            }
            y += 58f;
            Titulo("Nível, Classe ou Link");
            for (var nivel = 1; nivel <= 12; nivel++, x += 40f)
            {
                var n = nivel;
                var botao = p.Vazio(caixa, "nivel" + n, null, x, y, 35f, 36f, () => Alternar(Filtro.Niveis, n));
                p.Forma(botao.transform, "fundo", 0f, 0f, 35f, 36f, Cor(Filtro.Niveis.Contains(n) ? "#1f7ae0" : "#12233f"), 5f);
                p.Texto(botao.transform, "n", 0f, 0f, 35f, 36f, n.ToString(), 17f, p.Do("texto"), true, HorizontalAlignmentOptions.Center);
            }
            y += 48f;
            Titulo("Subtipo");
            foreach (var par in NomeSubtipo.Where(s => (subtiposDoBanco & s.Key) != 0))
                Etiqueta(Filtro.Subtipos, par.Key, T(par.Value));
            y += 48f;
            var arquetipos = ArquetiposDoDeck();
            if (arquetipos.Count > 0)
            {
                Titulo("Arquétipo");
                foreach (var nome in arquetipos)
                    Etiqueta(Filtro.Arquetipos, nome, nome);
                y += 48f;
            }
            Titulo("Raridade");
            foreach (var r in pecas.Economia.raridades)
            {
                var ligado = Filtro.Raridades.Contains(r.id);
                var botao = p.Vazio(caixa, r.id, null, x, y, 42f, 42f, () => Alternar(Filtro.Raridades, r.id));
                if (ligado)
                    p.Forma(botao.transform, "ligado", -2f, -2f, 46f, 46f, Cor("#1f5cb0"), 10f, p.Do("destaque"), 2f);
                p.Imagem(botao.transform, "essencias/" + r.id, 6f, 1.5f, 39f, 39f, ligado ? 1f : 0.75f);
                x += 47f;
            }
            y += 54f;
            Titulo("Limite na lista");
            Etiqueta(Filtro.Limites, 0, T("Proibida"));
            Etiqueta(Filtro.Limites, 1, T("1 cópia"));
            Etiqueta(Filtro.Limites, 2, T("[?] cópias", 2));
            y += 52f;
            var ver = p.Botao(caixa, "ver", "primario", 0f, y, 44f, null, achadas.Count == 1 ? T("Ver 1 carta") : T("Ver [?] cartas", achadas.Count), Fechar);
            x = w - 14f - ((RectTransform)ver.transform).sizeDelta.x;
            ((RectTransform)ver.transform).anchoredPosition = new Vector2(x, -y);
            var limpar = p.Botao(caixa, "limpar", "botao", 0f, y, 44f, null, T("Limpar filtros"), () => { var busca = Filtro.Busca; Filtro.Limpar(); Filtro.Busca = busca; Procurar(); Filtros(); });
            ((RectTransform)limpar.transform).anchoredPosition = new Vector2(x - 12f - ((RectTransform)limpar.transform).sizeDelta.x, -y);
            // A peca foi criada antes de a altura ser conhecida.
            var altura = y + 58f;
            caixa.sizeDelta = new Vector2(w, altura);
            ((RectTransform)caixa.GetChild(0)).sizeDelta = new Vector2(w + 12f, altura + 12f);
        }

        // O banco real tem centenas de arquetipos: a janela oferece os do deck aberto e os ja filtrados. Os outros se acham pela busca.
        List<string> ArquetiposDoDeck() => Filtro.Arquetipos.Concat(Editor.Deck.Todas.Select(banco.De).Where(c => c != null).SelectMany(c => c.Arquetipos)
            .GroupBy(a => a).OrderByDescending(g => g.Count()).Select(g => g.Key)).Concat(ArquetiposExtras).Distinct().Take(6).ToList();

        /// <summary>Sugestoes de arquetipo alem dos que estao no deck.</summary>
        public IReadOnlyList<string> ArquetiposExtras { get; set; } = Array.Empty<string>();

        /// <summary>Janela de "Testar mao" com as cartas ja sorteadas.</summary>
        public void MostrarMao(IReadOnlyList<int> mao, bool podeComprar, Action novaMao, Action comprar)
        {
            Fechar();
            p.Forma(p.Vazio(areaJanela, "fora", null, -2000f, -1000f, 5920f, 3080f, Fechar).transform, "escuro", 0f, 0f, 5920f, 3080f, new Color32(3, 8, 19, 208), 0f);
            float mw = 186f, mh = 271f, w = Mathf.Max(900f, mao.Count * mw + (mao.Count - 1) * 16f + 68f), h = 514.44f, y = 28f;
            var caixa = p.Caixa(areaJanela, "mao", (1920f - w) / 2f, (1080f - h) / 2f, w, h);
            p.Peca(caixa, "painel", 0f, 0f, w, h).raycastTarget = true;
            var iniciadoras = mao.Count(Editor.Iniciadora);
            p.Texto(caixa, "titulo", 0f, y, w, 40.5f, iniciadoras == 0 ? T("Nenhuma iniciadora na mão") : iniciadoras == 1 ? T("1 iniciadora na mão") : T("[?] iniciadoras na mão", iniciadoras),
                30f, p.Do("texto"), true, HorizontalAlignmentOptions.Center);
            y += 46.5f;
            p.Texto(caixa, "chance", 0f, y, w, 25.64f, T("Este deck abre com iniciadora em [?]% das mãos de [?] cartas.", Mathf.RoundToInt((float)Editor.ChanceIniciadora(L.regras.mao) * 100f), L.regras.mao),
                19f, p.Do("textoApoio"), false, HorizontalAlignmentOptions.Center);
            y += 47.64f;
            var x = (w - mao.Count * mw - (mao.Count - 1) * 16f) / 2f;
            foreach (var id in mao)
            {
                contexto.Arte(Arte(caixa, mw, mh, pecas.carta, x, y), id);
                if (Editor.Iniciadora(id))
                    p.Texto(caixa, "iniciadora", x, y + 282.3f, mw, 20f, T("Iniciadora"), 15f, p.Do("ok"), true, HorizontalAlignmentOptions.Center);
                x += mw + 16f;
            }
            y += 276.3f + 44f;
            var botoes = new[]
            {
                p.Botao(caixa, "nova", "primario", 0f, y, 44f, "embaralhar", T("Nova mão"), novaMao),
                p.Botao(caixa, "comprar", "botao", 0f, y, 44f, "mais", T("Comprar 1"), comprar, ativo: podeComprar),
                p.Botao(caixa, "fechar", "botao", 0f, y, 44f, null, T("Fechar"), Fechar)
            };
            x = (w - botoes.Sum(b => ((RectTransform)b.transform).sizeDelta.x) - 32f) / 2f;
            foreach (var botao in botoes)
            {
                var rect = (RectTransform)botao.transform;
                rect.anchoredPosition = new Vector2(x, -y);
                x += rect.sizeDelta.x + 16f;
            }
            Foco(botoes[0]);
        }
    }

    /// <summary>Contorno tracejado de uma area vazia.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class LinhaTracejada : MaskableGraphic
    {
        public float traco = 3f, passo = 6f;

        protected override void OnPopulateMesh(VertexHelper malha)
        {
            malha.Clear();
            var r = rectTransform.rect;
            void Quadro(float x0, float y0, float x1, float y1)
            {
                var i = malha.currentVertCount;
                malha.AddVert(new Vector3(x0, y0), color, Vector4.zero);
                malha.AddVert(new Vector3(x0, y1), color, Vector4.zero);
                malha.AddVert(new Vector3(x1, y1), color, Vector4.zero);
                malha.AddVert(new Vector3(x1, y0), color, Vector4.zero);
                malha.AddTriangle(i, i + 1, i + 2);
                malha.AddTriangle(i, i + 2, i + 3);
            }
            for (var x = r.xMin + 4f; x < r.xMax - 4f; x += passo)
            {
                Quadro(x, r.yMax - 1f, Mathf.Min(x + traco, r.xMax), r.yMax);
                Quadro(x, r.yMin, Mathf.Min(x + traco, r.xMax), r.yMin + 1f);
            }
            for (var y = r.yMin + 4f; y < r.yMax - 4f; y += passo)
            {
                Quadro(r.xMin, y, r.xMin + 1f, Mathf.Min(y + traco, r.yMax));
                Quadro(r.xMax - 1f, y, r.xMax, Mathf.Min(y + traco, r.yMax));
            }
        }
    }
}
