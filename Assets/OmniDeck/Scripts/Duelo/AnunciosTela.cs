using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using OmniDeck.Decks;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OmniDeck.Duelo
{
    /// <summary>corrente.json: medidas e tempos dos anuncios e da corrente.</summary>
    public sealed class CorrenteConfig
    {
        public sealed class DadosEtiqueta { public float largura, altura, distancia, entrarMs, ficarMs, sairMs; }
        public sealed class DadosColuna { public float x, y, largura, altura, espaco; public int comprimirAcimaDe; }
        public sealed class DadosElo { public float entrarMs, intervaloMs, resolverMs, sairMs; }
        public sealed class DadosVez { public float alturaBase; public float[] carta; public int maximoCartas; }
        public sealed class DadosAviso { public float ficarMs; }
        public sealed class Modo { public string id, nome, chainCondition, texto; }

        public DadosEtiqueta etiqueta;
        public DadosColuna coluna;
        public DadosElo elo;
        public DadosVez suaVez;
        public DadosAviso aviso;
        public List<Modo> modos;
    }

    public enum TipoAnuncio { Normal, Especial, Virar, Ficha, Efeito, Magia, Armadilha, Revelada }

    /// <summary>Carta que pode responder, com um ou mais efeitos.</summary>
    public sealed class Candidata
    {
        public object carta;
        public int codigo;
        public string nome;
        public readonly List<(string texto, int resposta)> efeitos = new List<(string, int)>();
    }

    /// <summary>O que a tela precisa do duelo.</summary>
    public interface IContextoAnuncios
    {
        /// <summary>Retangulo da carta na tela, de 0 a 1, com y para baixo.</summary>
        bool Lugar(object carta, out Rect lugar);
        void Arte(RawImage destino, int codigo);
        /// <summary>Acende a carta na cor do dono, ou como opcao de resposta. Falso quando ela nao esta desenhada no campo.</summary>
        bool Brilhar(object carta, bool ligado, bool minha, bool opcao);
        /// <summary>Texto completo da carta, a pedido do jogador.</summary>
        void Texto(object carta, int codigo, bool aberto);
        string Traduzir(string frase, params string[] valores);
        /// <summary>Tempo que resta ao jogador. Nulo em partida sem tempo.</summary>
        int? Segundos { get; }
        /// <summary>Falso com as configuracoes abertas: nada aparece por cima delas.</summary>
        bool Livre { get; }
        /// <summary>Falso enquanto o teclado serve ao bate-papo ou a outra janela.</summary>
        bool Teclas { get; }
        /// <summary>Os botoes do duelo estao na tela.</summary>
        bool Botoes { get; }
    }

    /// <summary>Etiqueta ao lado da carta, coluna da corrente, vez de responder e modo de pergunta. Medidas em 1920x1080, presas ao lado direito da tela.</summary>
    public sealed class AnunciosTela : MonoBehaviour
    {
        /// <summary>Nome do prefab em Resources.</summary>
        public const string Recurso = "AnunciosDuelo";
        const float Compacto = 52f, EspacoCompacto = 4f, AlturaDoModo = 52f, AcimaDosBotoes = 196f;
        const int MaximoEtiquetas = 3;

        sealed class Etiqueta
        {
            public object carta;
            public RectTransform r;
            public CanvasGroup grupo;
            public bool esquerda, minha;
            public float t, altura;
            public Rect lugar;
        }

        sealed class Elo
        {
            public int n, codigo;
            public object carta;
            public string nome, efeito;
            public bool meu, resolvendo, negado, compacto, sairDepois;
            public RectTransform r;
            public CanvasGroup grupo;
            public Image fundo, faixa;
            public float y = -1f, h, entrou, dourado, sai = -1f;
        }

        public PecasEditor pecas;
        public TMP_FontAsset titulo;
        [Tooltip("corrente.json")] public TextAsset dados;
        public Material cinza;

        Pincel p;
        IContextoAnuncios contexto;
        RectTransform palco, areaBrilhos, areaEtiquetas, areaCorrente, areaVez, areaModo, areaFala;
        CanvasGroup tudo;
        NavegacaoFoco foco;
        readonly List<Etiqueta> etiquetas = new List<Etiqueta>();
        readonly List<Elo> elos = new List<Elo>();
        readonly List<(Candidata candidata, RectTransform luz)> brilhos = new List<(Candidata, RectTransform)>();
        float esquerda, fundo = 1080f, alturaDaVez, yDaVez = -1f, pulso, avisoFalta, falaFalta;
        RectTransform vez, aviso, fala;
        Image luzDaVez;
        TextMeshProUGUI relogio;
        List<Candidata> candidatas;
        Candidata aberta;
        string tituloDaVez, textoDaVez;
        bool podePassar;
        Action<int> escolher;
        Action passar;
        RolagemLateral rolagem;

        public CorrenteConfig Config { get; private set; }
        public bool Perguntando => candidatas != null;
        public IReadOnlyList<Candidata> Candidatas => candidatas;
        public int Elos => elos.Count(e => e.sai < 0f);
        public int Etiquetas => etiquetas.Count;
        /// <summary>Etiquetas na tela e a carta de cada uma, em 1920x1080. Os testes conferem que uma nao cobre a outra.</summary>
        public IEnumerable<(Rect etiqueta, Rect carta)> Lugares => etiquetas.Select(e =>
            (new Rect(e.r.anchoredPosition.x, -e.r.anchoredPosition.y, e.r.sizeDelta.x, e.r.sizeDelta.y), e.lugar));
        /// <summary>Numeros dos elos na ordem em que resolveram, desde a ultima corrente aberta.</summary>
        public readonly List<int> Resolvidos = new List<int>();
        public string UltimoAviso { get; private set; }
        public event Action TrocarModo;

        string T(string frase, params string[] valores) => contexto.Traduzir(frase, valores);
        static Color Cor(string hex) => Pincel.Cor(hex);
        static Color DoDono(bool meu) => Cor(meu ? "#2f8cf0" : "#e08a1a");

        public void Montar(IContextoAnuncios novo)
        {
            contexto = novo;
            Config = JsonConvert.DeserializeObject<CorrenteConfig>(dados.text);
            p = new Pincel(pecas);
            tudo = gameObject.GetComponent<CanvasGroup>();
            if (tudo == null)
                tudo = gameObject.AddComponent<CanvasGroup>();
            palco = p.Caixa(transform, "palco", 0f, 0f, 1920f, 1080f);
            (palco.anchorMin, palco.anchorMax, palco.pivot) = (Vector2.one, Vector2.one, Vector2.one / 2f);
            RectTransform Area(string nome) => p.Caixa(palco, nome, 0f, 0f, 1920f, 1080f);
            areaBrilhos = Area("brilhos");
            areaEtiquetas = Area("etiquetas");
            areaCorrente = Area("corrente");
            areaVez = Area("vez");
            areaFala = Area("fala");
            areaModo = Area("modo");
            foco = new NavegacaoFoco(p, palco, () => new Transform[] { areaVez });
            Encaixar();
        }

        void Encaixar()
        {
            var area = ((RectTransform)transform).rect.size;
            if (area.x <= 0f)
                return;
            var escala = Mathf.Min(area.x / 1920f, area.y / 1080f);
            palco.localScale = Vector3.one * escala;
            palco.anchoredPosition = new Vector2(-960f, -540f) * escala;
            (esquerda, fundo) = (1920f - area.x / escala, area.y / escala);
            areaModo.anchoredPosition = new Vector2(0f, -(fundo - AcimaDosBotoes));
        }

        void Update()
        {
            if (contexto == null)
                return;
            var livre = contexto.Livre;
            tudo.alpha = livre ? 1f : 0f;
            tudo.blocksRaycasts = tudo.interactable = livre;
            Avancar(Time.unscaledDeltaTime * 1000f);
            if (areaModo.gameObject.activeSelf != contexto.Botoes)
                areaModo.gameObject.SetActive(contexto.Botoes);
            if (livre && Perguntando && contexto.Teclas)
                Teclas();
            foco.Pintar();
        }

        /// <summary>Um passo de tempo. Separado do Update para as capturas.</summary>
        public void Avancar(float ms)
        {
            Encaixar();
            MoverEtiquetas(ms);
            MoverCorrente(ms);
            MoverVez(ms);
            if (falaFalta > 0f && (falaFalta -= ms) <= 0f)
                Tirar(ref fala);
        }

        void Tirar(ref RectTransform rect)
        {
            if (rect != null)
                p.Tirar(rect);
            rect = null;
        }

        /// <summary>Tira tudo da tela na hora.</summary>
        public void Limpar()
        {
            foreach (var e in etiquetas)
                Apagar(e);
            etiquetas.Clear();
            foreach (var e in elos)
                p.Tirar(e.r);
            elos.Clear();
            FecharPergunta();
            Tirar(ref aviso);
            Tirar(ref fala);
            avisoFalta = falaFalta = 0f;
        }

        Image Quadro(Transform pai, bool dourado, float w, float h)
        {
            var imagem = p.Imagem(pai, dourado ? "corrente/anuncio_resolvendo" : "corrente/anuncio", -8f, -8f, w + 16f, h + 16f);
            imagem.type = Image.Type.Sliced;
            return imagem;
        }

        // O brilho das bordas fica fora do retangulo da peca.
        static void Medir(Image quadro, float w, float h) => quadro.rectTransform.sizeDelta = new Vector2(w + 16f, h + 16f);

        Image Faixa(Transform pai, float x, float h, Color cor) => Pincel.SemTema(p.Forma(pai, "faixa", x, 0f, 5f, h, cor, 0f));

        TextMeshProUGUI Curto(Transform pai, string nome, float x, float y, float w, float h, string conteudo, float tamanho, Color cor, bool forte)
        {
            var texto = p.Texto(pai, nome, x, y, w, h, conteudo, tamanho, cor, forte);
            texto.overflowMode = TextOverflowModes.Ellipsis;
            return texto;
        }

        // ---------------------------------------------------------------- etiqueta ao lado da carta

        static readonly Dictionary<TipoAnuncio, (string icone, string texto)> Acoes = new Dictionary<TipoAnuncio, (string, string)>
        {
            [TipoAnuncio.Normal] = ("invocar", "Invocação-Normal"), [TipoAnuncio.Especial] = ("invocar_especial", "Invocação-Especial"), [TipoAnuncio.Virar] = ("invocar", "Invocação-Virar"),
            [TipoAnuncio.Ficha] = ("ficha", "Ficha invocada"), [TipoAnuncio.Efeito] = ("ativar", "Ativou o efeito"), [TipoAnuncio.Magia] = ("ativar", "Ativou a Magia"),
            [TipoAnuncio.Armadilha] = ("ativar", "Ativou a Armadilha"), [TipoAnuncio.Revelada] = ("ativar", "Carta revelada")
        };

        public void Anunciar(TipoAnuncio tipo, object carta, string nome, bool minha)
        {
            if (!contexto.Lugar(carta, out _))
                return;
            foreach (var velha in etiquetas.Where(e => ReferenceEquals(e.carta, carta)).ToList())
                Remover(velha);
            while (etiquetas.Count >= MaximoEtiquetas)
                Remover(etiquetas[0]);
            var c = Config.etiqueta;
            var duasLinhas = p.Largura(nome, 20f, true) > c.largura - 76f;
            var h = duasLinhas ? c.altura + 15f : c.altura;
            var nova = new Etiqueta { carta = carta, minha = minha, altura = h, r = p.Caixa(areaEtiquetas, "etiqueta", 0f, 0f, c.largura, h) };
            nova.grupo = nova.r.gameObject.AddComponent<CanvasGroup>();
            nova.grupo.blocksRaycasts = false;
            nova.grupo.alpha = 0f;
            var naTela = Lugar(carta);
            nova.esquerda = naTela.xMax + c.distancia + c.largura > Config.coluna.x - 20f;
            Quadro(nova.r, false, c.largura, h);
            Faixa(nova.r, nova.esquerda ? c.largura - 5f : 0f, nova.esquerda ? h - 12f : h, DoDono(minha));
            var (icone, acao) = Acoes[tipo];
            p.Imagem(nova.r, "corrente/icones/" + icone, 17f, 20f, 34f, 34f);
            Curto(nova.r, "acao", 62f, 9f, c.largura - 76f, 22f, T(acao), 15f, Cor("#cfe0f5"), false);
            if (duasLinhas)
                p.Paragrafo(nova.r, "nome", 62f, 29f, c.largura - 76f, 54f, nome, 20f, 25f, Color.white, true);
            else
                Curto(nova.r, "nome", 62f, 27f, c.largura - 76f, 30f, nome, 20f, Color.white, true);
            etiquetas.Add(nova);
            contexto.Brilhar(carta, true, minha, false);
            MoverEtiquetas(0f);
        }

        void Remover(Etiqueta e)
        {
            etiquetas.Remove(e);
            Apagar(e);
        }

        void Apagar(Etiqueta e)
        {
            if (candidatas == null || candidatas.All(c => !ReferenceEquals(c.carta, e.carta)))
                contexto.Brilhar(e.carta, false, e.minha, false);
            p.Tirar(e.r);
        }

        Rect Lugar(object carta)
        {
            if (!contexto.Lugar(carta, out var r))
                return Rect.zero;
            var largura = 1920f - esquerda;
            return new Rect(esquerda + r.x * largura, r.y * fundo, r.width * largura, r.height * fundo);
        }

        void MoverEtiquetas(float ms)
        {
            var c = Config.etiqueta;
            var ocupados = new List<Rect>();
            if (fala != null)
                ocupados.Add(new Rect(fala.anchoredPosition.x, -fala.anchoredPosition.y, fala.sizeDelta.x, fala.sizeDelta.y));
            foreach (var e in etiquetas.ToList())
            {
                e.t += ms;
                if (e.t >= c.entrarMs + c.ficarMs + c.sairMs)
                {
                    Remover(e);
                    continue;
                }
                var carta = Lugar(e.carta);
                if (carta.width > 0f)
                    e.lugar = carta;
                var x = e.esquerda ? e.lugar.xMin - c.distancia - c.largura : e.lugar.xMax + c.distancia;
                var y = Mathf.Clamp(e.lugar.center.y - c.altura / 2f, 10f, fundo - 100f);
                var passo = c.altura + 25f; // cabe a etiqueta de duas linhas
                foreach (var tentativa in new[] { 0f, -passo, passo, -2f * passo, 2f * passo, -3f * passo, 3f * passo })
                {
                    var aqui = new Rect(x, y + tentativa, c.largura, e.altura);
                    if (aqui.y < 10f || aqui.y > fundo - 84f || ocupados.Any(o => o.Overlaps(aqui)))
                        continue;
                    y = aqui.y;
                    break;
                }
                ocupados.Add(new Rect(x, y, c.largura, e.altura));
                var visivel = Mathf.Clamp01(e.t / c.entrarMs) * Mathf.Clamp01((c.entrarMs + c.ficarMs + c.sairMs - e.t) / c.sairMs);
                e.grupo.alpha = visivel;
                e.r.anchoredPosition = new Vector2(x - 14f * (1f - visivel), -y);
            }
        }

        // ---------------------------------------------------------------- coluna da corrente

        public void NovoElo(int n, object carta, int codigo, string nome, string efeito, bool meu)
        {
            // Restos da corrente anterior, que ainda estavam saindo.
            foreach (var velho in elos.Where(e => e.n >= n || e.sai >= 0f).ToList())
            {
                p.Tirar(velho.r);
                elos.Remove(velho);
            }
            if (n == 1)
                Resolvidos.Clear();
            if (aviso != null && aviso.Find("numero") is Transform numero)
                p.Tirar(numero); // o lugar agora e do elo novo
            var elo = new Elo { n = n, carta = carta, codigo = codigo, nome = nome, meu = meu, efeito = string.IsNullOrWhiteSpace(efeito) ? T("Ativou o efeito") : efeito };
            elo.r = p.Caixa(areaCorrente, "elo" + n, Config.coluna.x, 0f, Config.coluna.largura, Config.coluna.altura);
            elo.grupo = elo.r.gameObject.AddComponent<CanvasGroup>();
            elos.Add(elo);
            Arrumar();
            Pintar(elo);
            elo.h = AlturaDe(elo);
            MoverCorrente(0f);
        }

        Elo De(int n) => elos.FirstOrDefault(e => e.n == n && e.sai < 0f);

        /// <summary>O elo comecou a resolver: fica dourado.</summary>
        public void Resolver(int n)
        {
            Resolvidos.Add(n);
            if (De(n) is not Elo elo)
                return;
            elo.resolvendo = true;
            elo.dourado = 0f;
            Pintar(elo);
        }

        public void Negar(int n)
        {
            if (De(n) is not Elo elo || elo.negado)
                return;
            elo.negado = true;
            Pintar(elo);
        }

        /// <summary>O elo terminou. Sai depois do tempo minimo em dourado.</summary>
        public void Resolvido(int n)
        {
            if (De(n) is Elo elo)
                elo.sairDepois = true;
        }

        /// <summary>A corrente acabou, com ou sem erro no caminho.</summary>
        public void FimDaCorrente()
        {
            foreach (var elo in elos)
                elo.sairDepois = true;
        }

        float AlturaDe(Elo e) => e.compacto && !e.resolvendo ? Compacto : Config.coluna.altura;

        // Decide quem encolhe: muitos elos, ou a vez de responder sem espaco embaixo.
        void Arrumar()
        {
            var vivos = elos.Where(e => e.sai < 0f).ToList();
            var limite = fundo - AcimaDosBotoes - 14f;
            var cheio = Config.coluna.y + vivos.Count * (Config.coluna.altura + Config.coluna.espaco) + alturaDaVez;
            var compacto = vivos.Count > Config.coluna.comprimirAcimaDe || vivos.Count > 1 && cheio > limite;
            foreach (var e in vivos.Where(e => e.compacto != compacto))
            {
                e.compacto = compacto;
                if (e.fundo != null)
                    Pintar(e);
            }
            // Corrente maior que a tela: os elos mais antigos dao lugar aos novos.
            var cabem = Mathf.Max(1, Mathf.FloorToInt((limite - Config.coluna.y - alturaDaVez) / (Compacto + EspacoCompacto)));
            for (var i = 0; i < vivos.Count; i++)
                vivos[i].r.gameObject.SetActive(!compacto || i >= vivos.Count - cabem);
        }

        void Numero(Transform pai, int n, string arte, float y)
        {
            var hexagono = p.Imagem(pai, "corrente/" + arte, -24f, y, 60f, 60f);
            hexagono.name = "numero";
            var texto = p.Texto(hexagono.transform, "n", 0f, 0f, 60f, 60f, n.ToString(), 23f, Color.white, true, HorizontalAlignmentOptions.Center);
            texto.font = titulo;
        }

        void Pintar(Elo e)
        {
            p.Limpar(e.r);
            var (w, curto) = (Config.coluna.largura, e.compacto && !e.resolvendo);
            var h = AlturaDe(e);
            e.fundo = Quadro(e.r, e.resolvendo && !e.negado, w, h);
            e.faixa = Faixa(e.r, w - 5f, h - 12f, DoDono(e.meu));
            if (e.n > 1 && !e.compacto) // comprimida, a ligacao cobriria o numero de cima
                p.Imagem(e.r, "corrente/ligacao", -9f, -32f, 30f, 56f);
            Numero(e.r, e.n, e.negado ? "elo_negado" : e.resolvendo ? "elo_resolvendo" : "elo_espera", curto ? -4f : 16f);
            Miniatura(e.r, e.codigo, 44f, 5f, 56f, curto ? 42f : 82f, curto, e.negado);
            Curto(e.r, "nome", 112f, curto ? 11f : 7f, w - 128f, 28f, e.nome, 18f, Color.white, true);
            if (!curto)
                p.Paragrafo(e.r, "efeito", 112f, 34f, w - 128f, 44f, e.negado ? T("Negado") : e.efeito, 16f, 20f, Cor(e.negado ? "#ff9aa4" : "#cfe0f5"));
            var toque = p.Vazio(e.r, "toque", null, 0f, 0f, w, h, () => contexto.Texto(e.carta, e.codigo, true));
            toque.Passou = dentro =>
            {
                contexto.Texto(e.carta, e.codigo, dentro);
                contexto.Brilhar(e.carta, dentro, e.meu, false);
            };
        }

        void Miniatura(Transform pai, int codigo, float x, float y, float w, float h, bool cortada, bool apagada)
        {
            var imagem = p.Caixa(pai, "carta", x, y, w, h).gameObject.AddComponent<RawImage>();
            imagem.raycastTarget = false;
            if (cortada)
                imagem.uvRect = new Rect(0f, 0.42f, 1f, h / 82f);
            if (apagada)
                (imagem.material, imagem.color) = (cinza, new Color(0.75f, 0.75f, 0.75f));
            contexto.Arte(imagem, codigo);
        }

        void MoverCorrente(float ms)
        {
            var c = Config.elo;
            var y = Config.coluna.y;
            var suave = 1f - Mathf.Exp(-ms / 50f);
            for (var i = 0; i < elos.Count; i++)
            {
                var e = elos[i];
                e.entrou += ms;
                if (e.resolvendo)
                    e.dourado += ms;
                if (e.sairDepois && e.sai < 0f && (!e.resolvendo || e.dourado >= c.resolverMs))
                {
                    e.sai = 0f;
                    Arrumar();
                }
                else if (e.sai >= 0f && (e.sai += ms) >= c.sairMs)
                {
                    p.Tirar(e.r);
                    elos.RemoveAt(i--);
                    continue;
                }
                var saida = e.sai < 0f ? 0f : e.sai / c.sairMs;
                var entrada = Quadratica(Mathf.Clamp01(e.entrou / c.entrarMs));
                e.h = Mathf.Lerp(e.h, AlturaDe(e), suave);
                Medir(e.fundo, Config.coluna.largura, e.h);
                e.faixa.rectTransform.sizeDelta = new Vector2(5f, e.h - 12f);
                e.y = e.y < 0f ? y : Mathf.Lerp(e.y, y, suave);
                e.grupo.alpha = entrada * (1f - saida) * (e.negado ? 0.72f : 1f);
                e.r.anchoredPosition = new Vector2(Config.coluna.x + 60f * (1f - entrada) + 70f * saida, -e.y);
                if (e.r.gameObject.activeSelf)
                    y += (e.h + (e.compacto ? EspacoCompacto : Config.coluna.espaco)) * (1f - saida);
            }
            yDaVez = yDaVez < 0f || elos.Count == 0 && vez == null && aviso == null ? y : Mathf.Lerp(yDaVez, y, suave);
        }

        static float Quadratica(float k) => 1f - (1f - k) * (1f - k);

        // ---------------------------------------------------------------- a vez de responder

        /// <summary>Mostra as cartas que podem responder. Uma pergunta recebe uma resposta so.</summary>
        public void Perguntar(string cabecalho, string texto, List<Candidata> opcoes, Action<int> aoEscolher, Action aoPassar)
        {
            FecharPergunta();
            Tirar(ref aviso);
            avisoFalta = 0f;
            (tituloDaVez, textoDaVez, candidatas, escolher, passar, podePassar) = (cabecalho, texto, opcoes, aoEscolher, aoPassar, aoPassar != null);
            PintarVez();
            foreach (var c in opcoes)
                if (!contexto.Brilhar(c.carta, true, true, true))
                {
                    // Cemiterio, banidas e deck: a luz fica no lugar da pilha.
                    var luz = p.Caixa(areaBrilhos, "pilha", 0f, 0f, 104f, 130f);
                    p.Luz(luz, 0f, 0f, 104f, 130f, 10f, 4f, 20f, Cor("#ffc23a"));
                    brilhos.Add((c, luz));
                }
        }

        public void FecharPergunta()
        {
            if (candidatas == null)
                return;
            foreach (var c in candidatas)
                contexto.Brilhar(c.carta, false, true, true);
            foreach (var (_, luz) in brilhos)
                p.Tirar(luz);
            brilhos.Clear();
            (candidatas, aberta, escolher, passar, relogio, rolagem, luzDaVez) = (null, null, null, null, null, null, null);
            Tirar(ref vez);
            alturaDaVez = 0f;
            contexto.Texto(null, 0, false);
            Arrumar();
        }

        /// <summary>O jogador escolheu a carta, por qualquer caminho. Falso se ela nao pode responder.</summary>
        public bool Escolher(object carta)
        {
            var candidata = candidatas?.FirstOrDefault(c => ReferenceEquals(c.carta, carta));
            if (candidata == null)
                return false;
            if (candidata.efeitos.Count == 1)
                Responder(candidata.efeitos[0].resposta);
            else
            {
                aberta = candidata;
                PintarVez();
            }
            return true;
        }

        void Responder(int resposta)
        {
            var acao = escolher;
            FecharPergunta();
            acao?.Invoke(resposta);
        }

        /// <summary>Esc, botao direito ou voltar do controle.</summary>
        public void Passar()
        {
            if (aberta != null)
            {
                aberta = null;
                PintarVez();
                return;
            }
            if (!Perguntando || !podePassar)
                return;
            var acao = passar;
            FecharPergunta();
            acao();
        }

        void PintarVez()
        {
            Tirar(ref vez);
            var c = Config.coluna;
            var dentro = c.largura - 60f;
            vez = p.Caixa(areaVez, "sua_vez", c.x, yDaVez, c.largura, 92f);
            var quadro = Quadro(vez, true, c.largura, 92f);
            luzDaVez = quadro;
            var faixa = Faixa(vez, c.largura - 5f, 80f, Cor("#ffc23a"));
            var vivos = Elos;
            if (vivos > 0)
            {
                if (elos.All(e => !e.compacto))
                    p.Imagem(vez, "corrente/ligacao", -9f, -32f, 30f, 56f);
                Numero(vez, vivos + 1, "elo_resolvendo", 16f);
            }
            else
                p.Imagem(vez, "corrente/icones/corrente", 6f, 14f, 30f, 30f);
            var tempo = contexto.Segundos.HasValue ? 64f : 0f;
            var cabecalho = Curto(vez, "titulo", 44f, 12f, dentro - tempo, 30f, aberta != null ? T("Qual efeito?") : tituloDaVez, 21f, Color.white, true);
            (cabecalho.enableAutoSizing, cabecalho.fontSizeMin, cabecalho.fontSizeMax) = (true, 16f, 21f);
            relogio = tempo > 0f ? p.Texto(vez, "relogio", c.largura - 16f - tempo, 12f, tempo, 30f, string.Empty, 18f, Cor("#ffd24a"), true, HorizontalAlignmentOptions.Right) : null;
            var y = 42f;
            var frase = aberta != null ? aberta.nome : textoDaVez;
            var texto = p.Paragrafo(vez, "texto", 44f, y, dentro, 64f, frase, 16f, 20f, Cor("#cfe0f5"));
            var linhas = Mathf.Clamp(Mathf.CeilToInt(texto.GetPreferredValues(frase, dentro, 1000f).y / 20f - 0.3f), 1, 3);
            texto.rectTransform.sizeDelta = new Vector2(dentro, linhas * 20f + 4f);
            y += linhas * 20f + 10f;
            if (aberta != null)
            {
                foreach (var (descricao, resposta) in aberta.efeitos)
                {
                    var frases = string.IsNullOrWhiteSpace(descricao) ? T("Ativar o efeito") : descricao;
                    var altura = p.Largura(frases, 16f, false) > dentro - 28f ? 62f : 46f;
                    var botao = p.Vazio(vez, "efeito", "botao", 44f, y, dentro, altura, () => Responder(resposta));
                    p.Paragrafo(botao.transform, "texto", 14f, 0f, dentro - 28f, altura, frases, 16f, 20f, Color.white, false, HorizontalAlignmentOptions.Left, true);
                    y += altura + 8f;
                }
                p.Botao(vez, "voltar", "botao", 44f, y, 45f, "voltar", T("Voltar"), Passar, dentro);
                y += 45f;
            }
            else
            {
                PintarMiniaturas(y, dentro);
                y += Config.suaVez.carta[1];
                if (podePassar)
                {
                    y += 12f;
                    var botao = p.Vazio(vez, "passar", "botao", 44f, y, dentro, 45f, Passar);
                    var rotulo = T("Não responder");
                    var largura = p.Largura(rotulo, 18f, true);
                    var x = (dentro - largura - 52f) / 2f;
                    p.Texto(botao.transform, "texto", x, 0f, largura, 45f, rotulo, 18f, Color.white, true);
                    p.Forma(botao.transform, "tecla", x + largura + 10f, 11f, 42f, 23f, Cor("#0c1930"), 5f, Cor("#4a78b4"));
                    p.Texto(botao.transform, "esc", x + largura + 10f, 11f, 42f, 23f, "Esc", 15f, Color.white, true, HorizontalAlignmentOptions.Center);
                    y += 45f;
                }
            }
            var encolhida = elos.Any(e => e.compacto);
            alturaDaVez = y + 16f;
            Medir(quadro, c.largura, alturaDaVez);
            faixa.rectTransform.sizeDelta = new Vector2(5f, alturaDaVez - 12f);
            vez.sizeDelta = new Vector2(c.largura, alturaDaVez);
            quadro.raycastTarget = true; // o clique no painel nao passa para o campo
            Arrumar();
            if (!encolhida && elos.Any(e => e.compacto) && vez.Find("corrente/ligacao") is Transform ligacao)
                ligacao.gameObject.SetActive(false);
            MoverVez(0f);
        }

        void PintarMiniaturas(float y, float dentro)
        {
            float w = Config.suaVez.carta[0], h = Config.suaVez.carta[1];
            var maximo = Config.suaVez.maximoCartas;
            var vao = candidatas.Count < maximo ? 8f : (dentro - w * maximo) / (maximo - 1);
            // A janela passa 4 px para fora: o contorno da carta marcada nao e cortado.
            var janela = p.Caixa(vez, "cartas", 40f, y - 4f, dentro + 8f, h + 8f);
            var conteudo = p.Caixa(janela, "conteudo", 0f, 0f, dentro + 8f, h + 8f);
            rolagem = null;
            if (candidatas.Count > maximo)
            {
                janela.gameObject.AddComponent<RectMask2D>();
                var fundoDaRolagem = janela.gameObject.AddComponent<Image>();
                fundoDaRolagem.color = Color.clear;
                rolagem = janela.gameObject.AddComponent<RolagemLateral>();
                rolagem.Preparar(conteudo, w + vao, candidatas.Count - maximo);
                var trilho = p.Forma(vez, "trilho", 44f, y + h + 4f, dentro, 4f, Cor("#16305c"), 2f);
                rolagem.Barra = p.Forma(trilho.transform, "barra", 0f, 0f, dentro * maximo / candidatas.Count, 4f, Cor("#ffd24a"), 2f).rectTransform;
            }
            for (var i = 0; i < candidatas.Count; i++)
            {
                var (c, n) = (candidatas[i], i);
                var botao = p.Vazio(conteudo, "carta" + n, null, 4f + i * (w + vao), 4f, w, h, () => Escolher(c.carta));
                Miniatura(botao.transform, c.codigo, 0f, 0f, w, h, false, false);
                var aro = Pincel.SemTema(p.Forma(botao.transform, "aro", -3f, -3f, w + 6f, h + 6f, Color.clear, 6f, Cor("#ffd24a"), 3f));
                aro.gameObject.SetActive(false);
                botao.Passou = em =>
                {
                    aro.gameObject.SetActive(em);
                    if (em && rolagem != null)
                        rolagem.Mostrar(n, maximo);
                    contexto.Texto(c.carta, c.codigo, em);
                };
            }
        }

        void MoverVez(float ms)
        {
            pulso += ms;
            if (vez != null)
            {
                vez.anchoredPosition = new Vector2(Config.coluna.x, -yDaVez);
                var forca = 0.86f + 0.14f * Mathf.Sin(pulso / 800f * Mathf.PI);
                luzDaVez.color = new Color(1f, 1f, 1f, forca);
                if (relogio != null && contexto.Segundos is int s)
                    relogio.text = $"{Mathf.Max(0, s) / 60}:{Mathf.Max(0, s) % 60:00}";
            }
            foreach (var (candidata, luz) in brilhos)
            {
                var lugar = Lugar(candidata.carta);
                luz.gameObject.SetActive(lugar.width > 0f);
                luz.anchoredPosition = new Vector2(lugar.center.x - 52f, -(lugar.center.y - 65f));
                foreach (var imagem in luz.GetComponentsInChildren<Image>())
                    imagem.color = new Color(1f, 0.76f, 0.23f, 0.35f + 0.25f * Mathf.Sin(pulso / 700f * Mathf.PI));
            }
            if (aviso == null)
                return;
            aviso.anchoredPosition = new Vector2(Config.coluna.x, -yDaVez);
            if ((avisoFalta -= ms) <= 0f)
                Tirar(ref aviso);
        }

        /// <summary>Aviso curto abaixo da corrente, sem numero de elo. Nao espera nada do jogador.</summary>
        public void Avisar(string texto)
        {
            Tirar(ref aviso);
            UltimoAviso = texto;
            avisoFalta = Config.aviso.ficarMs;
            var w = Config.coluna.largura;
            aviso = p.Caixa(areaVez, "aviso", Config.coluna.x, yDaVez, w, 56f);
            var grupo = aviso.gameObject.AddComponent<CanvasGroup>();
            (grupo.alpha, grupo.blocksRaycasts) = (0.95f, false);
            Quadro(aviso, false, w, 56f);
            p.Imagem(aviso, "corrente/icones/passar", 14f, 14f, 28f, 28f);
            Curto(aviso, "texto", 52f, 13f, w - 68f, 30f, texto, 18f, Cor("#cfe0f5"), true);
            MoverVez(0f);
        }

        void Teclas()
        {
            var teclado = Keyboard.current;
            if (teclado != null)
                for (var i = 0; i < 5; i++)
                    if (teclado[Key.Digit1 + i].wasPressedThisFrame || teclado[Key.Numpad1 + i].wasPressedThisFrame)
                    {
                        EscolherPorNumero(i);
                        return;
                    }
            var direcao = foco.Direcao();
            if (direcao != Vector2.zero)
                foco.Andar(direcao);
            else if (NavegacaoFoco.Confirmou)
            {
                if (foco.PorTeclado && foco.Atual != null)
                    foco.Atual.Acionar();
                else
                    foco.Andar(Vector2.right); // o primeiro toque mostra onde o foco esta
            }
        }

        /// <summary>Teclas 1 a 5: a carta visivel naquela posicao, ou o efeito.</summary>
        public void EscolherPorNumero(int i)
        {
            if (aberta != null)
            {
                if (i < aberta.efeitos.Count)
                    Responder(aberta.efeitos[i].resposta);
                return;
            }
            i += rolagem != null ? rolagem.Primeira : 0;
            if (candidatas != null && i < candidatas.Count)
                Escolher(candidatas[i].carta);
        }

        // ---------------------------------------------------------------- modo de pergunta e falas

        /// <param name="condicao">Nome em ChainCondition. Nulo esconde o botao.</param>
        public void Modo(string condicao)
        {
            p.Limpar(areaModo);
            if (condicao == null)
                return;
            var modo = Config.modos.First(m => m.chainCondition == condicao);
            const float Largura = 252f;
            var x = 1896f - Largura;
            var botao = p.Vazio(areaModo, "modo", "botao", x, 0f, Largura, AlturaDoModo, () => TrocarModo?.Invoke());
            p.Imagem(botao.transform, "corrente/icones/modo_" + modo.id, 16f, 12f, 28f, 28f);
            p.Texto(botao.transform, "nome", 56f, 0f, Largura - 66f, AlturaDoModo, T(modo.nome), 18f, Color.white, true);
            RectTransform dica = null;
            botao.Passou = em =>
            {
                Tirar(ref dica);
                if (!em)
                    return;
                var frase = T(modo.texto);
                dica = p.Caixa(areaModo, "dica", 1520f, -84f, 376f, 72f);
                Quadro(dica, false, 376f, 72f);
                p.Paragrafo(dica, "texto", 16f, 0f, 344f, 72f, frase, 17f, 23f, Cor("#cfe0f5"), false, HorizontalAlignmentOptions.Left, true);
            };
        }

        /// <summary>O nome do modo em minusculas, para o aviso de quem passou sozinho.</summary>
        public string NomeDoModo(string condicao) => T(Config.modos.First(m => m.chainCondition == condicao).nome).ToLowerInvariant();

        /// <summary>Fala do oponente, ao lado do retrato dele.</summary>
        public void Falar(string texto)
        {
            Tirar(ref fala);
            const float W = 320f;
            falaFalta = 2500f + Mathf.Min(3000f, texto.Length * 40f);
            var linhas = Mathf.Clamp(Mathf.CeilToInt(p.Largura(texto, 17f, false) / (W - 40f)), 1, 3);
            var h = linhas * 23f + 24f;
            fala = p.Caixa(areaFala, "fala", 1180f, 20f, W, h);
            fala.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
            Quadro(fala, false, W, h);
            Faixa(fala, W - 5f, h - 12f, DoDono(false));
            p.Paragrafo(fala, "texto", 16f, 0f, W - 34f, h, texto, 17f, 23f, Color.white, false, HorizontalAlignmentOptions.Left, true);
        }
    }

    /// <summary>Fileira de cartas que anda de uma em uma com a roda do mouse.</summary>
    public sealed class RolagemLateral : MonoBehaviour, IScrollHandler
    {
        RectTransform conteudo;
        float passo;
        int ultima;

        internal RectTransform Barra;
        public int Primeira { get; private set; }

        internal void Preparar(RectTransform fileira, float distancia, int maximo) => (conteudo, passo, ultima) = (fileira, distancia, maximo);

        public void OnScroll(PointerEventData e) => Ir(Primeira - (int)Mathf.Sign(e.scrollDelta.y));

        internal void Mostrar(int carta, int visiveis) => Ir(carta < Primeira ? carta : Mathf.Max(Primeira, carta - visiveis + 1));

        void Ir(int primeira)
        {
            Primeira = Mathf.Clamp(primeira, 0, ultima);
            conteudo.anchoredPosition = new Vector2(-Primeira * passo, 0f);
            if (Barra != null)
                Barra.anchoredPosition = new Vector2((((RectTransform)Barra.parent).sizeDelta.x - Barra.sizeDelta.x) * Primeira / Mathf.Max(1, ultima), 0f);
        }
    }
}
