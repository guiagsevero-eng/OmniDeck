using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;

namespace OmniDeck.Acesso
{
    /// <summary>
    /// Login do Google feito pelo proprio Firebase, em uma pagina local aberta no navegador do sistema (signInWithPopup).
    /// O Google exige client secret na troca direta do codigo, e ele nao pode ficar no executavel; aqui nao ha segredo nenhum.
    /// A pagina so responde nesta maquina e so com o state sorteado; o token volta no corpo do pedido, nunca no endereco.
    /// </summary>
    public static class LoginPaginaFirebase
    {
        const string Sdk = "https://www.gstatic.com/firebasejs/12.15.0/";
        const int EsperaMaxima = 120, CorpoMaximo = 16384;

        public static async Task<(EstadoLogin, string token, string usuario)> EntrarAsync(string chave, string dominio, string simulador, CancellationToken ct)
        {
            var escuta = new TcpListener(IPAddress.Loopback, 0);
            escuta.Start();
            try
            {
                var porta = ((IPEndPoint)escuta.LocalEndpoint).Port;
                var state = LoginNavegador.Sortear();
                var endereco = $"http://localhost:{porta}/?state={state}";
                if (simulador != null)
                    UnityWebRequest.Get($"{simulador}/navegador?porta={porta}&state={state}").SendWebRequest(); // nos testes, sem navegador
                else
                    Application.OpenURL(endereco);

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
                    conexao.ReceiveTimeout = conexao.SendTimeout = 1500;
                    var resposta = await Task.Run(() => Atender(conexao, porta, state, chave, dominio));
                    if (resposta != null)
                        return (EstadoLogin.Sucesso, (string)resposta["token"], (string)resposta["usuario"]);
                }
                return (EstadoLogin.Expirou, null, null);
            }
            finally { escuta.Stop(); }
        }

        // Devolve o corpo so quando a pagina entrega o login com o state certo.
        static JObject Atender(TcpClient conexao, int porta, string state, string chave, string dominio)
        {
            try
            {
                var fluxo = conexao.GetStream();
                var dados = new byte[8192 + CorpoMaximo];
                int lidos = 0, corpo = -1, tamanho = 0;
                string cabecalho = null;
                while (lidos < dados.Length && (corpo < 0 || lidos < corpo + tamanho))
                {
                    var n = fluxo.Read(dados, lidos, dados.Length - lidos);
                    if (n <= 0)
                        break;
                    lidos += n;
                    if (corpo >= 0)
                        continue;
                    var texto = Encoding.ASCII.GetString(dados, 0, lidos);
                    var meio = texto.IndexOf("\r\n\r\n", StringComparison.Ordinal);
                    if (meio < 0)
                        continue;
                    corpo = meio + 4;
                    cabecalho = texto.Substring(0, meio);
                    int.TryParse(Campo(cabecalho, "Content-Length"), out tamanho);
                    if (tamanho < 0 || tamanho > CorpoMaximo)
                        return null;
                }
                if (cabecalho == null || Campo(cabecalho, "Host") != "localhost:" + porta) // recusa outro nome apontado para ca
                {
                    Responder(fluxo, "403 Forbidden", "text/plain", string.Empty);
                    return null;
                }
                var pedido = cabecalho.Split('\r')[0];
                if (pedido.StartsWith("GET /?state=" + state + " ", StringComparison.Ordinal))
                {
                    Responder(fluxo, "200 OK", "text/html", Pagina(chave, dominio));
                    return null;
                }
                if (pedido.StartsWith("POST /entrar ", StringComparison.Ordinal))
                {
                    var recebido = JObject.Parse(Encoding.UTF8.GetString(dados, corpo, lidos - corpo));
                    if ((string)recebido["state"] == state && !string.IsNullOrEmpty((string)recebido["token"]))
                    {
                        Responder(fluxo, "200 OK", "text/plain", "ok");
                        return recebido;
                    }
                }
                Responder(fluxo, "404 Not Found", "text/plain", string.Empty);
            }
            catch (Exception e) when (e is IOException || e is Newtonsoft.Json.JsonException || e is SocketException || e is ObjectDisposedException) { }
            return null;
        }

        static string Campo(string cabecalho, string nome)
        {
            foreach (var linha in cabecalho.Split(new[] { "\r\n" }, StringSplitOptions.None))
                if (linha.StartsWith(nome + ":", StringComparison.OrdinalIgnoreCase))
                    return linha.Substring(nome.Length + 1).Trim();
            return null;
        }

        static void Responder(Stream fluxo, string situacao, string tipo, string corpo)
        {
            var bytes = Encoding.UTF8.GetBytes(corpo);
            var inicio = Encoding.ASCII.GetBytes($"HTTP/1.1 {situacao}\r\nContent-Type: {tipo}; charset=utf-8\r\nContent-Length: {bytes.Length}\r\nCache-Control: no-store\r\nReferrer-Policy: no-referrer\r\nX-Content-Type-Options: nosniff\r\nX-Frame-Options: DENY\r\nConnection: close\r\n\r\n");
            fluxo.Write(inicio, 0, inicio.Length);
            fluxo.Write(bytes, 0, bytes.Length);
        }

        static string Pagina(string chave, string dominio) => @"<!DOCTYPE html><html lang=""pt-BR""><meta charset=""utf-8""><title>OmniDeck</title>
<style>body{margin:0;min-height:100vh;display:grid;place-content:center;gap:20px;text-align:center;background:#050b18;color:#f4f8fd;font:18px system-ui,sans-serif}
button{font:inherit;padding:14px 28px;border:0;border-radius:30px;background:#fff;color:#1a1d24;cursor:pointer}button:disabled{opacity:.5;cursor:default}</style>
<h1>OmniDeck</h1><p id=""aviso"">Carregando...</p><button id=""entrar"" disabled>Continuar com Google</button>
<script type=""module"">
const aviso=document.getElementById('aviso'),botao=document.getElementById('entrar'),state=new URLSearchParams(location.search).get('state');
history.replaceState(null,'','/');
try{
const {initializeApp}=await import('" + Sdk + @"firebase-app.js');
const {initializeAuth,inMemoryPersistence,browserPopupRedirectResolver,GoogleAuthProvider,signInWithPopup}=await import('" + Sdk + @"firebase-auth.js');
const auth=initializeAuth(initializeApp(" + new JObject { ["apiKey"] = chave, ["authDomain"] = dominio }.ToString(Newtonsoft.Json.Formatting.None) + @"),{persistence:inMemoryPersistence,popupRedirectResolver:browserPopupRedirectResolver});
aviso.textContent='Entre com a sua conta para voltar ao jogo.';botao.disabled=false;
botao.onclick=async()=>{botao.disabled=true;try{
const google=new GoogleAuthProvider();google.setCustomParameters({prompt:'select_account'});
const {user}=await signInWithPopup(auth,google);
const r=await fetch('/entrar',{method:'POST',body:JSON.stringify({state,token:user.refreshToken,usuario:user.email})});
if(!r.ok)throw new Error();aviso.textContent='Tudo certo. Pode fechar esta aba e voltar ao OmniDeck.';botao.remove();
}catch(e){aviso.textContent='O login não foi concluído. Tente de novo.';botao.disabled=false}};
}catch(e){aviso.textContent='Não foi possível abrir o login do Google. Confira a internet e tente de novo pelo jogo.'}
</script></html>";
    }
}
