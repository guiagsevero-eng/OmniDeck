using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace MDPro3.Net
{
    internal static unsafe class Dll
    {
        [DllImport("ygoserver", CharSet = CharSet.Unicode, CallingConvention = CallingConvention.Cdecl)]
        public static extern int start_server([MarshalAs(UnmanagedType.LPStr)] string args);
        [DllImport("ygoserver", CharSet = CharSet.Unicode, CallingConvention = CallingConvention.Cdecl)]
        public static extern void stop_server();
    }

    /// <summary>
    /// O servidor de duelo deste computador, em uma linha de execucao do jogo. O codigo nativo so aguenta um por vez:
    /// o seguinte espera o anterior sair de verdade, e ninguem espera na linha da tela.
    /// </summary>
    public class YgoServer
    {
        sealed class Sala
        {
            public Thread linha, parador;
            public volatile bool ligada, cancelada;
        }

        // Quem sai da sala fecha a conexao antes: o servidor encerra o duelo sozinho, e a ordem de parar nao o pega no meio do trabalho.
        const int Folga = 300, Insistir = 100;
        static Sala atual;

        /// <summary>Milissegundos a mais para o servidor subir, so nos testes.</summary>
        internal static int AtrasoDeTeste;

        public static void StartServer(string args)
        {
            StopServer();
            var anterior = atual;
            var sala = new Sala();
            sala.linha = new Thread(() =>
            {
                anterior?.linha.Join();
                anterior?.parador?.Join();
                if (sala.cancelada)
                    return;
                sala.ligada = true;
                if (AtrasoDeTeste > 0)
                    Thread.Sleep(AtrasoDeTeste);
                Dll.start_server(args);
            }) { IsBackground = true };
            atual = sala;
            sala.linha.Start();
        }

        public static void StopServer()
        {
            var sala = atual;
            if (sala == null || !sala.linha.IsAlive || sala.cancelada)
                return;
            sala.cancelada = true;
            sala.parador = new Thread(() =>
            {
                // Um servidor que ainda esta subindo ignora a ordem: insiste ate ele sair.
                for (var espera = Folga; !sala.linha.Join(espera); espera = Insistir)
                    if (sala.ligada)
                        Dll.stop_server();
            }) { IsBackground = true };
            sala.parador.Start();
        }

        /// <summary>Para e espera um pouco. So ao fechar o jogo.</summary>
        public static void StopServerAndWait(int milissegundos)
        {
            StopServer();
            atual?.linha.Join(milissegundos);
        }

        /// <summary>Ha um servidor no ar, subindo ou ainda fechando.</summary>
        public static bool ServerRunning() => atual != null && atual.linha.IsAlive;

        /// <summary>A sala pedida por ultimo, para saber se ainda e ela.</summary>
        internal static object Atual => atual;

        /// <summary>Esta sala continua sendo a atual e ninguem mandou parar.</summary>
        internal static bool Vale(object sala) => sala is Sala s && s == atual && !s.cancelada && s.linha.IsAlive;

        /// <summary>O anterior ja saiu e este comecou a subir: antes disso a porta pode ser do anterior.</summary>
        internal static bool Ligada(object sala) => sala is Sala s && s.ligada;
    }
}
