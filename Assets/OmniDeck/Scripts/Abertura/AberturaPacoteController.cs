using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using OmniDeck.Economia;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OmniDeck.Decks
{
    /// <summary>Etapas da abertura, na ordem em que acontecem. AberturaPacoteController.Ir recusa qualquer troca fora dela.</summary>
    public enum EstadoAbertura
    {
        Idle, PackSelected, PackIntro, PackShaking, PackOpening, PackBurst, CardsEmerging, CardsPositioning, CardReveal, CardFlip, CardSpecialEffect, ResultPresentation, Finished
    }

    /// <summary>
    /// Roteiro da abertura. So mostra: quando comeca, as cartas ja foram sorteadas, cobradas e entregues pelo IServicoColecao.
    /// Dois sinais: o clique adianta so a espera atual; o cancelamento interrompe o roteiro para pular ou fechar.
    /// </summary>
    public sealed class AberturaPacoteController : MonoBehaviour
    {
        [Serializable] public sealed class Som { public string evento; public AudioClip clipe; }

        const float QuadroMaximoMs = 50f;

        public PecasEditor pecas;
        public RectTransform fundo, palco;
        [Tooltip("Um clipe para cada momento. Vazios por enquanto.")] public List<Som> sons = new List<Som>();

        Pincel p;
        AberturaConfig config;
        EconomiaCartas economia;
        EconomiaCartas.Pacote pacote;
        IContextoEditor contexto;
        IBancoCartas banco;
        IReadOnlyList<PacoteAberto> pacotes;
        int excedentes;
        long moedas;

        RectTransform tremido, camadaAtras, camadaBrilhos, camadaCartas, camadaBrilhoTopo, camadaCartaTopo, camadaPacotes, camadaTextos, rodape, fila;
        CanvasGroup cabecalho;
        TextMeshProUGUI titulo, dica, dicaMenor, achou;
        BotaoEditor botaoPular;
        EntradaRasgo entrada;
        BrilhoRaridade brilho;
        ParticulasUI.Grupo particulas;
        readonly List<PacoteNaCena> naCena = new List<PacoteNaCena>();
        readonly List<CartaAbertura> grandes = new List<CartaAbertura>(), pequenas = new List<CartaAbertura>();
        readonly List<(RawImage imagem, Image luz)> miniaturas = new List<(RawImage, Image)>();
        readonly List<BotaoEditor> botoes = new List<BotaoEditor>();
        readonly Relogio relogio = new Relogio();
        Valor visivelCabecalho, visivelAchou;
        bool jaComemorou;
        int foco = -1;

        CancellationTokenSource pulo, fim;
        Relogio.Espera esperaRasgo, esperaBotao, esperaToque, esperaEscolha;
        bool rapido, tudo, arrastando;
        readonly List<int> escolhidas = new List<int>();
        CeuAbertura ceuVivo;
        RaiosUI raios;
        Image cortina;
        Valor escuridao;
        Texture2D folha;
        int atual;

        public EstadoAbertura Estado { get; private set; }
        /// <summary>1 e o normal. So o teste muda.</summary>
        public float Velocidade { get; set; } = 1f;
        /// <summary>Movimento reduzido: sem tremor, particulas, clarao, giro nem voo de cartas. O rasgo, a virada e as cores continuam.</summary>
        public bool Calmo { get; set; } = MovimentoReduzido.Ligado;

        /// <summary>Verdadeiro enquanto os detalhes de uma carta estao por cima: a cena para e nao le teclas.</summary>
        public Func<bool> Coberta { get; set; }
        bool estavaCoberta;

        /// <summary>abrir (quantidade), ver (carta), desmontar_excedentes, concluir.</summary>
        public event Action<string, int> Pediu;
        /// <summary>Momento do som e intensidade de 0 a 1.</summary>
        public event Action<string, float> Tocar;

        public IReadOnlyList<CartaAbertura> Cartas => pacotes == null ? Array.Empty<CartaAbertura>() : pequenas.Any(c => c.Visivel) ? pequenas : grandes;
        public PacoteNaCena PacoteAtual => naCena.Count == 0 ? null : naCena[0];
        public EntradaRasgo Entrada => entrada;
        public BrilhoRaridade Brilho => brilho;
        public int Pacote => atual;
        public IReadOnlyList<PacoteAberto> Abertos => pacotes;
        /// <summary>A cena da carta procurada esta na tela; Achou, com a frase dela visivel.</summary>
        public bool Procurando { get; private set; }
        public bool Achou => achou != null && visivelAchou.Atual > 0.5f;
        /// <summary>O pacote esta parado, a espera do toque.</summary>
        public bool EsperaToque => esperaToque != null;
        /// <summary>Trocas de etapa recusadas por estarem fora da ordem. Zero em uma abertura certa.</summary>
        public int ForaDeOrdem { get; private set; }
        /// <summary>A folha de quadros do pacote que vai ser aberto. Nula usa a do Pacote Aurora.</summary>
        public Texture2D Folha
        {
            get => folha == null ? pecas.folhaPacote : folha;
            set
            {
                folha = value;
                foreach (var x in naCena)
                    x.Vestir(Folha);
                foreach (var (imagem, _) in miniaturas)
                    imagem.texture = Folha;
            }
        }

        /// <summary>Momentos que podem ter som.</summary>
        public static IEnumerable<string> Momentos(AberturaConfig config) =>
            new[] { "entrada", "raio", "promocao", "rasgo_inicio", "rasgo_continuo", "rasgo_fim", "cartas_saem", "cartas_sobem", "virar", "suspense" }.Concat(config.raridades.Select(r => "revela_" + r.id)).Append("procurada").Append("pular");

        string T(string frase, params object[] valores) => contexto.Traduzir(frase, valores.Select(v => v.ToString()).ToArray());
        int Ordem(string raridade) => economia.De(raridade).Ordem;
        int OrdemAlta => Ordem(config.pular.altasAPartirDe);
        CartaRevelada Melhor(PacoteAberto p) => p.Cartas.Aggregate((a, b) => Ordem(b.RaridadeId) > Ordem(a.RaridadeId) ? b : a);
        Color CorDaMelhor(int i) => Pincel.Cor(config.De(Melhor(pacotes[i]).RaridadeId).cor);
        void Soar(string momento, float forca = 1f) => Tocar?.Invoke(momento, forca);

        // ---------------------------------------------------------------- montagem

        static Sprite ceu;

        void Montar()
        {
            p = new Pincel(pecas);
            config = pecas.Abertura;
            economia = pecas.Economia;
            p.Limpar(palco);
            p.Limpar(fundo);

            if (ceu == null)
                ceu = PacotesTela.Radial(512, d => Color.Lerp(Pincel.Cor("#0f1d50"), Pincel.Cor("#030611"), d));
            // Cor lisa ate a borda de qualquer tela, e o ceu no meio. Aqui tambem entra o mouse.
            var bordas = Cobrir(Camada(fundo, "bordas"), Pincel.Cor("#030611"));
            bordas.raycastTarget = true;
            entrada = bordas.gameObject.AddComponent<EntradaRasgo>();
            var imagem = Camada(fundo, "ceu").gameObject.AddComponent<Image>();
            imagem.sprite = ceu;
            imagem.rectTransform.sizeDelta *= Mathf.Sqrt(2f); // o degrade termina na cor das bordas, sem emenda em telas largas
            imagem.raycastTarget = false;

            ceuVivo = new CeuAbertura(Camada(fundo, "vivo"), pecas.soma);

            // De tras para a frente.
            tremido = Camada(palco, "tremido");
            camadaAtras = Camada(tremido, "interior");
            camadaBrilhos = Camada(tremido, "brilhos");
            camadaCartas = Camada(tremido, "cartas");
            var escuro = Cobrir(Camada(tremido, "escuro"), Color.clear);
            camadaBrilhoTopo = Camada(tremido, "brilho_destaque");
            camadaCartaTopo = Camada(tremido, "carta_destaque");
            camadaPacotes = Camada(palco, "pacotes");
            raios = Camada(palco, "raios").gameObject.AddComponent<RaiosUI>();
            raios.material = pecas.soma;
            raios.raycastTarget = false;
            var camadaParticulas = Camada(palco, "particulas");
            var clarao = Cobrir(Camada(palco, "clarao"), Color.clear);
            cortina = Cobrir(Camada(palco, "cortina"), Color.clear);
            camadaTextos = Camada(palco, "textos");

            brilho = new BrilhoRaridade(pecas, camadaBrilhos, tremido, escuro, clarao);
            particulas = new ParticulasUI.Grupo(pecas, camadaParticulas,
                config.raridades.Where(r => r.particulas != null).Select(r => r.particulas.sprite).Concat(new[] { "particula_luz", "particula_papel" }).Distinct());

            var topo = p.Caixa(camadaTextos, "cabecalho", 0f, 0f, 1920f, 140f);
            cabecalho = topo.gameObject.AddComponent<CanvasGroup>();
            cabecalho.blocksRaycasts = false;
            titulo = p.Texto(topo, "titulo", 0f, 26f, 1920f, 40f, string.Empty, 30f, p.Do("texto"), true, HorizontalAlignmentOptions.Center);
            fila = p.Caixa(topo, "fila", 0f, 78f, 1920f, 46f);
            dica = p.Texto(camadaTextos, "dica", 0f, 972f, 1920f, 30f, string.Empty, 22f, Color.white, true, HorizontalAlignmentOptions.Center);
            dicaMenor = p.Texto(camadaTextos, "dica_menor", 0f, 1006f, 1920f, 23f, string.Empty, 17f, Pincel.Cor("#a9bddb"), false, HorizontalAlignmentOptions.Center);
            achou = p.Texto(camadaTextos, "achou", 0f, config.procurada.textoY, 1920f, 64f, string.Empty, 46f, Pincel.Cor(config.procurada.cor), true, HorizontalAlignmentOptions.Center);
            achou.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            achou.rectTransform.anchoredPosition += new Vector2(960f, -32f);
            rodape = p.Caixa(camadaTextos, "rodape", 0f, 0f, 1920f, 1080f);

            naCena.Clear();
            grandes.Clear();
            pequenas.Clear();
            miniaturas.Clear();
            Novo();
            entrada.Comecou += () => { Soar("rasgo_inicio"); Dica(T("Continue até a outra ponta"), string.Empty); Tocado(true); };
            entrada.Clicou += Clicado;
            entrada.Apertou += ponto => apertada = CartaEm(ponto);
            entrada.Arrastou += Escolher;
        }

        RectTransform Camada(Transform pai, string nome)
        {
            var rect = (RectTransform)new GameObject(nome, typeof(RectTransform)) { layer = pai.gameObject.layer }.transform;
            rect.SetParent(pai, false);
            rect.sizeDelta = new Vector2(1920f, 1080f);
            return rect;
        }

        static Image Cobrir(RectTransform camada, Color cor)
        {
            camada.sizeDelta = new Vector2(6000f, 4000f);
            var imagem = camada.gameObject.AddComponent<Image>();
            imagem.color = cor;
            imagem.raycastTarget = false;
            return imagem;
        }

        PacoteNaCena Novo()
        {
            var novo = new PacoteNaCena(pecas, camadaAtras, camadaPacotes);
            novo.Vestir(Folha);
            novo.Papel = (ponto, quantos, escala, cor) => particulas.Rasgo(ponto, quantos, escala, cor, novo.Rasgo.Direcao);
            naCena.Add(novo);
            return novo;
        }

        // Cria agora tudo o que a cena vai usar, para nao criar nada durante a animacao.
        void Reservar()
        {
            while (grandes.Count < pacote.cartas)
                grandes.Add(new CartaAbertura(pecas, p, contexto, camadaCartas, false));
            if (pacotes.Count > 1)
            {
                while (pequenas.Count < pacotes.Count * pacote.cartas)
                    pequenas.Add(new CartaAbertura(pecas, p, contexto, camadaCartas, true));
                while (naCena.Count < pacotes.Count)
                    Novo();
                while (miniaturas.Count < pacotes.Count)
                {
                    var luz = p.Luz(fila, 0f, 0f, 32f, 46f, 2f, 1f, 9f, Color.white);
                    var imagem = p.Caixa(fila, "pacote", 0f, 0f, 32f, 46f).gameObject.AddComponent<RawImage>();
                    imagem.raycastTarget = false;
                    imagem.texture = Folha;
                    miniaturas.Add((imagem, luz));
                }
            }
            brilho.Reservar(pacotes.Count == 1 ? pacote.cartas : Mathf.Max(pacote.cartas, pacotes.Sum(x => x.Cartas.Count(c => Ordem(c.RaridadeId) >= OrdemAlta || c.Procurada))));
        }

        // ---------------------------------------------------------------- comandos

        /// <summary>Nome da carta que o jogador veio buscar, para o resumo contar tambem quando ela nao sai. Vazio quando ele so abriu pacotes.</summary>
        public string NomeProcurada { get; set; } = string.Empty;
        /// <summary>O resumo esta com a carta procurada em evidencia.</summary>
        public bool Evidenciada { get; private set; }
        public string Titulo => titulo.text;

        /// <summary>Comeca a mostrar pacotes que ja sao do jogador.</summary>
        public void Abrir(EconomiaCartas.Pacote novoPacote, IReadOnlyList<PacoteAberto> abertos, IBancoCartas novoBanco, IContextoEditor novoContexto, int novosExcedentes, long novasMoedas)
        {
            Interromper();
            (pacote, pacotes, banco, contexto, excedentes, moedas) = (novoPacote, abertos, novoBanco, novoContexto, novosExcedentes, novasMoedas);
            gameObject.SetActive(true);
            if (p == null)
                Montar();
            Limpar();
            Reservar();
            Ir(EstadoAbertura.PackSelected);
            ForaDeOrdem = 0;
            brilho.Calmo = ceuVivo.Calmo = Calmo;
            (rapido, tudo, jaComemorou, Procurando, atual) = (false, false, false, false, 0);
            visivelAchou.Ja(0f);
            pulo = new CancellationTokenSource();
            fim = new CancellationTokenSource();
            BotaoPular(T("Pular"));
            // As imagens de todas as cartas comecam a carregar enquanto o jogador rasga o primeiro pacote.
            if (pacotes.Count > 1)
                for (var i = 0; i < pacotes.Count * pacote.cartas; i++)
                    PrepararPequena(i);
            foreach (var carta in pequenas)
                carta.Raiz.gameObject.SetActive(false);
            Roteiro(pulo.Token, fim.Token);
        }

        /// <summary>O jogador desmontou os excedentes no resumo: refaz so os botoes.</summary>
        public void AtualizarResumo(int novosExcedentes, long novasMoedas)
        {
            (excedentes, moedas) = (novosExcedentes, novasMoedas);
            if (Estado == EstadoAbertura.Finished)
                BotoesDoResumo();
        }

        /// <summary>Fecha em qualquer momento. As cartas ja estao na colecao.</summary>
        public void Fechar()
        {
            Interromper();
            if (p != null)
                Limpar();
            Ir(EstadoAbertura.Idle);
            gameObject.SetActive(false);
        }

        void OnDestroy() => Interromper();

        /// <summary>Solta o roteiro que estiver esperando. Seguro mesmo com a cena ja destruida.</summary>
        public void Interromper()
        {
            if (fim == null)
                return;
            fim.Cancel();
            pulo.Cancel();
            relogio.Conferir();
            fim = null;
        }

        /// <summary>O clique da cena: termina so a espera atual das cartas.</summary>
        public void Adiantar()
        {
            if (Estado >= EstadoAbertura.CardFlip && Estado < EstadoAbertura.Finished)
                relogio.Adiantar();
        }

        CartaAbertura apertada;

        /// <summary>Cartas ja viradas na tela, na ordem em que aparecem.</summary>
        public IEnumerable<CartaAbertura> Viradas => pequenas.Concat(grandes).Where(c => c.Visivel && c.FrenteVisivel);

        // So com a cena parada, a espera do jogador. No meio da animacao o clique adianta.
        CartaAbertura CartaEm(Vector2 ponto)
        {
            if (Estado != EstadoAbertura.Finished && (Estado != EstadoAbertura.CardReveal || rapido))
                return null;
            return Viradas.OrderByDescending(c => c.Dados.Procurada).FirstOrDefault(c =>
                Mathf.Abs(c.Pos.x - ponto.x) < config.cartas.largura * c.Raiz.localScale.x / 2f && Mathf.Abs(c.Pos.y - ponto.y) < config.cartas.altura * c.Raiz.localScale.y / 2f);
        }

        void Clicado(Vector2 ponto)
        {
            // Quem virou a carta com este mesmo aperto nao quer os detalhes ainda.
            var carta = CartaEm(ponto);
            var mesma = carta != null && carta == apertada;
            apertada = null;
            if (mesma)
                Pediu?.Invoke("ver", carta.Dados.CartaId);
            else if (Estado == EstadoAbertura.CardReveal)
                Escolher(ponto);
            else if (esperaToque != null || esperaRasgo != null)
                Confirmar();
            else
                Adiantar();
        }

        // O jogador tocou no pacote (o corte e automatico) ou comecou a rasgar com o mouse.
        void Tocado(bool comMouse)
        {
            if (esperaToque == null)
                return;
            arrastando = comMouse;
            Soltar(ref esperaToque);
        }

        /// <summary>Escolhe para virar a carta que estiver neste ponto.</summary>
        public void Escolher(Vector2 ponto)
        {
            if (Estado != EstadoAbertura.CardReveal && Estado != EstadoAbertura.CardFlip && Estado != EstadoAbertura.CardSpecialEffect || rapido)
                return;
            for (var j = 0; j < pacote.cartas; j++)
                if (Mathf.Abs(Lugar(j).x - ponto.x) < config.cartas.largura * Tamanho / 2f && Mathf.Abs(Lugar(j).y - ponto.y) < config.cartas.altura * Tamanho / 2f)
                    Escolher(j);
        }

        public void Escolher(int j)
        {
            Marcar(j);
            if (esperaEscolha != null && escolhidas.Count > 0)
                Soltar(ref esperaEscolha);
        }

        void Marcar(int j)
        {
            if (Grande(j).Vista || Grande(j).Aberta || escolhidas.Contains(j))
                return;
            escolhidas.Add(j);
            if (Especial(j))
            {
                Grande(j).Tremer(true);
                Soar("suspense");
            }
        }

        public void AbrirTodas()
        {
            // Todas marcadas antes de soltar o roteiro: as simples viram juntas.
            for (var j = 0; j < pacote.cartas; j++)
                Marcar(j);
            if (esperaEscolha != null && escolhidas.Count > 0)
                Soltar(ref esperaEscolha);
        }

        // A procurada vira sozinha, seja qual for a raridade.
        bool Especial(int j) => Grande(j).Dados.Procurada || Ordem(Grande(j).Dados.RaridadeId) >= Ordem("super");

        /// <summary>Primeira vez: abre e vira o que falta depressa. De novo: mostra tudo na hora.</summary>
        public void Pular()
        {
            if (Estado == EstadoAbertura.Idle || Estado == EstadoAbertura.Finished || fim == null)
                return;
            Soar("pular");
            if (!rapido)
            {
                rapido = true;
                pulo.Cancel();
                relogio.Conferir();
                return;
            }
            tudo = true;
            relogio.Adiantar();
        }

        /// <summary>Espaco, Enter ou o botao principal do controle.</summary>
        public void Confirmar()
        {
            if (foco >= 0 && foco < botoes.Count)
                botoes[foco].Acionar();
            else if (rapido)
                Adiantar();
            else if (esperaToque != null)
                Tocado(false);
            else if (esperaRasgo != null)
            {
                // O jogador parou o mouse no meio: o resto rasga sozinho.
                entrada.Mirar(null);
                PacoteAtual.Rasgo.Sozinho(config.rasgo.automaticoMs);
            }
            else
                Adiantar();
        }

        /// <summary>Esc ou o botao de voltar do controle.</summary>
        public void Voltar()
        {
            if (Estado == EstadoAbertura.Finished)
                Pediu?.Invoke("concluir", 0);
            else
                Pular();
        }

        public void MoverFoco(int passo)
        {
            var ativos = botoes.Where(b => b.Ativo).ToList();
            if (ativos.Count == 0)
                return;
            var i = foco < 0 ? -1 : ativos.IndexOf(botoes[foco]);
            Focar(botoes.IndexOf(ativos[(i + passo + ativos.Count) % ativos.Count]));
        }

        void Focar(int qual)
        {
            foco = qual;
            for (var i = 0; i < botoes.Count; i++)
                botoes[i].Focar(i == foco);
        }

        void Update()
        {
            // A tecla que fecha os detalhes nao pode valer tambem para a cena.
            var antes = estavaCoberta;
            estavaCoberta = Coberta?.Invoke() == true;
            if (antes || estavaCoberta)
                return;
            LerTeclas();
            Avancar(Mathf.Min(QuadroMaximoMs, Time.unscaledDeltaTime * 1000f) * Velocidade);
        }

        void LerTeclas()
        {
            var teclado = Keyboard.current;
            var controle = Gamepad.current;
            bool confirmar = false, voltar = false;
            var lado = 0;
            if (teclado != null)
            {
                confirmar = teclado.spaceKey.wasPressedThisFrame || teclado.enterKey.wasPressedThisFrame || teclado.numpadEnterKey.wasPressedThisFrame;
                voltar = teclado.escapeKey.wasPressedThisFrame;
                if (teclado.rightArrowKey.wasPressedThisFrame || teclado.tabKey.wasPressedThisFrame && !teclado.shiftKey.isPressed) lado = 1;
                if (teclado.leftArrowKey.wasPressedThisFrame || teclado.tabKey.wasPressedThisFrame && teclado.shiftKey.isPressed) lado = -1;
            }
            if (controle != null)
            {
                confirmar |= controle.buttonSouth.wasPressedThisFrame;
                voltar |= controle.buttonEast.wasPressedThisFrame;
                if (controle.dpad.right.wasPressedThisFrame || controle.leftStick.right.wasPressedThisFrame) lado = 1;
                if (controle.dpad.left.wasPressedThisFrame || controle.leftStick.left.wasPressedThisFrame) lado = -1;
            }
            if (lado != 0) MoverFoco(lado);
            if (voltar) Voltar();
            else if (confirmar) Confirmar();
        }

        /// <summary>Anda a cena inteira. O jogo chama uma vez por quadro.</summary>
        public void Avancar(float ms)
        {
            if (p == null)
                return;
            var todosAbertos = true;
            for (var i = 0; i < naCena.Count; i++)
            {
                var pacoteNaCena = naCena[i];
                if (pacoteNaCena.Avancar(ms))
                    Soar("rasgo_fim");
                todosAbertos &= !pacoteNaCena.Visivel || pacoteNaCena.Rasgo.Estado == Rasgo.Situacao.Aberto;
            }
            if (arrastando && esperaRasgo != null)
                Soar("rasgo_continuo", Mathf.Clamp01(entrada.Velocidade / config.rasgo.velocidadeMaxima));
            for (var i = 0; i < grandes.Count; i++)
                grandes[i].Avancar(ms);
            for (var i = 0; i < pequenas.Count; i++)
                pequenas[i].Avancar(ms);
            brilho.Avancar(ms);
            particulas.Avancar(ms);
            ceuVivo.Avancar(ms);
            raios.Avancar(ms);
            visivelAchou.Avancar(ms);
            achou.enabled = visivelAchou.Atual > 0.003f;
            achou.alpha = Mathf.Clamp01(visivelAchou.Atual);
            achou.rectTransform.localScale = Vector3.one * (Calmo ? 1f : Mathf.LerpUnclamped(0.7f, 1f, visivelAchou.Atual));
            escuridao.Avancar(ms);
            cortina.enabled = escuridao.Atual > 0.003f;
            cortina.color = new Color(0f, 0f, 0f, escuridao.Atual);
            visivelCabecalho.Avancar(ms);
            cabecalho.alpha = visivelCabecalho.Atual;
            if (todosAbertos && esperaRasgo != null)
                Soltar(ref esperaRasgo);
            relogio.Avancar(ms);
        }

        static void Soltar(ref Relogio.Espera espera)
        {
            var esta = espera;
            espera = null;
            esta.Terminar();
        }

        void Ir(EstadoAbertura estado)
        {
            if (!Pode(Estado, estado))
            {
                ForaDeOrdem++;
                Debug.LogError($"[Abertura] etapa fora de ordem: {Estado} para {estado}");
            }
            Estado = estado;
        }

        static bool Pode(EstadoAbertura de, EstadoAbertura para)
        {
            if (para == EstadoAbertura.Idle || para == EstadoAbertura.PackSelected || para >= de)
                return true;
            // Depois de um pacote vem outro. Entre as cartas, o jogador escolhe e vira quantas vezes precisar.
            return de == EstadoAbertura.ResultPresentation || para >= EstadoAbertura.CardReveal && de <= EstadoAbertura.CardSpecialEffect;
        }

        // ---------------------------------------------------------------- roteiro

        async void Roteiro(CancellationToken normal, CancellationToken fechar)
        {
            try
            {
                try
                {
                    for (; atual < pacotes.Count; atual++)
                    {
                        await UmPacote(normal);
                        if (pacotes.Count == 1)
                            break;
                        await FimDoPacote(normal);
                    }
                    if (pacotes.Count > 1)
                        await Grade(true, fechar);
                }
                catch (OperationCanceledException) when (!fechar.IsCancellationRequested)
                {
                    if (pacotes.Count == 1)
                        await UmDepressa(fechar);
                    else
                        await Grade(false, fechar);
                }
                Resumo();
            }
            catch (OperationCanceledException) { }
            catch (Exception e)
            {
                // Um erro na animacao nunca prende o jogador: as cartas ja sao dele, e o resumo aparece.
                Debug.LogException(e);
                Resumo();
            }
        }

        /// <summary>Espera do roteiro. Depois de "Mostrar tudo", nenhuma espera sobra.</summary>
        async Awaitable Esperar(float ms, CancellationToken sinal)
        {
            sinal.ThrowIfCancellationRequested();
            if (!tudo && ms > 0f)
                await relogio.Esperar(ms, sinal);
        }

        async Awaitable Rasgos(CancellationToken sinal)
        {
            esperaRasgo = relogio.Ate(sinal);
            await esperaRasgo.Fim;
        }

        CartaAbertura Grande(int j) => grandes[j];

        async Awaitable UmPacote(CancellationToken sinal)
        {
            LimparCena();
            titulo.text = pacotes.Count > 1 ? T("Pacote [?] de [?]", atual + 1, pacotes.Count) : pacote.nome;
            Fila(false);
            var q = config.sequencia;
            var esta = naCena[0];
            var ordem = Ordem(Melhor(pacotes[atual]).RaridadeId);
            var especial = ordem >= Ordem("super");
            for (var j = 0; j < pacote.cartas; j++)
            {
                PrepararGrande(j);
                Grande(j).Raiz.gameObject.SetActive(false);
            }

            Ir(EstadoAbertura.PackIntro);
            arrastando = false;
            ceuVivo.Tingir(corDaEspera);
            await Entra(esta, sinal);
            esta.Guia = true;
            entrada.Mirar(esta);
            Dica(entrada.Toque ? T("Toque no pacote para abrir") : T("Clique para abrir o pacote"), Gamepad.current != null && Keyboard.current == null ? T("Ou aperte o botão principal") : T("Ou aperte Espaço, ou rasgue de uma ponta à outra"));
            esperaToque = relogio.Ate(sinal);
            await esperaToque.Fim;
            esta.Guia = false;

            Ir(EstadoAbertura.PackShaking);
            var quantos = especial ? ordem >= Ordem("ultra") ? 3 : 2 : 1;
            if (arrastando)
            {
                Raio(esta);
                await Rasgos(sinal);
            }
            else
            {
                entrada.Mirar(null);
                Dica(string.Empty, string.Empty);
                for (var i = 0; i < quantos; i++)
                {
                    Raio(esta);
                    await Esperar(q.raioIntervaloMs, sinal);
                }
                await Esperar(q.raiosMs[quantos - 1] - quantos * q.raioIntervaloMs, sinal);
                if (especial && !Calmo)
                {
                    // O pacote encolhe, estoura e assume a cor da melhor carta.
                    Soar("promocao");
                    esta.Pulsar(q.promocaoEscala);
                    await Esperar(q.promocaoTrocaMs, sinal);
                    ceuVivo.Tingir(CorDaMelhor(atual));
                    ceuVivo.Pulsar(1f, 700f);
                    brilho.Clarear(0.3f, CorDaMelhor(atual));
                    particulas.Estourar(config.De(Melhor(pacotes[atual]).RaridadeId).particulas, esta.Centro, 1.5f);
                    await Esperar(Trilha.Fim(q.promocaoEscala) - q.promocaoTrocaMs, sinal);
                }
            }

            Ir(EstadoAbertura.PackOpening);
            entrada.Mirar(null);
            Dica(string.Empty, string.Empty);
            if (!arrastando)
            {
                Soar("rasgo_inicio");
                esta.Rasgo.Sozinho(q.corteMs);
                await Rasgos(sinal);
            }
            ceuVivo.Tingir(CorDaMelhor(atual));
            brilho.Clarear(config.seguranca.claraoMaximo, Color.white);
            await Saem(esta, 1f, sinal);
            await Revelar(sinal);
            Ir(EstadoAbertura.ResultPresentation);
            ceuVivo.Correr(false, 500f);
            await Esperar(q.saidaMs, sinal);
        }

        static readonly Color corDaEspera = new Color(0.35f, 0.55f, 1f);

        void Raio(PacoteNaCena alvo)
        {
            Soar("raio");
            if (Calmo)
                return;
            var ponto = alvo.Centro + new Vector2(UnityEngine.Random.Range(-70f, 70f), UnityEngine.Random.Range(-120f, 60f));
            raios.color = PacoteNaCena.Tingir(corDaEspera);
            raios.Cair(ponto);
            ceuVivo.Pulsar(0.9f, 420f);
            alvo.Tremer();
            particulas.Soltar("particula_luz", new[] { Color.white, raios.color }, 14, ponto, 520f, 700f, 0.5f, Vector2.one * 20f);
        }

        /// <summary>O primeiro pacote chega girando; em uma compra de varios, todos giram juntos e so ele fica. Os outros entram pelo lado.</summary>
        async Awaitable Entra(PacoteNaCena esta, CancellationToken sinal)
        {
            var q = config.sequencia;
            var dados = config.pacote;
            var centro = new Vector2(dados.centroX, dados.centroY);
            if (atual > 0)
            {
                esta.Mostrar(centro, dados.escala, CorDaMelhor(atual), 0f, Calmo);
                if (Calmo)
                    return;
                esta.Ir(centro.x + 1300f, dados.escala, 0f, Curva.Frear);
                esta.Ir(centro.x, dados.escala, q.entraDoLadoMs, Curva.Frear);
                await Esperar(q.entraDoLadoMs, sinal);
                return;
            }
            Soar("entrada");
            escuridao.Ja(1f);
            escuridao.Ir(0f, q.cortinaMs, Curva.Suave);
            ceuVivo.Nascer(100f, 400f);
            if (pacotes.Count == 1 || Calmo)
            {
                esta.Mostrar(centro, dados.escala, CorDaMelhor(atual), 0f, Calmo);
                esta.Girar(q.giroGraus, q.giroMs, q.giroAtrasoMs);
                await Esperar(q.giroAtrasoMs + q.giroMs, sinal);
                return;
            }
            const int colunas = 5;
            const float pequena = 0.6f;
            for (var i = 0; i < pacotes.Count; i++)
            {
                naCena[i].Mostrar(new Vector2(960f + (i % colunas - (colunas - 1) / 2f) * 300f, i < colunas ? 330f : 780f), pequena, CorDaMelhor(i), 0f, Calmo);
                naCena[i].Girar(-q.giroGraus, q.filaGiroMs, q.giroAtrasoMs + i * q.filaIntervaloMs);
            }
            await Esperar(q.filaSaiMs, sinal);
            for (var i = 1; i < pacotes.Count; i++)
                naCena[i].Ir(naCena[i].Centro.x + 2000f, pequena, q.filaSairMs, Curva.Acelerar, i % colunas * 20f);
            await Esperar(q.filaSairMs * 0.6f, sinal);
            esta.Ir(centro.x, dados.escala, q.filaSairMs, Curva.Frear);
            esta.Subir(centro.y, q.filaSairMs);
            await Esperar(q.filaSairMs + 100f, sinal);
            for (var i = 1; i < pacotes.Count; i++)
                naCena[i].Esconder();
        }

        void PrepararGrande(int j)
        {
            var carta = pacotes[atual].Cartas[j];
            Grande(j).Preparar(carta, economia.De(carta.RaridadeId), true, Calmo);
            Grande(j).Raiz.SetParent(camadaCartas, false);
            (Grande(j).Casa, Grande(j).EscalaCasa) = (Lugar(j), Tamanho);
        }

        // Pacote com mais cartas do que cabem em uma fileira usa duas, com as cartas um pouco menores.
        bool DuasFilas => pacote.cartas > config.cartas.porFila;
        float Tamanho => DuasFilas ? config.cartas.escala : 1f;

        Vector2 Lugar(int j)
        {
            var c = config.cartas;
            var emCima = DuasFilas ? (pacote.cartas + 1) / 2 : pacote.cartas;
            var embaixo = j >= emCima;
            var (i, naFila) = embaixo ? (j - emCima, pacote.cartas - emCima) : (j, emCima);
            return new Vector2(960f + (i - (naFila - 1) / 2f) * (c.largura * Tamanho + c.espaco), !DuasFilas ? c.centroY : c.filaDeCimaY + (embaixo ? c.filaPasso : 0f));
        }

        /// <summary>O pacote aberto desce, dispara as cartas para fora da tela e cai; elas voltam por baixo, de verso, em fileira.</summary>
        async Awaitable Saem(PacoteNaCena de, float ritmo, CancellationToken sinal)
        {
            var q = config.sequencia;
            visivelCabecalho.Ir(0f, 200f, Curva.Suave);
            await Esperar(q.depoisDoCorteMs * ritmo, sinal);
            ceuVivo.Correr(true, 480f * ritmo);
            de.Descer(q.descerPx, q.descerMs * ritmo);
            await Esperar((q.descerMs + q.disparoAtrasoMs) * ritmo, sinal);

            Ir(EstadoAbertura.PackBurst);
            Soar("cartas_saem");
            for (var j = 0; j < pacote.cartas; j++)
            {
                var carta = Grande(j);
                var boca = de.Centro + new Vector2((j - (pacote.cartas - 1) / 2f) * 6f, q.descerPx - 40f);
                carta.Raiz.gameObject.SetActive(true);
                carta.Por(boca, 0.94f);
                carta.Ir(new Vector2(boca.x, -420f), 0.94f, q.disparoMs * ritmo, 0f, Curva.IrEVoltar);
                de.Recuar(q.recuoPx);
                ceuVivo.Pulsar(0.8f, 160f);
                if (!Calmo)
                    particulas.Soltar("particula_luz", new[] { Color.white, PacoteNaCena.Tingir(CorDaMelhor(atual)) }, 8, new Vector2(de.Centro.x, de.PontoDaCena(new Vector2(250f, config.rasgo.linhaY)).y + q.descerPx), 620f, 900f, 0.45f, new Vector2(150f, 10f));
                await Esperar(q.disparoIntervaloMs * ritmo, sinal);
            }
            de.Cair(q.pacoteSaiMs * ritmo);
            await Esperar(q.pacoteSaiMs * ritmo, sinal);

            Ir(EstadoAbertura.CardsEmerging);
            Soar("cartas_sobem");
            brilho.Clarear(0.22f, Color.white);
            for (var j = 0; j < pacote.cartas; j++)
            {
                Grande(j).Por(new Vector2(Lugar(j).x, 1420f), Tamanho);
                Grande(j).Ir(Lugar(j), Tamanho, q.subirMs * ritmo, j * q.subirIntervaloMs * ritmo, Curva.Frear);
            }
            visivelCabecalho.Ir(1f, 200f, Curva.Suave);
            await Esperar((q.subirMs + (pacote.cartas - 1) * q.subirIntervaloMs) * ritmo, sinal);
            Ir(EstadoAbertura.CardsPositioning);
            await Esperar(q.posicionarMs * ritmo, sinal);
        }

        /// <summary>O jogador escolhe quais virar. As simples viram juntas; as altas balancam e viram depois, uma de cada vez.</summary>
        async Awaitable Revelar(CancellationToken sinal)
        {
            escolhidas.Clear();
            for (var j = 0; j < pacote.cartas; j++)
                if (Especial(j))
                    Grande(j).Insinuar();
            while (Enumerable.Range(0, pacote.cartas).Any(j => !Grande(j).Vista))
            {
                Ir(EstadoAbertura.CardReveal);
                if (escolhidas.Count == 0)
                {
                    Dica(entrada.Toque ? T("Toque nas cartas ou arraste sobre elas para virar") : T("Clique nas cartas ou arraste sobre elas para virar"), string.Empty);
                    dica.rectTransform.anchoredPosition = new Vector2(0f, -930f);
                    Botoes(p.Botao(rodape, "abrir_todas", "primario", 0f, 982f, 54f, null, T("Abrir todas"), AbrirTodas, tamanho: 20f, margem: 40f));
                    Focar(0);
                    esperaEscolha = relogio.Ate(sinal);
                    await esperaEscolha.Fim;
                    Botoes();
                    Dica(string.Empty, string.Empty);
                }
                var simples = escolhidas.Where(j => !Especial(j)).ToList();
                if (simples.Count > 0)
                {
                    escolhidas.RemoveAll(simples.Contains);
                    await VirarSimples(simples, sinal);
                }
                else
                {
                    var j = escolhidas.OrderBy(i => Grande(i).Dados.Procurada).ThenBy(i => Ordem(Grande(i).Dados.RaridadeId)).First();
                    escolhidas.Remove(j);
                    if (Grande(j).Dados.Procurada)
                    {
                        Ir(EstadoAbertura.CardSpecialEffect);
                        await Comemorar(Grande(j), sinal);
                    }
                    else
                        await VirarEspecial(j, sinal);
                }
            }
            escolhidas.Clear();
        }

        async Awaitable VirarSimples(List<int> quais, CancellationToken sinal)
        {
            var q = config.sequencia;
            Ir(EstadoAbertura.CardFlip);
            Soar("virar");
            foreach (var j in quais)
                Grande(j).Virar(q.viradaMs);
            await Esperar(q.viradaMs * 0.53f, sinal);
            foreach (var j in quais)
                Mostrada(j);
            await Esperar(q.viradaTotalMs - q.viradaMs * 0.53f, sinal);
        }

        async Awaitable VirarEspecial(int j, CancellationToken sinal)
        {
            var carta = Grande(j);
            var r = config.De(carta.Dados.RaridadeId);
            var chaves = Ordem(r.id) >= Ordem("ultra") ? config.sequencia.ultra : config.sequencia.super;
            Ir(EstadoAbertura.CardSpecialEffect);
            carta.Raiz.SetParent(camadaCartaTopo, false);
            brilho.Escurecer(Mathf.Max(r.escurecer, 0.35f));
            Soar("virar");
            carta.Apresentar(chaves);
            var frente = Calmo ? 0f : Trilha.Quando(chaves.giro, 90f);
            await Esperar(frente, sinal);
            var cresce = Calmo ? 1f : chaves.escala.Max(c => c[1]);
            var maior = cresce * carta.EscalaCasa;
            var meio = Calmo ? carta.Casa : carta.NoAlto(cresce);
            Mostrada(j, camadaBrilhoTopo, meio, maior);
            if (!Calmo)
                particulas.Estourar(r.particulas, meio, maior);
            brilho.Clarear(Mathf.Max(r.clarao, 0.18f), Pincel.Cor(r.cor));
            brilho.Tremer(Mathf.Max(r.tremorPx, maior > 1.7f ? 5f : 0f));
            await Esperar(Mathf.Max(0f, chaves.escala[chaves.escala.Length - 2][0] - frente), sinal);
            brilho.Escurecer(0f);
            Repousar(carta, r);
            carta.MostrarLegenda();
            await Esperar(chaves.totalMs - chaves.escala[chaves.escala.Length - 2][0], sinal);
            Assentar(carta);
        }

        /// <summary>A carta que o jogador procurava: vem ao centro, vira, comemora e volta ao lugar. A segunda do mesmo pedido passa mais depressa.</summary>
        async Awaitable Comemorar(CartaAbertura carta, CancellationToken sinal)
        {
            var q = config.procurada;
            var r = config.De(q.brilhoDe);
            var cor = Pincel.Cor(q.cor);
            var centro = Calmo ? carta.Casa : new Vector2(config.destaque.centroX, config.destaque.centroY + 20f);
            var escala = Calmo ? carta.EscalaCasa : q.escala;
            Procurando = true;
            carta.Raiz.SetParent(camadaCartaTopo, false);
            brilho.Escurecer(q.escurecer);
            Soar("suspense");
            carta.Ir(centro, escala, q.irMs);
            carta.Suspense(true);
            await Esperar(jaComemorou ? q.irMs : q.irMs + q.suspenseMs, sinal);
            Soar("virar");
            carta.Virar(q.viradaMs);
            await Esperar(q.viradaMs * 0.55f, sinal);
            carta.Vista = true;
            carta.MostrarLegenda();
            Soar("procurada");
            achou.text = T("É a carta que você queria!");
            visivelAchou.Ir(1f, 320f, Curva.Carta);
            var halo = carta.Halo = brilho.Pegar(r);
            halo?.Raiz.SetParent(camadaBrilhoTopo, false);
            halo?.Acender(centro, q.brilhoTamanho * escala / q.escala, 120f, 1f, 480f);
            brilho.Clarear(config.seguranca.claraoMaximo, cor);
            brilho.Tremer(q.tremorPx);
            for (var i = 0; i < (jaComemorou ? 1 : q.estouros) && !tudo; i++)
            {
                if (!Calmo)
                    particulas.Estourar(q.particulas, centro, escala);
                await Esperar(q.estouroIntervaloMs, sinal);
            }
            await Esperar(jaComemorou ? q.pausaRepetidaMs : q.pausaMs, sinal);
            jaComemorou = true;
            visivelAchou.Ir(0f, 220f, Curva.Suave);
            brilho.Escurecer(0f);
            carta.Ir(carta.Casa, carta.EscalaCasa, q.voltarMs);
            // O brilho continua atras dela: na grade, e como o jogador a encontra.
            halo?.Ir(carta.Casa, r.brilhoTamanho * config.repouso.escala * carta.EscalaCasa, 0.9f, q.voltarMs);
            await Esperar(q.voltarMs, sinal);
            Assentar(carta);
            Procurando = false;
        }

        void Mostrada(int j, Transform camada = null, Vector2? onde = null, float escala = 1f)
        {
            var carta = Grande(j);
            var r = config.De(carta.Dados.RaridadeId);
            carta.Vista = true;
            // A ampliada ganha a legenda quando volta ao tamanho normal.
            if (camada == null)
                carta.MostrarLegenda();
            Soar("revela_" + r.id);
            var halo = carta.Halo = brilho.Pegar(r);
            if (halo == null)
                return;
            halo.Raiz.SetParent(camada ?? camadaBrilhos, false);
            if (camada != null)
                halo.Acender(onde.Value, r.brilhoTamanho * escala, 96f * escala, r.brilhoOpacidade, 420f);
            else
                halo.Acender(carta.Casa, r.brilhoTamanho * config.repouso.escala * carta.EscalaCasa, 96f, r.brilhoOpacidade * config.repouso.opacidade, 300f);
        }

        void Repousar(CartaAbertura carta, AberturaConfig.Raridade r) =>
            carta.Halo?.Ir(carta.Casa, r.brilhoTamanho * config.repouso.escala * carta.EscalaCasa, r.brilhoOpacidade * config.repouso.opacidade, config.destaque.voltarMs);

        async Awaitable Virar(int j, bool depressa, CancellationToken sinal)
        {
            var carta = Grande(j);
            if (carta.Dados.Procurada && !tudo)
            {
                await Comemorar(carta, sinal);
                return;
            }
            var r = config.De(carta.Dados.RaridadeId);
            var casa = carta.Casa;
            var normal = carta.EscalaCasa;
            var destaque = !depressa && !Calmo && r.zoom > 1f;
            var centro = destaque ? new Vector2(config.destaque.centroX, config.destaque.centroY) : casa;
            var escala = (destaque ? r.zoom : 1f) * normal;
            var escurece = r.escurecer > 0f && !depressa;
            if (destaque || escurece)
                carta.Raiz.SetParent(camadaCartaTopo, false);
            if (destaque)
                carta.Ir(centro, escala, config.destaque.irMs);
            if (escurece)
                brilho.Escurecer(r.escurecer);
            if (r.antecipacaoMs > 0f && !depressa)
            {
                Soar("suspense");
                carta.Suspense(true);
                await Esperar(r.antecipacaoMs, sinal);
            }
            var virada = depressa ? Mathf.Min(r.viradaMs, 260f) : r.viradaMs;
            Soar("virar");
            carta.Virar(virada);
            await Esperar(virada * 0.55f, sinal);
            carta.Vista = true;
            carta.MostrarLegenda();
            Soar("revela_" + r.id);
            var halo = carta.Halo = brilho.Pegar(r);
            if (halo != null)
            {
                halo.Raiz.SetParent(destaque || escurece ? camadaBrilhoTopo : camadaBrilhos, false);
                halo.Acender(centro, r.brilhoTamanho * escala, 96f * escala, r.brilhoOpacidade, 420f);
            }
            if (!Calmo)
                particulas.Estourar(r.particulas, centro, escala);
            brilho.Clarear(r.clarao, Pincel.Cor(r.cor));
            brilho.Tremer(r.tremorPx);
            await Esperar(depressa ? 70f : r.pausaMs + virada * 0.45f, sinal);
            if (destaque)
                carta.Ir(casa, normal, config.destaque.voltarMs);
            brilho.Escurecer(0f);
            halo?.Ir(casa, r.brilhoTamanho * config.repouso.escala * normal, r.brilhoOpacidade * config.repouso.opacidade, config.destaque.voltarMs);
            if (destaque)
                await Esperar(config.destaque.voltarMs * 0.7f, sinal);
            Assentar(carta);
        }

        void Assentar(CartaAbertura carta)
        {
            carta.Raiz.SetParent(camadaCartas, false);
            carta.Halo?.Raiz.SetParent(camadaBrilhos, false);
        }

        async Awaitable FimDoPacote(CancellationToken sinal)
        {
            Fila(true);
            var ultimo = atual == pacotes.Count - 1;
            esperaBotao = relogio.Ate(sinal);
            Botoes(p.Botao(rodape, "proximo", "primario", 0f, 982f, 54f, null, ultimo ? T("Ver as [?] cartas", pacotes.Count * pacote.cartas) : T("Próximo pacote"), () =>
            {
                if (esperaBotao != null)
                    Soltar(ref esperaBotao);
            }, tamanho: 20f, margem: 22f));
            Focar(0);
            await esperaBotao.Fim;
            Botoes();
            if (ultimo)
                return;
            var q = config.sequencia;
            for (var j = 0; j < pacote.cartas; j++)
            {
                Grande(j).Ir(Lugar(j) - new Vector2(2100f, 0f), Tamanho, q.saidaMs, j * q.saidaIntervaloMs, Curva.Acelerar);
                Grande(j).Halo?.Apagar();
            }
            await Esperar(q.saidaMs + (pacote.cartas - 1) * q.saidaIntervaloMs, sinal);
        }

        // ---------------------------------------------------------------- pular

        // Solta tudo o que esperava o jogador e deixa a cena pronta para o atalho.
        void Acelerar()
        {
            entrada.Mirar(null);
            esperaToque = esperaEscolha = null;
            escolhidas.Clear();
            Botoes();
            Dica(string.Empty, string.Empty);
            brilho.Escurecer(0f);
            raios.Limpar();
            escuridao.Ja(0f);
            visivelAchou.Ja(0f);
            Procurando = false;
            BotaoPular(T("Mostrar tudo"));
            visivelCabecalho.Ir(1f, 200f, Curva.Suave);
        }

        async Awaitable UmDepressa(CancellationToken sinal)
        {
            Acelerar();
            var esta = naCena[0];
            if (!Grande(0).Visivel)
            {
                if (Estado < EstadoAbertura.PackOpening)
                    Ir(EstadoAbertura.PackOpening);
                esta.Firmar();
                if (esta.Rasgo.Estado != Rasgo.Situacao.Aberto)
                {
                    esta.Rasgo.Sozinho(240f);
                    await RasgosOuTudo(sinal);
                }
                await Saem(esta, 0.45f, sinal);
            }
            else
            {
                esta.Apagar(150f);
                for (var j = 0; j < pacote.cartas; j++)
                {
                    var carta = Grande(j);
                    carta.Raiz.gameObject.SetActive(true);
                    carta.Suspense(false);
                    carta.Tremer(false);
                    Assentar(carta);
                    carta.Ir(Lugar(j), Tamanho, 200f);
                    if (!carta.Vista)
                        continue;
                    carta.MostrarLegenda();
                    Repousar(carta, config.De(carta.Dados.RaridadeId));
                }
            }
            Ir(EstadoAbertura.CardFlip);
            for (var j = 0; j < pacote.cartas; j++)
                if (!Grande(j).Vista)
                    await Virar(j, true, sinal);
            Ir(EstadoAbertura.ResultPresentation);
            ceuVivo.Correr(false, 400f);
        }

        async Awaitable RasgosOuTudo(CancellationToken sinal)
        {
            while (!tudo && naCena.Any(x => x.Visivel && x.Rasgo.Estado != Rasgo.Situacao.Aberto))
                await Esperar(16f, sinal);
            foreach (var x in naCena.Where(x => x.Visivel && x.Rasgo.Estado != Rasgo.Situacao.Aberto))
                x.Rasgo.Completar();
        }

        void PrepararPequena(int i)
        {
            var carta = pacotes[i / pacote.cartas].Cartas[i % pacote.cartas];
            pequenas[i].Preparar(carta, economia.De(carta.RaridadeId), Ordem(carta.RaridadeId) >= OrdemAlta, Calmo);
        }

        /// <summary>
        /// Todas as cartas na grade, em ate 5 linhas: cada linha leva um pacote, ou dois lado a lado. Os pacotes fechados entram em fila, se juntam no centro e rasgam de uma vez; todas as cartas
        /// saem dali viradas para baixo e so viram depois que a ultima chega. Quem ja abriu os pacotes um por um ve as cartas sairem abertas.
        /// </summary>
        async Awaitable Grade(bool vistas, CancellationToken sinal)
        {
            var g = config.pular;
            int n = pacotes.Count, porPacote = pacote.cartas;
            Acelerar();
            Ir(EstadoAbertura.ResultPresentation);
            fila.gameObject.SetActive(false);
            var total = n * porPacote;
            var saiuDoAtual = atual < n && Grande(0).Visivel;
            LimparCena();
            // As imagens carregam durante a cena dos pacotes; as cartas so aparecem depois.
            for (var i = 0; i < total; i++)
            {
                PrepararPequena(i);
                pequenas[i].Raiz.gameObject.SetActive(false);
            }

            var faltam = Enumerable.Range(0, n).Where(i => !vistas && (i > atual || i == atual && !saiuDoAtual)).ToList();
            var centro = new Vector2(960f, g.pacoteCentroY);
            if (faltam.Count > 0)
            {
                Ir(EstadoAbertura.PackOpening);
                titulo.text = faltam.Count == 1 ? T("Abrindo 1 pacote") : T("Abrindo [?] pacotes", faltam.Count);
                float DoMeio(int j) => j - (faltam.Count - 1) / 2f;
                for (var j = 0; j < faltam.Count; j++)
                {
                    naCena[j].Mostrar(centro + new Vector2(1300f + DoMeio(j) * g.pacotePasso, 0f), g.pacoteEscala, CorDaMelhor(faltam[j]), 0f, Calmo);
                    naCena[j].Ir(960f + DoMeio(j) * g.pacotePasso, g.pacoteEscala, g.filaMs, Curva.Carta, j * g.filaIntervaloMs);
                }
                await Esperar(g.filaMs + (faltam.Count - 1) * g.filaIntervaloMs + g.filaPausaMs, sinal);
                if (faltam.Count > 1)
                {
                    // Os de fora chegam por ultimo.
                    for (var j = 0; j < faltam.Count; j++)
                        naCena[j].Ir(960f + DoMeio(j) * g.juntarPassoX, g.juntarEscala, g.juntarMs, Curva.IrEVoltar, Mathf.Abs(DoMeio(j)) * g.juntarIntervaloMs);
                    await Esperar(g.juntarMs + faltam.Count / 2f * g.juntarIntervaloMs, sinal);
                }
                for (var j = 0; j < faltam.Count; j++)
                {
                    naCena[j].Firmar();
                    naCena[j].Tremer();
                }
                await Esperar(g.tremorMs, sinal);
                Soar("rasgo_inicio");
                for (var j = 0; j < faltam.Count; j++)
                    naCena[j].Rasgo.Sozinho(g.rasgoMs);
                await RasgosOuTudo(sinal);
                if (!tudo)
                {
                    brilho.Clarear(config.seguranca.claraoMaximo * 0.6f, Color.white);
                    brilho.Tremer(4f);
                }
                await Esperar(60f, sinal);
            }

            Ir(EstadoAbertura.CardsEmerging);
            Soar("cartas_saem");
            titulo.text = T("[?] cartas", n * porPacote);
            // Cada linha leva um pacote; de 6 pacotes em diante, dois.
            var porLinha = Mathf.CeilToInt(n / 5f);
            int colunas = porLinha * porPacote, linhas = Mathf.CeilToInt(n / (float)porLinha);
            const float entrePacotes = 30f;
            var passoX = Mathf.Min(g.passoX, (1840f - (porLinha - 1) * entrePacotes) / colunas);
            var escala = Mathf.Min(g.cartaLargura, passoX * 0.87f) / config.cartas.largura;
            (int coluna, int linha) Posto(int i) => (i / porPacote % porLinha * porPacote + i % porPacote, i / porPacote / porLinha);
            for (var i = 0; i < total; i++)
            {
                var (coluna, linha) = Posto(i);
                var carta = pequenas[i];
                carta.Raiz.gameObject.SetActive(true);
                carta.Casa = new Vector2(960f + (coluna - (colunas - 1) / 2f) * passoX + (coluna / porPacote - (porLinha - 1) / 2f) * entrePacotes, g.topoY + g.cartaAltura / 2f + linha * g.passoY);
                carta.EscalaCasa = escala;
                if (vistas)
                    carta.AbrirJa();
                carta.Por(centro, escala * 0.6f);
                carta.Ir(carta.Casa, escala, g.voarMs, (linha * 5 + Mathf.Abs(coluna - (colunas - 1) / 2f)) * g.voarIntervaloMs);
            }
            foreach (var x in naCena)
                x.Apagar(260f);
            await Esperar(g.voarMs + ((linhas - 1) * 5 + colunas / 2f) * g.voarIntervaloMs + g.voarPausaMs, sinal);
            if (vistas)
                foreach (var carta in pequenas.Take(total))
                    BrilhoPequeno(carta);

            Ir(EstadoAbertura.CardFlip);
            // Em onda, do canto de cima a esquerda para o de baixo a direita.
            var restam = Enumerable.Range(0, total).OrderBy(i => Posto(i).coluna + Posto(i).linha).Select(i => pequenas[i]).Where(c => !c.Vista).ToList();
            var queridas = restam.Where(c => c.Dados.Procurada).ToList();
            restam.RemoveAll(queridas.Contains);
            foreach (var carta in restam.Where(c => Ordem(c.Dados.RaridadeId) < OrdemAlta).ToList())
            {
                VirarPequena(carta);
                await Esperar(g.viradaIntervaloMs, sinal);
            }
            var altas = restam.Where(c => Ordem(c.Dados.RaridadeId) >= OrdemAlta).OrderBy(c => Ordem(c.Dados.RaridadeId)).ToList();
            foreach (var carta in altas)
            {
                var melhor = carta == altas[altas.Count - 1];
                if (!tudo)
                {
                    carta.Suspense(true);
                    await Esperar(melhor ? g.melhorEsperaMs : g.altasIntervaloMs * 0.55f, sinal);
                }
                VirarPequena(carta);
                var r = config.De(carta.Dados.RaridadeId);
                if (!tudo)
                {
                    brilho.Clarear(r.clarao, Pincel.Cor(r.cor));
                    brilho.Tremer(r.tremorPx * 0.6f);
                }
                await Esperar(g.altasIntervaloMs * 0.45f, sinal);
            }
            // A que o jogador procurava fica para o fim. Com varias copias, a cena grande e uma so; as outras viram antes, no lugar delas.
            foreach (var carta in queridas)
                if (tudo || jaComemorou || carta != queridas[queridas.Count - 1])
                {
                    VirarPequena(carta);
                    await Esperar(g.altasIntervaloMs * 0.45f, sinal);
                }
                else
                    await Comemorar(carta, sinal);
            await Esperar(restam.Count > 0 ? 350f : 0f, sinal);
            Ir(EstadoAbertura.ResultPresentation);
            ceuVivo.Correr(false, 400f);
        }

        void VirarPequena(CartaAbertura carta)
        {
            Soar("virar");
            carta.Virar(config.pular.viradaMs);
            carta.MostrarLegenda();
            carta.Vista = true;
            BrilhoPequeno(carta);
            if (!Calmo && !tudo)
                particulas.Estourar(config.De(carta.Dados.RaridadeId).particulas, carta.Casa, Ordem(carta.Dados.RaridadeId) >= OrdemAlta ? 0.42f : 0.2f);
        }

        // Na grade, a comum nao tem luz nenhuma, a rara e a super tem so o contorno e da ultra para cima ha brilho, que nao passa para tras das vizinhas. So a procurada brilha longe.
        void BrilhoPequeno(CartaAbertura carta)
        {
            var r = config.De(carta.Dados.Procurada ? config.procurada.brilhoDe : carta.Dados.RaridadeId);
            if (Ordem(r.id) < OrdemAlta || carta.Halo != null)
                return;
            carta.Halo = brilho.Pegar(r);
            var tamanho = (carta.Dados.Procurada ? config.pular.brilhoProcurada : config.pular.brilhoTamanho) * r.brilhoTamanho / 900f;
            carta.Halo?.Acender(carta.Casa, tamanho, tamanho * 0.3f, 0.85f, 360f);
        }

        // ---------------------------------------------------------------- resumo, textos e botoes

        void Resumo()
        {
            Ir(EstadoAbertura.Finished);
            fim = null;
            esperaRasgo = esperaBotao = esperaToque = esperaEscolha = null;
            escuridao.Ja(0f);
            raios.Limpar();
            ceuVivo.Correr(false, 400f);
            entrada.Mirar(null);
            Dica(string.Empty, string.Empty);
            fila.gameObject.SetActive(false);
            brilho.Escurecer(0f);
            BotaoPular(null);
            visivelCabecalho.Ir(1f, 200f, Curva.Suave);
            foreach (var x in naCena)
                x.Apagar(150f);
            if (tudo)
            {
                foreach (var carta in Cartas)
                    if (carta.Visivel)
                        carta.Assentar();
                foreach (var x in naCena)
                    x.Esconder();
                brilho.Assentar();
                particulas.Limpar();
            }
            var todas = pacotes.SelectMany(x => x.Cartas).ToList();
            var novas = todas.Count(c => c.Nova);
            var melhor = todas.Aggregate((a, b) => Ordem(b.RaridadeId) > Ordem(a.RaridadeId) ? b : a);
            visivelAchou.Ja(0f);
            var queridas = todas.Where(c => c.Procurada).ToList();
            if (queridas.Count > 0)
            {
                var nome = banco.De(queridas[0].CartaId).Nome;
                titulo.text = queridas.Count == 1 ? T("Saiu a carta que você queria: [?]!", nome) : T("Saiu [?]x a carta que você queria: [?]!", queridas.Count, nome);
                Evidenciar();
            }
            else
                titulo.text = (NomeProcurada.Length > 0 ? T("Desta vez não saiu: [?]", NomeProcurada) + ". " : string.Empty) + (novas == 0 ? T("Nenhuma carta nova") : novas == 1 ? T("1 carta nova") : T("[?] cartas novas", novas)) + ". "
                + T("Melhor: [?], [?]", banco.De(melhor.CartaId).Nome, economia.De(melhor.RaridadeId).nome);
            if (queridas.Count == 0 && NomeProcurada.Length > 0)
                titulo.color = Pincel.Cor(config.procurada.corFalta);
            BotoesDoResumo();
        }

        // Quem pula precisa bater o olho e saber se conseguiu: as outras cartas escurecem e a procurada fica maior, na frente, com contorno dourado.
        void Evidenciar()
        {
            var q = config.procurada;
            var cor = Pincel.Cor(q.cor);
            var naGrade = Cartas == pequenas;
            var achadas = Cartas.Where(c => c.Visivel && c.Dados.Procurada).ToList();
            foreach (var carta in achadas)
            {
                var vezes = !naGrade ? q.resumoEscala : achadas.Count > 1 ? q.resumoEscalaRepetida : q.resumoEscalaGrade;
                // Perto da borda, a carta maior nao pode cobrir o titulo nem os botoes.
                if (naGrade)
                    carta.Casa = new Vector2(carta.Casa.x, Mathf.Clamp(carta.Casa.y, 100f + config.pular.cartaAltura * vezes / 2f, 960f - config.pular.cartaAltura * vezes / 2f));
                var escala = carta.EscalaCasa * vezes;
                carta.Raiz.SetParent(camadaCartaTopo, false);
                carta.Evidenciar(cor);
                carta.Ir(carta.Casa, escala, Calmo ? 0f : q.voltarMs);
                var r = config.De(q.brilhoDe);
                carta.Halo ??= brilho.Pegar(r);
                carta.Halo?.Raiz.SetParent(camadaBrilhoTopo, false);
                carta.Halo?.Ir(carta.Casa, naGrade ? config.pular.brilhoProcurada * r.brilhoTamanho / 900f * vezes : r.brilhoTamanho * config.repouso.escala * escala, 1f, q.voltarMs);
            }
            brilho.Escurecer(q.resumoEscurecer);
            (titulo.color, titulo.fontSize) = (cor, q.resumoTexto);
            Evidenciada = achadas.Count > 0;
        }

        void BotoesDoResumo()
        {
            var preco = (long)pacote.precoPadrao * pacotes.Count;
            var pode = moedas >= preco;
            var rotulo = T("Abrir mais [?]", pacotes.Count);
            var valor = Moedas.Exato(preco);
            var largura = p.Largura(rotulo, 20f, true) + p.Largura(valor, 20f, true) + 96f;
            var lista = new List<BotaoEditor>();
            rodape.gameObject.SetActive(true);
            p.Limpar(rodape);
            if (excedentes > 0)
                lista.Add(p.Botao(rodape, "excedentes", "botao", 0f, 982f, 54f, "desmontar", excedentes == 1 ? T("Desmontar 1 excedente") : T("Desmontar [?] excedentes", excedentes),
                    () => Pediu?.Invoke("desmontar_excedentes", 0), tamanho: 20f, margem: 22f));
            lista.Add(p.Botao(rodape, "concluir", "botao", 0f, 982f, 54f, null, T("Concluir"), () => Pediu?.Invoke("concluir", 0), tamanho: 20f, margem: 22f));
            var mais = p.Vazio(rodape, "mais", "primario", 0f, 982f, largura, 54f, () => Pediu?.Invoke("abrir", pacotes.Count), pode);
            PacotesTela.ComMoeda(p, mais, largura, 54f, rotulo, valor, 20f, 34f, pode);
            lista.Add(mais);
            Botoes(lista.ToArray());
            Focar(lista.Count - 2);
        }

        // Poe os botoes lado a lado, no meio. Sem nenhum, limpa o rodape.
        void Botoes(params BotaoEditor[] novos)
        {
            botoes.Clear();
            foco = -1;
            if (novos.Length == 0)
                p.Limpar(rodape);
            botoes.AddRange(novos);
            var x = (1920f - novos.Sum(b => ((RectTransform)b.transform).sizeDelta.x) - (novos.Length - 1) * 18f) / 2f;
            foreach (var botao in novos)
            {
                var rect = (RectTransform)botao.transform;
                rect.anchoredPosition = new Vector2(x, rect.anchoredPosition.y);
                x += rect.sizeDelta.x + 18f;
            }
        }

        void BotaoPular(string rotulo)
        {
            if (botaoPular != null)
            {
                botaoPular.transform.SetParent(null, false);
                if (Application.isPlaying) Destroy(botaoPular.gameObject); else DestroyImmediate(botaoPular.gameObject);
                botaoPular = null;
            }
            if (rotulo == null)
                return;
            // Encosta na margem direita; a largura acompanha o texto.
            var b = config.pular.botao;
            botaoPular = p.Botao(camadaTextos, "pular", "botao", b.x, b.y, b.altura, "pular", rotulo, Pular);
            var rect = (RectTransform)botaoPular.transform;
            rect.anchoredPosition = new Vector2(b.x + b.largura - rect.sizeDelta.x, rect.anchoredPosition.y);
        }

        void Dica(string principal, string menor, bool noMeio = false)
        {
            dica.rectTransform.anchoredPosition = new Vector2(0f, -972f);
            dica.text = principal;
            dicaMenor.text = menor;
            dicaMenor.rectTransform.anchoredPosition = new Vector2(0f, noMeio ? -976f : -1006f);
        }

        void Fila(bool abriuEste)
        {
            fila.gameObject.SetActive(pacotes.Count > 1);
            if (pacotes.Count == 1)
                return;
            var x = (1920f - pacotes.Count * 32f - (pacotes.Count - 1) * 12f) / 2f + 16f;
            for (var i = 0; i < miniaturas.Count; i++, x += 44f)
            {
                var (imagem, luz) = miniaturas[i];
                var usado = i < pacotes.Count;
                bool aberto = usado && (i < atual || i == atual && abriuEste), este = i == atual && !abriuEste;
                imagem.enabled = usado;
                luz.enabled = aberto;
                if (!usado)
                    continue;
                if (aberto)
                {
                    luz.color = CorDaMelhor(i);
                    luz.rectTransform.anchoredPosition = new Vector2(x - luz.rectTransform.sizeDelta.x / 2f, luz.rectTransform.anchoredPosition.y);
                }
                imagem.uvRect = new Rect(aberto ? 0.25f : 0.5f, 0f, 0.25f, 1f);
                imagem.color = new Color(1f, 1f, 1f, aberto ? 0.9f : este ? 1f : 0.55f);
                imagem.rectTransform.pivot = Vector2.one / 2f;
                imagem.rectTransform.anchoredPosition = new Vector2(x, -23f);
                imagem.rectTransform.localScale = Vector3.one * (este ? 1.25f : 1f);
            }
        }

        // Tira da cena cartas, pacotes e luzes. Os textos continuam.
        void LimparCena()
        {
            // A carta procurada termina o resumo na camada da frente, com o brilho dela.
            foreach (var carta in grandes.Concat(pequenas))
            {
                Assentar(carta);
                carta.Guardar();
            }
            foreach (var x in naCena)
                x.Esconder();
            brilho.Limpar();
            esperaRasgo = null;
        }

        void Limpar()
        {
            LimparCena();
            particulas.Limpar();
            raios.Limpar();
            ceuVivo.Limpar();
            escuridao.Ja(0f);
            esperaToque = esperaEscolha = null;
            escolhidas.Clear();
            Botoes();
            BotaoPular(null);
            Dica(string.Empty, string.Empty);
            titulo.text = string.Empty;
            (titulo.color, titulo.fontSize, Evidenciada) = (p.Do("texto"), 30f, false);
            fila.gameObject.SetActive(false);
            visivelCabecalho.Ja(1f);
            cabecalho.alpha = 1f;
        }

        // ---------------------------------------------------------------- mostruario do editor

#if UNITY_EDITOR
        /// <summary>O que ficou preso na cena depois do resumo. Vazio quando esta tudo certo.</summary>
        public string Sobras()
        {
            var lista = new List<string>();
            if (naCena.Any(x => x.Visivel)) lista.Add("pacote");
            if (brilho.Sombra > 0.003f && !Evidenciada) lista.Add("cena escura");
            if (brilho.Tremendo || tremido.anchoredPosition != Vector2.zero) lista.Add("tremor");
            if (brilho.Clareando > 0.003f) lista.Add("clarao");
            if (camadaBrilhoTopo.childCount + camadaCartaTopo.childCount > 0 && !Evidenciada) lista.Add("destaque");
            if (particulas.Total > 0) lista.Add("particulas");
            if (relogio.Pendentes > 0) lista.Add("espera");
            if (botaoPular != null) lista.Add("botao Pular");
            if (cabecalho.alpha < 0.999f) lista.Add("titulo apagado");
            for (var i = 0; i < Cartas.Count; i++)
                if (Cartas[i].Visivel && Vector2.Distance(Cartas[i].Pos, Cartas == pequenas ? Cartas[i].Casa : Lugar(i)) > 0.5f)
                    lista.Add("carta " + i + " fora do lugar");
            return string.Join(", ", lista);
        }

        /// <summary>As dez raridades lado a lado, so para o teste do editor.</summary>
        public void Mostruario(EconomiaCartas.Pacote novoPacote, IReadOnlyList<CartaRevelada> dez, IBancoCartas novoBanco, IContextoEditor novoContexto)
        {
            Interromper();
            (pacote, banco, contexto, pacotes) = (novoPacote, novoBanco, novoContexto, new[] { new PacoteAberto(dez) });
            gameObject.SetActive(true);
            if (p == null)
                Montar();
            Limpar();
            brilho.Calmo = Calmo;
            while (grandes.Count < dez.Count)
                grandes.Add(new CartaAbertura(pecas, p, contexto, camadaCartas, false));
            var chances = economia.Chances(pacote, false);
            for (var i = 0; i < dez.Count; i++)
            {
                const float escala = 0.62f;
                var r = config.De(dez[i].RaridadeId);
                var lugar = new Vector2(960f + (i % 5 - 2) * 350f, i < 5 ? 300f : 710f);
                grandes[i].Preparar(dez[i], economia.De(r.id), true, Calmo, T("[?] por carta", PacotesTela.Porcento(chances[Ordem(r.id)].chance)));
                grandes[i].Por(lugar, escala);
                grandes[i].AbrirJa();
                (grandes[i].Casa, grandes[i].EscalaCasa) = (lugar, escala);
                grandes[i].Halo = brilho.Pegar(r);
                grandes[i].Halo?.Acender(lugar, r.brilhoTamanho * escala * 0.72f, r.brilhoTamanho * escala * 0.72f, r.brilhoOpacidade, 0f);
            }
            titulo.text = T("Brilho de cada raridade. Clique em uma carta para ver a virada");
            Botoes(p.Botao(rodape, "fechar", "botao", 0f, 982f, 54f, null, T("Fechar"), () => Pediu?.Invoke("concluir", 0), tamanho: 20f, margem: 22f));
            Focar(0);
            Ir(EstadoAbertura.Finished);
            fim = pulo = new CancellationTokenSource();
            entrada.Clicou -= Repetir;
            entrada.Clicou += Repetir;
        }

        /// <summary>No mostruario, repete a virada da carta clicada. Um clique durante a virada adianta.</summary>
        public async void Repetir(Vector2 ponto)
        {
            if (fim == null || grandes.Count(c => c.Visivel) != config.raridades.Count)
                return;
            if (relogio.Pendentes > 0)
            {
                relogio.Adiantar();
                return;
            }
            var qual = grandes.FindIndex(c => Mathf.Abs(c.Casa.x - ponto.x) < config.cartas.largura * c.EscalaCasa / 2f && Mathf.Abs(c.Casa.y - ponto.y) < config.cartas.altura * c.EscalaCasa / 2f);
            if (qual < 0)
                return;
            var carta = grandes[qual];
            var sinal = fim.Token;
            carta.Halo?.Guardar();
            carta.Preparar(carta.Dados, economia.De(carta.Dados.RaridadeId), true, Calmo, string.Empty);
            try
            {
                await Esperar(260f, sinal);
                await Virar(qual, false, sinal);
            }
            catch (OperationCanceledException) { }
        }
#endif
    }
}
