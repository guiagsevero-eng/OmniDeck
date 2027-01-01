using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using MDPro3;
using MDPro3.UI;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using OmniDeck.Acesso;
using OmniDeck.Economia;
using UnityEngine;

namespace OmniDeck.Perfil
{
    /// <summary>
    /// O progresso da conta no banco dela: Omnis, cartas, decks, personagens, missoes, aparencia e replays. So o dono le e grava
    /// (regras em firebase/firestore.rules). O jogo continua gravando neste computador e envia uma copia; ao entrar, traz a da conta.
    /// Quando os dois lados mudaram, quem decide e o jogador, e o lado que sai fica guardado em "guardado", na pasta da conta.
    /// </summary>
    public static class ProgressoNaConta
    {
        public enum Estado
        {
            /// <summary>Sem conta do Firebase, ou o banco ainda nao aceita o progresso.</summary>
            SemServico,
            EmDia,
            /// <summary>Instalacao nova que nao conseguiu ler a conta.</summary>
            Falhou,
            /// <summary>A conta e este computador mudaram cada um para um lado.</summary>
            Escolher,
            /// <summary>Gravado por um jogo mais novo que este.</summary>
            JogoAntigo
        }

        const string Colecao = "omnideck_progresso";
        const int Formato = 1, MaximoDeReplays = 50, MaximoDoTexto = 900000;
        const float DepoisDeFalhar = 120f;
        // Mudam sozinhos e nao sao progresso.
        static readonly string[] foraDaCopia = { "colecaoEnviada" };

        /// <summary>Segundos sem nenhuma mudanca antes de enviar.</summary>
        public static float Espera = 20f;
        public static int Envios { get; private set; }
        public static bool Conflito { get; private set; }

        /// <summary>O que este computador sabe da copia que esta na conta.</summary>
        sealed class Marca
        {
            public string hora, marca, aparencia, enviando;
            /// <summary>Por arquivo de replay, a marca do que esta ou ja esteve na conta.</summary>
            public Dictionary<string, string> replays = new Dictionary<string, string>();
        }

        sealed class Pacote
        {
            public int formato = Formato;
            public string economia;
            public SortedDictionary<string, string> decks = new SortedDictionary<string, string>(StringComparer.Ordinal);
            public SortedDictionary<string, string> aparencia = new SortedDictionary<string, string>(StringComparer.Ordinal);
        }

        static Marca marca = new Marca();
        static (string hora, string marca, DateTime quando, Pacote pacote) daConta;
        static string economiaLida, visto, enviado;
        static float mudou, repetirEm;
        static bool ligada, enviando, fechando, pedido;

        static string Pasta => Path.GetDirectoryName(Conta.Caminho);
        static string ArquivoDaMarca => Path.Combine(Pasta, "conta.json");
        static string Documento => $"{Colecao}/{Contas.Atual.Id}";
        // Uma conta de teste nunca chega ao banco de verdade.
        static bool Pode => Contas.Atual.PodeJogarOnline && (!Conta.EmTeste || Environment.GetCommandLineArgs().Contains("-contateste"));
        static bool Nova => !PerfilDoJogador.TemNome && Conta.Atual.loginDias == 0;

        #region Entrada

        /// <summary>O arquivo como estava, antes de o jogo renovar as missoes do dia: e ele que diz se algo mudou desde o ultimo envio.</summary>
        public static void AoLer(string arquivo)
        {
            economiaLida = null;
            try
            {
                if (File.Exists(arquivo))
                    economiaLida = Limpar(File.ReadAllText(arquivo));
            }
            catch (Exception erro) when (erro is IOException || erro is JsonException)
            {
                Debug.LogWarning("[Progresso] arquivo ilegivel: " + erro.Message);
            }
        }

