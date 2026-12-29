using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using MDPro3;
using OmniDeck.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace OmniDeck.Acesso
{
    /// <summary>
    /// Percorre carregamento, login e home com teclado e controle virtuais e grava evidencias. So existe com -testeacesso &lt;pasta&gt;.
    /// Roteiros (-parte): completo, sessao, expirada, discord, sessaodiscord, offline, real (Firebase configurado, sem criar conta).
    /// </summary>
    public class AcessoAutoTeste : MonoBehaviour
    {
        string pasta, parte;
        readonly StringBuilder relatorio = new StringBuilder();
        int falhas, errosNoLog;
        Keyboard teclado;
        Gamepad controle;
        AcessoFluxo fluxo;

        static string Argumento(string nome)
        {
            var args = Environment.GetCommandLineArgs();
            var i = Array.IndexOf(args, nome);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        public static void IniciarSePedido(GameObject dono)
        {
            var pasta = Argumento("-testeacesso");
            if (pasta == null)
                return;
            var teste = new GameObject("AcessoAutoTeste").AddComponent<AcessoAutoTeste>();
            DontDestroyOnLoad(teste.gameObject);
            teste.pasta = pasta;
            teste.parte = Argumento("-parte") ?? "completo";
            teste.fluxo = dono.GetComponent<AcessoFluxo>();
            if (teste.parte == "completo")
                foreach (var etapa in new[] { "conectar", "sincronizar", "recursos", "finalizar" })
                    ServicoCarregamento.FalharNoTeste.Add(etapa);
        }

        void Awake()
        {
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            teclado = InputSystem.AddDevice<Keyboard>("TecladoTeste");
            controle = InputSystem.AddDevice<Gamepad>("ControleTeste");
            Application.logMessageReceived += Registrar;
        }

        IEnumerator Start()
        {
            Directory.CreateDirectory(pasta);
            StartCoroutine(Encerrar());
            StartCoroutine(Barra());
            if (parte == "completo")
                foreach (var etapa in fluxo.Carregamento != null ? fluxo.Carregamento.etapas : new CarregamentoTela.Etapa[0])
                    yield return FalhaDaEtapa(etapa);
            if (parte == "completo") yield return Completo();
            else if (parte == "sessao" || parte == "novopc" || parte.StartsWith("sessaodiscord")) yield return Sessao();
            else if (parte.StartsWith("discord")) yield return Discord();
            else if (parte == "expirada") yield return Expirada();
            else if (parte == "real") yield return Real();
            else yield return Offline();
            Terminar();
        }

        // Mede a barra em cada quadro: o maior pulo, o maior tempo parada e o ritmo a cada segundo.
        IEnumerator Barra()
        {
            yield return Ate(() => fluxo.Carregamento != null, 30f);
            float antes = 0f, pulo = 0f, parada = 0f, maiorParada = 0f, volta = 0f, marca = Time.realtimeSinceStartup;
            var textos = new System.Collections.Generic.List<string>();
            var ritmo = new System.Collections.Generic.List<string>();
            var saltos = 0f;
            while (fluxo.Carregamento != null && !fluxo.Carregamento.Cheia)
            {
                var tela = fluxo.Carregamento;
                pulo = Mathf.Max(pulo, tela.Mostrado - antes);
                volta = Mathf.Min(volta, tela.Mostrado - antes);
                parada = tela.Mostrado - antes > 0.002f || tela.tentar.gameObject.activeInHierarchy ? 0f : parada + Time.unscaledDeltaTime;
                maiorParada = Mathf.Max(maiorParada, parada);
                antes = tela.Mostrado;
                saltos = Mathf.Max(saltos, tela.pontos[1].rectTransform.anchoredPosition.y - tela.mensagem.rectTransform.anchoredPosition.y);
                if (tela.mensagem.text.Length > 0 && (textos.Count == 0 || textos[textos.Count - 1] != tela.mensagem.text))
                {
                    textos.Add(tela.mensagem.text);
                    if (parte != "completo")
                        yield return Foto("carregando_" + textos.Count);
                }
                if (Time.realtimeSinceStartup - marca >= 0.5f)
                {
                    marca = Time.realtimeSinceStartup;
                    ritmo.Add(Mathf.RoundToInt(antes).ToString());
                }
                yield return null;
            }
            Verificar("barra sem pulo", pulo <= 3.1f && volta >= 0f, $"maior passo {pulo:0.0}%");
            Verificar("barra nunca parada", maiorParada < 1f, $"maior parada {maiorParada:0.00} s");
            Verificar("pontos pulam", saltos > 5f || JanelaWindows.MovimentoReduzido, $"{saltos:0.0} px");
            Verificar("textos do carregamento", textos.Count >= 4, string.Join(" > ", textos));
            Verificar("ritmo da barra", ritmo.Count > 0, "a cada meio segundo: " + string.Join(" ", ritmo));
        }

        IEnumerator FalhaDaEtapa(CarregamentoTela.Etapa etapa)
        {
            var tela = fluxo.Carregamento;
            yield return Ate(() => tela.tentar.gameObject.activeInHierarchy, 60f);
            yield return null;
            var antes = tela.porcentagem.text;
            Verificar("falha em " + etapa.id, tela.mensagem.color == tela.corErro && !tela.pontos[0].gameObject.activeSelf, $"{antes}, \"{tela.mensagem.text}\"");
            Verificar("offline so nas etapas de rede", tela.offline.gameObject.activeInHierarchy == (etapa.id == "conectar" || etapa.id == "sincronizar"), etapa.id);
            yield return Foto("falha_" + etapa.id);
            yield return Tecla(Key.Enter);
            yield return Ate(() => tela == null || !tela.tentar.gameObject.activeInHierarchy, 3f);
            Verificar("Enter retoma " + etapa.id, tela == null || int.Parse(tela.porcentagem.text.TrimEnd('%')) >= int.Parse(antes.TrimEnd('%')), "sem voltar a barra");
        }

        IEnumerator Completo()
        {
            var login = fluxo.Login;
            yield return Ate(() => (login = fluxo.Login) != null && fluxo.EmLogin && EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null, 90f);
            yield return new WaitForSecondsRealtime(1f);
            Verificar("login abre com foco no usuario", login.usuario.entrada.isFocused);
            yield return Foto("login");

            // Tab percorre a ordem do layout e volta ao inicio.
            var visitados = login.ordem.Where(o => o.IsActive()).ToList();
            var certos = 0;
            for (var i = 1; i <= visitados.Count; i++)
            {
                yield return Tecla(Key.Tab);
                if (EventSystem.current.currentSelectedGameObject == visitados[i % visitados.Count].gameObject)
                    certos++;
            }
            Verificar("Tab segue a ordem", certos == visitados.Count, $"{certos} de {visitados.Count}");

            yield return Tecla(Key.Enter);
            yield return Mensagem(login, "Preencha o e-mail ou usuário e a senha.", "vazio");
            Verificar("campos com erro", login.usuario.Erro && login.senha.Erro);
            yield return Foto("login_vazio");
            Digitar(login.usuario, "x");
            yield return null;
            Verificar("erro some ao digitar", login.aviso.text.Length == 0 && !login.usuario.Erro);

            yield return Enviar(login, "teste@omnideck.local", "errada");
            yield return Mensagem(login, "E-mail, usuário ou senha incorretos.", "senha errada");
            yield return Foto("login_incorreto");
            Verificar("senha limpa depois do envio", login.senha.entrada.text.Length == 0);
            var texto = login.aviso.text;
            yield return Enviar(login, "ninguem@omnideck.local", "errada");
            yield return Mensagem(login, texto, "usuario inexistente recebe a mesma mensagem");
            yield return Enviar(login, "bloqueio@omnideck.local", "errada");
            yield return Mensagem(login, "Muitas tentativas. Aguarde um pouco e tente de novo.", "muitas tentativas");
            yield return Enviar(login, "queda@omnideck.local", "errada");
            yield return Mensagem(login, "Sem conexão com o servidor. Tente de novo.", "sem conexao");
            Verificar("oferece jogar offline", login.offline.IsActive());
            yield return Foto("login_sem_conexao");
            yield return Tecla(Key.Escape);
            Verificar("Esc fecha o aviso sem fechar o jogo", login.aviso.text.Length == 0);

            // Controle: desce do usuario ate o olho e aciona com A.
            TelaAcesso.Focar(login.usuario.entrada);
            yield return null;
            yield return Botao(GamepadButton.DpadDown);
            yield return Botao(GamepadButton.DpadDown);
            var tipo = login.senha.entrada.contentType;
            yield return Botao(GamepadButton.South);
            Verificar("controle aciona o olho da senha", login.senha.entrada.contentType != tipo, EventSystem.current.currentSelectedGameObject.name);
            yield return Botao(GamepadButton.South);

            TelaAcesso.Focar(login.ordem.First(o => o.name == "link_criar"));
            yield return Tecla(Key.Enter);
            Verificar("criar conta troca o cartao", login.titulo.text == InterString.Get("Criar sua conta"));
            yield return Foto("login_criar");
            yield return Enviar(login, "teste@omnideck.local", "Segredo-QA-123");
            yield return Mensagem(login, "Este e-mail já tem uma conta.", "e-mail em uso");
            TelaAcesso.Focar(login.ordem.First(o => o.name == "link_criar"));
            yield return Tecla(Key.Enter);

            yield return Enviar(login, "teste@omnideck.local", "Segredo-QA-123", "entrando");
            yield return Home();
            Verificar("conta conectada", Contas.Atual.Conectado, Contas.Atual.Usuario);
            Verificar("sessao no cofre do Windows", CofreWindows.Ler("OmniDeck/sessao-teste", out _, out var token) && token.Length > 0);
        }

        IEnumerator Sessao()
        {
            yield return Home();
            Verificar("sessao salva pula o login", Contas.Atual.Conectado && !passouPeloLogin, Contas.Atual.Usuario);
        }

        IEnumerator Expirada()
        {
            yield return Ate(() => fluxo.EmLogin && fluxo.Login != null, 90f);
            yield return new WaitForSecondsRealtime(1.2f);
            var login = fluxo.Login;
            Verificar("usuario preenchido", login.usuario.entrada.text == "teste@omnideck.local", login.aviso.text);
            Verificar("foco na senha", login.senha.entrada.isFocused);
            yield return Foto("login_expirada");
            // Google, com o simulador no lugar do navegador, e sem lembrar a sessao.
            TelaAcesso.Focar(login.ordem.First(o => o.name == "lembrar"));
            yield return Tecla(Key.Enter);
            Verificar("lembrar desmarcado", !Contas.Atual.Lembrar && login.caixa.sprite == login.caixaVazia);
            TelaAcesso.Focar(login.ordem.First(o => o.name == "botao_google"));
            yield return Tecla(Key.Enter);
            yield return Home();
            Verificar("Google entrou", Contas.Atual.Conectado, Contas.Atual.Usuario);
            Verificar("sem lembrar, nada fica no cofre", !CofreWindows.Ler("OmniDeck/sessao-teste", out _, out _));
        }

        IEnumerator Discord()
        {
            yield return Ate(() => fluxo.EmLogin && fluxo.Login != null, 90f);
            yield return new WaitForSecondsRealtime(1.2f);
            TelaAcesso.Focar(fluxo.Login.ordem.First(o => o.name == "botao_discord"));
            yield return Tecla(Key.Enter);
            yield return Home();
            Verificar("Discord entrou", Contas.Atual.Conectado && Contas.Atual.Usuario == "Duelista QA", Contas.Atual.Usuario);
        }

        // Um unico pedido ao projeto de verdade, com um e-mail que nao existe.
        IEnumerator Real()
        {
            yield return Ate(() => fluxo.EmLogin && fluxo.Login != null, 90f);
            yield return new WaitForSecondsRealtime(1.2f);
            Verificar("servico configurado", Contas.Atual.Disponivel);
            yield return Enviar(fluxo.Login, "nao-existe@example.com", "invalida-000");
            yield return Mensagem(fluxo.Login, "E-mail, usuário ou senha incorretos.", "Firebase respondeu");
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Foto("login_real");
        }

        // Sem contas.json: so com o controle, do login ate a home.
        IEnumerator Offline()
        {
            yield return Ate(() => fluxo.EmLogin && fluxo.Login != null, 90f);
            yield return new WaitForSecondsRealtime(1.2f);
            Verificar("avisa que as contas nao foram configuradas", fluxo.Login.aviso.text.Length > 0, fluxo.Login.aviso.text);
            yield return Foto("login_sem_servico");
            yield return Botao(GamepadButton.DpadUp);
            yield return Botao(GamepadButton.DpadDown);
            Verificar("controle volta ao offline", EventSystem.current.currentSelectedGameObject == fluxo.Login.offline.gameObject);
            yield return Botao(GamepadButton.South);
            yield return Home();
            Verificar("entrou offline", !Contas.Atual.Conectado);
        }

        bool passouPeloLogin;

        void Update() => passouPeloLogin |= fluxo != null && fluxo.EmLogin;

        IEnumerator Home()
        {
            var inicio = Time.realtimeSinceStartup;
            yield return Ate(() => fluxo == null, 90f);
            Verificar("chegou na home", fluxo == null && Program.instance != null && (Program.instance.menu.showing || Program.instance.missoes.showing || Program.instance.perfil.showing), $"{Time.realtimeSinceStartup - inicio:0.0} s");
            Verificar("pede perfil so uma vez", Program.instance.perfil.showing == !Perfil.PerfilDoJogador.TemNome, Economia.Conta.Atual.nome);
            if (Program.instance.perfil.showing)
                yield return CriarPerfil();
            Verificar("presente do dia aparece sozinho", !Economia.Recompensas.Pronta || (Program.instance.missoes.showing && Program.instance.missoes.Aba == Economia.TelaMissoes.AbaLogin));
            Verificar("conta com identificador proprio", !Contas.Atual.Conectado || !string.IsNullOrEmpty(Contas.Atual.Id), Contas.Atual.Id ?? "visitante");
            Verificar("um so EventSystem", FindObjectsByType<EventSystem>(FindObjectsSortMode.None).Length == 1);
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Foto("home_" + parte);
        }

        IEnumerator CriarPerfil()
        {
            var tela = Program.instance.perfil;
            yield return new WaitForSecondsRealtime(2.5f);
            yield return Foto("perfil_" + parte);
            Economia.BotaoKit Achar(string nome) => tela.Botoes.First(b => b.name == nome);
            Verificar("sem nome nao confirma", !Achar("Confirmar").interactable);
            yield return Tecla(Key.Escape);
            yield return new WaitForSecondsRealtime(0.6f);
            Verificar("Esc nao pula o perfil", tela.showing);

            // So com teclado: abre o campo, digita e volta para a tela.
            EventSystem.current.SetSelectedGameObject(Achar("Nome").gameObject);
            yield return Tecla(Key.Enter);
            Verificar("Enter abre o campo do nome", tela.Entrada.isFocused);
            foreach (var letra in "Kaiba")
                tela.Entrada.ProcessEvent(new Event { type = EventType.KeyDown, character = letra }); // o campo le o teclado do Windows, nao o simulado
            tela.Entrada.ForceLabelUpdate();
            yield return null;
            Verificar("digita no campo", tela.Entrada.text == "Kaiba", tela.Entrada.text);
            yield return Tecla(Key.Enter);
            Verificar("Enter devolve o foco a tela", !tela.Entrada.isFocused && EventSystem.current.currentSelectedGameObject == Achar("Nome").gameObject);

            tela.Entrada.text = "P0rr4";
            yield return null;
            Verificar("palavrao disfarcado recusado", !Achar("Confirmar").interactable && tela.Aviso.text.Length > 0, tela.Aviso.text);
            yield return Foto("perfil_recusado_" + parte);

            var comServico = Contas.Atual.Conectado && !Contas.Atual.Id.StartsWith("discord-");
            if (comServico)
            {
                tela.Entrada.text = "Ocupado";
                yield return Ate(() => tela.Aviso.text.Length > 0, 10f);
                Verificar("nome com dono recusado", !Achar("Confirmar").interactable && tela.Aviso.text == InterString.Get("Esse nome já tem dono. Escolha outro."), tela.Aviso.text);
                // Livre na consulta, tomado por outra pessoa na hora de reservar.
                tela.Entrada.text = "Disputado";
                yield return Ate(() => tela.Aviso.text.Length > 0, 10f);
                Verificar("nome livre anunciado", tela.Aviso.text == InterString.Get("Nome disponível."), tela.Aviso.text);
                yield return Tecla(Key.Escape);
                Achar("Confirmar").OnSubmit(null);
                yield return null;
                yield return Ate(() => !tela.Ocupado, 15f);
                Verificar("perde a disputa e continua na tela", tela.showing && !Perfil.PerfilDoJogador.TemNome, tela.Aviso.text);
            }
            Achar("Sugerir").OnSubmit(null);
            yield return null;
            var nome = tela.Entrada.text;
            Verificar("sugestao valida", Achar("Confirmar").interactable, nome);
            var foto = Perfil.PerfilDoJogador.Fotos[7].id;
            // O jogo em teste tambem recebe o teclado de verdade: escolhe de novo logo antes de conferir.
            Achar("Foto_" + foto).OnSubmit(null);
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Foto("perfil_pronto_" + parte);
            Achar("Foto_" + foto).OnSubmit(null);
            Verificar("foto escolhida", tela.Foto == foto);
            Achar("Confirmar").OnSubmit(null);
            Achar("Confirmar").OnSubmit(null); // clique duplo
            yield return Ate(() => !tela.showing, 15f);
            yield return new WaitForSecondsRealtime(1.5f);
            var d = Economia.Conta.Atual;
            Verificar("perfil guardado", d.nome == nome && d.foto == foto && d.nomeReservado == comServico, $"{d.nome}, reservado {d.nomeReservado}");
            Verificar("nome e foto valem no duelo", Config.Get("DuelPlayerName0", "") == nome && Config.Get("DuelFace0", "") == foto.ToString());

            // As telas antigas mostram o nome, mas nao o trocam mais.
            var p = Program.instance;
            var antes = p.currentServant;
            p.ShiftToServant(p.online);
            yield return new WaitForSecondsRealtime(1.5f);
            var campo = (TMPro.TMP_InputField)typeof(MDPro3.UI.Servant).Assembly.GetType(p.online.GetType().FullName)
                .GetField("inputName", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public).GetValue(p.online);
            campo.onEndEdit.Invoke("Intruso");
            Verificar("Online nao troca o nome", campo.readOnly && campo.text == nome && Config.Get("DuelPlayerName0", "") == nome, campo.text);
            p.appearance.SwitchCondition(Appearance.Condition.Duel);
            p.ShiftToServant(p.appearance);
            yield return new WaitForSecondsRealtime(2.5f);
            p.appearance.ShowItems("PlayerName");
            p.appearance.inputPlayerName.onEndEdit.Invoke("Intruso");
            Verificar("Aparencia nao troca o nome", p.appearance.inputPlayerName.readOnly && Config.Get("DuelPlayerName0", "") == nome, p.appearance.inputPlayerName.text);
            yield return Foto("aparencia_nome_" + parte);
            p.ShiftToServant(antes);
            yield return new WaitForSecondsRealtime(1.5f);
        }

        IEnumerator Enviar(LoginTela login, string usuario, string senha, string foto = null)
        {
            Digitar(login.usuario, usuario);
            Digitar(login.senha, senha);
            TelaAcesso.Focar(login.entrar);
            yield return Tecla(Key.Enter);
            if (foto == null)
                yield break;
            Verificar("formulario bloqueado no envio", login.Ocupado && !login.entrar.interactable, login.textoEntrar.text);
            yield return Foto(foto);
        }

        static void Digitar(CampoAcesso campo, string texto) => campo.entrada.text = texto;

        IEnumerator Mensagem(LoginTela login, string texto, string nome)
        {
            yield return Ate(() => login.aviso.text == InterString.Get(texto) && !login.Ocupado, 20f);
            Verificar(nome, login.aviso.text == InterString.Get(texto), login.aviso.text);
        }

        IEnumerator Tecla(Key tecla)
        {
            InputSystem.QueueStateEvent(teclado, new KeyboardState(tecla));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(teclado, new KeyboardState());
            yield return null;
            yield return null;
        }

        IEnumerator Botao(GamepadButton botao)
        {
            InputSystem.QueueStateEvent(controle, new GamepadState(botao));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(controle, new GamepadState());
            yield return null;
            yield return null;
        }

        static IEnumerator Ate(Func<bool> pronto, float limite)
        {
            var fim = Time.realtimeSinceStartup + limite;
            while (!pronto() && Time.realtimeSinceStartup < fim)
                yield return null;
        }

        IEnumerator Foto(string nome)
        {
            yield return new WaitForEndOfFrame();
            var foto = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(pasta, nome + ".png"), foto.EncodeToPNG());
            Destroy(foto);
        }

        void Verificar(string nome, bool certo, string detalhe = null)
        {
            if (!certo)
                falhas++;
            relatorio.AppendLine($"{(certo ? "OK   " : "FALHA")} {nome}{(string.IsNullOrEmpty(detalhe) ? string.Empty : ": " + detalhe)}");
        }

        void Registrar(string mensagem, string pilha, LogType tipo)
        {
            if (tipo != LogType.Error && tipo != LogType.Exception && tipo != LogType.Assert)
                return;
            errosNoLog++;
            relatorio.AppendLine($"ERRO  {mensagem}");
        }

        IEnumerator Encerrar()
        {
            yield return new WaitForSecondsRealtime(170f);
            Verificar("terminou no prazo", false);
            Terminar();
        }

        void Terminar()
        {
            relatorio.AppendLine($"{parte}: {falhas} falha(s), {errosNoLog} erro(s) no console");
            File.WriteAllText(Path.Combine(pasta, $"relatorio_{parte}.txt"), relatorio.ToString());
            Application.Quit();
        }
    }
}
