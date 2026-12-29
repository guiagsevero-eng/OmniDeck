using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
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
    /// OAuth do Discord para aplicativo publico (docs.discord.com/developers/topics/oauth2): navegador do sistema, PKCE S256,
    /// state e retorno em 127.0.0.1.
    /// Nao usa client secret, que nao pode ficar no executavel.
    /// </summary>
    public static class LoginNavegador
    {
        public struct Servico
        {
            public string Cliente, Autorizacao, Troca, Escopo, Caminho;
            /// <summary>O Discord exige o endereco de retorno exatamente como foi cadastrado.</summary>
            public int Porta;
            public bool Simulado;
        }

        const int EsperaMaxima = 120;

        public static async Task<(EstadoLogin, JObject)> EntrarAsync(Servico servico, CancellationToken ct)
        {
            var escuta = new TcpListener(IPAddress.Loopback, servico.Porta);
            try { escuta.Start(); }
            catch (SocketException)
            {
                Debug.LogWarning("[Conta] a porta de retorno esta em uso: " + servico.Porta);
                return (EstadoLogin.Recusado, null);
            }
            try
            {
                var retorno = "http://127.0.0.1:" + ((IPEndPoint)escuta.LocalEndpoint).Port + servico.Caminho;
                string verificador = Sortear(), state = Sortear();
                string desafio;
                using (var sha = SHA256.Create())
                    desafio = Base64Url(sha.ComputeHash(Encoding.ASCII.GetBytes(verificador)));
                var pagina = servico.Autorizacao + $"?response_type=code&scope={Uri.EscapeDataString(servico.Escopo)}&client_id={Uri.EscapeDataString(servico.Cliente)}"
                    + $"&redirect_uri={Uri.EscapeDataString(retorno)}&state={state}&code_challenge={desafio}&code_challenge_method=S256";
                if (servico.Simulado)
                    UnityWebRequest.Get(pagina).SendWebRequest(); // nos testes o simulador devolve o retorno, sem navegador
                else
                    Application.OpenURL(pagina);

                var codigo = await EsperarRetornoAsync(escuta, state, ct);
                if (codigo == null)
                    return (EstadoLogin.Expirou, null);

                using var pedido = UnityWebRequest.Post(servico.Troca, new Dictionary<string, string>
                {
                    ["client_id"] = servico.Cliente, ["code"] = codigo, ["code_verifier"] = verificador,
                    ["grant_type"] = "authorization_code", ["redirect_uri"] = retorno
                });
                pedido.redirectLimit = 0;
                await Rede.EnviarAsync(pedido, 15, ct);
                if (pedido.responseCode == 0 || pedido.responseCode >= 500)
                    return (EstadoLogin.SemConexao, null);
                JObject resposta = null;
                try { resposta = JObject.Parse(pedido.downloadHandler.text); } catch (Exception) { }
                if (pedido.result == UnityWebRequest.Result.Success && resposta != null)
                    return (EstadoLogin.Sucesso, resposta);
                Debug.LogWarning($"[Conta] {new Uri(servico.Troca).Host} recusou a troca: {pedido.responseCode} {(string)resposta?["error"]}");
                return (EstadoLogin.Recusado, null);
            }
            finally { escuta.Stop(); }
        }

        // Aceita conexoes ate chegar o retorno com o state certo. Outro programa batendo na porta e ignorado.
        static async Task<string> EsperarRetornoAsync(TcpListener escuta, string state, CancellationToken ct)
        {
            var fim = Time.realtimeSinceStartup + EsperaMaxima;
            while (Time.realtimeSinceStartup < fim)
            {
                ct.ThrowIfCancellationRequested();
                if (!escuta.Pending())
                {
                    await Task.Yield();
                    continue;
                }
                using var conexao = escuta.AcceptTcpClient();
                conexao.ReceiveTimeout = conexao.SendTimeout = 2000;
                var (nosso, codigo) = await Task.Run(() => Atender(conexao, state));
                if (nosso)
                    return codigo;
            }
            return null;
        }

        static (bool, string) Atender(TcpClient conexao, string state)
        {
            try
            {
                var fluxo = conexao.GetStream();
                var dados = new byte[8192];
                var lidos = 0;
                while (lidos < dados.Length)
                {
                    var n = fluxo.Read(dados, lidos, dados.Length - lidos);
                    if (n <= 0)
                        break;
                    lidos += n;
                    if (Encoding.ASCII.GetString(dados, 0, lidos).Contains("\r\n"))
                        break;
                }
                var linha = Encoding.ASCII.GetString(dados, 0, lidos).Split('\r')[0].Split(' ');
                var campos = linha.Length > 1 && linha[1].Contains("?")
                    ? linha[1].Substring(linha[1].IndexOf('?') + 1).Split('&').Select(c => c.Split(new[] { '=' }, 2)).Where(c => c.Length == 2)
                        .GroupBy(c => c[0]).ToDictionary(g => g.Key, g => Uri.UnescapeDataString(g.First()[1]))
                    : new Dictionary<string, string>();
                var nosso = campos.TryGetValue("state", out var recebido) && recebido == state;
                campos.TryGetValue("code", out var codigo);
                var texto = nosso && codigo != null ? "Tudo certo. Volte para o OmniDeck." : "O login nao foi concluido. Volte para o OmniDeck.";
                var pagina = $"<!DOCTYPE html><meta charset=utf-8><title>OmniDeck</title><body style=\"font:20px sans-serif;background:#050b18;color:#fff;text-align:center;padding-top:20vh\">{texto}";
                var resposta = Encoding.UTF8.GetBytes($"HTTP/1.1 {(nosso ? "200 OK" : "400 Bad Request")}\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {Encoding.UTF8.GetByteCount(pagina)}\r\nConnection: close\r\n\r\n{pagina}");
                fluxo.Write(resposta, 0, resposta.Length);
                return (nosso, codigo);
            }
            catch (Exception) { return (false, null); }
        }

        internal static string Sortear()
        {
            var dados = new byte[32];
            using (var fonte = RandomNumberGenerator.Create())
                fonte.GetBytes(dados);
            return Base64Url(dados);
        }

        static string Base64Url(byte[] dados) => Convert.ToBase64String(dados).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