        /// <summary>Ao entrar na conta. Traz o progresso quando este computador nao tem nada a perder.</summary>
        public static async Task<Estado> EntrarAsync(CancellationToken ct)
        {
            if (!Pode)
                return Estado.SemServico;
            LerMarca();
            var (codigo, documento) = await Contas.Atual.DadosAsync("GET", Documento, null, ct);
            if (codigo == 404)
            {
                marca.hora = marca.marca = null;
                return Estado.EmDia; // o primeiro envio sai em seguida
            }
            if (codigo == 403)
                return Estado.SemServico;
            if (codigo != 200)
                return Nova ? Estado.Falhou : Estado.EmDia; // sem a hora certa, o envio e recusado e nada e trocado
            try
            {
                daConta = Abrir(documento);
            }
            catch (Exception erro) when (erro is JsonException || erro is FormatException || erro is InvalidDataException || erro is NullReferenceException)
            {
                Debug.LogError("[Progresso] a copia da conta nao abriu: " + erro.Message);
                return Estado.JogoAntigo;
            }
            if (daConta.pacote.formato > Formato || ((int?)JObject.Parse(daConta.pacote.economia)["versao"] ?? 0) > Conta.Versao)
                return Estado.JogoAntigo;
            var local = MarcaDe(economiaLida ?? string.Empty, LerDecks());
            if (daConta.hora == marca.hora)
                return Estado.EmDia;
            // O envio anterior chegou, mas a resposta se perdeu; ou os dois lados sao iguais.
            if (daConta.marca == marca.enviando || daConta.marca == local)
            {
                Combinar();
                return Estado.EmDia;
            }
            if (Nova || marca.marca != null && marca.marca == local)
            {
                Aplicar();
                return Estado.EmDia;
            }
            return Estado.Escolher;
        }

        /// <summary>O que falta decidir com o jogador depois que a tela de entrada sai da frente.</summary>
        public static async Task<Estado> PerguntarAsync(Estado estado, CancellationToken ct)
        {
            while (estado == Estado.Falhou)
            {
                if (!await PopupAsync("Progresso da conta", InterString.Get("Não consegui trazer o progresso da sua conta. Se continuar, este computador começa do zero, e você escolhe qual progresso vale na próxima entrada."), "Tentar de novo", "Continuar", ct))
                    return Estado.SemServico;
                estado = await EntrarAsync(ct);
            }
            while (estado == Estado.Escolher)
            {
                var texto = InterString.Get("Sua conta e este computador têm progressos diferentes. Qual você quer usar?")
                    + "\r\n\r\n" + InterString.Get("Na conta") + ": " + Resumo(JsonConvert.DeserializeObject<Conta.Dados>(daConta.pacote.economia), daConta.pacote.decks.Count, daConta.quando)
                    + "\r\n" + InterString.Get("Neste computador") + ": " + Resumo(Conta.Atual, LerDecks().Count, File.GetLastWriteTime(Conta.Caminho));
                if (await PopupAsync("Progresso da conta", texto, "Usar o da conta", "Usar o deste computador", ct))
                {
                    Resolver(true);
                    estado = Estado.EmDia;
                }
                // Esc tambem cai aqui: sem confirmar, a pergunta volta.
                else if (await PopupAsync("Progresso da conta", InterString.Get("O progresso da conta será trocado pelo deste computador. Uma cópia do que está na conta fica guardada aqui."), "Trocar", "Voltar", ct))
                {
                    Resolver(false);
                    estado = Estado.EmDia;
                }
            }
            if (estado == Estado.JogoAntigo)
                MessageManager.Toast(InterString.Get("O progresso da sua conta é de uma versão mais nova do jogo. Atualize o OmniDeck para usá-lo."));
            return estado;
        }

        static string Resumo(Conta.Dados d, int decks, DateTime quando) => InterString.Get("[?] Omnis", d.moedas.ToString("N0")) + ", "
            + InterString.Get("[?] cartas", d.cartas.Count.ToString("N0")) + ", " + InterString.Get("[?] decks", decks.ToString()) + " (" + quando.ToString("dd/MM/yyyy HH:mm") + ")";

