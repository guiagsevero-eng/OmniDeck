using System;
using System.Collections;
using System.Threading;
using System.Threading.Tasks;
using MDPro3;
using MDPro3.Net;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Networking;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceProviders;
using UnityEngine.SceneManagement;

namespace OmniDeck.Acesso
{
    /// <summary>Confere a internet, o servidor de cartas e o servico de contas.</summary>
    public class EtapaConectar : IEtapaDeRede
    {
        public string Id => "conectar";

        public async Task ExecutarAsync(IProgress<float> progresso, CancellationToken ct)
        {
            if (Application.internetReachability == NetworkReachability.NotReachable)
                throw new FalhaCarregamento("Sem conexão com a internet.", true);
            using (var pedido = UnityWebRequest.Get(Settings.Data.PrereleasePackVersionUrl))
            {
                await Rede.EnviarAsync(pedido, 15, ct);
                if (pedido.result != UnityWebRequest.Result.Success)
                    throw new FalhaCarregamento("O servidor de cartas não respondeu.", true);
            }
            progresso.Report(0.5f);
            if (Contas.Atual.Disponivel && !await Contas.Atual.ResponderAsync(ct))
                throw new FalhaCarregamento("O serviço de contas não respondeu.", true);
            progresso.Report(1f);
        }
    }

    /// <summary>Atualiza as cartas de pre-lancamento e recupera a sessao guardada.</summary>
    public class EtapaSincronizar : IEtapaDeRede
    {
        readonly MonoBehaviour dono;
        public EtapaSincronizar(MonoBehaviour dono) => this.dono = dono;

        public string Id => "sincronizar";
        public string Mensagem { get; private set; }
        public SessaoSalva Sessao { get; private set; }

        public async Task ExecutarAsync(IProgress<float> progresso, CancellationToken ct)
        {
            await dono.EsperarAsync(PrereleaseUpdater.Run((mensagem, parte) =>
            {
                Mensagem = mensagem;
                progresso.Report(parte * 0.9f);
            }), ct);
            Mensagem = null;
            if (PrereleaseUpdater.Falhou)
                throw new FalhaCarregamento("Não foi possível atualizar as cartas.", true);
            progresso.Report(0.9f);
            // Com sessao guardada, a conta entra aqui e o login nem aparece.
            Mensagem = InterString.Get("Autenticando sua conta...");
            Sessao = await Contas.Atual.RestaurarSessaoAsync(ct);
            if (Sessao == SessaoSalva.SemConexao)
                throw new FalhaCarregamento("O serviço de contas não respondeu.", true);
        }
    }

    /// <summary>Le os dados do jogo e a cena principal, que fica pronta e parada ate o jogador entrar.</summary>
    public class EtapaRecursos : IEtapaCarregamento
    {
        readonly Func<bool> artePronta;
        AsyncOperationHandle<SceneInstance> cena;
        public EtapaRecursos(Func<bool> artePronta) => this.artePronta = artePronta;

        public string Id => "recursos";

        public async Task ExecutarAsync(IProgress<float> progresso, CancellationToken ct)
        {
            // Com a cena parada, o Unity segura as outras leituras de pacote; a arte precisa chegar antes.
            while (!artePronta())
                await Proximo(ct);
            progresso.Report(0.1f);
            if (Program.items == null)
            {
                var itens = Addressables.LoadAssetAsync<Items>("Items");
                while (!itens.IsDone)
                {
                    progresso.Report(0.1f + itens.PercentComplete * 0.2f);
                    await Proximo(ct);
                }
                if (itens.Status != AsyncOperationStatus.Succeeded)
                    throw new FalhaCarregamento("Não foi possível carregar os recursos.");
                Program.items = itens.Result;
            }
            cena = Addressables.LoadSceneAsync("SceneMain", LoadSceneMode.Single, false);
            while (!cena.IsDone)
            {
                progresso.Report(0.3f + cena.PercentComplete * 0.7f);
                await Proximo(ct);
            }
            if (cena.Status != AsyncOperationStatus.Succeeded)
                throw new FalhaCarregamento("Não foi possível carregar os recursos.");
        }

        public AsyncOperation Ativar() => cena.Result.ActivateAsync();

        static async Task Proximo(CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            await Task.Yield();
        }
    }

    /// <summary>Prepara a tela seguinte.</summary>
    public class EtapaFinalizar : IEtapaCarregamento
    {
        readonly Func<Task> preparar;
        public EtapaFinalizar(Func<Task> preparar) => this.preparar = preparar;
        public string Id => "finalizar";
        public Task ExecutarAsync(IProgress<float> progresso, CancellationToken ct) => preparar();
    }

    public static class Corrotinas
    {
        public static async Task EsperarAsync(this MonoBehaviour dono, IEnumerator rotina, CancellationToken ct)
        {
            var pronta = false;
            IEnumerator Envolver()
            {
                yield return rotina;
                pronta = true;
            }
            dono.StartCoroutine(Envolver());
            while (!pronta)
            {
                ct.ThrowIfCancellationRequested();
                await Task.Yield();
            }
        }
    }
}
