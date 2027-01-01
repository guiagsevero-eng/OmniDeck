using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Newtonsoft.Json;

namespace System.Runtime.CompilerServices
{
    // O .NET do Unity nao traz este tipo, e os records precisam dele.
    internal static class IsExternalInit { }
}

namespace OmniDeck.Decks
{
    /// <param name="Procurada">A carta que trouxe o jogador a este pacote: ganha a cena dela.</param>
    public sealed record CartaRevelada(int CartaId, string RaridadeId, bool Nova, int Copias, bool Procurada = false, int Essencias = 0);
    public sealed record PacoteAberto(IReadOnlyList<CartaRevelada> Cartas);

    /// <summary>Pedido recusado sem mudar nada: falta moeda, carta ou essencia. A mensagem e para o jogador.</summary>
    public sealed class ColecaoRecusou : Exception
    {
        public ColecaoRecusou(string mensagem) : base(mensagem) { }
    }

    /// <summary>
    /// Dono das cartas, essencias e compras. Cada pedido leva um codigo de operacao: repetir o mesmo codigo devolve a mesma resposta e nao cobra de novo.
    /// </summary>
    public interface IServicoColecao
    {
        int Copias(int cartaId);
        int Essencias(string raridadeId);
        /// <summary>Compra, sorteia e entrega tudo de uma vez. Quando devolve, as cartas ja sao do jogador.</summary>
        Task<IReadOnlyList<PacoteAberto>> AbrirAsync(string pacoteId, int quantidade, Guid operacao);
        Task DesmontarAsync(int cartaId, int quantidade, Guid operacao);
        Task FabricarAsync(int cartaId, int quantidade, Guid operacao);
        event Action Mudou;
    }

    /// <summary>Sorteio de um pacote pelas chances de economia.json, com a garantia.</summary>
    public sealed class SorteioPacote
    {
        readonly EconomiaCartas economia;
        readonly Dictionary<string, int[]> porRaridade;
        readonly Func<double> acaso;

        /// <param name="acaso">Numero de 0 a menos de 1.</param>
        public SorteioPacote(EconomiaCartas economia, IEnumerable<Carta> cartas, Func<double> acaso)
        {
            this.economia = economia;
            this.acaso = acaso;
            porRaridade = cartas.GroupBy(c => c.Raridade).ToDictionary(g => g.Key, g => g.Select(c => c.Id).ToArray());
        }

        /// <param name="semGarantia">Pacotes seguidos sem a raridade garantida; sai atualizado.</param>
        public int[] Abrir(EconomiaCartas.Pacote pacote, ref int semGarantia)
        {
            var alta = economia.De(pacote.garantia.minimo).Ordem;
            var saiu = false;
            var cartas = new int[pacote.cartas];
            for (var i = 0; i < cartas.Length; i++)
            {
                var piso = 0;
                if (i == cartas.Length - 1)
                    piso = semGarantia + 1 >= pacote.garantia.aCada && !saiu ? alta : economia.De(pacote.ultimaCartaMinimo).Ordem;
                var raridade = Raridade(piso);
                saiu |= raridade.Ordem >= alta;
                var opcoes = porRaridade[raridade.id];
                cartas[i] = opcoes[(int)(acaso() * opcoes.Length)];
            }
            semGarantia = saiu ? 0 : semGarantia + 1;
            return cartas;
        }

        EconomiaCartas.Raridade Raridade(int piso)
        {
            // Uma raridade sem nenhuma carta fica de fora, e as outras dividem a chance dela.
            var lista = economia.raridades.Where(r => r.Ordem >= piso && porRaridade.ContainsKey(r.id)).ToList();
            if (lista.Count == 0)
                throw new InvalidOperationException("Nenhuma carta com a raridade minima do pacote.");
            var x = acaso() * lista.Sum(r => r.chance);
            foreach (var r in lista)
                if ((x -= r.chance) < 0)
                    return r;
            return lista[lista.Count - 1];
        }

        /// <summary>Numero de 0 a menos de 1 do gerador criptografico do sistema.</summary>
        public static double AcasoSeguro()
        {
            var bytes = new byte[8];
            using (var gerador = RandomNumberGenerator.Create())
                gerador.GetBytes(bytes);
            return (BitConverter.ToUInt64(bytes, 0) >> 11) / (double)(1UL << 53);
        }
    }

    /// <summary>
    /// SOMENTE DESENVOLVIMENTO: guarda a colecao em um arquivo deste computador, que o jogador pode alterar. No jogo publicado, isto e do servidor.
    /// Cada operacao e gravada inteira ou nao acontece.
    /// </summary>
    public sealed class ServicoColecaoLocal : IServicoColecao
    {
        sealed class Operacao { public Guid id; public List<PacoteAberto> pacotes; }
        sealed class Estado
        {
            public long moedas;
            public Dictionary<int, int> copias = new Dictionary<int, int>();
            public Dictionary<string, int> essencias = new Dictionary<string, int>(), semGarantia = new Dictionary<string, int>();
            public List<Operacao> operacoes = new List<Operacao>();
        }

        const int OperacoesLembradas = 200;
        readonly object trava = new object();
        readonly string arquivo;
        readonly EconomiaCartas economia;
        readonly IBancoCartas banco;
        readonly SorteioPacote sorteio;
        Estado estado;