        static async Task<bool> PopupAsync(string titulo, string texto, string sim, string nao, CancellationToken ct)
        {
            var resposta = new TaskCompletionSource<bool>();
            UIManager.ShowPopupYesOrNo(new List<string> { InterString.Get(titulo), texto, InterString.Get(sim), InterString.Get(nao) }, () => resposta.TrySetResult(true), () => resposta.TrySetResult(false));
            while (!resposta.Task.IsCompleted)
            {
                ct.ThrowIfCancellationRequested();
                await Task.Yield();
            }
            return resposta.Task.Result;
        }

        static void Resolver(bool usarConta)
        {
            var destino = Path.Combine(Pasta, "guardado", DateTime.Now.ToString("yyyyMMdd-HHmmss") + (usarConta ? "-deste-computador" : "-da-conta"));
            Directory.CreateDirectory(destino);
            if (usarConta)
            {
                Conta.Salvar();
                File.Copy(Conta.Caminho, Path.Combine(destino, "economia.json"));
                GravarDecks(Path.Combine(destino, "Deck"), LerDecks());
                Aplicar();
            }
            else
            {
                File.WriteAllText(Path.Combine(destino, "economia.json"), daConta.pacote.economia);
                GravarDecks(Path.Combine(destino, "Deck"), daConta.pacote.decks);
                marca.hora = daConta.hora; // o proximo envio troca exatamente o que o jogador viu
                GravarMarca();
            }
            Debug.Log("[Progresso] o jogador escolheu " + (usarConta ? "o da conta" : "o deste computador") + "; o outro ficou em " + destino);
        }

        static void Aplicar()
        {
            var p = daConta.pacote;
            var novo = Conta.Caminho + ".tmp";
            File.WriteAllText(novo, p.economia);
            if (File.Exists(Conta.Caminho))
                File.Replace(novo, Conta.Caminho, Conta.Caminho + ".bak");
            else
                File.Move(novo, Conta.Caminho);
            foreach (var sobra in LerDecks().Keys.Where(nome => !p.decks.ContainsKey(nome)))
                File.Delete(Path.Combine(Program.deckPath, sobra));
            GravarDecks(Program.deckPath, p.decks);
            foreach (var (chave, valor) in p.aparencia.Where(a => chavesDaAparencia.Contains(a.Key)).Select(a => (a.Key, a.Value)))
                Config.Set(chave, valor);
            Conta.Recarregar();
            Combinar();
            Debug.Log($"[Progresso] veio da conta: {Conta.Atual.moedas} Omnis, {Conta.Atual.cartas.Count} cartas, {p.decks.Count} decks");
        }

        static void Combinar()
        {
            (marca.hora, marca.marca, marca.enviando) = (daConta.hora, daConta.marca, null);
            GravarMarca();
        }

        #endregion

        #region Envio

        /// <summary>Depois de entrar: envia o que mudar, ate o jogo fechar.</summary>
        public static async void Ligar(Estado estado)
        {
            if (ligada || estado != Estado.EmDia)
                return;
            ligada = true;
            Application.wantsToQuit += AoFechar;
            mudou = -Espera;
            var ct = Application.exitCancellationToken;
            try
            {
                _ = ReplaysAsync(ct);
                while (!ct.IsCancellationRequested)
                {
                    var agora = Time.realtimeSinceStartup;
                    var atual = Assinatura();
                    if (atual != visto)
                    {
                        if (visto != null)
                            mudou = agora;
                        visto = atual;
                    }
                    if (visto != enviado && agora >= mudou + Espera && agora >= repetirEm && !fechando && !Program.instance.ocgcore.showing)
                    {
                        if (!await EnviarAsync(ct))
                            repetirEm = Time.realtimeSinceStartup + DepoisDeFalhar;
                        else
                            await ReplaysAsync(ct);
                    }
                    await Task.Delay(1000, ct);
                }
            }
            catch (OperationCanceledException) { }
        }

