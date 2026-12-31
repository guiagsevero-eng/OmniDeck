using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Threading;

namespace OmniDeck.Entrega
{
    /// <summary>De onde vem a versao: um endereco https ou uma pasta. So leitura.</summary>
    public sealed class Fonte
    {
        readonly string raiz;
        readonly bool web;
        // Hospedagens como o GitHub desviam cada pedido para um endereco que vale por alguns minutos.
        readonly ConcurrentDictionary<string, (Uri onde, DateTime ate)> desvios = new ConcurrentDictionary<string, (Uri, DateTime)>();
        /// <summary>So para teste: milissegundos parados a cada leitura, para ver o andamento com uma pasta local.</summary>
        internal static int Freio;
        readonly Ritmo ritmo = new Ritmo();
        /// <summary>A rede falhou mais de uma vez seguida e o download esta esperando ela voltar.</summary>
        public event Action Esperando;

        public Fonte(string raiz)
        {
            this.raiz = raiz.Trim().TrimEnd('/', '\\');
            web = this.raiz.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
            if (!web && !Path.IsPathRooted(this.raiz))
                throw new InvalidOperationException("Endereço de atualização inválido.");
            ServicePointManager.DefaultConnectionLimit = 16;
        }

        public byte[] Tudo(string nome, int espera)
        {
            if (!web)
                return File.ReadAllBytes(Path.Combine(raiz, nome));
            for (var tentativa = 1; ; tentativa++)
                try
                {
                    using (var r = Pedir(nome, espera, null))
                    using (var s = r.GetResponseStream())
                    using (var m = new MemoryStream())
                    {
                        s.CopyTo(m);
                        return m.ToArray();
                    }
                }
                // Quem ja tem o jogo consulta com espera curta e, sem internet, abre logo a versao que tem.
                catch (Exception e) when ((e is WebException || e is IOException) && espera >= 15000 && tentativa < 4)
                {
                    Thread.Sleep(2000 * tentativa);
                }
        }

        /// <summary>Um trecho de um pacote. Tenta de novo quando a rede falha.</summary>
        public byte[] Trecho(string nome, long inicio, int tamanho, Action<int> andou, CancellationToken parar)
        {
            for (var tentativa = 1; ; tentativa++)
            {
                var lidos = 0;
                try
                {
                    var dados = new byte[tamanho];
                    using (var origem = Abrir(nome, inicio, tamanho))
                        while (lidos < tamanho)
                        {
                            parar.ThrowIfCancellationRequested();
                            var n = origem.Read(dados, lidos, Math.Min(tamanho - lidos, 256 * 1024));
                            if (n == 0)
                                throw new IOException("O download terminou antes da hora.");
                            lidos += n;
                            andou(n);
                            if (web)
                                ritmo.Passou(n, parar);
                            if (Freio > 0)
                                Thread.Sleep(Freio);
                        }
                    return dados;
                }
                catch (Exception e) when ((e is WebException || e is IOException) && !(e is FileNotFoundException) && tentativa < (web ? 15 : 6))
                {
                    andou(-lidos);
                    // Uma internet que cai e volta nao pode perder a instalacao: insiste por uns cinco minutos.
                    if (tentativa > 1)
                        Esperando?.Invoke();
                    if (parar.WaitHandle.WaitOne(Math.Min(30000, 1000 * tentativa * tentativa)))
                        parar.ThrowIfCancellationRequested();
                }
            }
        }

        Stream Abrir(string nome, long inicio, int tamanho)
        {
            if (!web)
            {
                var arquivo = new FileStream(Path.Combine(raiz, nome), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16);
                arquivo.Position = inicio;
                return arquivo;
            }
            var resposta = Pedir(nome, 30000, (inicio, inicio + tamanho - 1));
            if (resposta.StatusCode != HttpStatusCode.PartialContent)
            {
                resposta.Dispose();
                throw new InvalidOperationException("O servidor não entrega partes de arquivo.");
            }
            return resposta.GetResponseStream();
        }

        HttpWebResponse Pedir(string nome, int espera, (long de, long ate)? trecho)
        {
            var conhecido = trecho.HasValue && desvios.TryGetValue(nome, out var d) && d.ate > DateTime.UtcNow;
            var pedido = (HttpWebRequest)WebRequest.Create(conhecido ? desvios[nome].onde : new Uri(raiz + "/" + Uri.EscapeDataString(nome)));
            pedido.UserAgent = "OmniDeck";
            pedido.Timeout = espera;
            pedido.ReadWriteTimeout = 30000;
            pedido.CachePolicy = new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.BypassCache);
            if (trecho.HasValue)
                pedido.AddRange(trecho.Value.de, trecho.Value.ate);
            HttpWebResponse resposta;
            try
            {
                resposta = (HttpWebResponse)pedido.GetResponse();
            }
            catch (WebException e)
            {
                if (e.Response != null)
                    desvios.TryRemove(nome, out _); // venceu: a proxima tentativa pergunta de novo
                throw;
            }
            if (resposta.ResponseUri.Scheme != "https")
            {
                resposta.Dispose();
                throw new InvalidOperationException("O servidor desviou para um endereço sem proteção.");
            }
            if (trecho.HasValue && !conhecido)
                desvios[nome] = (resposta.ResponseUri, DateTime.UtcNow.AddMinutes(30));
            return resposta;
        }
    }
}
