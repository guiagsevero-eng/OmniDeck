using System.Threading;
using System.Threading.Tasks;

namespace OmniDeck.Acesso
{
    public enum Provedor { Google, Discord }

    public enum EstadoLogin { Sucesso, Incorreto, SemConexao, Bloqueio, Indisponivel, Recusado, Expirou, EmailEmUso, EmailInvalido, SenhaFraca }

    public enum SessaoSalva { Nenhuma, Valida, Expirada, SemConexao }

    public readonly struct ResultadoLogin
    {
        public readonly EstadoLogin Estado;
        public readonly string Usuario;
        public ResultadoLogin(EstadoLogin estado, string usuario = null) { Estado = estado; Usuario = usuario; }
        public bool Entrou => Estado == EstadoLogin.Sucesso;
    }

    /// <summary>Contas do jogo. Nenhuma implementacao pode registrar senha, token ou corpo de pedido em log.</summary>
    public interface IServicoConta
    {
        /// <summary>Falso enquanto Data/contas.json nao tiver a chave do projeto.</summary>
        bool Disponivel { get; }
        bool Aceita(Provedor provedor);
        /// <summary>Marcado, guarda um token de renovacao no Gerenciador de Credenciais do Windows. Nunca a senha.</summary>
        bool Lembrar { get; set; }
        /// <summary>Quem esta conectado, ou quem estava na sessao que expirou.</summary>
        string Usuario { get; }
        bool Conectado { get; }
        /// <summary>Identificador fixo da conta, usado para separar o progresso. Nulo sem conta.</summary>
        string Id { get; }

        Task<bool> ResponderAsync(CancellationToken ct);
        Task<ResultadoLogin> EntrarAsync(string usuario, string senha, CancellationToken ct);
        Task<ResultadoLogin> EntrarComProvedorAsync(Provedor provedor, CancellationToken ct);
        Task<ResultadoLogin> CriarAsync(string email, string senha, CancellationToken ct);
        Task<ResultadoLogin> RecuperarSenhaAsync(string email, CancellationToken ct);
        Task<SessaoSalva> RestaurarSessaoAsync(CancellationToken ct);
        /// <summary>Sem internet: sabe de quem e a sessao guardada, sem entrar nela. Falso quando nao ha nenhuma.</summary>
        bool ReconhecerSemRede();
        Task SairAsync();

        /// <summary>A conta pode provar quem e para o servidor do OmniDeck Online.</summary>
        bool PodeJogarOnline { get; }
        /// <summary>Token curto do Firebase para o servidor do OmniDeck Online. Nulo sem conta do Firebase ou sem rede. Nunca vai para log nem arquivo.</summary>
        Task<string> TokenAsync(CancellationToken ct);

        /// <summary>Caminho completo dos documentos no banco do projeto.</summary>
        string RaizDosDados { get; }
        /// <summary>Pedido ao banco em nome da conta conectada. Codigo 0: sem conta do Firebase, sem rede ou sem resposta.</summary>
        Task<(long codigo, Newtonsoft.Json.Linq.JObject corpo)> DadosAsync(string metodo, string caminho, Newtonsoft.Json.Linq.JObject corpo, CancellationToken ct);
    }

    public static class Contas
    {
        static IServicoConta atual;
        public static IServicoConta Atual => atual ??= new ContaFirebase();
    }
}
