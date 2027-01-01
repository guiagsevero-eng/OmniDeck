using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using MDPro3;
using MDPro3.UI;
using UnityEngine;

namespace OmniDeck.Acesso
{
    /// <summary>Sai da conta e reabre o jogo no login. O progresso fica na conta e na pasta dela.</summary>
    public static class SaidaDaConta
    {
        const string Esperar = "-esperar";
        static bool saindo;

        public static bool Pode => !string.IsNullOrEmpty(Contas.Atual.Id);

        public static void Perguntar()
        {
            if (!Pode || saindo)
                return;
            UIManager.ShowPopupYesOrNo(new List<string>
            {
                InterString.Get("Sair da conta"),
                InterString.Get("Você está na conta [?].", Contas.Atual.Usuario) + "\r\n"
                    + InterString.Get("Seu progresso fica guardado na conta e neste computador. O jogo vai reabrir na tela de login, onde você pode entrar com esta ou com outra conta."),
                InterString.Get("Sair da conta"),
                InterString.Get("Cancelar")
            }, Sair, null);
        }

        static async void Sair()
        {
            if (saindo)
                return;
            saindo = true;
            Economia.Conta.GuardarPreferencias();
            Config.Save();
            await Perfil.ProgressoNaConta.EncerrarAsync(10f);
            await Contas.Atual.SairAsync();
            // Tudo do jogo depende da conta que entrou. Um processo novo comeca limpo.
            var args = Environment.GetCommandLineArgs();
            var teste = Array.IndexOf(args, "-testeacesso") >= 0 ? string.Join(" ", args.Skip(1).Select(a => "\"" + a + "\"")) + " " : string.Empty;
            try
            {
                using var eu = Process.GetCurrentProcess();
                Process.Start(new ProcessStartInfo(eu.MainModule.FileName, teste + Esperar + " " + eu.Id) { WorkingDirectory = Environment.CurrentDirectory, UseShellExecute = false });
            }
            catch (Exception erro)
            {
                UnityEngine.Debug.LogWarning("[Conta] o jogo nao reabriu sozinho: " + erro.Message);
            }
            Program.GameQuit();
        }

        // O jogo anterior ainda grava os arquivos dele ao fechar.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSplashScreen)]
        static void EsperarAnterior()
        {
            var args = Environment.GetCommandLineArgs();
            var i = Array.IndexOf(args, Esperar);
            if (i < 0 || i + 1 >= args.Length || !int.TryParse(args[i + 1], out var id))
                return;
            try
            {
                using var anterior = Process.GetProcessById(id);
                anterior.WaitForExit(10000);
            }
            catch (Exception erro) when (erro is ArgumentException || erro is InvalidOperationException) { } // ja fechou
        }
    }
}
