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
    public enum EstadoAbertura { Vitrine, AguardandoRasgo, Rasgando, SaindoCartas, Virando, FimPacote, PuloRasgo, PuloCartas, PuloVirada, Resumo }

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
        TextMeshProUGUI titulo, dica, dicaMenor;
        BotaoEditor botaoPular;
        EntradaRasgo entrada;
        BrilhoRaridade brilho;
        ParticulasUI.Grupo particulas;
        readonly List<PacoteNaCena> naCena = new List<PacoteNaCena>();
        readonly List<CartaAbertura> grandes = new List<CartaAbertura>(), pequenas = new List<CartaAbertura>();
        readonly List<(Image imagem, Image luz)> miniaturas = new List<(Image, Image)>();
        readonly List<BotaoEditor> botoes = new List<BotaoEditor>();
        readonly Relogio relogio = new Relogio();
        Valor visivelCabecalho;
        int foco = -1;

        CancellationTokenSource pulo, fim;
        Relogio.Espera esperaRasgo, esperaBotao;
        bool rapido, tudo;
        int atual;

        public EstadoAbertura Estado { get; private set; }
        /// <summary>1 e o normal. So o teste muda.</summary>
        public float Velocidade { get; set; } = 1f;
        /// <summary>Movimento reduzido: sem tremor, particulas, clarao, giro nem voo de cartas. O rasgo, a virada e as cores continuam.</summary>
        public bool Calmo { get; set; } = MovimentoReduzido.Ligado;

        /// <summary>abrir (quantidade), desmontar_excedentes, concluir.</summary>
        public event Action<string, int> Pediu;
        /// <summary>Momento do som e intensidade de 0 a 1.</summary>
        public event Action<string, float> Tocar;

        public IReadOnlyList<CartaAbertura> Cartas => pacotes == null ? Array.Empty<CartaAbertura>() : pequenas.Any(c => c.Visivel) ? pequenas : grandes;
        public PacoteNaCena PacoteAtual => naCena.Count == 0 ? null : naCena[0];
        public EntradaRasgo Entrada => entrada;
        public BrilhoRaridade Brilho => brilho;
        public int Pacote => atual;

        /// <summary>Momentos que podem ter som.</summary>
        public static IEnumerable<string> Momentos(AberturaConfig config) =>
            new[] { "rasgo_inicio", "rasgo_continuo", "rasgo_fim", "cartas_saem", "virar", "suspense" }.Concat(config.raridades.Select(r => "revela_" + r.id)).Append("pular");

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

            // De tras para a frente.
            tremido = Camada(palco, "tremido");
            camadaAtras = Camada(tremido, "interior");
            camadaBrilhos = Camada(tremido, "brilhos");
            camadaCartas = Camada(tremido, "cartas");
            var escuro = Cobrir(Camada(tremido, "escuro"), Color.clear);
            camadaBrilhoTopo = Camada(tremido, "brilho_destaque");
            camadaCartaTopo = Camada(tremido, "carta_destaque");
            camadaPacotes = Camada(palco, "pacotes");
            var camadaParticulas = Camada(palco, "particulas");
            var clarao = Cobrir(Camada(palco, "clarao"), Color.clear);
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
            rodape = p.Caixa(camadaTextos, "rodape", 0f, 0f, 1920f, 1080f);

            naCena.Clear();
            grandes.Clear();
            pequenas.Clear();
            miniaturas.Clear();
            Novo();
            entrada.Comecou += () => { Ir(EstadoAbertura.Rasgando); Soar("rasgo_inicio"); Dica(T("Continue até a outra ponta"), string.Empty); };
            entrada.Clicou += _ => Adiantar();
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
                    miniaturas.Add((p.Imagem(fila, "pacote/" + pacote.id, 0f, 0f, 32f, 46f), luz));
                }
            }
            brilho.Reservar(pacotes.Count == 1 ? pacote.cartas : Mathf.Max(pacote.cartas, pacotes.Sum(x => x.Cartas.Count(c => Ordem(c.RaridadeId) >= OrdemAlta))));
        }

        // ---------------------------------------------------------------- comandos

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
            brilho.Calmo = Calmo;
            (rapido, tudo, atual) = (false, false, 0);
            pulo = new CancellationTokenSource();
            fim = new CancellationTokenSource();
            BotaoPular(T("Pular"));
            // As imagens das 50 cartas comecam a carregar enquanto o jogador rasga o primeiro pacote.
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
            if (Estado == EstadoAbertura.Resumo)
                BotoesDoResumo();
        }

        /// <summary>Fecha em qualquer momento. As cartas ja estao na colecao.</summary>
        public void Fechar()
        {
            Interromper();
            if (p != null)
                Limpar();
            Ir(EstadoAbertura.Vitrine);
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

        /// <summary>O clique da cena: termina so a espera atual da virada.</summary>
        public void Adiantar()
        {
            if (Estado == EstadoAbertura.Virando)
                relogio.Adiantar();
        }

        /// <summary>Primeira vez: abre e vira o que falta depressa. De novo: mostra tudo na hora.</summary>
        public void Pular()
        {
            if (Estado == EstadoAbertura.Vitrine || Estado == EstadoAbertura.Resumo || fim == null)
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
            else if ((Estado == EstadoAbertura.AguardandoRasgo || Estado == EstadoAbertura.Rasgando) && !rapido)
            {
                if (Estado == EstadoAbertura.AguardandoRasgo)
                {
                    Ir(EstadoAbertura.Rasgando);
                    Soar("rasgo_inicio");
                }
                entrada.Mirar(null);
                PacoteAtual.Rasgo.Sozinho(config.rasgo.automaticoMs);
            }
            else
                Adiantar();
        }

        /// <summary>Esc ou o botao de voltar do controle.</summary>
        public void Voltar()
        {
            if (Estado == EstadoAbertura.Resumo)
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
            if (Estado == EstadoAbertura.Rasgando)
                Soar("rasgo_continuo", Mathf.Clamp01(entrada.Velocidade / config.rasgo.velocidadeMaxima));
            for (var i = 0; i < grandes.Count; i++)
                grandes[i].Avancar(ms);
            for (var i = 0; i < pequenas.Count; i++)
                pequenas[i].Avancar(ms);
            brilho.Avancar(ms);
            particulas.Avancar(ms);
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

        void Ir(EstadoAbertura estado) => Estado = estado;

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
            var dados = config.pacote;
            var esta = naCena[0];
            esta.Mostrar(new Vector2(dados.centroX, dados.centroY), dados.escala, CorDaMelhor(atual), dados.entradaMs, Calmo);
            esta.Guia = true;
            for (var j = 0; j < pacote.cartas; j++)
            {
                PrepararGrande(j);
                Grande(j).Raiz.gameObject.SetActive(false);
            }
            entrada.Mirar(esta);
            Ir(EstadoAbertura.AguardandoRasgo);
            Dica(entrada.Toque ? T("Passe o dedo de uma ponta à outra para rasgar") : T("Passe o mouse de uma ponta à outra para rasgar"), Gamepad.current != null && Keyboard.current == null ? T("Ou aperte o botão principal") : T("Ou aperte Espaço"));
            await Rasgos(sinal);
            entrada.Mirar(null);
            Dica(string.Empty, string.Empty);
            await SaemCartas(esta, 1f, sinal);
            Ir(EstadoAbertura.Virando);
            Dica(string.Empty, T("Clique para adiantar"), true);
            for (var j = 0; j < pacote.cartas; j++)
                await Virar(j, false, sinal);
            Dica(string.Empty, string.Empty);
        }

        void PrepararGrande(int j)
        {
            var carta = pacotes[atual].Cartas[j];
            Grande(j).Preparar(carta, economia.De(carta.RaridadeId), true, Calmo);
            Grande(j).Raiz.SetParent(camadaCartas, false);
            (Grande(j).Casa, Grande(j).EscalaCasa) = (Lugar(j), 1f);
        }

        Vector2 Lugar(int j)
        {
            var c = config.cartas;
            return new Vector2(960f + (j - (pacote.cartas - 1) / 2f) * (c.largura + c.espaco), c.centroY);
        }

        async Awaitable SaemCartas(PacoteNaCena de, float ritmo, CancellationToken sinal)
        {
            Ir(EstadoAbertura.SaindoCartas);
            Soar("cartas_saem");
            var s = config.saida;
            visivelCabecalho.Ir(0f, 200f, Curva.Suave);
            de.Tremer();
            await Esperar(s.luzMs * ritmo, sinal);
            const float escala = 0.94f;
            for (var j = 0; j < pacote.cartas; j++)
            {
                var carta = Grande(j);
                carta.Raiz.gameObject.SetActive(true);
                carta.Por(new Vector2(de.Centro.x + (j - 2) * 3f, de.Centro.y + 30f - j * 2f), escala);
                carta.Ir(new Vector2(de.Centro.x + (j - 2) * 4f, de.Centro.y + 30f - s.subirPx - j * 2f), escala, s.subirMs * ritmo, j * 18f * ritmo);
            }
            await Esperar(s.subirMs * ritmo, sinal);
            de.Cair(s.corpoDescerMs * ritmo);
            await Esperar(s.corpoDescerMs * 0.45f * ritmo, sinal);
            for (var j = 0; j < pacote.cartas; j++)
                Grande(j).Ir(Lugar(j), 1f, s.abrirLequeMs * ritmo, j * s.intervaloMs * ritmo);
            visivelCabecalho.Ir(1f, 200f, Curva.Suave);
            await Esperar((s.abrirLequeMs + (pacote.cartas - 1) * s.intervaloMs) * ritmo, sinal);
        }

        async Awaitable Virar(int j, bool depressa, CancellationToken sinal)
        {
            var carta = Grande(j);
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
            Ir(EstadoAbertura.FimPacote);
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
            for (var j = 0; j < pacote.cartas; j++)
            {
                Grande(j).Ir(new Vector2(300f + j * 20f, 1250f), 0.4f, 300f, j * 25f, Curva.Sair, -20f);
                Grande(j).Halo?.Apagar();
            }
            await Esperar(260f, sinal);
        }

        // ---------------------------------------------------------------- pular

        async Awaitable UmDepressa(CancellationToken sinal)
        {
            entrada.Mirar(null);
            Dica(string.Empty, string.Empty);
            brilho.Escurecer(0f);
            BotaoPular(T("Mostrar tudo"));
            visivelCabecalho.Ir(1f, 200f, Curva.Suave);
            var esta = naCena[0];
            if (!Grande(0).Visivel)
            {
                Ir(EstadoAbertura.PuloRasgo);
                if (esta.Rasgo.Estado != Rasgo.Situacao.Aberto)
                {
                    esta.Rasgo.Sozinho(240f);
                    await RasgosOuTudo(sinal);
                }
                await SaemCartas(esta, 0.5f, sinal);
            }
            else
            {
                esta.Apagar(150f);
                for (var j = 0; j < pacote.cartas; j++)
                {
                    Grande(j).Suspense(false);
                    Assentar(Grande(j));
                    Grande(j).Ir(Lugar(j), 1f, 200f);
                    if (Grande(j).Vista && Grande(j).Halo != null)
                    {
                        var r = config.De(Grande(j).Dados.RaridadeId);
                        Grande(j).Halo.Ir(Lugar(j), r.brilhoTamanho * config.repouso.escala, r.brilhoOpacidade * config.repouso.opacidade, 200f);
                    }
                }
            }
            Ir(EstadoAbertura.PuloVirada);
            for (var j = 0; j < pacote.cartas; j++)
                if (!Grande(j).Vista)
                    await Virar(j, true, sinal);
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

        /// <summary>Todas as cartas na grade: cada coluna e um pacote. As que o jogador ja viu entram abertas.</summary>
        async Awaitable Grade(bool vistas, CancellationToken sinal)
        {
            var g = config.pular;
            int n = pacotes.Count, porPacote = pacote.cartas;
            entrada.Mirar(null);
            Dica(string.Empty, string.Empty);
            Botoes();
            BotaoPular(T("Mostrar tudo"));
            fila.gameObject.SetActive(false);
            visivelCabecalho.Ir(1f, 200f, Curva.Suave);
            // O que o jogador ja viu: os pacotes anteriores inteiros e as cartas viradas do atual.
            var jaVista = new bool[n * porPacote];
            for (var i = 0; i < jaVista.Length; i++)
                jaVista[i] = vistas || i / porPacote < atual || i / porPacote == atual && Grande(i % porPacote).Vista;
            var saiuDoAtual = atual < n && Grande(0).Visivel;
            LimparCena();

            var faltam = Enumerable.Range(0, n).Where(i => !vistas && (i > atual || i == atual && !saiuDoAtual)).ToList();
            var origem = new Vector2?[n];
            if (faltam.Count > 0)
            {
                Ir(EstadoAbertura.PuloRasgo);
                titulo.text = faltam.Count == 1 ? T("Abrindo 1 pacote") : T("Abrindo [?] pacotes", faltam.Count);
                for (var j = 0; j < faltam.Count; j++)
                {
                    origem[faltam[j]] = new Vector2(960f + (j - (faltam.Count - 1) / 2f) * g.pacotePasso, g.pacoteCentroY);
                    naCena[j].Mostrar(origem[faltam[j]].Value, g.pacoteEscala, CorDaMelhor(faltam[j]), 160f, Calmo);
                }
                await Esperar(200f, sinal);
                var cada = g.rasgoMs / faltam.Count;
                Soar("rasgo_inicio");
                for (var j = 0; j < faltam.Count; j++)
                    naCena[j].Rasgo.Sozinho(cada * 1.15f, j * cada);
                await RasgosOuTudo(sinal);
                await Esperar(140f, sinal);
            }

            Ir(EstadoAbertura.PuloCartas);
            Soar("cartas_saem");
            titulo.text = T("[?] cartas", n * porPacote);
            var escala = g.cartaLargura / config.cartas.largura;
            for (var i = 0; i < jaVista.Length; i++)
            {
                int coluna = i / porPacote, linha = i % porPacote;
                var carta = pequenas[i];
                PrepararPequena(i);
                carta.Casa = new Vector2(960f + (coluna - (n - 1) / 2f) * g.passoX, g.topoY + g.cartaAltura / 2f + linha * g.passoY);
                carta.EscalaCasa = escala;
                if (jaVista[i])
                    carta.AbrirJa();
                carta.Por(origem[coluna] ?? (jaVista[i] ? carta.Casa : new Vector2(960f, config.cartas.centroY)), escala * (jaVista[i] ? 0.7f : 0.6f));
                carta.Ir(carta.Casa, escala, jaVista[i] ? 200f : g.voarMs, jaVista[i] ? 0f : (linha * 5 + Mathf.Abs(coluna - (n - 1) / 2f)) * g.voarIntervaloMs);
            }
            foreach (var x in naCena)
                x.Apagar(260f);
            await Esperar(vistas ? 200f : g.voarMs + 30f * g.voarIntervaloMs, sinal);
            for (var i = 0; i < jaVista.Length; i++)
                if (jaVista[i])
                    BrilhoPequeno(pequenas[i]);

            Ir(EstadoAbertura.PuloVirada);
            var restam = pequenas.Take(jaVista.Length).Where(c => !c.Vista).ToList();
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
            await Esperar(restam.Count > 0 ? 350f : 0f, sinal);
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

        // Na grade, o brilho so aparece da raridade alta para cima.
        void BrilhoPequeno(CartaAbertura carta)
        {
            var r = config.De(carta.Dados.RaridadeId);
            if (Ordem(r.id) < OrdemAlta || carta.Halo != null)
                return;
            carta.Halo = brilho.Pegar(r);
            var tamanho = config.pular.brilhoTamanho * r.brilhoTamanho / 900f;
            carta.Halo?.Acender(carta.Casa, tamanho, tamanho * 0.3f, 0.85f, 360f);
        }

        // ---------------------------------------------------------------- resumo, textos e botoes

        void Resumo()
        {
            Ir(EstadoAbertura.Resumo);
            fim = null;
            esperaRasgo = esperaBotao = null;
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
            titulo.text = (novas == 0 ? T("Nenhuma carta nova") : novas == 1 ? T("1 carta nova") : T("[?] cartas novas", novas)) + ". "
                + T("Melhor: [?], [?]", banco.De(melhor.CartaId).Nome, economia.De(melhor.RaridadeId).nome);
            BotoesDoResumo();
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
                imagem.sprite = pecas[aberto ? "pacote_aurora_corpo" : "pacote/" + pacote.id];
                imagem.color = new Color(1f, 1f, 1f, aberto ? 0.9f : este ? 1f : 0.55f);
                imagem.rectTransform.pivot = Vector2.one / 2f;
                imagem.rectTransform.anchoredPosition = new Vector2(x, -23f);
                imagem.rectTransform.localScale = Vector3.one * (este ? 1.25f : 1f);
            }
        }

        // Tira da cena cartas, pacotes e luzes. Os textos continuam.
        void LimparCena()
        {
            foreach (var carta in grandes.Concat(pequenas))
            {
                carta.Raiz.SetParent(camadaCartas, false);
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
            Botoes();
            BotaoPular(null);
            Dica(string.Empty, string.Empty);
            titulo.text = string.Empty;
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
            if (brilho.Sombra > 0.003f) lista.Add("cena escura");
            if (brilho.Tremendo || tremido.anchoredPosition != Vector2.zero) lista.Add("tremor");
            if (brilho.Clareando > 0.003f) lista.Add("clarao");
            if (camadaBrilhoTopo.childCount + camadaCartaTopo.childCount > 0) lista.Add("destaque");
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
            Ir(EstadoAbertura.Resumo);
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