        /// <summary>Envia o que falta, sem prender quem esta saindo. O que nao for agora vai na proxima entrada. Depois disto o jogo pode fechar.</summary>
        public static async Task EncerrarAsync(float segundos)
        {
            try { await EnviarOFinalAsync(segundos); }
            finally { liberado = true; }
        }

        static async Task EnviarOFinalAsync(float segundos)
        {
            if (!ligada || Conflito)
                return;
            fechando = true;
            Conta.GuardarPreferencias(); // o que o jogo grava ao fechar vai junto
            Config.Save();
            if (Assinatura() == enviado)
                return;
            using var limite = new CancellationTokenSource(TimeSpan.FromSeconds(segundos));
            try
            {
                while (enviando)
                    await Task.Delay(50, limite.Token);
                if (await EnviarAsync(limite.Token))
                    await ReplaysAsync(limite.Token);
            }
            catch (OperationCanceledException)
            {
                Debug.LogWarning("[Progresso] o jogo fechou antes de enviar tudo; vai na proxima entrada");
            }
        }

        static bool liberado;
        static bool AoFechar()
        {
            if (liberado || Conflito)
                return true;
            if (!pedido)
            {
                pedido = true;
                Fechar();
            }
            return false;
        }

        static async void Fechar()
        {
            await Task.Yield(); // o pedido de fechar que esta em curso precisa terminar antes do nosso
            try { await EncerrarAsync(6f); }
            catch (Exception erro) { Debug.LogException(erro); }
            Application.Quit();
        }

        static async Task<bool> EnviarAsync(CancellationToken ct)
        {
            if (enviando || Conflito)
                return Conflito;
            enviando = true;
            try
            {
                Conta.Salvar();
                var assinatura = Assinatura();
                var pacote = new Pacote { economia = Limpar(File.ReadAllText(Conta.Caminho)), decks = LerDecks(), aparencia = LerAparencia() };
                var nova = MarcaDe(pacote.economia, pacote.decks);
                var aparencia = Resumir(JsonConvert.SerializeObject(pacote.aparencia));
                if (marca.hora != null && nova == marca.marca && aparencia == marca.aparencia)
                {
                    enviado = assinatura;
                    return true;
                }
                var texto = Compactar(Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(pacote)));
                if (texto.Length > MaximoDoTexto)
                {
                    Debug.LogError("[Progresso] grande demais para a conta: " + texto.Length);
                    return false;
                }
                marca.enviando = nova;
                GravarMarca();
                var (codigo, resposta) = await Contas.Atual.DadosAsync("POST", ":commit", new JObject
                {
                    ["writes"] = new JArray(Escrita(Documento, new JObject
                    {
                        ["formato"] = Inteiro(Formato), ["marca"] = Texto(nova), ["dados"] = Texto(texto)
                    }, marca.hora == null ? new JObject { ["exists"] = false } : new JObject { ["updateTime"] = marca.hora }))
                }, ct);
                if (codigo == 400 || codigo == 409)
                {
                    // Outro computador gravou depois deste, a nao ser que seja o nosso envio anterior, que chegou sem resposta.
                    var (lido, documento) = await Contas.Atual.DadosAsync("GET", Documento, null, ct);
                    if (lido != 200)
                        return false;
                    daConta = Abrir(documento);
                    if (daConta.marca != nova)
                    {
                        Conflito = true;
                        Debug.LogWarning("[Progresso] a conta mudou em outro computador; nada foi trocado");
                        MessageManager.Toast(InterString.Get("Sua conta foi usada em outro computador. Feche e abra o jogo para escolher qual progresso usar."));
                        return true;
                    }
                    Combinar();
                }
                else if (codigo != 200)
                {
                    Debug.LogWarning("[Progresso] nao foi enviado: " + codigo);
                    return false;
                }
                else
                    (marca.hora, marca.marca, marca.enviando) = (Hora(resposta["writeResults"][0]["updateTime"]), nova, null);
                marca.aparencia = aparencia;
                GravarMarca();
                enviado = assinatura;
                Envios++;
                Debug.Log($"[Progresso] enviado para a conta: {pacote.decks.Count} decks, {texto.Length / 1024} KB");
                return true;
            }
            catch (Exception erro) when (erro is IOException || erro is UnauthorizedAccessException)
            {
                Debug.LogWarning("[Progresso] " + erro.Message);
                return false;
            }
            finally
            {
                enviando = false;
            }
        }

