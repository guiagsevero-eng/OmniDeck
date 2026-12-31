using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace OmniDeck.Entrega
{
    /// <summary>
    /// Leva uma pasta ate a versao mais nova. Baixa so os pedacos que faltam, monta tudo ao lado e troca no fim:
    /// se faltar luz ou internet no meio, o jogo continua como estava ou termina a troca na proxima abertura.
    /// </summary>
    public sealed class Motor
    {
        public const string Jogo = "OmniDeck.exe", Atualizador = "OmniDeck-Atualizador.exe", PastaPropria = ".omnideck";
        const int MaiorPedido = 3 * 1024 * 1024, VaoAceito = 128 * 1024, Ao_mesmo_tempo = 6;

        readonly string raiz, propria, novos;
        readonly Fonte fonte;
        readonly string chave;
        public Action<string, double> Progresso = (texto, parte) => { };
        /// <summary>O que vai ser trocado nesta vez, antes de baixar.</summary>
        public Action<IReadOnlyList<Arquivo>> Escolheu = arquivos => { };
        /// <summary>Um arquivo comecou a chegar, recebeu bytes ou ficou inteiro, com o lugar dele no disco. Chamados de varias threads.</summary>
        public Action<Arquivo> Comecou = arquivo => { };
        public Action<Arquivo, int> Recebeu = (arquivo, bytes) => { };
        public Action<Arquivo, string> Completou = (arquivo, onde) => { };
        long baixado, aBaixar;
        public long Baixado => Interlocked.Read(ref baixado);
        public long ABaixar => Interlocked.Read(ref aBaixar);

        public Motor(string pasta, Fonte fonte, string chavePublica)
        {
            raiz = Path.GetFullPath(pasta).TrimEnd('\\') + "\\";
            propria = raiz + PastaPropria + "\\";
            novos = propria + "novo\\";
            this.fonte = fonte;
            fonte.Esperando += () => Progresso("Sem internet. Tentando de novo…", -1);
            chave = chavePublica;
        }

        string ListaInstalada => propria + "instalado.gz";
        string ListaNova => propria + "nova.gz";
        string MarcaDeTroca => propria + "trocar";
        string Diario => propria + "baixado.txt";
        string NoDisco(string caminho) => raiz + caminho.Replace('/', '\\');
        string NoNovo(string caminho) => novos + caminho.Replace('/', '\\');

        public bool Instalado => File.Exists(ListaInstalada);
        public Manifesto Atual() => Instalado ? Manifesto.Ler(ListaInstalada) : null;

        /// <summary>Uma troca que ja tinha tudo baixado e foi interrompida: termina sem precisar de internet.</summary>
        public void TerminarTroca()
        {
            if (File.Exists(MarcaDeTroca))
                Trocar(Manifesto.Ler(ListaNova), Atual());
            if (Directory.Exists(propria))
                foreach (var velho in Directory.GetFiles(propria, "antigo-*"))
                    try { File.Delete(velho); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
        }

        /// <summary>Tudo ja baixou e so falta colocar no lugar, com o jogo fechado.</summary>
        public bool FaltaTrocar => File.Exists(MarcaDeTroca);

        public Aviso Consultar(int espera) => Aviso.Conferir(Encoding.UTF8.GetString(fonte.Tudo(Aviso.Nome, espera)), chave);

        /// <summary>Quanto a versao pesa para quem instala do zero.</summary>
        public (long download, long disco, int arquivos) Medir(Aviso aviso)
        {
            var lista = Manifesto.Ler(new MemoryStream(BaixarLista(aviso)));
            // A lista tambem guarda pedacos que so as versoes antigas usam.
            return (lista.Arquivos.SelectMany(a => a.Blocos).Distinct().Sum(b => (long)lista.Blocos[b].Gravado), lista.Arquivos.Sum(a => a.Tamanho), lista.Arquivos.Count);
        }

        byte[] BaixarLista(Aviso aviso)
        {
            var bytes = fonte.Tudo(aviso.Lista, 30000);
            if (Pedacos.Hash(bytes, 0, bytes.Length) != aviso.HashDaLista)
                throw new InvalidDataException("A lista de arquivos chegou com erro.");
            return bytes;
        }

        /// <param name="menos">Um processo do jogo que nao conta.</param>
        public static bool JogoAberto(string pasta, int menos = 0)
        {
            var alvo = Path.Combine(Path.GetFullPath(pasta), Jogo);
            foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Jogo)))
                using (p)
                    try
                    {
                        if (p.Id != menos && string.Equals(p.MainModule.FileName, alvo, StringComparison.OrdinalIgnoreCase))
                            return true;
                    }
                    catch (Exception) { return true; } // sem acesso para conferir: melhor nao mexer
            return false;
        }

        /// <param name="conferirTudo">Le cada arquivo do disco em vez de confiar na lista instalada.</param>
        public void Atualizar(Aviso aviso, bool conferirTudo, CancellationToken parar)
        {
            Trazer(aviso, conferirTudo, parar);
            TerminarTroca();
        }

        /// <summary>Baixa e confere tudo ao lado do jogo, sem mudar nada do que esta em uso. Pode rodar com o jogo aberto.</summary>
        public void Trazer(Aviso aviso, bool conferirTudo, CancellationToken parar)
        {
            Directory.CreateDirectory(propria);
            File.SetAttributes(propria.TrimEnd('\\'), FileAttributes.Directory | FileAttributes.Hidden);
            Progresso("Preparando…", -1);
            var bytes = BaixarLista(aviso);
            var nova = Manifesto.Ler(new MemoryStream(bytes));
            if (nova.Versao != aviso.Versao)
                throw new InvalidDataException("A lista não é desta versão.");
            var atual = Atual();

            // A mesma lista de antes: aproveita o que ja tinha baixado. Outra: comeca de novo.
            var retomar = File.Exists(ListaNova) && File.ReadAllBytes(ListaNova).SequenceEqual(bytes);
            if (!retomar)
            {
                File.Delete(Diario);
                if (Directory.Exists(novos))
                    Directory.Delete(novos, true);
                File.WriteAllBytes(ListaNova, bytes);
            }

            var antigos = (atual?.Arquivos ?? new List<Arquivo>()).ToDictionary(a => a.Caminho, StringComparer.OrdinalIgnoreCase);
            var mudaram = nova.Arquivos.Where(a => Precisa(a, nova, antigos, atual, conferirTudo, parar)).ToList();
            Baixar(nova, atual, mudaram, retomar, parar);
            parar.ThrowIfCancellationRequested();
            File.WriteAllText(MarcaDeTroca, nova.Versao.ToString());
        }

        bool Precisa(Arquivo a, Manifesto nova, Dictionary<string, Arquivo> antigos, Manifesto atual, bool conferirTudo, CancellationToken parar)
        {
            parar.ThrowIfCancellationRequested();
            var info = new FileInfo(NoDisco(a.Caminho));
            if (!info.Exists)
                return true;
            if (a.SoInicial)
                return false;
            if (info.Length != a.Tamanho)
                return true;
            if (!conferirTudo && antigos.TryGetValue(a.Caminho, out var antes))
                return !antes.Blocos.Select(b => atual.Blocos[b].Hash).SequenceEqual(a.Blocos.Select(b => nova.Blocos[b].Hash));
            Progresso("Conferindo os arquivos…", -1);
            using (var f = Ler(info.FullName))
                foreach (var b in a.Blocos.Select(i => nova.Blocos[i]))
                {
                    var dados = new byte[b.Tamanho];
                    if (Encher(f, dados) != b.Tamanho || Pedacos.Hash(dados, 0, dados.Length) != b.Hash)
                        return true;
                }
            return false;
        }

        static FileStream Ler(string caminho) => new FileStream(caminho, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16);

        static int Encher(Stream s, byte[] dados)
        {
            int tem = 0, n;
            while (tem < dados.Length && (n = s.Read(dados, tem, dados.Length - tem)) > 0)
                tem += n;
            return tem;
        }

        void Baixar(Manifesto nova, Manifesto atual, List<Arquivo> mudaram, bool retomar, CancellationToken parar)
        {
            // Onde cada pedaco vai parar. O mesmo pedaco pode estar em varios arquivos.
            var destinos = new Dictionary<int, List<(Arquivo arquivo, long inicio)>>();
            foreach (var a in mudaram)
            {
                long inicio = 0;
                foreach (var b in a.Blocos)
                {
                    if (!destinos.TryGetValue(b, out var lista))
                        destinos[b] = lista = new List<(Arquivo, long)>();
                    lista.Add((a, inicio));
                    inicio += nova.Blocos[b].Tamanho;
                }
            }
            Espaco(mudaram);
            var restam = mudaram.ToDictionary(a => a, a => a.Blocos.Length);

            var prontos = new HashSet<int>();
            if (retomar && File.Exists(Diario))
                foreach (var linha in File.ReadAllLines(Diario))
                    if (int.TryParse(linha, out var b) && destinos.TryGetValue(b, out var onde) && onde.All(d => Confere(nova.Blocos[b], NoNovo(d.arquivo.Caminho), d.inicio)))
                    {
                        parar.ThrowIfCancellationRequested();
                        prontos.Add(b);
                        Progresso("Retomando de onde parou…", -1);
                    }

            // Quem continua um download ve a conta seguir de onde estava.
            var ja = prontos.Sum(b => (long)nova.Blocos[b].Gravado);
            Interlocked.Exchange(ref baixado, ja);
            Interlocked.Exchange(ref aBaixar, destinos.Keys.Sum(b => (long)nova.Blocos[b].Gravado));
            Escolheu(mudaram);

            // Cada arquivo nasce quando o primeiro pedaco dele chega: criar os 41 mil antes parava um disco mecanico por minutos.
            foreach (var d in mudaram.Select(a => Path.GetDirectoryName(NoNovo(a.Caminho))).Distinct(StringComparer.OrdinalIgnoreCase))
                Directory.CreateDirectory(d);
            foreach (var a in mudaram.Where(a => a.Blocos.Length == 0))
            {
                File.WriteAllBytes(NoNovo(a.Caminho), new byte[0]);
                Completou(a, NoNovo(a.Caminho));
            }
            void Contar(int b)
            {
                foreach (var d in destinos[b])
                {
                    Recebeu(d.arquivo, nova.Blocos[b].Tamanho);
                    bool inteiro;
                    lock (restam)
                        inteiro = --restam[d.arquivo] == 0;
                    if (inteiro)
                        Completou(d.arquivo, NoNovo(d.arquivo.Caminho));
                }
            }
            foreach (var b in prontos)
                Contar(b);

            var trava = new object();
            using (var diario = new StreamWriter(new FileStream(Diario, retomar ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.Read)) { AutoFlush = true })
            {
                void Guardar(int b, byte[] dados)
                {
                    foreach (var d in destinos[b])
                        using (var f = new FileStream(NoNovo(d.arquivo.Caminho), FileMode.OpenOrCreate, FileAccess.Write, FileShare.ReadWrite, 4096))
                        {
                            if (f.Length != d.arquivo.Tamanho)
                                f.SetLength(d.arquivo.Tamanho);
                            f.Position = d.inicio;
                            f.Write(dados, 0, dados.Length);
                        }
                    lock (trava)
                    {
                        prontos.Add(b);
                        diario.WriteLine(b);
                    }
                    Contar(b);
                }

                Aproveitar(nova, atual, destinos, prontos, Guardar, parar);

                var faltam = destinos.Keys.Where(b => !prontos.Contains(b)).OrderBy(b => nova.Blocos[b].Pacote).ThenBy(b => nova.Blocos[b].Inicio).ToList();
                var pedidos = Juntar(nova, faltam);
                long total = pedidos.Sum(x => (long)x.tamanho), andou = 0;
                Interlocked.Exchange(ref aBaixar, ja + total);
                var relogio = Stopwatch.StartNew();
                long ultimo = -1000;
                void Andar(int n)
                {
                    var agora = Interlocked.Add(ref andou, n);
                    Interlocked.Add(ref baixado, n);
                    var ms = relogio.ElapsedMilliseconds;
                    if (ms - Interlocked.Read(ref ultimo) < 200)
                        return;
                    Interlocked.Exchange(ref ultimo, ms);
                    var porSegundo = agora / Math.Max(1.0, ms / 1000.0);
                    var resta = porSegundo > 1 ? TimeSpan.FromSeconds((total - agora) / porSegundo) : TimeSpan.Zero;
                    Progresso($"Baixando {Tamanho(agora)} de {Tamanho(total)}" + (ms > 5000 && porSegundo > 1 ? $" · {Tamanho((long)porSegundo)}/s · faltam {Tempo(resta)}" : ""), total == 0 ? 1 : agora / (double)total);
                }
                try
                {
                    Parallel.ForEach(pedidos, new ParallelOptions { MaxDegreeOfParallelism = Ao_mesmo_tempo, CancellationToken = parar }, x =>
                    {
                        Comecou(destinos[x.blocos[0]][0].arquivo);
                        for (var tentativa = 1; ; tentativa++)
                        {
                            var dados = fonte.Trecho(nova.Pacotes[x.pacote], x.inicio, x.tamanho, Andar, parar);
                            try
                            {
                                foreach (var b in x.blocos)
                                    if (tentativa == 1 || !Pronto(b))
                                        Guardar(b, Pedacos.Abrir(dados, (int)(nova.Blocos[b].Inicio - x.inicio), nova.Blocos[b]));
                                return;
                            }
                            catch (InvalidDataException) when (tentativa < 3)
                            {
                                Andar(-x.tamanho);
                            }
                        }
                    });
                }
                catch (AggregateException e)
                {
                    throw e.Flatten().InnerExceptions[0];
                }
                bool Pronto(int b) { lock (trava) return prontos.Contains(b); }
            }
        }

        // O que o jogo instalado ja tem nao precisa ser baixado de novo.
        void Aproveitar(Manifesto nova, Manifesto atual, Dictionary<int, List<(Arquivo, long)>> destinos, HashSet<int> prontos, Action<int, byte[]> guardar, CancellationToken parar)
        {
            if (atual == null)
                return;
            var procurados = destinos.Keys.Where(b => !prontos.Contains(b)).ToDictionary(b => nova.Blocos[b].Hash);
            foreach (var a in atual.Arquivos)
            {
                if (procurados.Count == 0)
                    return;
                if (!a.Blocos.Any(b => procurados.ContainsKey(atual.Blocos[b].Hash)) || !File.Exists(NoDisco(a.Caminho)))
                    continue;
                Progresso("Aproveitando o que você já tem…", -1);
                using (var f = Ler(NoDisco(a.Caminho)))
                {
                    long inicio = 0;
                    foreach (var b in a.Blocos.Select(i => atual.Blocos[i]))
                    {
                        parar.ThrowIfCancellationRequested();
                        if (procurados.TryGetValue(b.Hash, out var indice))
                        {
                            var dados = new byte[b.Tamanho];
                            f.Position = inicio;
                            if (Encher(f, dados) == b.Tamanho && Pedacos.Hash(dados, 0, dados.Length) == b.Hash)
                            {
                                guardar(indice, dados);
                                procurados.Remove(b.Hash);
                            }
                        }
                        inicio += b.Tamanho;
                    }
                }
            }
        }

        static bool Confere(Bloco b, string arquivo, long inicio)
        {
            if (!File.Exists(arquivo))
                return false;
            using (var f = Ler(arquivo))
            {
                f.Position = inicio;
                var dados = new byte[b.Tamanho];
                return Encher(f, dados) == b.Tamanho && Pedacos.Hash(dados, 0, dados.Length) == b.Hash;
            }
        }

        static List<(int pacote, long inicio, int tamanho, List<int> blocos)> Juntar(Manifesto m, List<int> faltam)
        {
            var r = new List<(int pacote, long inicio, int tamanho, List<int> blocos)>();
            foreach (var i in faltam)
            {
                var b = m.Blocos[i];
                if (r.Count > 0)
                {
                    var u = r[r.Count - 1];
                    var fim = b.Inicio + b.Gravado - u.inicio;
                    if (u.pacote == b.Pacote && b.Inicio - (u.inicio + u.tamanho) <= VaoAceito && fim <= MaiorPedido)
                    {
                        u.blocos.Add(i);
                        r[r.Count - 1] = (u.pacote, u.inicio, (int)fim, u.blocos);
                        continue;
                    }
                }
                r.Add((b.Pacote, b.Inicio, b.Gravado, new List<int> { i }));
            }
            return r;
        }

        void Espaco(List<Arquivo> mudaram)
        {
            long preciso = mudaram.Sum(a => a.Tamanho - (File.Exists(NoNovo(a.Caminho)) ? new FileInfo(NoNovo(a.Caminho)).Length : 0)) + 200L * 1024 * 1024;
            var livre = new DriveInfo(Path.GetPathRoot(raiz)).AvailableFreeSpace;
            if (livre < preciso)
                throw new IOException($"Falta espaço em {Path.GetPathRoot(raiz)} São precisos {Tamanho(preciso)} e há {Tamanho(livre)} livres.");
        }

        // Pode ser repetida do comeco quantas vezes for preciso: o que ja foi trocado nao esta mais na pasta nova.
        void Trocar(Manifesto nova, Manifesto atual)
        {
            var vez = 0;
            foreach (var a in nova.Arquivos)
            {
                if (vez++ % 200 == 0)
                    Progresso("Colocando tudo no lugar…", vez / (double)nova.Arquivos.Count);
                var origem = NoNovo(a.Caminho);
                if (!File.Exists(origem))
                    continue;
                var destino = NoDisco(a.Caminho);
                Directory.CreateDirectory(Path.GetDirectoryName(destino));
                if (a.SoInicial && File.Exists(destino))
                {
                    File.Delete(origem);
                    continue;
                }
                if (File.Exists(destino))
                {
                    // Um programa em uso nao pode ser apagado, mas pode mudar de nome: e o caso deste atualizador.
                    if (a.Caminho.Equals(Atualizador, StringComparison.OrdinalIgnoreCase))
                        File.Move(destino, propria + "antigo-" + Guid.NewGuid().ToString("N") + ".exe");
                    else
                    {
                        File.SetAttributes(destino, FileAttributes.Normal);
                        Insistir(() => File.Delete(destino));
                    }
                }
                Insistir(() => File.Move(origem, destino));
            }
            if (atual != null)
            {
                var ficam = new HashSet<string>(nova.Arquivos.Select(a => a.Caminho), StringComparer.OrdinalIgnoreCase);
                foreach (var a in atual.Arquivos.Where(a => !a.SoInicial && !ficam.Contains(a.Caminho)))
                    if (File.Exists(NoDisco(a.Caminho)))
                        Insistir(() => File.Delete(NoDisco(a.Caminho)));
            }
            File.Copy(ListaNova, ListaInstalada + ".novo", true);
            if (File.Exists(ListaInstalada))
                File.Delete(ListaInstalada);
            File.Move(ListaInstalada + ".novo", ListaInstalada);
            File.Delete(MarcaDeTroca);
            File.Delete(Diario);
            File.Delete(ListaNova);
            if (Directory.Exists(novos))
                Directory.Delete(novos, true);
        }

        static void Insistir(Action fazer)
        {
            for (var tentativa = 1; ; tentativa++)
                try
                {
                    fazer();
                    return;
                }
                catch (Exception e) when ((e is IOException || e is UnauthorizedAccessException) && tentativa < 10)
                {
                    Thread.Sleep(300); // antivirus costuma segurar arquivo novo por um instante
                }
        }

        /// <summary>Tira o que veio na instalacao. Decks, progresso e ajustes do jogador ficam na pasta.</summary>
        public bool Desinstalar()
        {
            var atual = Atual();
            if (atual == null)
                return true;
            var pastas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var a in atual.Arquivos.Where(a => !a.SoInicial))
            {
                var caminho = NoDisco(a.Caminho);
                for (var p = Path.GetDirectoryName(caminho); p.Length > raiz.Length; p = Path.GetDirectoryName(p))
                    pastas.Add(p);
                if (File.Exists(caminho) && !caminho.Equals(System.Reflection.Assembly.GetExecutingAssembly().Location, StringComparison.OrdinalIgnoreCase))
                    Insistir(() => File.Delete(caminho));
            }
            foreach (var p in pastas.OrderByDescending(p => p.Length))
                if (Directory.Exists(p) && !Directory.EnumerateFileSystemEntries(p).Any())
                    Directory.Delete(p);
            Directory.Delete(propria, true);
            return !Directory.EnumerateFileSystemEntries(raiz).Any(x => !x.EndsWith("\\" + Atualizador, StringComparison.OrdinalIgnoreCase));
        }

        public static string Tamanho(long n) => n >= 1L << 30 ? $"{n / (double)(1L << 30):0.0} GB" : n >= 1 << 20 ? $"{n / (double)(1 << 20):0} MB" : $"{Math.Max(0, n) / 1024.0:0} KB";
        public static string Tempo(TimeSpan t) => t.TotalHours >= 1 ? $"{(int)t.TotalHours} h {t.Minutes} min" : t.TotalMinutes >= 1 ? $"{(int)Math.Ceiling(t.TotalMinutes)} min" : $"{Math.Max(1, (int)t.TotalSeconds)} s";
    }
}
