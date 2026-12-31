using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using MDPro3;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;

namespace OmniDeck.Acesso
{
    /// <summary>
    /// Contas pelo Firebase Authentication (API REST documentada em firebase.google.com/docs/reference/rest/auth).
    /// A chave fica em Data/contas.json; o Firebase a trata como publica. So HTTPS, com a validacao de certificado do Unity.
    /// Discord: com discordFirebaseProvider preenchido (provedor OpenID no Firebase), vira conta do Firebase como as outras.
    /// Sem ele, a sessao e do proprio Discord e vale so neste computador.
    /// </summary>
    public class ContaFirebase : IServicoConta
    {
        const int Limite = 15;
        const string Arquivo = "contas.json", DoDiscord = "discord:";

        readonly string chave, dominio, clienteDiscord, provedorDiscord, contas = "https://identitytoolkit.googleapis.com", tokens = "https://securetoken.googleapis.com", dados = "https://firestore.googleapis.com", cofre = "OmniDeck/sessao";
        readonly string discord = "https://discord.com/api";
        readonly int portaDiscord;
        readonly string simulador;
        string renovacao, acesso;
        float acessoAte;

        public bool Disponivel => !string.IsNullOrEmpty(chave);
        public bool Aceita(Provedor provedor) => Disponivel && !string.IsNullOrEmpty(provedor == Provedor.Google ? dominio : clienteDiscord);
        public bool Lembrar { get; set; } = true;
        public string Usuario { get; private set; }
        public bool Conectado { get; private set; }
        public string Id { get; private set; }

        public ContaFirebase()
        {
            try
            {
                var caminho = Program.dataPath + Arquivo;
                if (File.Exists(caminho))
                {
                    var dados = JObject.Parse(File.ReadAllText(caminho));
                    chave = ((string)dados["firebaseApiKey"])?.Trim();
                    dominio = ((string)dados["firebaseAuthDomain"])?.Trim();
                    clienteDiscord = ((string)dados["discordClientId"])?.Trim();
                    provedorDiscord = ((string)dados["discordFirebaseProvider"])?.Trim();
                    portaDiscord = (int?)dados["discordPort"] ?? 0;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Conta] contas.json invalido: " + e.GetType().Name);
            }

            // -contateste <endereco>: simulador dos testes. So aceita esta propria maquina e usa outro lugar no cofre.
            var args = Environment.GetCommandLineArgs();
            var i = Array.IndexOf(args, "-contateste");
            if (i < 0 || i + 1 >= args.Length || !Uri.TryCreate(args[i + 1], UriKind.Absolute, out var endereco) || endereco.Host != "127.0.0.1")
                return;
            simulador = contas = tokens = dados = discord = endereco.GetLeftPart(UriPartial.Authority);
            chave = dominio = clienteDiscord = "teste";
            provedorDiscord = args.Contains("-discordfirebase") ? "oidc.discord" : null;
            cofre = "OmniDeck/sessao-teste";
        }

        public async Task<bool> ResponderAsync(CancellationToken ct)
        {
            using var pedido = UnityWebRequest.Get(contas + "/");
            await Rede.EnviarAsync(pedido, Limite, ct);
            return pedido.responseCode > 0; // qualquer resposta prova que o servico esta alcancavel
        }

        public Task<ResultadoLogin> EntrarAsync(string usuario, string senha, CancellationToken ct) =>
            AbrirAsync("signInWithPassword", new JObject { ["email"] = usuario, ["password"] = senha, ["returnSecureToken"] = true }, ct);

        public Task<ResultadoLogin> CriarAsync(string email, string senha, CancellationToken ct) =>
            AbrirAsync("signUp", new JObject { ["email"] = email, ["password"] = senha, ["returnSecureToken"] = true }, ct);

