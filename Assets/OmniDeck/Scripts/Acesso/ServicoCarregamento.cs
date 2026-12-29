using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace OmniDeck.Acesso
{
    public interface IEtapaCarregamento
    {
        string Id { get; }
        Task ExecutarAsync(IProgress<float> progresso, CancellationToken ct);
    }

    /// <summary>Etapa que depende da internet: e pulada em "Jogar offline".</summary>
    public interface IEtapaDeRede : IEtapaCarregamento { }

    /// <summary>Falha com mensagem para o jogador. As de rede sao repetidas sozinhas ate duas vezes.</summary>
    public class FalhaCarregamento : Exception
    {
        public readonly bool Rede;
        public FalhaCarregamento(string mensagem, bool rede = false) : base(mensagem) => Rede = rede;
    }

    /// <summary>Executa as etapas em ordem e retoma na que falhou. O progresso vem do trabalho real de cada uma.</summary>
    public class ServicoCarregamento
    {
        const int Repeticoes = 2;

        readonly List<(IEtapaCarregamento etapa, float inicio, float fim)> etapas = new List<(IEtapaCarregamento, float, float)>();
        int atual;

        /// <summary>Etapas que falham uma vez, usadas so pelo teste automatico.</summary>
        public static readonly HashSet<string> FalharNoTeste = new HashSet<string>();

        public float Progresso { get; private set; }
        public bool SemRede { get; set; }
        public IEtapaCarregamento Etapa => atual < etapas.Count ? etapas[atual].etapa : null;
        /// <summary>Onde a etapa atual termina na barra.</summary>
        public float Fim => atual < etapas.Count ? etapas[atual].fim : 100f;
        /// <summary>Segundos que cada etapa levou.</summary>
        public readonly Dictionary<string, float> Tempos = new Dictionary<string, float>();

        public void Adicionar(IEtapaCarregamento etapa, float inicio, float fim) => etapas.Add((etapa, inicio, fim));

        /// <summary>Devolve nulo quando tudo terminou, ou a falha da etapa atual.</summary>
        public async Task<FalhaCarregamento> ExecutarAsync(CancellationToken ct)
        {
            for (; atual < etapas.Count; atual++)
            {
                var (etapa, inicio, fim) = etapas[atual];
                var comeco = Time.realtimeSinceStartup;
                if (!(SemRede && etapa is IEtapaDeRede))
                    for (var tentativa = 0; ; tentativa++)
                        try
                        {
                            if (FalharNoTeste.Remove(etapa.Id))
                                throw new FalhaCarregamento("Não foi possível sincronizar.");
                            await etapa.ExecutarAsync(new Avanco(p => Progresso = Mathf.Max(Progresso, Mathf.Lerp(inicio, fim, p))), ct);
                            break;
                        }
                        catch (OperationCanceledException) { throw; }
                        catch (FalhaCarregamento falha)
                        {
                            Debug.Log($"[Carregamento] {etapa.Id} falhou na tentativa {tentativa + 1}");
                            if (!falha.Rede || tentativa >= Repeticoes)
                                return falha;
                            await Task.Delay(500 * (tentativa + 1), ct);
                        }
                        catch (Exception e)
                        {
                            Debug.LogWarning($"[Carregamento] {etapa.Id}: {e.GetType().Name} {e.Message}");
                            return new FalhaCarregamento("Não foi possível carregar o jogo.");
                        }
                Tempos[etapa.Id] = Time.realtimeSinceStartup - comeco;
                Progresso = Mathf.Max(Progresso, fim);
            }
            return null;
        }

        class Avanco : IProgress<float>
        {
            readonly Action<float> acao;
            public Avanco(Action<float> acao) => this.acao = acao;
            public void Report(float valor) => acao(Mathf.Clamp01(valor));
        }
    }
}
