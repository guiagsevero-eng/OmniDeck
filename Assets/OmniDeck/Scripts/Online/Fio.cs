using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace OmniDeck.Online
{
    /// <summary>
    /// Uma conexao com o servidor. Le e escreve fora da linha principal; quem usa busca o que chegou em <see cref="Proximo"/>.
    /// Endereco seguro usa a validacao de certificado do sistema, sem excecao.
    /// </summary>
    public sealed class Fio
    {
        const int Vida = 15000, Mudo = 40000, Abrir = 15000, MaiorQuadro = 1 << 20;

        readonly ConcurrentQueue<(byte[] quadro, string texto)> chegou = new ConcurrentQueue<(byte[], string)>();
        readonly BlockingCollection<(byte[] dados, WebSocketMessageType tipo)> saida = new BlockingCollection<(byte[], WebSocketMessageType)>();
        readonly CancellationTokenSource fim = new CancellationTokenSource();
        readonly ClientWebSocket ligacao = new ClientWebSocket();
        int ultimoSinal;

        public volatile bool Aberto;
        volatile bool acabou;
        /// <summary>A conexao terminou e nao ha mais nada para ler.</summary>
        public bool Acabou => acabou && chegou.IsEmpty;

        public Fio(Uri endereco, IEnumerable<KeyValuePair<string, string>> cabecalhos)
        {
            foreach (var par in cabecalhos)
                ligacao.Options.SetRequestHeader(par.Key, par.Value);
            Task.Run(() => Correr(endereco));
        }

        public bool Proximo(out byte[] quadro, out string texto)
        {
            var ha = chegou.TryDequeue(out var item);
            (quadro, texto) = item;
            return ha;
        }

        public void Mandar(byte[] dados) => Por(dados, WebSocketMessageType.Binary);
        public void Mandar(string texto) => Por(Encoding.UTF8.GetBytes(texto), WebSocketMessageType.Text);

        void Por(byte[] dados, WebSocketMessageType tipo)
        {
            try { saida.Add((dados, tipo)); }
            catch (InvalidOperationException) { } // ja estava fechando
        }

        /// <summary>Manda o que falta e desliga.</summary>
        public void Fechar()
        {
            saida.CompleteAdding();
            fim.CancelAfter(2000);
        }

        async Task Correr(Uri endereco)
        {
            try
            {
                using (var limite = CancellationTokenSource.CreateLinkedTokenSource(fim.Token))
                {
                    limite.CancelAfter(Abrir);
                    await ligacao.ConnectAsync(endereco, limite.Token);
                }
                ultimoSinal = Environment.TickCount;
                Aberto = true;
                var escrita = Task.Run(Escrever);
                await Ler();
                fim.Cancel();
                await escrita;
            }
            // So o tipo do erro: a mensagem pode trazer o endereco com o codigo da sala.
            catch (Exception erro)
            {
                if (!fim.IsCancellationRequested)
                    Debug.LogWarning("[Online] conexao: " + (erro.InnerException ?? erro).GetType().Name);
            }
            finally
            {
                Aberto = false;
                acabou = true;
                fim.Cancel();
                ligacao.Dispose();
            }
        }

        async Task Ler()
        {
            var parte = new byte[8192];
            using var junto = new MemoryStream();
            while (ligacao.State == WebSocketState.Open || ligacao.State == WebSocketState.CloseSent)
            {
                var r = await ligacao.ReceiveAsync(new ArraySegment<byte>(parte), fim.Token);
                Volatile.Write(ref ultimoSinal, Environment.TickCount);
                if (r.MessageType == WebSocketMessageType.Close)
                    return;
                junto.Write(parte, 0, r.Count);
                if (junto.Length > MaiorQuadro)
                    throw new InvalidDataException();
                if (!r.EndOfMessage)
                    continue;
                var dados = junto.ToArray();
                junto.SetLength(0);
                if (r.MessageType == WebSocketMessageType.Binary)
                    chegou.Enqueue((dados, null));
                else
                {
                    var texto = Encoding.UTF8.GetString(dados);
                    if (texto != "pong")
                        chegou.Enqueue((null, texto));
                }
            }
        }

        async Task Escrever()
        {
            try
            {
                while (!fim.IsCancellationRequested)
                {
                    if (saida.TryTake(out var item, Vida, fim.Token))
                        await ligacao.SendAsync(new ArraySegment<byte>(item.dados), item.tipo, true, fim.Token);
                    else if (saida.IsCompleted)
                    {
                        await ligacao.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, string.Empty, fim.Token);
                        return;
                    }
                    else if (Environment.TickCount - Volatile.Read(ref ultimoSinal) > Mudo)
                        break; // a rede sumiu sem avisar
                    else
                        await ligacao.SendAsync(new ArraySegment<byte>(Encoding.ASCII.GetBytes("ping")), WebSocketMessageType.Text, true, fim.Token);
                }
            }
            catch (Exception) { }
            fim.Cancel();
        }

        /// <summary>So para os testes: corta a conexao como uma queda de internet.</summary>
        internal void Cortar() => fim.Cancel();
    }
}
