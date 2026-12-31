using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace OmniDeck.Decks
{
    /// <summary>
    /// Escreve um PDF com imagens de carta em folhas A4. As imagens entram como estao no PNG, sem perda e sem mudar cor.
    /// Cada imagem e gravada uma vez, mesmo com varias copias da carta. So o que este arquivo precisa do formato PDF 1.7.
    /// </summary>
    public sealed class PdfCartas : IDisposable
    {
        const double Ponto = 72 / 25.4;
        readonly Stream saida;
        readonly long[] fixos = new long[2]; // catalogo e lista de paginas, escritos por ultimo
        readonly List<long> lugares = new List<long>();
        readonly List<int> paginas = new List<int>();
        readonly Dictionary<int, (int w, int h)> imagens = new Dictionary<int, (int, int)>();
        long posicao;

        public PdfCartas(Stream destino)
        {
            saida = destino;
            Escrever("%PDF-1.7\n%");
            Escrever(new byte[] { 0xE2, 0xE3, 0xCF, 0xD3, (byte)'\n' });
        }

        public int Paginas => paginas.Count;

        void Escrever(byte[] bytes)
        {
            saida.Write(bytes, 0, bytes.Length);
            posicao += bytes.Length;
        }

        void Escrever(string texto) => Escrever(Encoding.ASCII.GetBytes(texto));

        int Objeto(string dicionario, IReadOnlyList<ArraySegment<byte>> dados = null)
        {
            lugares.Add(posicao);
            var numero = lugares.Count + fixos.Length;
            Corpo(numero, dicionario, dados);
            return numero;
        }

        void Corpo(int numero, string dicionario, IReadOnlyList<ArraySegment<byte>> dados = null)
        {
            Escrever($"{numero} 0 obj\n<< {dicionario}{(dados == null ? "" : $" /Length {dados.Sum(d => d.Count)}")} >>\n");
            if (dados != null)
            {
                Escrever("stream\n");
                foreach (var parte in dados)
                {
                    saida.Write(parte.Array, parte.Offset, parte.Count);
                    posicao += parte.Count;
                }
                Escrever("\nendstream\n");
            }
            Escrever("endobj\n");
        }

        /// <summary>PNG de 8 bits por cor, sem transparencia. Devolve o numero para usar em Pagina.</summary>
        public int Imagem(byte[] png)
        {
            int Inteiro(int em) => png[em] << 24 | png[em + 1] << 16 | png[em + 2] << 8 | png[em + 3];
            if (png.Length < 33 || Inteiro(0) != unchecked((int)0x89504E47))
                throw new InvalidDataException("A imagem da carta nao e PNG.");
            int w = Inteiro(16), h = Inteiro(20);
            if (png[24] != 8 || png[25] != 2 || png[28] != 0)
                throw new InvalidDataException($"PNG de formato inesperado: {png[24]} bits, cor {png[25]}, entrelacado {png[28]}.");
            var dados = new List<ArraySegment<byte>>();
            for (var i = 8; i + 8 <= png.Length;)
            {
                var n = Inteiro(i);
                if (Encoding.ASCII.GetString(png, i + 4, 4) == "IDAT")
                    dados.Add(new ArraySegment<byte>(png, i + 8, n));
                i += n + 12;
            }
            var numero = Objeto($"/Type /XObject /Subtype /Image /Width {w} /Height {h} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Interpolate true /Filter /FlateDecode /DecodeParms << /Predictor 15 /Colors 3 /BitsPerComponent 8 /Columns {w} >>", dados);
            imagens[numero] = (w, h);
            return numero;
        }

        static string N(double valor) => valor.ToString("0.#####", CultureInfo.InvariantCulture);

        /// <param name="cartas">Imagem, lugar na folha e se ela vai de cabeca para baixo.</param>
        public void Pagina(IReadOnlyCollection<(int imagem, int lugar, bool girada)> cartas, bool marcas)
        {
            var desenho = new StringBuilder();
            foreach (var (imagem, lugar, girada) in cartas)
            {
                var (x, y) = FolhasDeImpressao.Canto(lugar);
                var (w, h) = imagens[imagem];
                double cw = FolhasDeImpressao.LarguraCarta, ch = FolhasDeImpressao.AlturaCarta, escala = Math.Min(cw / w, ch / h);
                // A imagem do jogo e 0,2% mais larga que 59 x 86. Ela entra inteira e na proporcao certa;
                // embaixo, a mesma imagem no tamanho exato preenche o fio de 0,09 mm que sobraria em branco na borda.
                Desenhar(x, y, cw, ch);
                Desenhar(x + (cw - w * escala) / 2, y + (ch - h * escala) / 2, w * escala, h * escala);
                void Desenhar(double ix, double iy, double iw, double ih)
                {
                    var baixo = FolhasDeImpressao.AlturaFolha - iy - ih; // o PDF mede de baixo para cima
                    desenho.Append(girada ? $"q {N(-iw * Ponto)} 0 0 {N(-ih * Ponto)} {N((ix + iw) * Ponto)} {N((baixo + ih) * Ponto)}" : $"q {N(iw * Ponto)} 0 0 {N(ih * Ponto)} {N(ix * Ponto)} {N(baixo * Ponto)}").Append($" cm /I{imagem} Do Q\n");
                }
            }
            if (marcas)
            {
                desenho.Append("0.25 w 0 G\n");
                foreach (var (x0, y0, x1, y1) in FolhasDeImpressao.Marcas(cartas.Select(c => c.lugar)))
                    desenho.Append($"{N(x0 * Ponto)} {N((FolhasDeImpressao.AlturaFolha - y0) * Ponto)} m {N(x1 * Ponto)} {N((FolhasDeImpressao.AlturaFolha - y1) * Ponto)} l S\n");
            }
            var conteudo = Objeto(string.Empty, new[] { new ArraySegment<byte>(Encoding.ASCII.GetBytes(desenho.ToString())) });
            var usadas = string.Join(" ", cartas.Select(c => c.imagem).Distinct().Select(i => $"/I{i} {i} 0 R"));
            paginas.Add(Objeto($"/Type /Page /Parent 2 0 R /MediaBox [0 0 {N(FolhasDeImpressao.LarguraFolha * Ponto)} {N(FolhasDeImpressao.AlturaFolha * Ponto)}] /Resources << /XObject << {usadas} >> >> /Contents {conteudo} 0 R"));
        }

        /// <param name="bordaLonga">Nulo quando so ha frentes. O leitor de PDF usa isto para ja abrir a impressao com a virada certa e sem ajustar ao papel.</param>
        public void Terminar(bool? bordaLonga)
        {
            fixos[0] = posicao;
            Corpo(1, $"/Type /Catalog /Pages 2 0 R /ViewerPreferences << /PrintScaling /None /PickTrayByPDFSize true /Duplex /{(bordaLonga == null ? "Simplex" : bordaLonga.Value ? "DuplexFlipLongEdge" : "DuplexFlipShortEdge")} >>");
            fixos[1] = posicao;
            Corpo(2, $"/Type /Pages /Count {paginas.Count} /Kids [{string.Join(" ", paginas.Select(n => n + " 0 R"))}]");
            var tabela = posicao;
            var todos = fixos.Concat(lugares).ToList();
            Escrever($"xref\n0 {todos.Count + 1}\n0000000000 65535 f \n" + string.Concat(todos.Select(l => l.ToString("D10") + " 00000 n \n")));
            Escrever($"trailer\n<< /Size {todos.Count + 1} /Root 1 0 R >>\nstartxref\n{tabela}\n%%EOF\n");
            saida.Flush();
        }

        /// <summary>Le o arquivo gravado de volta: comeco, fim, tabela no lugar anunciado e numero de paginas.</summary>
        public static bool Conferir(string caminho, int paginas)
        {
            using var arquivo = File.OpenRead(caminho);
            string Trecho(long de, int quantos)
            {
                arquivo.Position = Math.Max(0, de);
                var bytes = new byte[quantos];
                var lidos = 0;
                for (int n; lidos < quantos && (n = arquivo.Read(bytes, lidos, quantos - lidos)) > 0;)
                    lidos += n;
                return Encoding.ASCII.GetString(bytes, 0, lidos);
            }
            var fim = Trecho(arquivo.Length - 64, 64);
            var marca = fim.LastIndexOf("startxref\n", StringComparison.Ordinal);
            if (!Trecho(0, 5).Equals("%PDF-") || !fim.EndsWith("%%EOF\n") || marca < 0 || !long.TryParse(fim.Substring(marca + 10).Split('\n')[0], out var tabela))
                return false;
            return Trecho(tabela, 5) == "xref\n" && Trecho(tabela - 4096, 4096).Contains($"/Type /Pages /Count {paginas} ");
        }

        public void Dispose() => saida.Dispose();
    }
}
