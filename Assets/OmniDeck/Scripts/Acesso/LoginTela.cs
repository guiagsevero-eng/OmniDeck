using System;
using System.Threading;
using System.Threading.Tasks;
using MDPro3;
using OmniDeck.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OmniDeck.Acesso
{
    /// <summary>Tela de login. Fala so com IServicoConta e nunca registra o que foi digitado.</summary>
    public class LoginTela : TelaAcesso
    {
        public CampoAcesso usuario, senha;
        public Image olho, caixa, girando;
        public Sprite olhoOculto, olhoVisivel, caixaMarcada, caixaVazia;
        public ElementoHome entrar, offline;
        public GameObject seta;
        public TextMeshProUGUI titulo, textoEntrar, aviso, perguntaConta, linkConta;
        public RectTransform cartao;

        IServicoConta conta;
        CancellationToken cancelar;
        TaskCompletionSource<bool> fim;
        Color corErro;
        Vector2 lugarCartao;
        float tremor = 1f;
        bool ocupado, criando, avisoCaps;

        public bool Ocupado => ocupado;

        void Awake()
        {
            corErro = aviso.color;
            lugarCartao = cartao.anchoredPosition;
            Acao += Atender;
            foreach (var campo in new[] { usuario, senha })
            {
                campo.entrada.onValueChanged.AddListener(_ => Avisar(null));
                campo.entrada.onSubmit.AddListener(_ => Atender("entrar"));
            }
        }

        /// <summary>Espera o jogador. Verdadeiro: entrou com a conta. Falso: escolheu jogar offline.</summary>
        public Task<bool> EsperarAsync(IServicoConta servico, string usuarioAnterior, CancellationToken ct)
        {
            conta = servico;
            cancelar = ct;
            fim = new TaskCompletionSource<bool>();
            ct.Register(() => fim.TrySetCanceled());
            conta.Lembrar = true;
            offline.gameObject.SetActive(!conta.Disponivel);
            usuario.entrada.SetTextWithoutNotify(usuarioAnterior ?? string.Empty);
            if (!conta.Disponivel)
                Avisar("As contas ainda não foram configuradas neste jogo.", false);
            else if (!string.IsNullOrEmpty(usuarioAnterior))
                Avisar("Sua sessão expirou. Entre de novo.", false);
            Focar(!conta.Disponivel ? offline : string.IsNullOrEmpty(usuarioAnterior) ? usuario.entrada : senha.entrada);
            return fim.Task;
        }

        /// <summary>O cartao ja esta na tela; o cenario aparece logo depois.</summary>
        public async Task Aparecer()
        {
            var cenario = GetComponent<CenaAcesso>().grupoCenario;
            for (var t = 0f; t < 1f && cenario != null; t += Time.unscaledDeltaTime / 0.6f)
            {
                cenario.alpha = t;
                await Task.Yield();
            }
            if (cenario != null)
                cenario.alpha = 1f;
        }

        async void Atender(string acao)
        {
            if (ocupado || conta == null)
                return;
            try
            {
                switch (acao)
                {
                    case "mostrar_senha":
                        MostrarSenha(senha.entrada.contentType == TMP_InputField.ContentType.Password);
                        break;
                    case "lembrar":
                        conta.Lembrar = !conta.Lembrar;
                        caixa.sprite = conta.Lembrar ? caixaMarcada : caixaVazia;
                        break;
                    case "criar_conta":
                        AlternarCriacao();
                        break;
                    case "jogar_offline":
                        fim.TrySetResult(false);
                        break;
                    case "entrar":
                        await EnviarAsync();
                        break;
                    case "recuperar_senha":
                        await RecuperarAsync();
                        break;
                    case "entrar_google":
                        await EntrarComAsync(Provedor.Google);
                        break;
                    case "entrar_discord":
                        await EntrarComAsync(Provedor.Discord);
                        break;
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception e)
            {
                Debug.LogWarning("[Login] " + e.GetType().Name); // sem a mensagem: poderia citar o pedido
                if (this == null)
                    return;
                Ocupar(false);
                Avisar("Sem conexão com o servidor. Tente de novo.");
            }
        }

        async Task EnviarAsync()
        {
            var nome = usuario.entrada.text.Trim();
            bool semNome = nome.Length == 0, semSenha = senha.entrada.text.Length == 0;
            if (semNome || semSenha)
            {
                Falhar("Preencha o e-mail ou usuário e a senha.", semNome, semSenha);
                return;
            }
            if (!conta.Disponivel)
            {
                senha.entrada.SetTextWithoutNotify(string.Empty);
                Avisar("As contas ainda não foram configuradas neste jogo.", false);
                return;
            }
            Ocupar(true, criando ? "Criando..." : "Entrando...");
            var pedido = criando ? conta.CriarAsync(nome, senha.entrada.text, cancelar) : conta.EntrarAsync(nome, senha.entrada.text, cancelar);
            senha.entrada.SetTextWithoutNotify(string.Empty);
            MostrarSenha(false);
            Concluir(await pedido);
        }

        async Task RecuperarAsync()
        {
            var email = usuario.entrada.text.Trim();
            if (!conta.Disponivel)
                Avisar("As contas ainda não foram configuradas neste jogo.", false);
            else if (email.Length == 0)
                Falhar("Digite seu e-mail para receber o link.", true, false);
            else
            {
                Ocupar(true, "Enviando...");
                var resultado = await conta.RecuperarSenhaAsync(email, cancelar);
                Ocupar(false);
                if (resultado.Entrou)
                    Avisar("Se este e-mail tiver conta, você vai receber um link para trocar a senha.", false);
                else
                    Falhar(Texto(resultado.Estado), true, false);
            }
        }

        async Task EntrarComAsync(Provedor provedor)
        {
            if (!conta.Aceita(provedor))
            {
                Avisar(conta.Disponivel ? "Esta forma de entrar ainda não está disponível." : "As contas ainda não foram configuradas neste jogo.", false);
                return;
            }
            Ocupar(true, "Aguardando o navegador...");
            Concluir(await conta.EntrarComProvedorAsync(provedor, cancelar));
        }

        void Concluir(ResultadoLogin resultado)
        {
            if (resultado.Entrou)
            {
                fim.TrySetResult(true); // continua bloqueado ate a tela sair
                return;
            }
            Ocupar(false);
            offline.gameObject.SetActive(!conta.Disponivel || resultado.Estado == EstadoLogin.SemConexao);
            var dados = resultado.Estado == EstadoLogin.Incorreto;
            Falhar(Texto(resultado.Estado), dados || resultado.Estado == EstadoLogin.EmailEmUso || resultado.Estado == EstadoLogin.EmailInvalido, dados || resultado.Estado == EstadoLogin.SenhaFraca);
        }

        string Texto(EstadoLogin estado) => estado switch
        {
            EstadoLogin.Incorreto => "E-mail, usuário ou senha incorretos.",
            EstadoLogin.SemConexao => "Sem conexão com o servidor. Tente de novo.",
            EstadoLogin.Bloqueio => "Muitas tentativas. Aguarde um pouco e tente de novo.",
            EstadoLogin.Expirou => "O login no navegador não foi concluído. Tente de novo.",
            EstadoLogin.EmailEmUso => "Este e-mail já tem uma conta.",
            EstadoLogin.EmailInvalido => criando ? "Digite um e-mail válido." : "E-mail, usuário ou senha incorretos.",
            EstadoLogin.SenhaFraca => "A senha precisa ter pelo menos 6 caracteres.",
            EstadoLogin.Indisponivel => "Esta forma de entrar ainda não está disponível.",
            _ => "O serviço de contas recusou o pedido. Tente mais tarde."
        };

        void AlternarCriacao()
        {
            criando = !criando;
            titulo.text = InterString.Get(criando ? "Criar sua conta" : "Entrar na sua conta");
            textoEntrar.text = InterString.Get(criando ? "Criar conta" : "Entrar");
            perguntaConta.text = InterString.Get(criando ? "Já tem uma conta?" : "Não tem uma conta?");
            linkConta.text = InterString.Get(criando ? "Entrar" : "Criar conta");
            Avisar(null);
        }

        void MostrarSenha(bool mostrar)
        {
            senha.entrada.contentType = mostrar ? TMP_InputField.ContentType.Standard : TMP_InputField.ContentType.Password;
            senha.entrada.ForceLabelUpdate();
            olho.sprite = mostrar ? olhoVisivel : olhoOculto;
        }

        void Ocupar(bool sim, string texto = null)
        {
            ocupado = sim;
            foreach (var item in ordem)
                item.interactable = !sim;
            girando.gameObject.SetActive(sim);
            seta.SetActive(!sim);
            textoEntrar.text = InterString.Get(texto ?? (criando ? "Criar conta" : "Entrar"));
            if (sim)
                Avisar(null);
        }

        void Falhar(string texto, bool noUsuario, bool naSenha)
        {
            Avisar(texto);
            usuario.Erro = noUsuario;
            senha.Erro = naSenha;
            tremor = 0f;
            Focar(noUsuario ? usuario.entrada : naSenha ? senha.entrada : entrar);
        }

        void Avisar(string texto, bool erro = true)
        {
            avisoCaps = false;
            usuario.Erro = senha.Erro = false;
            aviso.text = string.IsNullOrEmpty(texto) ? string.Empty : InterString.Get(texto);
            aviso.color = erro ? corErro : Color.white;
        }

        protected override void Update()
        {
            base.Update();
            if (tremor < 1f)
            {
                tremor = JanelaWindows.MovimentoReduzido ? 1f : Mathf.Min(1f, tremor + Time.unscaledDeltaTime / 0.32f);
                cartao.anchoredPosition = lugarCartao + new Vector2(Mathf.Sin(tremor * Mathf.PI * 6f) * 10f * (1f - tremor), 0f);
            }
            if (ocupado)
                girando.rectTransform.localEulerAngles = new Vector3(0f, 0f, -30f * Mathf.Floor(Time.unscaledTime / 0.9f * 12f % 12f));

            var caps = senha.entrada.isFocused && JanelaWindows.CapsLock;
            if (caps && aviso.text.Length == 0)
            {
                Avisar("Caps Lock está ligado.", false);
                avisoCaps = true;
            }
            else if (!caps && avisoCaps)
                Avisar(null);
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame && !ocupado)
                Avisar(null);
        }
    }
}