        // Muda quando um arquivo muda. Barato: nao abre nenhum.
        static string Assinatura()
        {
            var texto = new StringBuilder();
            texto.Append(File.Exists(Conta.Caminho) ? File.GetLastWriteTimeUtc(Conta.Caminho).Ticks : 0);
            foreach (var pasta in new[] { Program.deckPath, Program.replayPath })
                if (Directory.Exists(pasta))
                    foreach (var arquivo in new DirectoryInfo(pasta).GetFiles().OrderBy(a => a.Name, StringComparer.Ordinal))
                        texto.Append('|').Append(arquivo.Name).Append(arquivo.LastWriteTimeUtc.Ticks);
            foreach (var (chave, valor) in LerAparencia().Select(a => (a.Key, a.Value)))
                texto.Append('|').Append(chave).Append('=').Append(valor);
            return texto.ToString();
        }

        #endregion

        #region Replays

        static bool nosReplays, avisouLimite;

        /// <summary>
        /// Cada replay e um documento. Apagado aqui, sai da conta; apagado em outro computador, continua aqui, mas nao volta para a conta.
        /// </summary>
        static async Task ReplaysAsync(CancellationToken ct)
        {
            if (nosReplays)
                return;
            nosReplays = true;
            try
            {
                var (codigo, lista) = await Contas.Atual.DadosAsync("GET", Documento + "/replays?pageSize=300&mask.fieldPaths=nome&mask.fieldPaths=marca", null, ct);
                if (codigo != 200)
                    return;
                var naConta = new Dictionary<string, string>();
                foreach (var d in lista?["documents"] as JArray ?? new JArray())
                    naConta[Campo(d, "nome", "stringValue") ?? string.Empty] = Campo(d, "marca", "stringValue");
                Directory.CreateDirectory(Program.replayPath);
                var aqui = new DirectoryInfo(Program.replayPath).GetFiles().Where(a => NomeValido(a.Name, Program.yrp3dExpansion, Program.yrpExpansion)).OrderByDescending(a => a.LastWriteTimeUtc).ToList();
                var nomes = aqui.Select(a => a.Name).ToHashSet();
                foreach (var nome in naConta.Keys.Where(n => !nomes.Contains(n)).ToList())
                {
                    if (!NomeValido(nome, Program.yrp3dExpansion, Program.yrpExpansion))
                        continue;
                    if (marca.replays.ContainsKey(nome))
                    {
                        if ((await Contas.Atual.DadosAsync("DELETE", DocumentoDe(nome), null, ct)).codigo != 200)
                            continue;
                        marca.replays.Remove(nome);
                        naConta.Remove(nome);
                    }
                    else
                    {
                        var (lido, d) = await Contas.Atual.DadosAsync("GET", DocumentoDe(nome), null, ct);
                        if (lido != 200)
                            continue;
                        var destino = Path.Combine(Program.replayPath, nome);
                        File.WriteAllBytes(destino, Descompactar(Campo(d, "dados", "stringValue")));
                        if (long.TryParse(Campo(d, "gravado", "integerValue"), out var gravado))
                            File.SetLastWriteTimeUtc(destino, DateTimeOffset.FromUnixTimeSeconds(gravado).UtcDateTime);
                        marca.replays[nome] = naConta[nome];
                        Debug.Log("[Progresso] replay veio da conta: " + nome);
                    }
                    GravarMarca();
                }
                foreach (var arquivo in aqui)
                {
                    var bytes = File.ReadAllBytes(arquivo.FullName);
                    var nova = Resumir(bytes);
                    if (marca.replays.TryGetValue(arquivo.Name, out var antes) && antes == nova)
                        continue;
                    if (naConta.TryGetValue(arquivo.Name, out var la) && la == nova)
                    {
                        marca.replays[arquivo.Name] = nova;
                        continue;
                    }
                    var texto = Compactar(bytes);
                    if (texto.Length > MaximoDoTexto || !naConta.ContainsKey(arquivo.Name) && naConta.Count >= MaximoDeReplays)
                    {
                        Debug.LogWarning("[Progresso] replay fica so neste computador: " + arquivo.Name);
                        if (!avisouLimite)
                            MessageManager.Toast(InterString.Get("A conta guarda até [?] replays. Os outros ficam só neste computador.", MaximoDeReplays.ToString()));
                        avisouLimite = true;
                        continue;
                    }
                    var (resposta, _) = await Contas.Atual.DadosAsync("POST", ":commit", new JObject
                    {
                        ["writes"] = new JArray(Escrita(DocumentoDe(arquivo.Name), new JObject
                        {
                            ["nome"] = Texto(arquivo.Name), ["marca"] = Texto(nova), ["dados"] = Texto(texto),
                            ["gravado"] = Inteiro(new DateTimeOffset(arquivo.LastWriteTimeUtc).ToUnixTimeSeconds())
                        }, null))
                    }, ct);
                    if (resposta != 200)
                        continue;
                    marca.replays[arquivo.Name] = naConta[arquivo.Name] = nova;
                    GravarMarca();
                    Debug.Log("[Progresso] replay enviado: " + arquivo.Name);
                }
                GravarMarca();
            }
            catch (Exception erro) when (erro is IOException || erro is UnauthorizedAccessException || erro is FormatException || erro is InvalidDataException)
            {
                Debug.LogWarning("[Progresso] replays: " + erro.Message);
            }
            finally
            {
                nosReplays = false;
            }
        }

