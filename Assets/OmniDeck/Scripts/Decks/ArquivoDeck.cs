using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace OmniDeck.Decks
{
    /// <summary>Importar e exportar .ydk, lista em texto, nome de arquivo e gravacao segura.</summary>
    public static class ArquivoDeck
    {
        public sealed class Lido
        {
            public readonly List<int> Principal = new List<int>(), Adicional = new List<int>(), Side = new List<int>();
            /// <summary>Codigos que o banco do jogo nao tem. Ficam de fora.</summary>
            public readonly List<int> Desconhecidos = new List<int>();
            /// <summary>Cartas que estavam na secao errada e foram para a certa.</summary>
            public readonly List<int> Trocadas = new List<int>();
            /// <summary>Linhas de uma lista por nome que nao correspondem a nenhuma carta.</summary>
            public readonly List<string> NaoAchadas = new List<string>();
            /// <summary>Titulo que veio na lista, quando havia um.</summary>
            public string Nome;
            public int Total => Principal.Count + Adicional.Count + Side.Count;

            internal void Por(int id, Zona zona, IBancoCartas banco)
            {
                var carta = banco.De(id);
                if (carta == null)
                {
                    Desconhecidos.Add(id);
                    return;
                }
                id = carta.Id; // o banco pode conhecer a carta por outro codigo
                var destino = zona == Zona.Side ? Zona.Side : carta.ZonaPropria;
                if (destino != zona)
                    Trocadas.Add(id);
                (destino == Zona.Principal ? Principal : destino == Zona.Adicional ? Adicional : Side).Add(id);
            }
        }

        const string Ydke = "ydke://";
        const int MaximoPorLinha = 60;

        /// <summary>Conteudo de um .ydk, codigo ydke:// ou lista de nomes, o que o texto for. Nulo quando nao tem nada de deck.</summary>
        /// <param name="achar">Codigo da carta com aquele nome, ou zero.</param>
        public static Lido LerTexto(string texto, IBancoCartas banco, Func<string, int> achar)
        {
            var lido = LerYdke(texto, banco) ?? Ler(texto, banco) ?? LerNomes(texto, banco, achar);
            return lido.Total + lido.Desconhecidos.Count + lido.NaoAchadas.Count == 0 ? null : lido;
        }

        /// <summary>ydke://principal!adicional!side! com os codigos em base64, 4 bytes cada.</summary>
        public static Lido LerYdke(string texto, IBancoCartas banco)
        {
            var inicio = texto.IndexOf(Ydke, StringComparison.OrdinalIgnoreCase);
            if (inicio < 0)
                return null;
            var partes = texto.Substring(inicio + Ydke.Length).Split((char[])null, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Split('!') ?? new string[0];
            var lido = new Lido();
            for (var i = 0; i < 3 && i < partes.Length; i++)
            {
                byte[] bytes;
                try
                {
                    bytes = Convert.FromBase64String(partes[i]);
                }
                catch (FormatException)
                {
                    return new Lido();
                }
                for (var b = 0; b + 4 <= bytes.Length; b += 4)
                    lido.Por(bytes[b] | bytes[b + 1] << 8 | bytes[b + 2] << 16 | bytes[b + 3] << 24, (Zona)i, banco);
            }
            return lido;
        }

        static readonly HashSet<string> titulosDoSide = new HashSet<string> { "side", "sidedeck", "deckside", "reserva" };
        static readonly HashSet<string> titulos = new HashSet<string>
        {
            "main", "maindeck", "deckprincipal", "principal", "extra", "extradeck", "deckadicional", "deckextra", "adicional", "monstros", "monstro", "monsters", "monster",
            "magias", "magia", "spells", "spell", "armadilhas", "armadilha", "traps", "trap"
        };
        static readonly Regex quantidadeAntes = new Regex(@"^(\d{1,2})\s*[xX×]?\s+(.+)$"), quantidadeDepois = new Regex(@"^(.+?)\s+[xX×]\s*(\d{1,2})$"),
            contagem = new Regex(@"[\s(\[]*\d*[\s)\]]*:?\s*$"), comentario = new Regex(@"\s*[(\[][^)\]]*[)\]]\s*$");

        /// <summary>So letras e numeros, sem acento: "Blue-Eyes" e "blue eyes" sao o mesmo nome.</summary>
        public static string Chave(string nome) => new string(ColecaoConsulta.SemAcento(nome).Where(char.IsLetterOrDigit).ToArray());

        /// <summary>Uma carta por linha: "3 Nome", "3x Nome", "Nome x3", "Nome" ou o codigo. Titulos separam o side.</summary>
        public static Lido LerNomes(string texto, IBancoCartas banco, Func<string, int> achar)
        {
            var lido = new Lido();
            var noSide = false;
            foreach (var bruta in texto.Split('\n'))
            {
                var linha = bruta.Trim().TrimStart('\uFEFF', '-', '•', '*').Trim();
                if (linha.Length == 0 || linha.StartsWith("#") || linha.StartsWith("//"))
                    continue;
                var titulo = Chave(contagem.Replace(linha, string.Empty));
                if (titulosDoSide.Contains(titulo) || titulos.Contains(titulo))
                {
                    noSide = titulosDoSide.Contains(titulo);
                    continue;
                }
                // Primeiro a linha inteira: ha cartas cujo nome comeca com numero.
                var quantas = 1;
                var id = Achar(linha);
                if (id == 0)
                {
                    var antes = quantidadeAntes.Match(linha);
                    var depois = quantidadeDepois.Match(linha);
                    if (antes.Success)
                        (id, quantas) = (Achar(antes.Groups[2].Value), int.Parse(antes.Groups[1].Value));
                    else if (depois.Success)
                        (id, quantas) = (Achar(depois.Groups[1].Value), int.Parse(depois.Groups[2].Value));
                    else if (lido.Nome == null && lido.Total == 0 && lido.NaoAchadas.Count == 0 && lido.Desconhecidos.Count == 0)
                    {
                        lido.Nome = linha;
                        continue;
                    }
                }
                if (id == 0)
                    lido.NaoAchadas.Add(linha);
                else
                    for (var i = 0; i < Math.Min(quantas, MaximoPorLinha); i++)
                        lido.Por(id, noSide ? Zona.Side : banco.De(id)?.ZonaPropria ?? Zona.Principal, banco);
            }
            // Uma linha so, sem carta nenhuma: era um nome que nao existe, e nao um titulo.
            if (lido.Nome != null && lido.Total + lido.NaoAchadas.Count + lido.Desconhecidos.Count == 0)
            {
                lido.NaoAchadas.Add(lido.Nome);
                lido.Nome = null;
            }
            return lido;

            int Achar(string nome)
            {
                nome = nome.Trim();
                if (nome.Length >= 5 && nome.All(char.IsDigit) && int.TryParse(nome, out var codigo))
                    return codigo;
                var id = achar(nome);
                return id != 0 || !comentario.IsMatch(nome) ? id : achar(comentario.Replace(nome, string.Empty));
            }
        }

        /// <summary>Nulo quando o texto nao tem nenhuma secao de deck.</summary>
        public static Lido Ler(string ydk, IBancoCartas banco)
        {
            var lido = new Lido();
            Zona? zona = null;
            var achou = false;
            foreach (var bruta in ydk.Split('\n'))
            {
                var linha = bruta.Trim().TrimStart('\uFEFF');
                switch (linha.ToLowerInvariant())
                {
                    case "#main": zona = Zona.Principal; achou = true; continue;
                    case "#extra": zona = Zona.Adicional; achou = true; continue;
                    case "!side": zona = Zona.Side; achou = true; continue;
                }
                if (linha.StartsWith("#"))
                {
                    // Depois do side vem aparencia e outros dados do jogo: nao sao cartas.
                    if (zona == Zona.Side)
                        zona = null;
                    continue;
                }
                if (zona == null || !int.TryParse(linha, out var id) || id <= 0)
                    continue;
                lido.Por(id, zona.Value, banco);
            }
            return achou ? lido : null;
        }

        /// <summary>Codigo que os outros programas conhecem. O jogo troca pela lista de artes proprias.</summary>
        public static Func<int, int> Oficial = id => id;

        public static string Ydk(DeckAtual deck) => Ydk(deck.Principal, deck.Adicional, deck.Side);

        public static string Ydk(IEnumerable<int> principal, IEnumerable<int> adicional, IEnumerable<int> side)
        {
            var texto = new StringBuilder("#created by OmniDeck\r\n");
            foreach (var (secao, cartas) in new[] { ("#main", principal), ("#extra", adicional), ("!side", side) })
            {
                texto.Append(secao).Append("\r\n");
                foreach (var id in cartas)
                    texto.Append(Oficial(id)).Append("\r\n");
            }
            return texto.ToString();
        }

        /// <summary>Quantidade e nome, separados por parte do deck.</summary>
        public static string Lista(DeckAtual deck, IBancoCartas banco, Func<Zona, string> nomeDa)
        {
            var texto = new StringBuilder(deck.Nome).Append("\r\n");
            foreach (var zona in new[] { Zona.Principal, Zona.Adicional, Zona.Side })
            {
                var cartas = deck.Da(zona);
                if (cartas.Count == 0)
                    continue;
                texto.Append("\r\n").Append(nomeDa(zona)).Append(" (").Append(cartas.Count).Append(")\r\n");
                foreach (var grupo in cartas.GroupBy(id => banco.De(id)?.Raiz ?? id))
                    texto.Append(grupo.Count()).Append(' ').Append(banco.De(grupo.First())?.Nome ?? grupo.Key.ToString()).Append("\r\n");
            }
            return texto.ToString();
        }

        static readonly char[] proibidos = { '\\', '/', ':', '*', '?', '"', '<', '>', '|' };
        static readonly string[] reservados = { "CON", "PRN", "AUX", "NUL" };

        /// <summary>O nome do deck e o nome do arquivo no Windows.</summary>
        public static bool NomeValido(string nome)
        {
            if (string.IsNullOrWhiteSpace(nome) || nome.Length > 60 || nome.Trim() != nome || nome.EndsWith(".") || nome.IndexOfAny(proibidos) >= 0 || nome.Any(char.IsControl))
                return false;
            var antes = nome.Split('.')[0].ToUpperInvariant();
            return !reservados.Contains(antes) && !(antes.Length == 4 && (antes.StartsWith("COM") || antes.StartsWith("LPT")) && char.IsDigit(antes[3]));
        }

        /// <summary>O nome mais proximo que serve para um deck, sem repetir um ocupado.</summary>
        public static string NomeLivre(string nome, Func<string, bool> ocupado, string reserva)
        {
            nome = new string((nome ?? string.Empty).Where(c => !char.IsControl(c) && !proibidos.Contains(c)).ToArray());
            nome = (nome.Length > 54 ? nome.Substring(0, 54) : nome).Trim().TrimEnd('.').Trim(); // sobra lugar para o " (999)"
            if (!NomeValido(nome))
                nome = reserva;
            var livre = nome;
            for (var i = 2; ocupado(livre); i++)
                livre = $"{nome} ({i})";
            return livre;
        }

        /// <summary>Grava em um arquivo ao lado e so entao troca: uma queda no meio deixa o anterior inteiro.</summary>
        /// <param name="assinatura">Tres bytes de UTF-8 no comeco. Alguns leitores de .ydk de fora nao os esperam.</param>
        public static void Gravar(string caminho, string texto, bool assinatura = true)
        {
            var parcial = caminho + ".parcial";
            using (var fluxo = new FileStream(parcial, FileMode.Create, FileAccess.Write))
            {
                var bytes = new UTF8Encoding(assinatura).GetPreamble().Concat(Encoding.UTF8.GetBytes(texto)).ToArray();
                fluxo.Write(bytes, 0, bytes.Length);
                fluxo.Flush(true);
            }
            if (File.Exists(caminho))
                File.Replace(parcial, caminho, null);
            else
                File.Move(parcial, caminho);
        }
    }

    /// <summary>Copia do deck aberto, gravada a cada 30 s enquanto ha algo por salvar. Apagada ao salvar ou descartar.</summary>
    public sealed class RascunhoDeck
    {
        /// <summary>Nome do arquivo do deck quando ele foi aberto; o jogador pode ter trocado o nome depois.</summary>
        public string arquivo = string.Empty, nome = string.Empty;
        public DateTime quando;
        public List<int> principal = new List<int>(), adicional = new List<int>(), side = new List<int>(), iniciadoras = new List<int>();
        /// <summary>Vazia nos rascunhos de versoes anteriores.</summary>
        public List<int> aparencia = new List<int>();
        public List<int> capa = new List<int>();

        public static RascunhoDeck De(DeckAtual deck, string arquivo) => new RascunhoDeck
        {
            arquivo = arquivo, nome = deck.Nome, quando = DateTime.Now, principal = deck.Principal.ToList(), adicional = deck.Adicional.ToList(), side = deck.Side.ToList(), iniciadoras = deck.Iniciadoras.ToList(),
            aparencia = deck.Aparencia.ToList(), capa = deck.Capa.ToList()
        };

        public void Gravar(string caminho) => ArquivoDeck.Gravar(caminho, Newtonsoft.Json.JsonConvert.SerializeObject(this));

        /// <summary>Nulo quando nao ha rascunho ou ele nao pode ser lido.</summary>
        public static RascunhoDeck Ler(string caminho)
        {
            if (!File.Exists(caminho))
                return null;
            try
            {
                return Newtonsoft.Json.JsonConvert.DeserializeObject<RascunhoDeck>(File.ReadAllText(caminho));
            }
            catch (Exception erro) when (erro is Newtonsoft.Json.JsonException || erro is IOException)
            {
                return null;
            }
        }
    }
}
