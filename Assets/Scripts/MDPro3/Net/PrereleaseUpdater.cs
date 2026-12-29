using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace MDPro3.Net
{
    /// <summary>
    /// Atualiza as cartas de pre-lancamento na tela de entrada, antes de o jogo abrir os pacotes.
    /// Sem rede ou com falha, o jogo entra com o pacote que ja estiver instalado.
    /// </summary>
    public static class PrereleaseUpdater
    {
        const string VersionKey = "Prerelease";
        const int VersionTimeout = 10;
        const float StallTimeout = 20f;
        const int Connections = 4;
        // -esperapre <segundos> encurta a espera nos testes.
        static float MaxWait
        {
            get
            {
                var args = Environment.GetCommandLineArgs();
                var i = Array.IndexOf(args, "-esperapre");
                return i >= 0 && i + 1 < args.Length && float.TryParse(args[i + 1], out var value) ? value : 45f;
            }
        }
        const string PendingKey = "PrereleasePending";

        /// <summary>Ha um download em segundo plano.</summary>
        public static bool EmAndamento { get; private set; }

        /// <summary>A ultima execucao nao conseguiu consultar, baixar ou instalar.</summary>
        public static bool Falhou { get; private set; }

        class Runner : MonoBehaviour { }

        // Um erro aqui nunca pode prender o jogador na tela de entrada.
        public static IEnumerator Run(Action<string, float> report)
        {
            // Servidor lento: depois de MaxWait o jogo entra e o download continua; o pacote vale na proxima entrada.
            var host = new GameObject("PrereleaseUpdater").AddComponent<Runner>();
            UnityEngine.Object.DontDestroyOnLoad(host.gameObject);
            entering = true;
            Falhou = false;
            EmAndamento = true;
            host.StartCoroutine(Guard((message, progress) => { if (entering) report(message, progress); }));
            var started = Time.realtimeSinceStartup;
            var limit = MaxWait;
            while (EmAndamento && Time.realtimeSinceStartup - started < limit)
                yield return null;
            entering = false;
            if (EmAndamento)
                Debug.Log("[Prerelease] continua em segundo plano");
        }

        static bool entering;

        static IEnumerator Guard(Action<string, float> report)
        {
            var steps = UpdatePack(report);
            while (true)
            {
                object step;
                try
                {
                    if (!steps.MoveNext())
                        break;
                    step = steps.Current;
                }
                catch (Exception e)
                {
                    Debug.Log("[Prerelease] erro: " + e.Message);
                    Falhou = true;
                    break;
                }
                yield return step;
            }
            (steps as IDisposable)?.Dispose();
            EmAndamento = false;
        }

        static IEnumerator UpdatePack(Action<string, float> report)
        {
            // A opcao saiu das Configuracoes: o suporte fica sempre ligado.
            Config.SetBool("Expansions", true);
            Config.Save();

            report(InterString.Get("正在检查先行卡更新"), 0f);

            var target = Path.GetFullPath(Path.Combine(Program.expansionsPath, Path.GetFileName(Settings.Data.PrereleasePackUrl)));
            var pending = Config.Get(PendingKey, string.Empty);
            if (pending.Length > 0 && File.Exists(target + ".part"))
                Install(target + ".part", target, pending);
            Config.Set(PendingKey, string.Empty);

            string version;
            using (var request = UnityWebRequest.Get(Settings.Data.PrereleasePackVersionUrl))
            {
                request.timeout = VersionTimeout;
                request.SetRequestHeader("Cache-Control", "no-cache");
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success)
                {
                    Debug.Log("[Prerelease] sem resposta: " + request.error);
                    Falhou = true;
                    yield break;
                }
                version = request.downloadHandler.text.Replace("\r", "").Split('\n')[0].Trim();
            }

            var file = Path.GetFullPath(Path.Combine(Program.expansionsPath, Path.GetFileName(Settings.Data.PrereleasePackUrl)));
            if (version.Length == 0 || (File.Exists(file) && Config.Get(VersionKey, "0") == version))
            {
                Debug.Log("[Prerelease] em dia: " + version);
                yield break;
            }

            Directory.CreateDirectory(Program.expansionsPath);
            var part = file + ".part";
            var started = Time.realtimeSinceStartup;
            var requests = new List<UnityWebRequest>();
            try
            {
                var url = Settings.Data.PrereleasePackUrl;
                long length = 0;
                using (var head = UnityWebRequest.Head(url))
                {
                    head.timeout = VersionTimeout;
                    yield return head.SendWebRequest();
                    if (head.result == UnityWebRequest.Result.Success
                        && head.GetResponseHeader("Accept-Ranges") == "bytes"
                        && long.TryParse(head.GetResponseHeader("Content-Length"), out length))
                        url = head.url; // endereco final, depois do redirecionamento
                }

                // O servidor limita cada conexao; em partes simultaneas o pacote chega varias vezes mais rapido.
                var count = length > 0 ? Connections : 1;
                for (var i = 0; i < count; i++)
                {
                    var request = UnityWebRequest.Get(url);
                    if (count > 1)
                        request.SetRequestHeader("Range", $"bytes={length * i / count}-{length * (i + 1) / count - 1}");
                    requests.Add(request);
                    request.SendWebRequest();
                }

                ulong received = 0;
                var lastProgress = Time.realtimeSinceStartup;
                while (requests.Exists(r => !r.isDone))
                {
                    ulong total = 0;
                    var progress = 0f;
                    foreach (var request in requests)
                    {
                        total += request.downloadedBytes;
                        progress += Mathf.Clamp01(request.downloadProgress) / count;
                    }
                    if (total != received)
                    {
                        received = total;
                        lastProgress = Time.realtimeSinceStartup;
                    }
                    else if (Time.realtimeSinceStartup - lastProgress > StallTimeout)
                        requests.ForEach(r => r.Abort());

                    report(InterString.Get("正在更新先行卡[?]", Mathf.FloorToInt(progress * 100f) + "%"), progress);
                    yield return null;
                }

                var failed = requests.Find(r => r.result != UnityWebRequest.Result.Success
                    || r.responseCode != (count > 1 ? 206 : 200));
                if (failed != null)
                {
                    Debug.Log($"[Prerelease] download falhou: {failed.responseCode} {failed.error}");
                    Falhou = true;
                    yield break;
                }

                using (var stream = File.Create(part))
                    foreach (var request in requests)
                    {
                        var data = request.downloadHandler.data;
                        stream.Write(data, 0, data.Length);
                    }
            }
            finally
            {
                requests.ForEach(r => r.Dispose());
            }
            Debug.Log($"[PrereleaseTime] {Time.realtimeSinceStartup - started:0.0}s, {requests.Count} conexoes");

            if (entering)
                Install(part, file, version);
            else
            {
                Config.Set(PendingKey, version);
                Config.Save();
                Debug.Log("[Prerelease] pronto para a proxima entrada: " + version);
            }
        }

        // So troca o pacote instalado depois de conferir que o novo esta inteiro.
        static void Install(string part, string file, string version)
        {
            try
            {
                if (!Ionic.Zip.ZipFile.IsZipFile(part, true))
                    throw new InvalidDataException("pacote baixado esta corrompido");

                if (File.Exists(file))
                    File.Replace(part, file, null);
                else
                    File.Move(part, file);

                Config.Set(VersionKey, version);
                Config.Save();
                Debug.Log("[Prerelease] atualizado: " + version);
            }
            catch (Exception e)
            {
                Debug.Log("[Prerelease] nao instalado: " + e.Message);
                Falhou = true;
                if (File.Exists(part))
                    File.Delete(part);
            }
        }
    }
}