        public async Task<ResultadoLogin> EntrarComProvedorAsync(Provedor provedor, CancellationToken ct)
        {
            if (!Aceita(provedor))
                return new ResultadoLogin(EstadoLogin.Indisponivel);
            if (provedor == Provedor.Discord)
                return await EntrarNoDiscordAsync(ct);
            var (estado, token, usuario) = await LoginPaginaFirebase.EntrarAsync(chave, dominio, simulador, ct);
            if (estado != EstadoLogin.Sucesso)
                return new ResultadoLogin(estado);
            // O token veio pela pagina local: so vale depois que o Firebase o aceitar.
            using var pedido = PedirRenovacao(token);
            await Rede.EnviarAsync(pedido, Limite, ct);
            var resposta = Ler(pedido);
            var renovado = (string)resposta?["refresh_token"];
            if (pedido.result != UnityWebRequest.Result.Success || string.IsNullOrEmpty(renovado))
                return new ResultadoLogin(pedido.responseCode == 0 || pedido.responseCode >= 500 ? EstadoLogin.SemConexao : EstadoLogin.Recusado);
            Guardar(usuario, renovado, (string)resposta["user_id"]);
            return new ResultadoLogin(EstadoLogin.Sucesso, usuario);
        }

        UnityWebRequest PedirRenovacao(string token)
        {
            var peloDiscord = token.StartsWith(DoDiscord, StringComparison.Ordinal);
            var campos = new Dictionary<string, string> { ["grant_type"] = "refresh_token", ["refresh_token"] = peloDiscord ? token.Substring(DoDiscord.Length) : token };
            if (peloDiscord)
                campos["client_id"] = clienteDiscord ?? string.Empty;
            var pedido = UnityWebRequest.Post(peloDiscord ? discord + "/oauth2/token" : $"{tokens}/v1/token?key={Uri.EscapeDataString(chave)}", campos);
            pedido.redirectLimit = 0;
            return pedido;
        }

        async Task<ResultadoLogin> EntrarNoDiscordAsync(CancellationToken ct)
        {
            var noFirebase = !string.IsNullOrEmpty(provedorDiscord);
            var (estado, resposta) = await LoginNavegador.EntrarAsync(new LoginNavegador.Servico
            {
                Cliente = clienteDiscord, Escopo = noFirebase ? "identify openid" : "identify", Caminho = "/callback", Porta = portaDiscord, Simulado = simulador != null,
                Autorizacao = simulador != null ? simulador + "/autorizar" : "https://discord.com/oauth2/authorize",
                Troca = discord + "/oauth2/token"
            }, ct);
            if (estado != EstadoLogin.Sucesso)
                return new ResultadoLogin(estado);
            string acesso = (string)resposta["access_token"], renovar = (string)resposta["refresh_token"];
            if (string.IsNullOrEmpty(acesso) || string.IsNullOrEmpty(renovar))
                return new ResultadoLogin(EstadoLogin.Recusado);
            using var pedido = UnityWebRequest.Get(discord + "/users/@me");
            pedido.SetRequestHeader("Authorization", "Bearer " + acesso);
            pedido.redirectLimit = 0;
            await Rede.EnviarAsync(pedido, Limite, ct);
            var perfil = Ler(pedido);
            var nome = (string)perfil?["global_name"] ?? (string)perfil?["username"];
            if (pedido.result != UnityWebRequest.Result.Success || string.IsNullOrEmpty(nome))
                return new ResultadoLogin(pedido.responseCode == 0 || pedido.responseCode >= 500 ? EstadoLogin.SemConexao : EstadoLogin.Recusado);
            if (noFirebase)
            {
                var (aceito, conta) = await ChamarAsync("signInWithIdp", new JObject
                {
                    ["postBody"] = $"id_token={Uri.EscapeDataString((string)resposta["id_token"] ?? string.Empty)}&providerId={Uri.EscapeDataString(provedorDiscord)}",
                    ["requestUri"] = "http://localhost", ["returnSecureToken"] = true
                }, ct);
                if (aceito != EstadoLogin.Sucesso || string.IsNullOrEmpty((string)conta["refreshToken"]))
                    return new ResultadoLogin(aceito == EstadoLogin.Sucesso ? EstadoLogin.Recusado : aceito);
                Guardar(nome, (string)conta["refreshToken"], (string)conta["localId"]);
                return new ResultadoLogin(EstadoLogin.Sucesso, nome);
            }
            Guardar(nome, DoDiscord + renovar, "discord-" + (string)perfil["id"]);
            return new ResultadoLogin(EstadoLogin.Sucesso, nome);
        }

