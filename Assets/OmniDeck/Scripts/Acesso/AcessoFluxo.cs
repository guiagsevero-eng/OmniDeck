using System;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using DG.Tweening;
using MDPro3;
using OmniDeck.UI;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace OmniDeck.Acesso
{
    /// <summary>
    /// Entrada do jogo: carregamento (internet, servidores, cartas, recursos), login e home.
    /// So entra quem tem conta. Com sessao salva e perfil nesta instalacao, o login nao aparece. A home so e ativada no final.
    /// </summary>
    public class AcessoFluxo : MonoBehaviour
    {
        const float Troca = 0.25f, TempoMinimo = 1.2f;
        // Aberturas diretas em um deck, replay ou duelo.
        static readonly string[] Diretas = { "-j", "-d", "-r", "-s" };
        // Testes que comecam na home, sem conta.
        static readonly string[] Testes = { "-semlogin", "-testehome", "-testeeconomia" };

        GameObject prefabCarregamento, prefabLogin;
        readonly CancellationTokenSource fechar = new CancellationTokenSource();
        EventSystem eventos;
        bool ativada;

        public static AcessoFluxo Atual { get; private set; }
        public CarregamentoTela Carregamento { get; private set; }
        public LoginTela Login { get; private set; }
        public bool EmLogin { get; private set; }

        public static void Iniciar(GameObject carregamento, GameObject login)
        {
            var raiz = new GameObject("Acesso");
            DontDestroyOnLoad(raiz);
            Atual = raiz.AddComponent<AcessoFluxo>();
            Atual.prefabCarregamento = carregamento;
            Atual.prefabLogin = login;
            Application.wantsToQuit += Atual.AoFechar;
        }

        async void Start()
        {
            try { await RodarAsync(fechar.Token); }
            catch (OperationCanceledException) { }
            catch (Exception e) { Debug.LogException(e); }
        }

        void OnDestroy()
        {
            Application.wantsToQuit -= AoFechar;
            fechar.Cancel();
        }

        // Com a cena da home parada na espera, o Unity nunca termina de fechar. Aqui ainda nao ha nada do jogo a gravar.
        bool AoFechar()
        {
            if (!ativada && !Application.isEditor)
                System.Diagnostics.Process.GetCurrentProcess().Kill();
            return true;
        }

        async Task RodarAsync(CancellationToken ct)
        {
            eventos = new GameObject("Eventos", typeof(EventSystem)).GetComponent<EventSystem>();
            eventos.transform.SetParent(transform);
            eventos.gameObject.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
            AcessoAutoTeste.IniciarSePedido(gameObject);

            var inicio = Time.realtimeSinceStartup;
            Carregamento = Criar<CarregamentoTela>(prefabCarregamento);
            Carregamento.Mostrar(0f, InterString.Get("Abrindo o OmniDeck"));
            await Task.Yield(); // a tela aparece antes do trabalho pesado
            await Task.Yield();
            var args = Environment.GetCommandLineArgs().Select(a => a.ToLowerInvariant()).ToList();
            var teste = args.Any(Testes.Contains);
            var direto = teste || args.Any(Diretas.Contains);
            var atualizacao = direto ? null : AtualizacaoDoJogo.Comecar();
            Program.PrepararRecursos();
            await Addressables.InitializeAsync().Task;
            var arte = Carregamento.GetComponentInChildren<ArteHome>(true);
            arte.Carregar();
            if (atualizacao != null && await atualizacao.EsperarAsync(Carregamento, ct))
            {
                Application.Quit(); // AoFechar encerra na hora; o atualizador troca os arquivos e abre o jogo de novo
                return;
            }

            // Sem internet, so joga quem ja entrou nesta instalacao.
            bool ContaDaqui() => Contas.Atual.ReconhecerSemRede() && Economia.Conta.TemPerfil(Contas.Atual.Id);
            var sincronizar = new EtapaSincronizar(this);
            var recursos = new EtapaRecursos(() => arte.Pronta);
            var servico = new ServicoCarregamento();
            var previsto = Repartir(Carregamento.etapas);
            foreach (var faixa in Carregamento.etapas)
                servico.Adicionar(faixa.id switch
                {
                    "conectar" => new EtapaConectar(),
                    "sincronizar" => sincronizar,
                    "recursos" => recursos,
                    _ => new EtapaFinalizar(() => PrepararLoginAsync(arte))
                }, faixa.inicio, faixa.fim);
            Carregamento.Acompanhar(servico, () => sincronizar.Mensagem, previsto);

            var tropecou = false;
            FalhaCarregamento falha;
            while ((falha = await servico.ExecutarAsync(ct)) != null)
            {
                tropecou = true;
                if (await Carregamento.FalharAsync(falha.Message, servico.Etapa is IEtapaDeRede && ContaDaqui(), ct) == "jogar_offline")
                    servico.SemRede = true;
            }
            if (!tropecou)
                Lembrar(servico);
            while (!Carregamento.Cheia || Time.realtimeSinceStartup - inicio < TempoMinimo)
            {
                ct.ThrowIfCancellationRequested();
                await Task.Yield();
            }

            Component aberta = Carregamento;
            // A sessao fica no Windows, nao na pasta do jogo: uma instalacao nova nao entra sozinha na conta de outra.
            var entrou = servico.SemRede || sincronizar.Sessao == SessaoSalva.Valida;
            if (!teste && !(entrou && Economia.Conta.TemPerfil(Contas.Atual.Id)))
            {
                direto = false;
                EmLogin = true;
                Login.gameObject.SetActive(true);
                await Task.WhenAll(TrocarAsync(Login, 1f), Login.Aparecer());
                Destroy(Carregamento.gameObject);
                aberta = Login;
                var anterior = Contas.Atual.Usuario;
                await Login.EsperarAsync(Contas.Atual, anterior != null && anterior.Contains("@") ? anterior : null, sincronizar.Sessao switch
                {
                    SessaoSalva.Expirada => "Sua sessão expirou. Entre de novo.",
                    SessaoSalva.Valida => "Entre na sua conta para jogar aqui.",
                    _ => null
                }, ct);
                EmLogin = false;
            }
            else
                Destroy(Login.gameObject);
            Debug.Log($"[Acesso] entrando: conta {(Contas.Atual.Conectado ? "conectada" : teste ? "de teste" : "conhecida, sem internet")}, {Time.realtimeSinceStartup - inicio:0.0} s desde a abertura");

            // Esta tela fica por cima ate a home estar desenhada.
            DestroyImmediate(eventos.gameObject);
            var ativar = recursos.Ativar();
            while (!ativar.isDone)
                await Task.Yield();
            ativada = true;
            var limite = Time.realtimeSinceStartup + 8f;
            while (Time.realtimeSinceStartup < limite && (Program.instance == null || Program.instance.menu == null || Program.instance.menu.Home == null || !Program.instance.menu.Home.Arte.Pronta))
                await Task.Yield();
            var progresso = direto ? Perfil.ProgressoNaConta.Estado.SemServico : await Perfil.ProgressoNaConta.EntrarAsync(ct);
            if (progresso == Perfil.ProgressoNaConta.Estado.Falhou || progresso == Perfil.ProgressoNaConta.Estado.Escolher)
            {
                // A pergunta e uma janela do jogo: a tela de entrada sai da frente dela.
                await TrocarAsync(aberta, 0f);
                aberta.gameObject.SetActive(false);
                progresso = await Perfil.ProgressoNaConta.PerguntarAsync(progresso, ct);
            }
            else if (progresso == Perfil.ProgressoNaConta.Estado.JogoAntigo)
                await Perfil.ProgressoNaConta.PerguntarAsync(progresso, ct);
            var tinhaNome = Perfil.PerfilDoJogador.TemNome;
            var (comPerfil, motivo) = direto ? (true, null) : await Perfil.PerfilDoJogador.EntrarAsync(ct);
            await TrocarAsync(aberta, 0f);
            Destroy(gameObject);
            Program.instance.UnloadUnusedAssets();
            if (direto)
                return;
            Perfil.CopiaDaColecao.Ligar();
            Perfil.ProgressoNaConta.Ligar(progresso);
            if (comPerfil)
            {
                Program.instance.menu.Home.Jogador.Atualizar();
                // A conta so tinha o nome: falta escolher o personagem.
                if (!tinhaNome && Economia.Conta.Atual.personagem.Length == 0)
                    Program.instance.ShiftToServant(Program.instance.personagem);
                else
                    AbrirPresente();
            }
            else
                Program.instance.perfil.Abrir(motivo, AbrirPresente);
        }

        const string Tempos = "TemposDaAbertura";

        // Cada etapa ocupa na barra a fatia do tempo que levou na ultima abertura; na primeira vale o layout. Devolve os segundos previstos.
        static float Repartir(CarregamentoTela.Etapa[] etapas)
        {
            var antes = (Config.Have(Tempos) ? Config.Get(Tempos, string.Empty) : string.Empty).Split(' ')
                .Select(t => float.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var s) ? Mathf.Clamp(s, 0.2f, 20f) : 0f).ToArray();
            if (antes.Length != etapas.Length || antes.Any(s => s <= 0f))
                return 9f;
            // Nenhuma etapa some da barra, por mais rapida que seja.
            var fatias = antes.Select(s => Mathf.Max(s / antes.Sum(), 0.06f)).ToArray();
            var inicio = 0f;
            for (var i = 0; i < etapas.Length; i++)
            {
                etapas[i].inicio = inicio;
                etapas[i].fim = inicio = i == etapas.Length - 1 ? 100f : inicio + fatias[i] / fatias.Sum() * 100f;
            }
            return antes.Sum();
        }

        void Lembrar(ServicoCarregamento servico)
        {
            Config.Set(Tempos, string.Join(" ", Carregamento.etapas.Select(e => servico.Tempos[e.id].ToString("0.00", CultureInfo.InvariantCulture))));
            Config.Save();
            Debug.Log("[Carregamento] segundos por etapa: " + Config.Get(Tempos, string.Empty));
        }

        // O presente do dia se apresenta sozinho ao entrar, depois do perfil.
        static void AbrirPresente()
        {
            if (!Economia.Recompensas.Pronta || !Program.instance.menu.showing)
                return;
            Program.instance.missoes.IrPara(Economia.TelaMissoes.AbaLogin);
            Program.instance.ShiftToServant(Program.instance.missoes);
        }

        async Task PrepararLoginAsync(ArteHome arte)
        {
            if (Login != null)
                return;
            Login = Criar<LoginTela>(prefabLogin);
            Login.GetComponentInChildren<ArteHome>(true).Copiar(arte);
            Login.GetComponent<CanvasGroup>().alpha = 0f;
            Login.gameObject.SetActive(false);
            await Task.Yield();
        }

        T Criar<T>(GameObject prefab) where T : Component
        {
            var copia = Instantiate(prefab, transform);
            var canvas = copia.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000 + transform.childCount;
            if (!copia.TryGetComponent<CanvasGroup>(out _))
                copia.AddComponent<CanvasGroup>();
            return copia.GetComponent<T>();
        }

        static async Task TrocarAsync(Component tela, float alfa)
        {
            var grupo = tela.GetComponent<CanvasGroup>();
            var pronto = false;
            grupo.DOFade(alfa, Troca).SetUpdate(true).OnComplete(() => pronto = true);
            while (!pronto)
                await Task.Yield();
        }
    }
}
