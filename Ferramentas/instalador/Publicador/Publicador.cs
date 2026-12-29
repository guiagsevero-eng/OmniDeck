using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace OmniDeck.Entrega
{
    /// <summary>
    /// Monta uma versao para distribuir: so grava em pacote o que nenhuma versao anterior tinha.
    /// Uso: Publicador chave [arquivo da chave publica]
    ///      Publicador montar [versao] [pasta da publicacao] [origens.txt]
    /// </summary>
    static class Publicador
    {
        const long TamanhoDoPacote = 512L * 1024 * 1024;
        static readonly string ArquivoDaChave = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OmniDeckPublicador", "chave.bin");
        static readonly HashSet<string> JaComprimidos = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".jpg", ".png", ".ypk", ".zip", ".ogg", ".mp3", ".mp4" };
        // Trava final: nada disto pode sair deste computador, venha de onde vier.
        static readonly string[] Pessoais = { "data/perfis/", "data/economia.json", "data/config.conf", "data/rarity.json", "data/hosts.conf", "deck/", "replay/", "tempfolder/", "cache/" };

        static int Main(string[] args)
        {
            try
            {
                if (args.Length == 2 && args[0] == "chave")
                {
                    using (var chave = Chave(true))
                        File.WriteAllText(args[1], chave.ToXmlString(false));
                    return 0;
                }
                if (args.Length == 4 && args[0] == "montar")
                {
                    Montar(int.Parse(args[1]), args[2], args[3]);
                    return 0;
                }
                Console.Error.WriteLine("Uso: Publicador chave <arquivo> | montar <versao> <pasta> <origens.txt>");
                return 2;
            }
            catch (Exception e)
            {
                Console.Error.WriteLine("ERRO " + e.Message);
                return 1;
            }
        }

        // A chave privada fica cifrada pelo Windows, para este usuario neste computador, fora da pasta do projeto.
        static RSACng Chave(bool criar)
        {
            var rsa = new RSACng(3072);
            if (File.Exists(ArquivoDaChave))
                rsa.FromXmlString(Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(ArquivoDaChave), null, DataProtectionScope.CurrentUser)));
            else if (criar)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ArquivoDaChave));
                File.WriteAllBytes(ArquivoDaChave, ProtectedData.Protect(Encoding.UTF8.GetBytes(rsa.ToXmlString(true)), null, DataProtectionScope.CurrentUser));
            }
            else
                throw new InvalidOperationException("Sem a chave de publicacao: " + ArquivoDaChave);
            return rsa;
        }

        sealed class Item
        {
            public string Origem, Caminho;
            public bool SoInicial;
        }

        // Linha: modo (A ou I), origem no disco, destino no jogo ("." = raiz), e o que pular, separado por virgula.
        static List<Item> Listar(string origens)
        {
            var itens = new Dictionary<string, Item>(StringComparer.OrdinalIgnoreCase);
            foreach (var linha in File.ReadAllLines(origens, Encoding.UTF8).Where(l => l.Length > 0 && l[0] != '#'))
            {
                var c = Environment.ExpandEnvironmentVariables(linha).Split('|').Select(x => x.Trim()).ToArray();
                var destino = c[2] == "." ? "" : c[2];
                if (File.Exists(c[1]))
                {
                    itens[destino] = new Item { Origem = c[1], Caminho = destino, SoInicial = c[0] == "I" };
                    continue;
                }
                if (!Directory.Exists(c[1]))
                    throw new FileNotFoundException("Nao existe: " + c[1]);
                var raiz = Path.GetFullPath(c[1]).TrimEnd('\\') + "\\";
                var pular = c.Length > 3 ? c[3].Split(',').Select(p => p.Trim().ToLowerInvariant()).Where(p => p.Length > 0).ToArray() : new string[0];
                foreach (var arquivo in Directory.EnumerateFiles(raiz, "*", SearchOption.AllDirectories))
                {
                    var relativo = arquivo.Substring(raiz.Length).Replace('\\', '/');
                    if (pular.Any(p => p.EndsWith("/") ? relativo.StartsWith(p, StringComparison.OrdinalIgnoreCase) : relativo.Equals(p, StringComparison.OrdinalIgnoreCase)))
                        continue;
                    var caminho = destino.Length == 0 ? relativo : destino + "/" + relativo;
                    itens[caminho] = new Item { Origem = arquivo, Caminho = caminho, SoInicial = c[0] == "I" };
                }
            }
            foreach (var i in itens.Values)
            {
                Manifesto.CaminhoSeguro(i.Caminho);
                if (Pessoais.Any(p => i.Caminho.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidOperationException("Arquivo pessoal na lista: " + i.Caminho);
            }
            return itens.Values.OrderBy(i => i.Caminho, StringComparer.Ordinal).ToList();
        }

        static void Montar(int versao, string pasta, string origens)
        {
            var relogio = Stopwatch.StartNew();
            Directory.CreateDirectory(pasta);
            string publica;
            RSACng chave = Chave(false);
            publica = chave.ToXmlString(false);
            var arquivoAviso = Path.Combine(pasta, Aviso.Nome);
            Manifesto anterior = null;
            if (File.Exists(arquivoAviso))
            {
                var aviso = Aviso.Conferir(File.ReadAllText(arquivoAviso), publica);
                if (versao <= aviso.Versao)
                    throw new InvalidOperationException($"A versao {versao} nao e maior que a publicada ({aviso.Versao}).");
                anterior = Manifesto.Ler(Path.Combine(pasta, aviso.Lista));
            }
            // Sobras de uma montagem interrompida desta mesma versao: ainda nao fazem parte de nada.
            foreach (var sobra in Directory.GetFiles(pasta, $"pacote-{versao:0000}-*.omni"))
                File.Delete(sobra);

            var m = new Manifesto { Versao = versao };
            var conhecidos = new Dictionary<string, int>();
            if (anterior != null)
            {
                m.Pacotes.AddRange(anterior.Pacotes);
                foreach (var b in anterior.Blocos)
                {
                    conhecidos[b.Hash] = m.Blocos.Count;
                    m.Blocos.Add(b);
                }
            }
            var memoria = LerMemoria(Path.Combine(pasta, "memoria.local"));
            var novaMemoria = new List<string>();
            var fila = new List<(Bloco bloco, byte[] dados, bool comprimir)>();
            var pacote = (FileStream)null;
            var numero = 0;
            long novos = 0, gravados = 0;

            void Descarregar()
            {
                var prontos = new byte[fila.Count][];
                Parallel.For(0, fila.Count, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(2, Environment.ProcessorCount / 2) },
                    i => prontos[i] = fila[i].comprimir ? Pedacos.Comprimir(fila[i].dados) : fila[i].dados);
                for (var i = 0; i < prontos.Length; i++)
                {
                    if (pacote == null || pacote.Length + prontos[i].Length > TamanhoDoPacote)
                    {
                        pacote?.Dispose();
                        var nome = $"pacote-{versao:0000}-{++numero:00}.omni";
                        m.Pacotes.Add(nome);
                        pacote = new FileStream(Path.Combine(pasta, nome), FileMode.CreateNew, FileAccess.Write, FileShare.Read, 1 << 20);
                    }
                    var b = fila[i].bloco;
                    b.Pacote = m.Pacotes.Count - 1;
                    b.Inicio = pacote.Position;
                    b.Gravado = prontos[i].Length;
                    pacote.Write(prontos[i], 0, prontos[i].Length);
                    gravados += prontos[i].Length;
                }
                fila.Clear();
            }

            var itens = Listar(origens);
            long total = 0;
            var pendente = 0L;
            foreach (var item in itens)
            {
                var info = new FileInfo(item.Origem);
                var marca = $"{item.Origem}\t{info.Length}\t{info.LastWriteTimeUtc.Ticks}";
                int[] blocos;
                if (memoria.TryGetValue(marca, out var hashes) && hashes.All(conhecidos.ContainsKey))
                    blocos = hashes.Select(h => conhecidos[h]).ToArray();
                else
                {
                    var lista = new List<int>();
                    using (var entrada = new FileStream(item.Origem, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1 << 20, FileOptions.SequentialScan))
                        foreach (var dados in Pedacos.Cortar(entrada))
                        {
                            var hash = Pedacos.Hash(dados, 0, dados.Length);
                            if (!conhecidos.TryGetValue(hash, out var indice))
                            {
                                conhecidos[hash] = indice = m.Blocos.Count;
                                var bloco = new Bloco { Hash = hash, Tamanho = dados.Length };
                                m.Blocos.Add(bloco);
                                fila.Add((bloco, dados, !JaComprimidos.Contains(Path.GetExtension(item.Origem))));
                                novos += dados.Length;
                                pendente += dados.Length;
                                if (pendente > 64L * 1024 * 1024)
                                {
                                    Descarregar();
                                    pendente = 0;
                                }
                            }
                            lista.Add(indice);
                        }
                    blocos = lista.ToArray();
                }
                var arquivo = new Arquivo { Caminho = item.Caminho, SoInicial = item.SoInicial, Blocos = blocos, Tamanho = blocos.Sum(b => (long)m.Blocos[b].Tamanho) };
                if (arquivo.Tamanho != info.Length)
                    throw new IOException("Mudou durante a leitura: " + item.Origem);
                novaMemoria.Add(marca + "\t" + string.Join(",", blocos.Select(b => m.Blocos[b].Hash)));
                m.Arquivos.Add(arquivo);
                total += arquivo.Tamanho;
            }
            Descarregar();
            if (pacote != null)
            {
                pacote.Flush(true);
                pacote.Dispose();
            }

            var limpo = Enxugar(m);
            var lista_ = $"lista-{versao:0000}.gz";
            var temporario = Path.Combine(pasta, lista_);
            limpo.Gravar(temporario);
            Manifesto.Ler(temporario); // confere antes de anunciar
            var bytes = File.ReadAllBytes(temporario);
            var novoAviso = new Aviso { Versao = versao, Lista = lista_, HashDaLista = Pedacos.Hash(bytes, 0, bytes.Length) }.Assinar(chave);
            Aviso.Conferir(novoAviso, publica);
            File.WriteAllLines(Path.Combine(pasta, "memoria.local"), novaMemoria, new UTF8Encoding(false));
            // Por ultimo: ate aqui, quem consulta a pasta ainda ve a versao anterior inteira.
            File.WriteAllText(arquivoAviso + ".novo", novoAviso, new UTF8Encoding(false));
            if (File.Exists(arquivoAviso))
                File.Replace(arquivoAviso + ".novo", arquivoAviso, null);
            else
                File.Move(arquivoAviso + ".novo", arquivoAviso);
            Console.WriteLine($"versao {versao}: {m.Arquivos.Count} arquivos, {total / 1048576} MB; novo {novos / 1048576} MB, gravado {gravados / 1048576} MB em {numero} pacote(s); {relogio.Elapsed.TotalSeconds:0} s");
        }

        // So os pedacos e pacotes que esta versao usa. Os outros continuam na pasta para quem estiver baixando.
        static Manifesto Enxugar(Manifesto m)
        {
            var r = new Manifesto { Versao = m.Versao };
            var pacotes = new Dictionary<int, int>();
            var blocos = new Dictionary<int, int>();
            foreach (var a in m.Arquivos)
            {
                r.Arquivos.Add(new Arquivo
                {
                    Caminho = a.Caminho, SoInicial = a.SoInicial, Tamanho = a.Tamanho,
                    Blocos = a.Blocos.Select(i =>
                    {
                        if (blocos.TryGetValue(i, out var novo))
                            return novo;
                        var b = m.Blocos[i];
                        if (!pacotes.TryGetValue(b.Pacote, out var p))
                        {
                            pacotes[b.Pacote] = p = r.Pacotes.Count;
                            r.Pacotes.Add(m.Pacotes[b.Pacote]);
                        }
                        blocos[i] = novo = r.Blocos.Count;
                        r.Blocos.Add(new Bloco { Hash = b.Hash, Pacote = p, Inicio = b.Inicio, Gravado = b.Gravado, Tamanho = b.Tamanho });
                        return novo;
                    }).ToArray()
                });
            }
            return r;
        }

        static Dictionary<string, string[]> LerMemoria(string caminho)
        {
            var r = new Dictionary<string, string[]>();
            if (File.Exists(caminho))
                foreach (var linha in File.ReadAllLines(caminho, Encoding.UTF8))
                {
                    var corte = linha.LastIndexOf('\t');
                    r[linha.Substring(0, corte)] = linha.Length == corte + 1 ? new string[0] : linha.Substring(corte + 1).Split(',');
                }
            return r;
        }
    }
}