        public async Task<ResultadoLogin> RecuperarSenhaAsync(string email, CancellationToken ct)
        {
            var (estado, _) = await ChamarAsync("sendOobCode", new JObject { ["requestType"] = "PASSWORD_RESET", ["email"] = email }, ct);
            // Nao conta a quem pergunta se o e-mail tem conta.
            return new ResultadoLogin(estado == EstadoLogin.Incorreto ? EstadoLogin.Sucesso : estado);
        }

        public async Task<SessaoSalva> RestaurarSessaoAsync(CancellationToken ct)
        {
            if (Conectado)
                return SessaoSalva.Valida;
            if (!LerCofre(out var token))
                return SessaoSalva.Nenhuma;
            var usuario = Usuario;
            var peloDiscord = token.StartsWith(DoDiscord, StringComparison.Ordinal);
            using var pedido = PedirRenovacao(token);
            await Rede.EnviarAsync(pedido, Limite, ct);
            var resposta = Ler(pedido);
            if (pedido.result == UnityWebRequest.Result.Success && resposta?["refresh_token"] != null)
            {
                Guardar(usuario, (peloDiscord ? DoDiscord : string.Empty) + (string)resposta["refresh_token"], (string)resposta["user_id"] ?? Id);
                return SessaoSalva.Valida;
            }
            // So o servidor invalida a sessao. Queda de rede ou erro dele mantem o token guardado.
            if (pedido.responseCode != 400)
                return SessaoSalva.SemConexao;
            CofreWindows.Apagar(cofre);
            Id = null;
            if (peloDiscord)
                Usuario = null; // e um nome do Discord, nao serve para o campo de e-mail
            return peloDiscord ? SessaoSalva.Nenhuma : SessaoSalva.Expirada;
        }

        public bool ReconhecerSemRede() => Conectado || LerCofre(out _) && !string.IsNullOrEmpty(Id);

        // O cofre guarda nome e identificador juntos: sem internet, o progresso continua sendo o desta conta.
        bool LerCofre(out string token)
        {
            token = null;
            if (!Disponivel || !CofreWindows.Ler(cofre, out var usuario, out token))
                return false;
            var partes = usuario.Split('\t');
            Usuario = partes[0];
            Id = partes.Length > 1 ? partes[1] : null;
            return true;
        }

        public Task SairAsync()
        {
            CofreWindows.Apagar(cofre);
            renovacao = acesso = Usuario = Id = null;
            Conectado = false;
            return Task.CompletedTask;
        }

        async Task<ResultadoLogin> AbrirAsync(string metodo, JObject corpo, CancellationToken ct)
        {
            var (estado, resposta) = await ChamarAsync(metodo, corpo, ct);
            if (estado != EstadoLogin.Sucesso)
                return new ResultadoLogin(estado);
            var token = (string)resposta["refreshToken"];
            if (string.IsNullOrEmpty(token))
                return new ResultadoLogin(EstadoLogin.Recusado);
            Guardar((string)resposta["email"] ?? (string)resposta["displayName"], token, (string)resposta["localId"]);
            return new ResultadoLogin(EstadoLogin.Sucesso, Usuario);
        }

        void Guardar(string usuario, string token, string id)
        {
            if (Id != id)
                acesso = null;
            Usuario = usuario;
            Id = id;
            renovacao = token;
            Conectado = true;
            if (!Lembrar)
                CofreWindows.Apagar(cofre);
            else if (!CofreWindows.Guardar(cofre, usuario + "\t" + id, renovacao))
                Debug.LogWarning("[Conta] o Windows nao guardou a sessao; ela vale so ate fechar o jogo");
        }

        public string RaizDosDados => $"projects/{dominio?.Split('.')[0]}/databases/(default)/documents";

        public bool PodeJogarOnline => Conectado && !string.IsNullOrEmpty(dominio) && renovacao != null && !renovacao.StartsWith(DoDiscord, StringComparison.Ordinal);

