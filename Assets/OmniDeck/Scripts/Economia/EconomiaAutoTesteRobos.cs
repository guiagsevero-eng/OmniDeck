using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using MDPro3;
using MDPro3.Net;
using MDPro3.Utility;
using OmniDeck.Confronto;
using UnityEngine;
using WindBot;
using WindBot.Game;

namespace OmniDeck.Economia
{
    // Parte "robos": cada oponente da lista joga um duelo inteiro contra o Mokey Mokey no servidor do jogo, sem tela.
    public partial class EconomiaAutoTeste
    {
        sealed class Robo
        {
            public GameClient Cliente;
            public volatile bool Fim;
            public volatile int Erros, Passos;
            public string PrimeiroErro;

            // Turno do duelo, para saber se ele andou.
            public int Turno
            {
                get
                {
                    var comportamento = Cliente?.Behavior;
                    var duelo = comportamento == null ? null : (Duel)typeof(GameBehavior).GetField("_duel", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(comportamento);
                    return duelo?.Turn ?? 0;
                }
            }

            public void Entrar(string nome, string deck, int porta)
            {
                new Thread(() =>
                {
                    try
                    {
                        Cliente = new GameClient(new WindBotInfo { Name = nome, Deck = deck, Host = "127.0.0.1", Port = porta, Chat = false });
                        Cliente.Start();
                        while (Cliente.Connection.IsConnected && !Fim)
                        {
                            try { Cliente.Tick(); }
                            catch (Exception e) { Erros++; PrimeiroErro ??= e.ToString(); }
                            Passos++;
                            Thread.Sleep(1);
                        }
                    }
                    catch (Exception e) { Erros++; PrimeiroErro ??= e.ToString(); }
                    Fim = true;
                }) { IsBackground = true }.Start();
            }
        }

        IEnumerator Robos()
        {
            var tela = Resources.Load<GameObject>(EscolhaTela.Recurso).GetComponent<EscolhaTela>();
            var lista = new ListaDeOponentes(tela.oponentes.text, File.ReadAllLines(MDPro3.Program.localesPath + Language.GetConfig() + "/bot.conf"), WindBot.Program.SabeJogar);
            Verificar("oponentes na lista", lista.Todos.Count >= 60, $"{lista.Todos.Count}; sem dados proprios: {string.Join(", ", lista.SemEntrada)}; sem robo: {string.Join(", ", lista.SemRobo)}");
            foreach (var o in lista.Todos)
                if (Resources.Load<Texture2D>("Oponentes/" + Path.GetFileNameWithoutExtension(o.retrato)) == null)
                    Verificar("retrato de " + o.nome, false, o.retrato);
            WindBot.Program.Preparar(new string[0]);

            var de = int.Parse(Argumento("-de") ?? "0");
            var quantos = int.Parse(Argumento("-quantos") ?? "100");
            var porta = 7951;
            foreach (var o in lista.Todos.Skip(de).Take(quantos))
            {
                while (!TcpHelper.IsPortAvailable(porta))
                    porta++;
                YgoServer.StartServer(porta + " -1 5 0 F F F 8000 5 1 0 0");
                yield return new WaitForSecondsRealtime(0.4f);
                Robo a = new Robo(), b = new Robo();
                a.Entrar("Oponente", o.deckBot, porta);
                yield return new WaitForSecondsRealtime(0.3f);
                b.Entrar("Mokey", "MokeyMokey", porta);
                var inicio = Time.realtimeSinceStartup;
                var mudou = inicio;
                var turno = 0;
                while (!a.Fim && !b.Fim && Time.realtimeSinceStartup - inicio < 45f && Time.realtimeSinceStartup - mudou < 15f)
                {
                    yield return new WaitForSecondsRealtime(0.1f);
                    if (a.Turno != turno)
                        (turno, mudou) = (a.Turno, Time.realtimeSinceStartup);
                }
                var acabou = a.Fim || b.Fim;
                var parou = !acabou && Time.realtimeSinceStartup - mudou >= 15f;
                Verificar($"{o.deckBot}: joga com o proprio deck", a.Cliente?.ExecutorName != null && a.Turno > 0 && a.Erros == 0 && !parou,
                    $"{a.Cliente?.ExecutorName}, {a.Turno} turnos em {Time.realtimeSinceStartup - inicio:0.0} s, {(acabou ? "terminou" : parou ? "PAROU" : "ainda jogando")}, erros {a.Erros} {a.PrimeiroErro?.Split('\n').FirstOrDefault()} {a.PrimeiroErro?.Split('\n').Skip(1).FirstOrDefault()?.Trim()}");
                a.Fim = b.Fim = true;
                yield return new WaitForSecondsRealtime(0.1f);
                YgoServer.StopServer();
                yield return Ate(() => !YgoServer.ServerRunning(), 10f);
                porta++;
            }
        }
    }
}
