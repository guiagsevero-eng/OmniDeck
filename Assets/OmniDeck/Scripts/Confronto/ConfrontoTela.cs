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
    public enum EstadoConfronto { Escolha, Confronto, SemResposta, Sorteando, Vencedor, EscolhendoQuemComeca, OponenteEscolhendo, QuemComeca }

    /// <summary>Quem duela e com que deck, para o texto da tela.</summary>
    public sealed class DadosDoConfronto
    {
        public string Eu;
        /// <summary>Personagem do perfil. Nulo mostra a figura padrao.</summary>
        public Texture MeuRetrato;
        public DeckGuardado MeuDeck;
        public Oponente Ele;
        public RegrasDoDuelo Regras;
    }

    /// <summary>
    /// Do botao Duelar ate o duelo abrir. As mensagens do servidor podem chegar a qualquer momento: cada uma so liga um sinal,
    /// e o roteiro as le quando a animacao permite.
    /// </summary>
    public sealed partial class ConfrontoTela : MonoBehaviour
    {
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
        /// <summary>O servidor so decide por pedra 2, papel 3 e tesoura 1: a jogada vai sorteada.</summary>
        public event Action<int> Jogar;
        public event Action<bool> Ordenar;
        public event Action TentarDeNovo, Sair, AbrirDuelo;
        public event Action<string> Som;
        /// <summary>Anuncios do ultimo sorteio, para os testes.</summary>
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
                await Sortear(sinal);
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
            Debug.Log("[Contra a IA] " + motivo);
            if (!Aberto)
                return;
            Ir(EstadoConfronto.SemResposta);
            MostrarFalha(motivo);
        }

        // Uma moeda com o rosto dos dois. O lado que cai e o resultado do servidor; empate la dentro so repete o pedido.
        async Awaitable Sortear(CancellationToken sinal)
        {
            var s = config.sorteio;
            await Chegar(() => pediuMao, sinal);
            Ir(EstadoConfronto.Sorteando);
            LimparMesa();
            IrParaMesa();
            Titulo(T("Quem escolhe?"), T("A moeda decide quem escolhe a ordem do duelo"));
            PorMoeda();
            (int minha, int dele) r;
            do
            {
                await Chegar(() => pediuMao, sinal);
                (pediuMao, resultado) = (false, null);
                Pedir(() => Jogar?.Invoke(UnityEngine.Random.Range(1, 4)));
                await Chegar(() => resultado != null, sinal);
                r = resultado.Value;
            }
            while (r.minha == r.dele);
            UltimoResultado = r;
            euVenci = r.dele % 3 + 1 == r.minha;

            Soar("moeda");
            Girar(euVenci);
            await Esperar(s.girarMs, sinal);
            Ir(EstadoConfronto.Vencedor);
            Soar(euVenci ? "venceu" : "perdeu");
            Titulo(string.Empty, string.Empty);
            Coroar(euVenci);
            Faixa(euVenci ? T("Você escolhe!") : T("[?] escolhe", dados.Ele.nome), euVenci ? T("A moeda caiu do seu lado") : T("A moeda caiu do lado do oponente"), euVenci ? Cor("#1f7ae0") : Cor(dados.Ele.cor));
            FraseDoResultado = UltimaFrase;
            Soltar("particula_estrela", new[] { "#ffe28a", "#ffffff", "#ffd24a" }, 24, 960f, s.moedaY, 620f, 400f, 0.8f, 60f, 40f);
            await Esperar(s.vencedorMs, sinal);
            SubirFaixa();
            LimparCartas();
        }

        bool euVenci;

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
                for (var i = 0; i < 2; i++)
                    if (teclado[Key.Digit1 + i].wasPressedThisFrame || teclado[Key.Numpad1 + i].wasPressedThisFrame)
                    {
                        teclas(i);
                        return;
                    }
            var direcao = foco.Direcao();
            var comBotoes = Estado == EstadoConfronto.EscolhendoQuemComeca || Estado == EstadoConfronto.SemResposta;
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
