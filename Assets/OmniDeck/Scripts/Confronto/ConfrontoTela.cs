using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using OmniDeck.Decks;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OmniDeck.Confronto
{
    public enum EstadoConfronto { Escolha, Confronto, SemResposta, Escolhendo, Contando, Revelando, Efeito, Empate, Vencedor, EscolhendoQuemComeca, OponenteEscolhendo, QuemComeca }

    /// <summary>Quem duela e com que deck, para o texto da tela.</summary>
    public sealed class DadosDoConfronto
    {
        public string Eu, MeuDeck, MinhaCaixa;
        public Oponente Ele;
        /// <summary>Deck trocado do oponente. Nulo: o dele.</summary>
        public string DeckDele;
        public RegrasDoDuelo Regras;
        /// <summary>Opcao AutoRPS: o jogo escolhe a jogada.</summary>
        public bool EscolherSozinho;
    }

    /// <summary>
    /// Do botao Duelar ate o duelo abrir. As mensagens do servidor podem chegar a qualquer momento: cada uma so liga um sinal,
    /// e o roteiro as le quando a animacao permite.
    /// </summary>
    public sealed partial class ConfrontoTela : MonoBehaviour
    {
        static readonly string[] Jogadas = { "pedra", "papel", "tesoura" };

        Pincel p;
        EscolhaTela escolha;
        ConfrontoConfig config;
        DadosDoConfronto dados;
        Func<string, object[], string> traduzir;
        readonly Relogio relogio = new Relogio();
        readonly Animacoes animacoes = new Animacoes();
        CancellationTokenSource fechar;
        NavegacaoFoco foco;

        // Sinais do servidor, na ordem em que o protocolo os manda.
        bool pediuMao, pediuOrdem;
        (int minha, int dele)? resultado;
        bool? comecaEu;
        string falha;

        public EstadoConfronto Estado { get; private set; }
        public bool Aberto => fechar != null;
        public bool Calmo { get; set; } = MovimentoReduzido.Ligado;
        public event Action<EstadoConfronto> Mudou;
        /// <summary>Pedra 2, papel 3, tesoura 1.</summary>
        public event Action<int> Jogar;
        public event Action<bool> Ordenar;
        public event Action TentarDeNovo, Sair, AbrirDuelo;
        public event Action<string> Som;
        /// <summary>Jogadas e anuncios da ultima rodada, para os testes.</summary>
        public string UltimaFrase { get; private set; }
        public string FraseDoResultado { get; private set; }
        public (int minha, int dele) UltimoResultado { get; private set; }

        string T(string frase, params object[] valores) => traduzir(frase, valores);
        static Color Cor(string hex) => Pincel.Cor(hex);

        // ---------------------------------------------------------------- servidor

        public void ChegouMao() => pediuMao = true;
        public void ChegouOrdem() => pediuOrdem = true;
        public void ChegouResultado(int minha, int dele) => resultado = (minha, dele);
        public void ChegouInicio(bool euComeco) => comecaEu = euComeco;
        public void Falhar(string motivo) => falha ??= motivo;

        // ---------------------------------------------------------------- entrada e saida

        public static ConfrontoTela Criar(EscolhaTela escolha, Func<string, object[], string> traduzir)
        {
            var rect = (RectTransform)new GameObject("Confronto", typeof(RectTransform)) { layer = escolha.gameObject.layer }.transform;
            rect.SetParent(escolha.transform, false);
            (rect.anchorMin, rect.anchorMax, rect.offsetMin, rect.offsetMax) = (Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var tela = rect.gameObject.AddComponent<ConfrontoTela>();
            (tela.escolha, tela.traduzir, tela.p) = (escolha, traduzir, new Pincel(escolha.pecas));
            tela.config = ConfrontoConfig.Ler(escolha.confronto.text);
            tela.Montar();
            rect.gameObject.SetActive(false);
            return tela;
        }

        /// <param name="retrato">O retrato do painel: sai de la e vira o oponente da arena.</param>
        public void Abrir(DadosDoConfronto novos, RawImage retrato)
        {
            Fechar();
            dados = novos;
            fechar = new CancellationTokenSource();
            gameObject.SetActive(true);
            Preparar(retrato);
            Zerar();
            _ = Roteiro(fechar.Token);
        }

        /// <summary>Volta para a escolha. Quem chama encerra o servidor e o robo.</summary>
        public void Fechar()
        {
            var antigo = fechar;
            fechar = null;
            antigo?.Cancel();
            relogio.Conferir();
            animacoes.Limpar();
            LimparMesa();
            if (retratoDele != null)
                p.Tirar(retratoDele.transform);
            retratoDele = null;
            escolhaVisivel.Ja(1f);
            MostrarEscolha();
            gameObject.SetActive(false);
            Estado = EstadoConfronto.Escolha;
        }

        void Zerar()
        {
            (pediuMao, pediuOrdem, resultado, comecaEu, falha) = (false, false, null, null, null);
            espera = 0f;
        }

        void Ir(EstadoConfronto novo)
        {
            Estado = novo;
            Mudou?.Invoke(novo);
        }

        void Soar(string evento) => Som?.Invoke(evento);

        void Pedir(Action acao)
        {
            if (Aberto)
                acao?.Invoke();
        }

        // ---------------------------------------------------------------- roteiro

        sealed class FalhaDoDuelo : Exception { public FalhaDoDuelo(string motivo) : base(motivo) { } }

        async Awaitable Esperar(float ms, CancellationToken sinal)
        {
            if (Calmo)
                ms = Mathf.Min(ms, 260f);
            if (ms > 0f)
                await relogio.Esperar(ms, sinal);
            sinal.ThrowIfCancellationRequested();
        }

        // Espera uma mensagem do servidor. So o prazo, a falha ou o jogador interrompem.
        async Awaitable Chegar(Func<bool> chegou, CancellationToken sinal)
        {
            while (!chegou())
            {
                if (falha != null)
                    throw new FalhaDoDuelo(falha);
                await relogio.Esperar(1f, sinal);
                sinal.ThrowIfCancellationRequested();
            }
        }

        async Awaitable Roteiro(CancellationToken sinal)
        {
            try
            {
                await Frente(sinal);
                await Chegar(() => pediuMao, sinal);
                for (var rodada = 0; ; rodada++)
                    if (await Rodada(rodada, sinal))
                        break;
                await Decidir(sinal);
                Pedir(AbrirDuelo);
            }
            catch (OperationCanceledException) { }
            catch (FalhaDoDuelo f) { SemResposta(f.Message); }
            catch (Exception e)
            {
                // Um erro de desenho nao pode prender o jogador: ele sabe o motivo e escolhe.
                Debug.LogException(e);
                if (Aberto)
                    SemResposta(T("Algo falhou ao mostrar o confronto."));
            }
        }

        async Awaitable Frente(CancellationToken sinal)
        {
            var c = config.confronto;
            Ir(EstadoConfronto.Confronto);
            EntrarNaArena();
            await Fixo(c.entrarMs * 0.8f, sinal);
            BaterVs();
            await Fixo(c.vsMs * 0.6f, sinal);
            Clarear(0.3f);
            Tremer(8f);
            Soar("confronto_vs");
            await Esperar(c.esperaMs, sinal);
        }

        // Entrada curta que o clique nao pula.
        async Awaitable Fixo(float ms, CancellationToken sinal)
        {
            var fim = tempo + (Calmo ? Mathf.Min(ms, 260f) : ms);
            await Chegar(() => tempo >= fim, sinal);
        }

        void SemResposta(string motivo)
        {
            if (!Aberto)
                return;
            Ir(EstadoConfronto.SemResposta);
            MostrarFalha(motivo);
        }

        async Awaitable<bool> Rodada(int rodada, CancellationToken sinal)
        {
            var j = config.jokenpo;
            (pediuMao, resultado) = (false, null);
            Ir(EstadoConfronto.Escolhendo);
            LimparMesa();
            IrParaMesa();
            Titulo(rodada > 0 ? T("Empatou. Escolha de novo") : T("Pedra, papel ou tesoura?"), T("Quem vencer decide quem começa"));

            var dele = new Carta(this, "dele");
            dele.Por(new Vector2(j.fechadaDele.x, j.fechadaDele.y + 240f), 0.2f);
            dele.Ir(j.fechadaDele.Pos, j.fechadaDele.escala, 360f);
            dele.Rotulo(string.Empty, T("[?] já escolheu", dados.Ele.nome), 1f / j.fechadaDele.escala * 0.92f);
            string escolhida = null;
            var cartas = j.opcoes.Select((o, i) =>
            {
                var carta = new Carta(this, o.id);
                carta.Frente(o.id, true);
                carta.Por(new Vector2(o.x, 1300f), j.opcaoEscala);
                carta.Ir(new Vector2(o.x, j.opcaoY), j.opcaoEscala, 320f, i * 60f);
                carta.Rotulo(T(NomeDa(o.id)), null, 1f, (i + 1).ToString());
                carta.Clicar(() => escolhida ??= o.id);
                return carta;
            }).ToList();
            teclas = n => { if (n < cartas.Count) escolhida ??= j.opcoes[n].id; };
            foco.Ir(cartas[1].Botao);
            if (dados.EscolherSozinho)
            {
                await Esperar(500f, sinal);
                escolhida ??= Jogadas[UnityEngine.Random.Range(0, 3)];
            }
            await Chegar(() => escolhida != null, sinal);
            teclas = null;
            Pedir(() => Jogar?.Invoke(j.valores[escolhida]));

            Ir(EstadoConfronto.Contando);
            Titulo(string.Empty, string.Empty);
            var minha = cartas[j.opcoes.FindIndex(o => o.id == escolhida)];
            foreach (var carta in cartas)
            {
                carta.Travar();
                if (carta != minha)
                    carta.Sair(new Vector2(carta.Centro.x, 900f), 0.8f, 220f);
            }
            minha.Rotulo(null, null);
            dele.Rotulo(null, null);
            minha.Virar(false, 260f);
            minha.Ir(new Vector2(j.mesa.eu[0], j.mesa.eu[1]), 1f, j.irMs);
            dele.Ir(new Vector2(j.mesa.ele[0], j.mesa.ele[1]), 1f, j.irMs);
            await Esperar(j.irMs + 40f, sinal);
            for (var i = 0; i < 3; i++)
                await Batida(j.palavras[i], minha, dele, j.batidaMs, sinal);
            // A resposta quase sempre ja chegou. Se nao, a ultima batida se repete mais devagar.
            while (resultado == null)
            {
                if (falha != null)
                    throw new FalhaDoDuelo(falha);
                await Batida(j.palavras[2], minha, dele, j.batidaMs * 2f, sinal);
            }
            Palavra(null);

            Ir(EstadoConfronto.Revelando);
            var (vMinha, vDele) = UltimoResultado = resultado.Value;
            string a = Da(vMinha), b = Da(vDele);
            minha.Frente(a, false);
            dele.Frente(b, false);
            minha.Virar(true, j.virarMs);
            dele.Virar(true, j.virarMs);
            Soar("virar");
            await Esperar(j.virarMs * 0.6f, sinal);
            minha.Rotulo(T(NomeDa(a)), T("Você"));
            dele.Rotulo(T(NomeDa(b)), dados.Ele.nome);
            Clarear(0.18f);
            await Esperar(j.mostrarMs + j.virarMs * 0.4f, sinal);

            Ir(EstadoConfronto.Efeito);
            foreach (var carta in new[] { minha, dele })
            {
                carta.Rotulo(null, null);
                carta.Sair(new Vector2(carta.Centro.x, 480f), 0.7f, 200f);
            }
            if (a == b)
            {
                await EfeitoEmpate(a, sinal);
                Ir(EstadoConfronto.Empate);
                Soar("empate");
                Faixa(T("Empate!"), T("Os dois escolheram [?]", T(NomeDa(a)).ToLower()), Cor("#5a6f96"));
                await Esperar(j.empateMs, sinal);
                await Chegar(() => pediuMao, sinal);
                return false;
            }
            var venci = j.vence[a] == b;
            var ganhou = venci ? a : b;
            await Efeito(ganhou, venci ? 1f : -1f, sinal);
            Ir(EstadoConfronto.Vencedor);
            Soar(venci ? "venceu" : "perdeu");
            Coroar(venci);
            Faixa(venci ? T("Você venceu!") : T("[?] venceu", dados.Ele.nome), T(j.frases[ganhou]), venci ? Cor("#1f7ae0") : Cor(dados.Ele.cor));
            FraseDoResultado = UltimaFrase;
            Soltar("particula_estrela", venci ? new[] { "#8fdcff", "#ffffff", "#ffd24a" } : new[] { dados.Ele.cor, "#ffffff" }, 46, 960f, 520f, 900f, 500f, 1.2f, 600f, 40f);
            await Esperar(j.vencedorMs, sinal);
            SubirFaixa();
            LimparCartas();
            euVenci = venci;
            return true;
        }

        bool euVenci;

        string Da(int valor) => config.jokenpo.valores.First(v => v.Value == valor).Key;
        static string NomeDa(string id) => id == "pedra" ? "Pedra" : id == "papel" ? "Papel" : "Tesoura";

        async Awaitable Decidir(CancellationToken sinal)
        {
            if (euVenci)
            {
                Ir(EstadoConfronto.EscolhendoQuemComeca);
                await Chegar(() => pediuOrdem, sinal);
                bool? ordem = null;
                MostrarOrdem(eu => ordem ??= eu);
                teclas = n => { if (n < 2) ordem ??= n == 0; };
                await Chegar(() => ordem != null, sinal);
                teclas = null;
                LimparOrdem();
                Pedir(() => Ordenar?.Invoke(ordem.Value));
            }
            else
            {
                Ir(EstadoConfronto.OponenteEscolhendo);
                FraseDaFaixa(T("[?] está escolhendo quem começa", dados.Ele.nome));
                await Esperar(config.quemComeca.oponentePensaMs, sinal);
            }
            // Quem comeca vem sempre do servidor, nunca do que foi pedido.
            await Chegar(() => comecaEu != null, sinal);
            Ir(EstadoConfronto.QuemComeca);
            Anunciar(comecaEu.Value ? T("Você começa") : T("[?] começa", dados.Ele.nome));
            await Esperar(config.quemComeca.anuncioMs, sinal);
        }

        // ---------------------------------------------------------------- quadro a quadro

        float tempo, espera;
        Action<int> teclas;

        public void Adiantar() => relogio.Adiantar();

        /// <summary>Um quadro da cena, em milissegundos. Os testes chamam direto.</summary>
        public void Avancar(float ms)
        {
            if (!Aberto)
                return;
            tempo += ms;
            if (Estado == EstadoConfronto.Confronto)
            {
                espera += ms;
                Progresso(espera / config.confronto.esperaMs);
                if (espera > config.confronto.esperaMaximaMs && !pediuMao)
                    Falhar(T("O oponente não respondeu."));
            }
            relogio.Avancar(ms);
            if (!Aberto)
                return;
            animacoes.Avancar(ms);
            MoverCena(ms);
        }

        void Update()
        {
            // Um travamento nao pode comer a cena.
            Avancar(Mathf.Min(Time.unscaledDeltaTime * 1000f, 50f));
            foco?.Pintar();
        }

        /// <param name="livre">Falso quando outra janela do jogo esta na frente.</param>
        public void Controles(bool livre)
        {
            if (!livre || !Aberto)
                return;
            if (MDPro3.UserInput.WasCancelPressed)
            {
                Sair?.Invoke();
                return;
            }
            var teclado = Keyboard.current;
            if (teclado != null && teclas != null)
                for (var i = 0; i < 3; i++)
                    if (teclado[Key.Digit1 + i].wasPressedThisFrame || teclado[Key.Numpad1 + i].wasPressedThisFrame)
                    {
                        teclas(i);
                        return;
                    }
            var direcao = foco.Direcao();
            var comBotoes = Estado == EstadoConfronto.Escolhendo || Estado == EstadoConfronto.EscolhendoQuemComeca || Estado == EstadoConfronto.SemResposta;
            if (comBotoes && direcao != Vector2.zero)
                foco.Andar(direcao);
            else if (NavegacaoFoco.Confirmou || teclado != null && teclado.spaceKey.wasPressedThisFrame)
            {
                if (comBotoes && foco.PorTeclado && foco.Atual != null)
                    foco.Atual.Acionar();
                else
                    Adiantar();
            }
        }

        /// <summary>O que o jogador faria com um clique, para os testes.</summary>
        public bool Escolher(int opcao)
        {
            if (teclas == null)
                return false;
            teclas(opcao);
            return true;
        }
    }
}
