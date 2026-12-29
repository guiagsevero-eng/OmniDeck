using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace OmniDeck.Entrega
{
    /// <summary>Pedaco de arquivo guardado em um pacote. O hash e do conteudo original.</summary>
    public sealed class Bloco
    {
        public string Hash;
        public int Pacote, Gravado, Tamanho;
        public long Inicio;
        public bool Comprimido => Gravado != Tamanho;
    }

    public sealed class Arquivo
    {
        public string Caminho;
        public long Tamanho;
        /// <summary>Do jogador: criado na primeira vez e nunca mais tocado.</summary>
        public bool SoInicial;
        public int[] Blocos;
    }

    /// <summary>Lista de tudo o que uma versao tem e de onde vem cada pedaco. Texto comprimido, uma linha por item.</summary>
    public sealed class Manifesto
    {
        const string Cabecalho = "omnideck-manifesto 1";
        public int Versao;
        public readonly List<string> Pacotes = new List<string>();
        public readonly List<Bloco> Blocos = new List<Bloco>();
        public readonly List<Arquivo> Arquivos = new List<Arquivo>();

        public void Gravar(string destino)
        {
            using (var saida = new FileStream(destino, FileMode.Create, FileAccess.Write))
            {
                using (var gz = new GZipStream(saida, CompressionLevel.Optimal, true))
                using (var texto = new StreamWriter(gz, new UTF8Encoding(false)) { NewLine = "\n" })
                {
                    texto.WriteLine(Cabecalho);
                    texto.WriteLine("V\t" + Versao);
                    foreach (var p in Pacotes)
                        texto.WriteLine("P\t" + p);
                    foreach (var b in Blocos)
                        texto.WriteLine($"B\t{b.Hash}\t{b.Pacote}\t{b.Inicio}\t{b.Gravado}\t{b.Tamanho}");
                    foreach (var a in Arquivos)
                        texto.WriteLine($"{(a.SoInicial ? "I" : "A")}\t{a.Caminho}\t{a.Tamanho}\t{string.Join(",", a.Blocos)}");
                    texto.WriteLine("FIM");
                }
                saida.Flush(true);
            }
        }

        public static Manifesto Ler(string origem)
        {
            using (var entrada = File.OpenRead(origem))
                return Ler(entrada);
        }

        public static Manifesto Ler(Stream origem)
        {
            var m = new Manifesto();
            using (var gz = new GZipStream(origem, CompressionMode.Decompress))
            using (var texto = new StreamReader(gz, Encoding.UTF8))
            {
                if (texto.ReadLine() != Cabecalho)
                    throw new InvalidDataException("Lista de arquivos em formato desconhecido.");
                string linha;
                while ((linha = texto.ReadLine()) != "FIM")
                {
                    if (linha == null)
                        throw new InvalidDataException("Lista de arquivos incompleta.");
                    var c = linha.Split('\t');
                    switch (c[0])
                    {
                        case "V": m.Versao = int.Parse(c[1]); break;
                        case "P": m.Pacotes.Add(NomeSimples(c[1])); break;
                        case "B": m.Blocos.Add(new Bloco { Hash = c[1], Pacote = int.Parse(c[2]), Inicio = long.Parse(c[3]), Gravado = int.Parse(c[4]), Tamanho = int.Parse(c[5]) }); break;
                        case "A":
                        case "I":
                            m.Arquivos.Add(new Arquivo
                            {
                                SoInicial = c[0] == "I", Caminho = CaminhoSeguro(c[1]), Tamanho = long.Parse(c[2]),
                                Blocos = c[3].Length == 0 ? new int[0] : c[3].Split(',').Select(int.Parse).ToArray()
                            });
                            break;
                    }
                }
            }
            foreach (var a in m.Arquivos)
                if (a.Blocos.Sum(b => (long)m.Blocos[b].Tamanho) != a.Tamanho)
                    throw new InvalidDataException("Tamanho errado na lista: " + a.Caminho);
            return m;
        }

        /// <summary>Nenhum caminho da lista pode sair da pasta do jogo nem entrar na pasta do instalador.</summary>
        public static string CaminhoSeguro(string caminho)
        {
            var partes = caminho.Split('/');
            if (caminho.Length == 0 || caminho.IndexOfAny(new[] { '\\', ':', '*', '?', '"', '<', '>', '|' }) >= 0
                || partes.Any(p => p.Length == 0 || p == "." || p == ".." || p.EndsWith(".") || p.EndsWith(" ")) || partes[0].Equals(".omnideck", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Caminho recusado: " + caminho);
            return caminho;
        }

        static string NomeSimples(string nome)
        {
            if (CaminhoSeguro(nome).IndexOf('/') >= 0)
                throw new InvalidDataException("Pacote recusado: " + nome);
            return nome;
        }
    }

    /// <summary>Aviso de versao, assinado: qual e a mais nova e qual lista vale para ela.</summary>
    public sealed class Aviso
    {
        public const string Nome = "versao.txt";
        public int Versao;
        public string Lista, HashDaLista;

        string Corpo => $"omnideck-versao 1\n{Versao}\n{Lista}\n{HashDaLista}\n";

        public string Assinar(RSA chave) =>
            Corpo + Convert.ToBase64String(chave.SignData(Encoding.UTF8.GetBytes(Corpo), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)) + "\n";

        /// <summary>So devolve o aviso se a assinatura for a de quem publica o jogo.</summary>
        public static Aviso Conferir(string texto, string chavePublica)
        {
            var l = texto.Replace("\r", "").Split('\n');
            if (l.Length < 5 || l[0] != "omnideck-versao 1")
                throw new InvalidDataException("Aviso de versão ilegível.");
            var aviso = new Aviso { Versao = int.Parse(l[1]), Lista = l[2], HashDaLista = l[3] };
            using (var rsa = new RSACng())
            {
                rsa.FromXmlString(chavePublica);
                if (!rsa.VerifyData(Encoding.UTF8.GetBytes(aviso.Corpo), Convert.FromBase64String(l[4]), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))
                    throw new CryptographicException("A assinatura desta versão não confere.");
            }
            if (Manifesto.CaminhoSeguro(aviso.Lista).IndexOf('/') >= 0)
                throw new InvalidDataException("Lista recusada.");
            return aviso;
        }
    }

    public static class Pedacos
    {
        const int Minimo = 256 * 1024, Maximo = 4 * 1024 * 1024;
        const ulong Mascara = 0xFFFFF00000000000UL; // corte a cada 1 MB, em media
        static readonly ulong[] engrenagem = Criar();

        static ulong[] Criar()
        {
            // Tabela fixa (splitmix64): mudar um numero daqui muda todos os cortes.
            var t = new ulong[256];
            var s = 0x4F4D4E494445434BUL;
            for (var i = 0; i < 256; i++)
            {
                s += 0x9E3779B97F4A7C15UL;
                var z = s;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                t[i] = z ^ (z >> 31);
            }
            return t;
        }

        /// <summary>Corta pelo conteudo: um trecho novo no meio do arquivo nao desloca os cortes seguintes.</summary>
        public static IEnumerable<byte[]> Cortar(Stream origem)
        {
            var buffer = new byte[Maximo];
            int tem = 0;
            while (true)
            {
                int lidos;
                while (tem < Maximo && (lidos = origem.Read(buffer, tem, Maximo - tem)) > 0)
                    tem += lidos;
                if (tem == 0)
                    yield break;
                var fim = Corte(buffer, tem);
                var pedaco = new byte[fim];
                Buffer.BlockCopy(buffer, 0, pedaco, 0, fim);
                Buffer.BlockCopy(buffer, fim, buffer, 0, tem - fim);
                tem -= fim;
                yield return pedaco;
            }
        }

        static int Corte(byte[] b, int tem)
        {
            if (tem <= Minimo)
                return tem;
            ulong h = 0;
            for (var i = Minimo - 64; i < tem; i++)
            {
                h = (h << 1) + engrenagem[b[i]];
                if (i >= Minimo && (h & Mascara) == 0)
                    return i + 1;
            }
            return tem;
        }

        [ThreadStatic] static SHA256 sha;
        public static string Hash(byte[] dados, int inicio, int tamanho)
        {
            if (sha == null)
                sha = new SHA256Cng();
            return BitConverter.ToString(sha.ComputeHash(dados, inicio, tamanho)).Replace("-", "").ToLowerInvariant();
        }

        public static byte[] Comprimir(byte[] dados)
        {
            using (var m = new MemoryStream(dados.Length))
            {
                using (var d = new DeflateStream(m, CompressionLevel.Optimal, true))
                    d.Write(dados, 0, dados.Length);
                return m.Length < dados.Length * 0.97 ? m.ToArray() : dados;
            }
        }

        /// <summary>Abre um pedaco e confere o conteudo. Falha se qualquer byte estiver diferente.</summary>
        public static byte[] Abrir(byte[] gravado, int inicio, Bloco b)
        {
            var dados = new byte[b.Tamanho];
            if (b.Comprimido)
                using (var d = new DeflateStream(new MemoryStream(gravado, inicio, b.Gravado), CompressionMode.Decompress))
                {
                    int tem = 0, lidos;
                    while (tem < dados.Length && (lidos = d.Read(dados, tem, dados.Length - tem)) > 0)
                        tem += lidos;
                }
            else
                Buffer.BlockCopy(gravado, inicio, dados, 0, b.Tamanho);
            if (Hash(dados, 0, dados.Length) != b.Hash)
                throw new InvalidDataException("Pedaço do jogo chegou com erro.");
            return dados;
        }
    }
}
