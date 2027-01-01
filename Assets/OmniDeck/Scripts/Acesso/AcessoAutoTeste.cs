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
    /// Roteiros (-parte): completo, sessao, expirada, novopc, sair, discord, sessaodiscord, offline, real (Firebase configurado, sem criar conta).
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
            else if (parte == "sessao" || parte.StartsWith("sessaodiscord")) yield return Sessao();
            else if (parte == "novopc") yield return NovoPc();
            else if (parte == "sair") yield return Sair();
            else if (parte.StartsWith("discord")) yield return Discord();
            else if (parte == "expirada") yield return Expirada();
            else if (parte == "real") yield return Real();
            else if (parte.StartsWith("nuvem")) yield return Progresso();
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
            Verificar("sem conta nao oferece jogar offline", !tela.offline.gameObject.activeInHierarchy, etapa.id);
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
            Verificar("sem conexao tambem nao entra sem conta", !login.offline.IsActive() && fluxo.EmLogin);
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
            if (!Contas.Atual.PodeJogarOnline)
                yield break;
            // Copia da colecao para o site: um envio por mudanca, nada quando esta igual, e o texto certo no banco.
            var d = Economia.Conta.Atual;
            d.cartas[43227] = 3;
            d.raridades[43227] = new System.Collections.Generic.Dictionary<string, int> { ["super"] = 1, ["rara"] = 1 };
            Perfil.CopiaDaColecao.Espera = 1f;
            Economia.Conta.Alterar();
            yield return Ate(() => Perfil.CopiaDaColecao.Envios > 0, 15f);
            var lido = Contas.Atual.DadosAsync("GET", "omnideck_colecoes/" + Contas.Atual.Id, null, default);
            yield return Ate(() => lido.IsCompleted, 15f);
            var texto = (string)lido.Result.corpo?["fields"]?["cartas"]?["stringValue"] ?? string.Empty;
            Verificar("colecao enviada para o site", (";" + texto).Contains(";43227=3,rara=1,super=1;") && texto == Perfil.CopiaDaColecao.Escrever(d), $"{texto.Split(';').Length - 1} cartas");
            var envios = Perfil.CopiaDaColecao.Envios;
            Economia.Conta.Alterar();
            yield return new WaitForSecondsRealtime(4f);
            Verificar("colecao igual nao e enviada de novo", Perfil.CopiaDaColecao.Envios == envios, Perfil.CopiaDaColecao.Envios.ToString());
            d.cartas[43227] = 2;
            d.raridades[43227].Remove("rara");
            Economia.Conta.Alterar();
            yield return Ate(() => Perfil.CopiaDaColecao.Envios > envios, 15f);
            Verificar("mudanca e enviada", Perfil.CopiaDaColecao.Envios == envios + 1, Perfil.CopiaDaColecao.Envios.ToString());
        }

        // A sessao esta no Windows, mas esta instalacao nunca viu a conta: o login aparece antes de qualquer home.
        IEnumerator NovoPc()
        {
            yield return NoLogin("instalacao nova");
            Verificar("usuario ja preenchido", fluxo.Login.usuario.entrada.text == "teste@omnideck.local", fluxo.Login.aviso.text);
            yield return Foto("login_novopc");
            yield return Enviar(fluxo.Login, "teste@omnideck.local", "Segredo-QA-123");
            yield return Home();
            Verificar("perfil veio da conta", Contas.Atual.Conectado && Perfil.PerfilDoJogador.TemNome, Economia.Conta.Atual.nome);
        }

        // O progresso na conta, em quatro aberturas: guarda e fecha; computador vazio; os dois lados diferentes, com cada escolha.
        IEnumerator Progresso()
        {
            const string NomeDoDeck = "Deck da conta.ydk", NomeDoReplay = "Duelo de teste.yrp3d", Apagado = "Apagado.yrp3d";
            var gravacao = Enumerable.Range(0, 60000).Select(i => (byte)(i * i % 251)).ToArray();
            MDPro3.UI.Popup.PopupYesOrNo Pergunta() => Program.instance == null ? null : Program.instance.ui_.popup.GetComponentInChildren<MDPro3.UI.Popup.PopupYesOrNo>();
            IEnumerator Responder(bool sim, string foto)
            {
                yield return Ate(() => Pergunta() != null, 90f);
                yield return new WaitForSecondsRealtime(1f);
                yield return Foto(foto);
                var janela = Pergunta();
                Verificar("pergunta " + foto, janela != null, janela?.args[1].Replace("\r\n", " | "));
                (sim ? janela.decideAction : janela.cancelAction).Invoke();
                janela.Hide();
                yield return new WaitForSecondsRealtime(1f);
            }
            if (parte == "nuvem1" || parte == "nuvem2")
            {
                yield return NoLogin("computador " + parte);
                yield return Enviar(fluxo.Login, "teste@omnideck.local", "Segredo-QA-123");
            }
            else if (parte == "nuvem3")
            {
                yield return Responder(false, "nuvem_escolher");
                yield return Responder(false, "nuvem_confirmar");
                yield return Responder(true, "nuvem_de_novo");
            }
            else
            {
                yield return Responder(false, "nuvem_escolher_aqui");
                yield return Responder(true, "nuvem_confirmar_aqui");
            }
            if (parte == "nuvem2")
                yield return Ate(() => fluxo == null, 90f);
            if (parte == "nuvem2")
                Verificar("com progresso na conta, nao pede perfil nem da o presente de novo", !Program.instance.perfil.showing && !Economia.Recompensas.Pronta && Program.instance.menu.showing);
            yield return Home();
            var d = Economia.Conta.Atual;
            Perfil.ProgressoNaConta.Espera = 2f;
            var pasta = Path.GetDirectoryName(Economia.Conta.Caminho);
            string Guardado(string fim) => Directory.Exists(pasta + "/guardado") ? Directory.GetDirectories(pasta + "/guardado", "*" + fim).Select(g => File.ReadAllText(g + "/economia.json")).FirstOrDefault() ?? string.Empty : string.Empty;
            if (parte == "nuvem1")
            {
                Economia.Recompensas.Receber(out _, out _);
                (d.moedas, d.personagem) = (777, "jaden_yuki");
                d.personagens.Add("seto_kaiba");
                File.WriteAllText(Program.deckPath + NomeDoDeck, "#main\n89631139\n#extra\n!side\n");
                File.WriteAllBytes(Program.replayPath + NomeDoReplay, gravacao);
                File.WriteAllBytes(Program.replayPath + Apagado, gravacao);
                var antes = Perfil.ProgressoNaConta.Envios;
                Economia.Conta.Alterar();
                yield return Ate(() => Perfil.ProgressoNaConta.Envios > antes, 30f);
                Verificar("mudanca enviada sozinha", Perfil.ProgressoNaConta.Envios > antes, Perfil.ProgressoNaConta.Envios.ToString());
                yield return new WaitForSecondsRealtime(4f);
                antes = Perfil.ProgressoNaConta.Envios;
                yield return new WaitForSecondsRealtime(6f);
                Verificar("sem mudanca nao envia de novo", Perfil.ProgressoNaConta.Envios == antes, Perfil.ProgressoNaConta.Envios.ToString());
                File.Delete(Program.replayPath + Apagado);
                Perfil.ProgressoNaConta.Espera = 999f; // daqui em diante, so o envio ao fechar
                d.moedas = 778;
                Economia.Conta.Alterar();
                yield break;
            }
            if (parte == "nuvem2")
            {
                Verificar("Omnis e personagens voltaram", d.moedas == 778 && d.personagem == "jaden_yuki" && d.personagens.Contains("seto_kaiba"), d.moedas + ", " + d.personagem);
                Verificar("nome voltou", d.nome.Length > 0 && Config.Get("DuelPlayerName0", "") == d.nome, d.nome);
                Verificar("decks voltaram", File.Exists(Program.deckPath + NomeDoDeck) && File.ReadAllText(Program.deckPath + NomeDoDeck).Contains("89631139"), Directory.GetFiles(Program.deckPath).Length.ToString());
                yield return Ate(() => File.Exists(Program.replayPath + NomeDoReplay), 20f);
                yield return new WaitForSecondsRealtime(1f);
                Verificar("replay voltou igual", File.Exists(Program.replayPath + NomeDoReplay) && File.ReadAllBytes(Program.replayPath + NomeDoReplay).SequenceEqual(gravacao));
                Verificar("replay apagado nao voltou", !File.Exists(Program.replayPath + Apagado));
                yield return OutroComputador(5000);
                yield return Conflitar(900);
            }
            else if (parte == "nuvem3")
            {
                Verificar("veio o progresso da conta", d.moedas == 5000, d.moedas.ToString());
                Verificar("o deste computador ficou guardado", Guardado("-deste-computador").Contains("\"moedas\": 900"));
                yield return OutroComputador(6000);
                yield return Conflitar(950);
            }
            else
            {
                Verificar("ficou o deste computador", d.moedas == 950, d.moedas.ToString());
                Verificar("o da conta ficou guardado", Guardado("-da-conta").Contains("\"moedas\": 6000"));
                yield return Ate(() => Perfil.ProgressoNaConta.Envios > 0, 30f);
                yield return NaConta(950);
            }
        }

        string dadosDaConta;
        static string Abrir(string texto)
        {
            using var zip = new System.IO.Compression.GZipStream(new MemoryStream(Convert.FromBase64String(texto)), System.IO.Compression.CompressionMode.Decompress);
            return new StreamReader(zip).ReadToEnd();
        }

        IEnumerator NaConta(int moedas)
        {
            var pedido = Contas.Atual.DadosAsync("GET", "omnideck_progresso/" + Contas.Atual.Id, null, default);
            yield return Ate(() => pedido.IsCompleted, 15f);
            dadosDaConta = Abrir((string)pedido.Result.corpo["fields"]["dados"]["stringValue"]);
            if (moedas > 0)
                Verificar("na conta ha " + moedas + " Omnis", dadosDaConta.Contains("\\\"moedas\\\": " + moedas + ","));
        }

        // Faz o papel de outro computador gravando na mesma conta.
        IEnumerator OutroComputador(int moedas)
        {
            yield return Ate(() => Perfil.ProgressoNaConta.Envios > 0, 10f);
            yield return new WaitForSecondsRealtime(3f);
            yield return NaConta(0);
            var novo = System.Text.RegularExpressions.Regex.Replace(dadosDaConta, "(moedas\\\\\": )\\d+", "${1}" + moedas);
            using var saida = new MemoryStream();
            using (var zip = new System.IO.Compression.GZipStream(saida, System.IO.Compression.CompressionLevel.Optimal))
                zip.Write(System.Text.Encoding.UTF8.GetBytes(novo));
            Newtonsoft.Json.Linq.JObject V(string valor) => new Newtonsoft.Json.Linq.JObject { ["stringValue"] = valor };
            var pedido = Contas.Atual.DadosAsync("POST", ":commit", new Newtonsoft.Json.Linq.JObject
            {
                ["writes"] = new Newtonsoft.Json.Linq.JArray(new Newtonsoft.Json.Linq.JObject
                {
                    ["update"] = new Newtonsoft.Json.Linq.JObject
                    {
                        ["name"] = Contas.Atual.RaizDosDados + "/omnideck_progresso/" + Contas.Atual.Id,
                        ["fields"] = new Newtonsoft.Json.Linq.JObject { ["formato"] = new Newtonsoft.Json.Linq.JObject { ["integerValue"] = "1" }, ["marca"] = V("outro" + moedas), ["dados"] = V(Convert.ToBase64String(saida.ToArray())) }
                    }
                })
            }, default);
            yield return Ate(() => pedido.IsCompleted, 15f);
            Verificar("outro computador gravou", pedido.Result.codigo == 200 && novo != dadosDaConta);
        }

        IEnumerator Conflitar(int moedas)
        {
            Economia.Conta.Atual.moedas = moedas;
            Economia.Conta.Alterar();
            yield return Ate(() => Perfil.ProgressoNaConta.Conflito, 20f);
            Verificar("percebe o outro computador e nao troca nada", Perfil.ProgressoNaConta.Conflito && Economia.Conta.Atual.moedas == moedas);
            yield return Foto("nuvem_aviso_" + parte);
            yield return NaConta(moedas == 900 ? 5000 : 6000);
        }

        IEnumerator NoLogin(string nome)
        {
            yield return Ate(() => fluxo.EmLogin && fluxo.Login != null, 90f);
            yield return new WaitForSecondsRealtime(1.2f);
            Verificar(nome + ": parou no login, sem home", fluxo.EmLogin && Program.instance == null);
        }

        // Sai pelo menu e, no jogo reaberto, confere que o login espera uma conta.
        IEnumerator Sair()
        {
            if (Environment.GetCommandLineArgs().Contains("-esperar"))
            {
                parte = "sair_reaberto";
                yield return NoLogin("reaberto depois de sair");
                Verificar("nada ficou da conta", !Contas.Atual.Conectado && string.IsNullOrEmpty(Contas.Atual.Id) && fluxo.Login.usuario.entrada.text.Length == 0 && !CofreWindows.Ler("OmniDeck/sessao-teste", out _, out _));
                yield return Foto("login_depois_de_sair");
                yield break;
            }
            yield return Home();
            var p = Program.instance;
            p.ShiftToServant(p.setting);
            yield return new WaitForSecondsRealtime(2f);
            yield return Foto("configuracoes_sair");
            var item = FindObjectsByType<MDPro3.UI.SelectionToggle_Setting>(FindObjectsSortMode.None).FirstOrDefault(t => t.name == "SairDaConta");
            Verificar("configuracoes mostram Sair da conta", item != null && item.isActiveAndEnabled);
            item.OnPointerClick(new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left });
            yield return Ate(() => p.ui_.popup.childCount > 0, 5f);
            yield return new WaitForSecondsRealtime(1f);
            yield return Foto("sair_pergunta");
            var janela = p.ui_.popup.GetComponentInChildren<MDPro3.UI.Popup.PopupYesOrNo>();
            Verificar("pergunta antes de sair", janela != null);
            Gravar();
            janela.decideAction.Invoke();
            yield return new WaitForSecondsRealtime(20f); // o jogo fecha antes disto
            Verificar("o jogo fechou para reabrir", false);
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

        // Sem contas.json ninguem entra: o login explica e continua ali.
        IEnumerator Offline()
        {
            yield return Ate(() => fluxo.EmLogin && fluxo.Login != null, 90f);
            yield return new WaitForSecondsRealtime(1.2f);
            Verificar("avisa que as contas nao foram configuradas", fluxo.Login.aviso.text.Length > 0, fluxo.Login.aviso.text);
            yield return Foto("login_sem_servico");
            yield return Enviar(fluxo.Login, "teste@omnideck.local", "Segredo-QA-123");
            yield return new WaitForSecondsRealtime(1f);
            Verificar("sem conta nao ha como passar do login", fluxo != null && fluxo.EmLogin && !fluxo.Login.offline.IsActive() && Program.instance == null);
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
            var rostos = tela.Botoes.Where(b => b.name.StartsWith("Personagem_")).ToList();
            Verificar("personagens liberados aparecem como foto", rostos.Count == 7 && rostos.All(b => b.GetComponentsInChildren<UnityEngine.UI.Image>().Any(i => i.name == "Rosto" && i.enabled && i.sprite != null)) && tela.Personagem == rostos[0].name.Substring(11), rostos.Count + " personagens, " + tela.Personagem);
            Verificar("nao ha icone no lugar do personagem", tela.Botoes.All(b => !b.name.StartsWith("Foto_")));
            var quem = parte.StartsWith("discord") ? "yusei_fudo" : "jaden_yuki"; // cada conta termina com um
            Achar("Personagem_yusei_fudo").OnSubmit(null);
            yield return Foto("perfil_personagem_" + parte);
            Verificar("personagem escolhido como foto", tela.Personagem == "yusei_fudo");
            var foto = Perfil.PerfilDoJogador.Fotos[0].id;
            // O jogo em teste tambem recebe o teclado de verdade: escolhe de novo logo antes de conferir.
            var opcao = "Personagem_" + quem;
            Achar(opcao).OnSubmit(null);
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Foto("perfil_pronto_" + parte);
            Achar(opcao).OnSubmit(null);
            Verificar("personagem escolhido", tela.Foto == foto && tela.Personagem == quem);
            Achar("Confirmar").OnSubmit(null);
            Achar("Confirmar").OnSubmit(null); // clique duplo
            yield return Ate(() => !tela.showing, 15f);
            yield return new WaitForSecondsRealtime(1.5f);
            var d = Economia.Conta.Atual;
            Verificar("perfil guardado", d.nome == nome && d.foto == foto && d.personagem == quem && d.nomeReservado == comServico, $"{d.nome}, reservado {d.nomeReservado}");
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
            Gravar();
            Application.Quit();
        }

        void Gravar() => File.WriteAllText(Path.Combine(pasta, $"relatorio_{parte}.txt"), relatorio + $"{parte}: {falhas} falha(s), {errosNoLog} erro(s) no console\r\n");
    }
}