        public async Task<string> TokenAsync(CancellationToken ct)
        {
            if (!PodeJogarOnline)
                return null;
            if (acesso == null || Time.realtimeSinceStartup > acessoAte)
            {
                using var troca = PedirRenovacao(renovacao);
                await Rede.EnviarAsync(troca, Limite, ct);
                var nova = Ler(troca);
                if (troca.result != UnityWebRequest.Result.Success || string.IsNullOrEmpty((string)nova?["id_token"]) || string.IsNullOrEmpty((string)nova["refresh_token"]))
                    return null;
                Guardar(Usuario, (string)nova["refresh_token"], Id);
                acesso = (string)nova["id_token"];
                acessoAte = Time.realtimeSinceStartup + 50f * 60f; // vale uma hora
            }
            return acesso;
        }

        public async Task<(long codigo, JObject corpo)> DadosAsync(string metodo, string caminho, JObject corpo, CancellationToken ct)
        {
            if (await TokenAsync(ct) == null)
                return (0, null);
            using var pedido = new UnityWebRequest($"{dados}/v1/{RaizDosDados}{(caminho.StartsWith(":") ? string.Empty : "/")}{caminho}", metodo) { downloadHandler = new DownloadHandlerBuffer(), redirectLimit = 0 };
            if (corpo != null)
                pedido.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(corpo.ToString(Newtonsoft.Json.Formatting.None))) { contentType = "application/json" };
            pedido.SetRequestHeader("Authorization", "Bearer " + acesso);
            await Rede.EnviarAsync(pedido, Limite, ct);
            if (pedido.responseCode == 403)
                Debug.LogWarning("[Conta] o banco recusou o pedido: confira se as regras de firebase/firestore.rules foram publicadas");
            return (pedido.responseCode, Ler(pedido));
        }

        async Task<(EstadoLogin, JObject)> ChamarAsync(string metodo, JObject corpo, CancellationToken ct)
        {
            if (!Disponivel)
                return (EstadoLogin.Indisponivel, null);
            using var pedido = new UnityWebRequest($"{contas}/v1/accounts:{metodo}?key={Uri.EscapeDataString(chave)}", "POST")
            {
                uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(corpo.ToString(Newtonsoft.Json.Formatting.None))) { contentType = "application/json" },
                downloadHandler = new DownloadHandlerBuffer(),
                redirectLimit = 0
            };
            await Rede.EnviarAsync(pedido, Limite, ct);
            var resposta = Ler(pedido);
            if (pedido.result == UnityWebRequest.Result.Success && resposta != null)
                return (EstadoLogin.Sucesso, resposta);
            if (pedido.responseCode == 0 || pedido.responseCode >= 500)
                return (EstadoLogin.SemConexao, null);
            var codigo = ((string)resposta?["error"]?["message"] ?? string.Empty).Split(' ', ':')[0];
            var estado = Traduzir(codigo, pedido.responseCode);
            if (estado == EstadoLogin.Recusado)
                Debug.LogWarning($"[Conta] {metodo} recusado: {pedido.responseCode} {codigo}"); // so o codigo, nunca o corpo
            return (estado, null);
        }

        static EstadoLogin Traduzir(string codigo, long http) => codigo switch
        {
            "EMAIL_NOT_FOUND" or "INVALID_PASSWORD" or "INVALID_LOGIN_CREDENTIALS" or "USER_DISABLED" => EstadoLogin.Incorreto,
            "TOO_MANY_ATTEMPTS_TRY_LATER" => EstadoLogin.Bloqueio,
            "EMAIL_EXISTS" => EstadoLogin.EmailEmUso,
            "INVALID_EMAIL" => EstadoLogin.EmailInvalido,
            "WEAK_PASSWORD" => EstadoLogin.SenhaFraca,
            _ => http == 429 ? EstadoLogin.Bloqueio : EstadoLogin.Recusado
        };

        static JObject Ler(UnityWebRequest pedido)
        {
            try { return JObject.Parse(pedido.downloadHandler.text); }
            catch (Exception) { return null; }
        }
    }

    public static class Rede
    {
        public static async Task EnviarAsync(UnityWebRequest pedido, int limite, CancellationToken ct)
        {
            pedido.timeout = limite;
            var envio = pedido.SendWebRequest();
            while (!envio.isDone)
            {
                if (ct.IsCancellationRequested)
                    pedido.Abort();
                ct.ThrowIfCancellationRequested();
                await Task.Yield();
            }
        }
    }
}