        static string DocumentoDe(string replay) => Documento + "/replays/" + Resumir(replay);

        #endregion

        #region Arquivos

        // O nome vem do banco: nunca pode apontar para fora da pasta.
        static bool NomeValido(string nome, params string[] finais) => !string.IsNullOrEmpty(nome) && nome.Length <= 200 && nome.IndexOfAny(Path.GetInvalidFileNameChars()) < 0
            && finais.Any(f => nome.EndsWith(f, StringComparison.OrdinalIgnoreCase));

        static SortedDictionary<string, string> LerDecks()
        {
            var decks = new SortedDictionary<string, string>(StringComparer.Ordinal);
            if (Directory.Exists(Program.deckPath))
                foreach (var arquivo in Directory.GetFiles(Program.deckPath, "*" + Program.ydkExpansion))
                    decks[Path.GetFileName(arquivo)] = File.ReadAllText(arquivo);
            return decks;
        }

        static void GravarDecks(string pasta, IDictionary<string, string> decks)
        {
            Directory.CreateDirectory(pasta);
            foreach (var deck in decks.Where(d => NomeValido(d.Key, Program.ydkExpansion)))
                File.WriteAllText(Path.Combine(pasta, deck.Key), deck.Value);
        }

        // O icone do perfil ja vai no progresso.
        static readonly HashSet<string> chavesDaAparencia = new[] { "Duel", "Watch", "Replay" }
            .SelectMany(c => new[] { "Face", "Frame", "Protector", "Field", "Grave", "Stand", "Mate", "Character" }.SelectMany(t => new[] { "0", "1", "0Tag", "1Tag" }.Select(j => c + t + j)))
            .Where(c => c != "DuelFace0").Append("Wallpaper").ToHashSet();

