using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using MDPro3;
using OmniDeck.UI;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace OmniDeck.Acesso
{
    /// <summary>
    /// Procura a versao nova durante o carregamento. Quem baixa e confere a assinatura e o OmniDeck-Atualizador.exe, escondido; aqui so aparece o andamento.
    /// Sem internet, sem atualizador ou com qualquer erro, o jogo abre normalmente.
    /// </summary>
    public sealed class AtualizacaoDoJogo
    {
        const string Programa = "OmniDeck-Atualizador.exe";
        const float EsperaPelaResposta = 8f, EsperaParado = 60f;
        /// <summary>So para teste: -testeatualizar "pasta ou endereco" troca o lugar de onde vem a versao.</summary>
        const string Teste = "-testeatualizar";

        readonly ConcurrentQueue<string> linhas = new ConcurrentQueue<string>();
        readonly string pasta, fonte;
        Process processo;

        AtualizacaoDoJogo(string pasta, string fonte) => (this.pasta, this.fonte) = (pasta, fonte);

        /// <summary>Comeca a procurar sem prender a abertura. Nulo quando esta copia do jogo nao veio do instalador.</summary>
        public static AtualizacaoDoJogo Comecar()
        {
            if (Application.isEditor)
                return null;
            var args = Environment.GetCommandLineArgs();
            var i = Array.FindIndex(args, a => a.Equals(Teste, StringComparison.OrdinalIgnoreCase));
            var pasta = Path.GetDirectoryName(Application.dataPath);
            if (!File.Exists(Path.Combine(pasta, Programa)) || !File.Exists(Path.Combine(pasta, ".omnideck", "instalado.gz")))
                return null;
            var esta = new AtualizacaoDoJogo(pasta, i >= 0 && i + 1 < args.Length ? args[i + 1] : null);
            try
            {
                esta.processo = esta.Chamar("--jogo", true);
                esta.processo.OutputDataReceived += (_, e) => { if (e.Data != null) esta.linhas.Enqueue(e.Data); };
                esta.processo.BeginOutputReadLine();
                return esta;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Atualizacao] nao abriu: " + e.Message);
                return null;
            }
        }

        Process Chamar(string modo, bool ouvir)
        {
            var pedido = $"{modo} --pai {Process.GetCurrentProcess().Id}" + (fonte == null ? string.Empty : $" --teste --fonte \"{fonte}\"");
            return Process.Start(new ProcessStartInfo(Path.Combine(pasta, Programa), pedido)
            {
                WorkingDirectory = pasta, UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = ouvir, StandardOutputEncoding = ouvir ? Encoding.UTF8 : null
            });
        }

        /// <summary>Espera a resposta e mostra o download. Verdadeiro quando o jogo precisa fechar para terminar a troca.</summary>
        public async Task<bool> EsperarAsync(CarregamentoTela tela, CancellationToken ct)
        {
            var limite = Time.realtimeSinceStartup + EsperaPelaResposta;
            var parte = 0f;
            tela.Mostrar(0f, InterString.Get("Procurando atualizações"));
            try
            {
                while (Time.realtimeSinceStartup < limite)
                {
                    ct.ThrowIfCancellationRequested();
                    while (linhas.TryDequeue(out var linha))
                    {
                        var campos = linha.Split('|');
                        switch (campos[0])
                        {
                            case "A" when campos.Length > 2:
                                float.TryParse(campos[2], NumberStyles.Float, CultureInfo.InvariantCulture, out parte);
                                limite = Time.realtimeSinceStartup + EsperaParado;
                                tela.Mostrar(Mathf.Clamp01(parte) * 100f, campos[1]);
                                break;
                            case "PRONTO":
                                Debug.Log("[Atualizacao] baixada: " + linha);
                                tela.Mostrar(100f, InterString.Get("Atualização pronta. O jogo vai reabrir"));
                                await Pausa(1.2f, ct);
                                Chamar("--trocar", false);
                                return true;
                            case "NADA":
                                Debug.Log("[Atualizacao] nenhuma");
                                return false;
                            case "ERRO":
                                Debug.LogWarning("[Atualizacao] " + linha);
                                return false;
                        }
                    }
                    if (processo.HasExited && linhas.IsEmpty)
                    {
                        await Pausa(0.2f, ct); // a ultima linha pode chegar depois do fim
                        if (linhas.IsEmpty)
                            return false;
                    }
                    await Task.Yield();
                }
                Debug.LogWarning("[Atualizacao] sem resposta; fica para a proxima abertura");
                return false;
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                Debug.LogWarning("[Atualizacao] " + e.Message);
                return false;
            }
            finally
            {
                // O que ja baixou fica guardado; o jogo aberto nao divide a internet com ele.
                try { if (!processo.HasExited) processo.Kill(); } catch (Exception) { }
                tela.Mostrar(0f, InterString.Get("Abrindo o OmniDeck"));
            }
        }

        static async Task Pausa(float segundos, CancellationToken ct)
        {
            for (var fim = Time.realtimeSinceStartup + segundos; Time.realtimeSinceStartup < fim;)
            {
                ct.ThrowIfCancellationRequested();
                await Task.Yield();
            }
        }
    }
}