        public event Action Mudou;

        public ServicoColecaoLocal(string arquivo, EconomiaCartas economia, IBancoCartas banco, long moedasIniciais, Func<double> acaso = null)
        {
            this.arquivo = arquivo;
            this.economia = economia;
            this.banco = banco;
            sorteio = new SorteioPacote(economia, banco.Todas, acaso ?? SorteioPacote.AcasoSeguro);
            estado = File.Exists(arquivo) ? JsonConvert.DeserializeObject<Estado>(File.ReadAllText(arquivo)) : new Estado { moedas = moedasIniciais };
        }

        public long Moedas => estado.moedas;
        public int Copias(int cartaId) => estado.copias.TryGetValue(cartaId, out var n) ? n : 0;
        public int Essencias(string raridadeId) => estado.essencias.TryGetValue(raridadeId, out var n) ? n : 0;
        /// <summary>Pacotes ate a garantia, contando o proximo.</summary>
        public int Faltam(EconomiaCartas.Pacote pacote) => pacote.garantia.aCada - (estado.semGarantia.TryGetValue(pacote.id, out var n) ? n : 0);

        public Task<IReadOnlyList<PacoteAberto>> AbrirAsync(string pacoteId, int quantidade, Guid operacao) => Task.Run<IReadOnlyList<PacoteAberto>>(() => Fazer(operacao, novo =>
        {
            var pacote = economia.pacotes.First(p => p.id == pacoteId);
            if (quantidade != 1 && quantidade != pacote.abrirVarios)
                throw new ArgumentOutOfRangeException(nameof(quantidade));
            var preco = (long)pacote.precoPadrao * quantidade;
            if (novo.moedas < preco)
                throw new ColecaoRecusou($"Faltam {preco - novo.moedas} moedas.");
            novo.moedas -= preco;
            novo.semGarantia.TryGetValue(pacoteId, out var semGarantia);
            var pacotes = new List<PacoteAberto>();
            for (var i = 0; i < quantidade; i++)
                pacotes.Add(new PacoteAberto(sorteio.Abrir(pacote, ref semGarantia).Select(id =>
                {
                    novo.copias.TryGetValue(id, out var tinha);
                    novo.copias[id] = tinha + 1;
                    return new CartaRevelada(id, banco.De(id).Raridade, tinha == 0, tinha + 1);
                }).ToList()));
            novo.semGarantia[pacoteId] = semGarantia;
            return pacotes;
        }));

        public Task DesmontarAsync(int cartaId, int quantidade, Guid operacao) => Trocar(cartaId, quantidade, operacao, false);
        public Task FabricarAsync(int cartaId, int quantidade, Guid operacao) => Trocar(cartaId, quantidade, operacao, true);

        // A essencia e sempre a da raridade da carta. Nada aqui muda a raridade.
        Task Trocar(int cartaId, int quantidade, Guid operacao, bool fabricar) => Task.Run(() => Fazer(operacao, novo =>
        {
            if (quantidade < 1)
                throw new ArgumentOutOfRangeException(nameof(quantidade));
            var raridade = economia.De(banco.De(cartaId).Raridade);
            novo.copias.TryGetValue(cartaId, out var tem);
            novo.essencias.TryGetValue(raridade.id, out var saldo);
            if (fabricar ? saldo < quantidade * raridade.fabricar : tem < quantidade)
                throw new ColecaoRecusou(fabricar ? $"Faltam {quantidade * raridade.fabricar - saldo} essências {raridade.nome}." : "Você não tem essa quantidade.");
            novo.copias[cartaId] = tem + (fabricar ? quantidade : -quantidade);
            novo.essencias[raridade.id] = saldo + quantidade * (fabricar ? -raridade.fabricar : raridade.desmontar);
            return null;
        }));

        List<PacoteAberto> Fazer(Guid operacao, Func<Estado, List<PacoteAberto>> mudar)
        {
            List<PacoteAberto> resposta;
            lock (trava)
            {
                var feita = estado.operacoes.FirstOrDefault(o => o.id == operacao);
                if (feita != null)
                    return feita.pacotes;
                // Trabalha em uma copia: se algo falhar, inclusive gravar, o estado de antes continua valendo.
                var novo = JsonConvert.DeserializeObject<Estado>(JsonConvert.SerializeObject(estado));
                resposta = mudar(novo);
                novo.operacoes.Add(new Operacao { id = operacao, pacotes = resposta });
                if (novo.operacoes.Count > OperacoesLembradas)
                    novo.operacoes.RemoveAt(0);
                Gravar(JsonConvert.SerializeObject(novo));
                estado = novo;
            }
            Mudou?.Invoke();
            return resposta;
        }

        void Gravar(string json)
        {
            var parcial = arquivo + ".parcial";
            using (var fluxo = new FileStream(parcial, FileMode.Create, FileAccess.Write))
            {
                var bytes = System.Text.Encoding.UTF8.GetBytes(json);
                fluxo.Write(bytes, 0, bytes.Length);
                fluxo.Flush(true);
            }
            if (File.Exists(arquivo))
                File.Replace(parcial, arquivo, null);
            else
                File.Move(parcial, arquivo);
        }
    }
}