        static SortedDictionary<string, string> LerAparencia()
        {
            var aparencia = new SortedDictionary<string, string>(StringComparer.Ordinal);
            foreach (var chave in chavesDaAparencia.Where(Config.Have))
                aparencia[chave] = Config.Get(chave, string.Empty);
            return aparencia;
        }

        static void LerMarca()
        {
            marca = new Marca();
            try
            {
                if (File.Exists(ArquivoDaMarca))
                    marca = LerJson<Marca>(File.ReadAllText(ArquivoDaMarca)) ?? marca;
            }
            catch (Exception erro) when (erro is IOException || erro is JsonException) { } // sem ela, o jogador escolhe
        }

        static void GravarMarca() => File.WriteAllText(ArquivoDaMarca, JsonConvert.SerializeObject(marca, Formatting.Indented));

        static T LerJson<T>(string texto) => JsonConvert.DeserializeObject<T>(texto, new JsonSerializerSettings { DateParseHandling = DateParseHandling.None });

        static string Limpar(string economia)
        {
            var dados = LerJson<JObject>(economia);
            foreach (var campo in foraDaCopia)
                dados.Remove(campo);
            return dados.ToString(Formatting.Indented);
        }

        static string MarcaDe(string economia, SortedDictionary<string, string> decks) => Resumir(economia + "\n" + JsonConvert.SerializeObject(decks));
        static string Resumir(string texto) => Resumir(Encoding.UTF8.GetBytes(texto));
        static string Resumir(byte[] bytes)
        {
            using var conta = SHA256.Create();
            return BitConverter.ToString(conta.ComputeHash(bytes), 0, 16).Replace("-", string.Empty).ToLowerInvariant();
        }

        static string Compactar(byte[] bytes)
        {
            using var saida = new MemoryStream();
            using (var zip = new GZipStream(saida, System.IO.Compression.CompressionLevel.Optimal))
                zip.Write(bytes, 0, bytes.Length);
            return Convert.ToBase64String(saida.ToArray());
        }

        static byte[] Descompactar(string texto)
        {
            using var zip = new GZipStream(new MemoryStream(Convert.FromBase64String(texto)), CompressionMode.Decompress);
            using var saida = new MemoryStream();
            zip.CopyTo(saida);
            return saida.ToArray();
        }

        #endregion

        #region Banco

        static (string, string, DateTime, Pacote) Abrir(JObject documento)
        {
            DateTime.TryParse(Hora(documento["updateTime"]), CultureInfo.InvariantCulture, DateTimeStyles.None, out var quando);
            var pacote = LerJson<Pacote>(Encoding.UTF8.GetString(Descompactar(Campo(documento, "dados", "stringValue"))));
            if (string.IsNullOrEmpty(pacote.economia) || LerJson<Conta.Dados>(pacote.economia) == null)
                throw new InvalidDataException("sem progresso");
            return (Hora(documento["updateTime"]), Campo(documento, "marca", "stringValue"), quando, pacote);
        }

        // A leitura do JSON transforma a hora em data; o banco precisa dela de volta igual.
        static string Hora(JToken hora) => hora?.Type == JTokenType.Date
            ? ((DateTime)hora).ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'", CultureInfo.InvariantCulture) : (string)hora;

        static string Campo(JToken documento, string nome, string tipo) => (string)documento?["fields"]?[nome]?[tipo];
        static JObject Texto(string valor) => new JObject { ["stringValue"] = valor };
        static JObject Inteiro(long valor) => new JObject { ["integerValue"] = valor.ToString() };

        static JObject Escrita(string documento, JObject campos, JObject condicao)
        {
            var escrita = new JObject
            {
                ["update"] = new JObject { ["name"] = Contas.Atual.RaizDosDados + "/" + documento, ["fields"] = campos },
                ["updateTransforms"] = new JArray(new JObject { ["fieldPath"] = "quando", ["setToServerValue"] = "REQUEST_TIME" })
            };
            if (condicao != null)
                escrita["currentDocument"] = condicao;
            return escrita;
        }

        #endregion
    }
}
