using System;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using OmniDeck.Acesso;
using OmniDeck.Economia;
using UnityEngine;

namespace OmniDeck.Perfil
{
    /// <summary>
    /// Copia da colecao no banco da conta, para o jogador ver as cartas dele no site. So cartas, quantidades e raridades; so o dono le
    /// (regras em firebase/firestore.rules). O jogo nunca le de volta: o progresso continua sendo o deste computador.
    /// </summary>
    public static class CopiaDaColecao
    {
        const string Colecoes = "omnideck_colecoes";
        const float DepoisDeFalhar = 600f;

        /// <summary>Segundos sem nenhuma mudanca antes de enviar: abrir varios boosters gera um envio so.</summary>
        public static float Espera = 60f;
        public static int Envios { get; private set; }

        static bool ligada, pedido;
        static float quando;

        public static async void Ligar()
        {
            // Uma conta de teste nunca chega ao banco de verdade.
            if (ligada || !Contas.Atual.PodeJogarOnline || Conta.EmTeste && !Environment.GetCommandLineArgs().Contains("-contateste"))
                return;
            ligada = true;
            Conta.Mudou += Pedir;
            Pedir();
            var ct = Application.exitCancellationToken;
            try
            {
                while (!ct.IsCancellationRequested)
                {
                    if (pedido && Time.realtimeSinceStartup >= quando + Espera && !MDPro3.Program.instance.ocgcore.showing)
                    {
                        pedido = false;
                        if (!await EnviarAsync(ct))
                        {
                            pedido = true;
                            quando = Time.realtimeSinceStartup + DepoisDeFalhar - Espera;
                        }
                    }
                    await Task.Delay(1000, ct);
                }
            }
            catch (OperationCanceledException) { }
        }

        static void Pedir()
        {
            pedido = true;
            quando = Time.realtimeSinceStartup;
        }

        static async Task<bool> EnviarAsync(CancellationToken ct)
        {
            var dados = Conta.Atual;
            var texto = Escrever(dados);
            var marca = Hash128.Compute(texto).ToString();
            if (texto.Length == 0 || marca == dados.colecaoEnviada)
                return true;
            var (codigo, _) = await Contas.Atual.DadosAsync("POST", ":commit", new JObject
            {
                ["writes"] = new JArray(new JObject
                {
                    ["update"] = new JObject
                    {
                        ["name"] = $"{Contas.Atual.RaizDosDados}/{Colecoes}/{Contas.Atual.Id}",
                        ["fields"] = new JObject { ["cartas"] = new JObject { ["stringValue"] = texto } }
                    },
                    ["updateTransforms"] = new JArray(new JObject { ["fieldPath"] = "quando", ["setToServerValue"] = "REQUEST_TIME" })
                })
            }, ct);
            if (codigo != 200)
            {
                Debug.LogWarning("[Colecao] a copia para o site nao foi enviada: " + codigo);
                return false;
            }
            Envios++;
            dados.colecaoEnviada = marca;
            Conta.Guardar();
            Debug.Log($"[Colecao] copia para o site enviada: {dados.cartas.Count} cartas");
            return true;
        }

        /// <summary>Uma carta por trecho: codigo=copias, e as copias que nao sao comuns. Ex.: 43227=3,rara=1,super=1;</summary>
        public static string Escrever(Conta.Dados dados)
        {
            var texto = new StringBuilder();
            foreach (var (id, copias) in dados.cartas.Where(c => c.Value > 0).OrderBy(c => c.Key).Select(c => (c.Key, c.Value)))
            {
                texto.Append(id).Append('=').Append(copias);
                if (dados.raridades.TryGetValue(id, out var raridades))
                    foreach (var r in raridades.Where(r => r.Value > 0).OrderBy(r => r.Key, StringComparer.Ordinal))
                        texto.Append(',').Append(r.Key).Append('=').Append(r.Value);
                texto.Append(';');
            }
            return texto.ToString();
        }
    }
}
