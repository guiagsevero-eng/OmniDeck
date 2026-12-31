using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace OmniDeck.Entrega
{
    static class Programa
    {
        const string Registro = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\OmniDeck";
        public static readonly string ChavePublica = Recurso("chave");

        static string Recurso(string nome)
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(nome))
            using (var r = new StreamReader(s))
                return r.ReadToEnd().Trim();
        }

        [STAThread]
        static int Main(string[] args)
        {
            string Valor(string nome)
            {
                var i = Array.IndexOf(args, nome);
                return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
            }
            var eu = Assembly.GetExecutingAssembly().Location;
            var aqui = Path.GetDirectoryName(eu);
            var instalado = File.Exists(Path.Combine(aqui, Motor.PastaPropria, "instalado.gz"));
            var fonte = new Fonte(Valor("--fonte") ?? Recurso("fonte"));
            var silencioso = args.Contains("--silencioso");
            var pasta = Valor("--pasta") ?? (instalado ? aqui : null);
            Application.EnableVisualStyles();

            // Uma copia por vez em cada pasta.
            using (var unico = new Mutex(false, @"Local\OmniDeckEntrega-" + Pedacos.Hash(Encoding.UTF8.GetBytes((pasta ?? "instalar").ToLowerInvariant()), 0, Encoding.UTF8.GetByteCount((pasta ?? "instalar").ToLowerInvariant())).Substring(0, 16)))
            {
                bool meu;
                // A troca espera quem baixou terminar de fechar.
                try { meu = unico.WaitOne(args.Contains("--trocar") ? 15000 : 0); } catch (AbandonedMutexException) { meu = true; }
                if (!meu)
                    return 3;
                if (args.Contains("--desinstalar") && instalado)
                    return Desinstalar(aqui, fonte, silencioso);
                int.TryParse(Valor("--pai"), out var pai);
                if (args.Contains("--jogo") && instalado)
                    return ParaOJogo(aqui, fonte, pai);
                if (instalado && !args.Contains("--reparar") && !silencioso && Abrir(aqui, fonte, pai, args.Contains("--sem-abrir"), args.Contains("--teste")))
                    return 0;
                if (silencioso)
                    return Silencioso(pasta, fonte, args.Contains("--reparar"));
                var programa = new System.Windows.Application();
                var janela = new Janela(fonte, instalado ? aqui : null, args.Contains("--reparar"));
                janela.Loaded += (s, e) => janela.Comecar();
                programa.Run(janela);
                return 0;
            }
        }

        /// <summary>
        /// O jogo chama enquanto carrega, sem janela nenhuma. Baixa a versao nova e conta o andamento, uma linha por vez:
        /// A|texto|parte, NADA (ja esta na ultima), PRONTO|versao (falta trocar com o jogo fechado) ou ERRO|mensagem.
        /// </summary>
        static int ParaOJogo(string pasta, Fonte fonte, int pai)
        {
            var saida = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true };
            void Falar(string linha)
            {
                try { lock (saida) saida.WriteLine(linha); } catch (IOException) { } // o jogo fechou
            }
            var parar = new CancellationTokenSource();
            // Se o jogo fechar, o download para; o que ja chegou fica guardado.
            if (pai > 0)
                new Thread(() => { Esperar(pai, -1); parar.Cancel(); }) { IsBackground = true }.Start();
            try
            {
                var motor = new Motor(pasta, fonte, ChavePublica);
                // Outra janela do jogo aberta impede a troca: fica para a proxima vez.
                if (Motor.JogoAberto(pasta, pai))
                {
                    Falar("NADA");
                    return 0;
                }
                if (!motor.FaltaTrocar)
                {
                    var aviso = motor.Consultar(6000);
                    var tem = motor.Atual()?.Versao ?? 0;
                    if (aviso.Versao <= tem)
                    {
                        Falar("NADA");
                        return 0;
                    }
                    motor.Progresso = (texto, parte) => Falar($"A|{texto}|{parte.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)}");
                    motor.Trazer(aviso, false, parar.Token);
                    Anotar(pasta, $"versao {aviso.Versao} baixada pelo jogo");
                }
                Falar("PRONTO|" + (motor.Atual()?.Versao ?? 0));
                return 0;
            }
            catch (OperationCanceledException) { return 1; }
            catch (Exception e)
            {
                Anotar(pasta, "ERRO " + e.GetType().Name + ": " + e.Message);
                Falar("ERRO|" + Explicar(e).Replace("\r", " ").Replace("\n", " "));
                return 1;
            }
        }

        static void Esperar(int processo, int ms)
        {
            try
            {
                using (var p = Process.GetProcessById(processo))
                    p.WaitForExit(ms);
            }
            catch (ArgumentException) { } // ja fechou
        }

        const string AoEntrar = @"Software\Microsoft\Windows\CurrentVersion\RunOnce";

        /// <summary>
        /// Termina a troca que estiver pendente e abre o jogo, sem mostrar nada. Serve tambem aos atalhos antigos, que apontavam para ca.
        /// Falso quando algo deu errado: ai a janela aparece e explica.
        /// </summary>
        static bool Abrir(string pasta, Fonte fonte, int pai, bool semAbrir, bool teste)
        {
            try
            {
                if (pai > 0)
                    Esperar(pai, 20000);
                var motor = new Motor(pasta, fonte, ChavePublica);
                if (motor.FaltaTrocar)
                {
                    if (Motor.JogoAberto(pasta))
                        return false;
                    // Se faltar luz no meio, o Windows termina a troca quando ligar de novo.
                    if (!teste)
                        using (var k = Registry.CurrentUser.CreateSubKey(AoEntrar))
                            k.SetValue("OmniDeck", $"\"{Path.Combine(pasta, Motor.Atualizador)}\" --trocar --sem-abrir");
                    motor.TerminarTroca();
                    if (!teste)
                        using (var k = Registry.CurrentUser.CreateSubKey(AoEntrar))
                            k.DeleteValue("OmniDeck", false);
                    Anotar(pasta, "versao " + motor.Atual()?.Versao);
                }
                if (!teste)
                    AcertarAtalhos(pasta);
                if (!semAbrir)
                    AbrirJogo(pasta);
                return true;
            }
            catch (Exception e)
            {
                Anotar(pasta, "ERRO " + e.GetType().Name + ": " + e.Message);
                return false;
            }
        }

        // Quem instalou antes da versao 88 tem atalhos para este programa. Passam a abrir o jogo direto.
        static void AcertarAtalhos(string pasta)
        {
            try
            {
                foreach (var lugar in new[] { Environment.SpecialFolder.Programs, Environment.SpecialFolder.DesktopDirectory })
                {
                    var atalho = Path.Combine(Environment.GetFolderPath(lugar), "OmniDeck.lnk");
                    if (File.Exists(atalho) && Destino(atalho).Equals(Path.Combine(pasta, Motor.Atualizador), StringComparison.OrdinalIgnoreCase))
                        Atalho(atalho, Path.Combine(pasta, Motor.Jogo), pasta);
                }
            }
            catch (Exception e)
            {
                Anotar(pasta, "atalho: " + e.Message); // o atalho antigo continua funcionando
            }
        }

        /// <summary>Sem janela, para teste e para quem instala por script. 0 = pronto, 1 = falhou, 4 = jogo aberto.</summary>
        static int Silencioso(string pasta, Fonte fonte, bool reparar)
        {
            try
            {
                if (pasta == null)
                    return 2;
                Aceitar(pasta);
                if (Motor.JogoAberto(pasta))
                    return 4;
                var motor = new Motor(pasta, fonte, ChavePublica);
                motor.TerminarTroca();
                var aviso = motor.Consultar(15000);
                var tem = motor.Atual()?.Versao ?? 0;
                if (aviso.Versao > tem || reparar && aviso.Versao == tem)
                    motor.Atualizar(aviso, reparar, CancellationToken.None);
                Anotar(pasta, $"versao {Math.Max(tem, aviso.Versao)}");
                return 0;
            }
            catch (Exception e)
            {
                Anotar(pasta, "ERRO " + e.GetType().Name + ": " + e.Message);
                return 1;
            }
        }

        public static void Anotar(string pasta, string texto)
        {
            try
            {
                Directory.CreateDirectory(Path.Combine(pasta, Motor.PastaPropria));
                File.AppendAllText(Path.Combine(pasta, Motor.PastaPropria, "registro.txt"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {texto}\r\n");
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
        }

        /// <summary>So instala em pasta vazia ou que ja seja uma instalacao: nunca por cima de arquivos de outra coisa.</summary>
        public static void Aceitar(string pasta)
        {
            if (!Path.IsPathRooted(pasta) || Path.GetPathRoot(pasta).TrimEnd('\\').Equals(pasta.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                throw new IOException("Escolha uma pasta, não o disco inteiro.");
            if (Directory.Exists(pasta) && Directory.EnumerateFileSystemEntries(pasta).Any() && !Directory.Exists(Path.Combine(pasta, Motor.PastaPropria)))
                throw new IOException("Essa pasta já tem arquivos. Escolha uma pasta vazia ou nova.");
        }

        /// <summary>A pasta livre mais proxima da escolhida: nunca o disco inteiro nem uma pasta com arquivos de outra coisa.</summary>
        public static string Sugerir(string pasta)
        {
            pasta = pasta.Trim().Trim('"');
            if (pasta.Length == 2 && pasta[1] == ':')
                pasta += "\\";
            if (!Path.IsPathRooted(pasta))
                return pasta;
            var raiz = Path.GetPathRoot(pasta).TrimEnd('\\').Equals(pasta.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
            if (!raiz && Livre(pasta))
                return pasta;
            if (raiz || !Path.GetFileName(pasta.TrimEnd('\\')).Equals("OmniDeck", StringComparison.OrdinalIgnoreCase))
                pasta = Path.Combine(pasta, "OmniDeck");
            pasta = pasta.TrimEnd('\\');
            var nome = pasta;
            for (var n = 2; !Livre(nome); n++)
                nome = pasta + " " + n;
            return nome;
        }

        static bool Livre(string pasta) => !File.Exists(pasta) && (!Directory.Exists(pasta) || Directory.Exists(Path.Combine(pasta, Motor.PastaPropria)) || !Directory.EnumerateFileSystemEntries(pasta).Any());

        /// <summary>Desligado so na captura de telas: ali nada pode ficar no Windows.</summary>
        internal static bool Registra = true;

        public static void Registrar(string pasta, bool areaDeTrabalho)
        {
            if (!Registra)
                return;
            string programa = Path.Combine(pasta, Motor.Atualizador), jogo = Path.Combine(pasta, Motor.Jogo);
            Atalho(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "OmniDeck.lnk"), jogo, pasta);
            if (areaDeTrabalho)
                Atalho(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "OmniDeck.lnk"), jogo, pasta);
            using (var k = Registry.CurrentUser.CreateSubKey(Registro))
            {
                k.SetValue("DisplayName", "OmniDeck");
                k.SetValue("DisplayIcon", Path.Combine(pasta, Motor.Jogo));
                k.SetValue("InstallLocation", pasta);
                k.SetValue("UninstallString", $"\"{programa}\" --desinstalar");
                k.SetValue("NoModify", 1);
                k.SetValue("ModifyPath", "");
                k.SetValue("NoRepair", 1);
            }
        }

        static void Atalho(string onde, string programa, string pasta)
        {
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            var a = shell.CreateShortcut(onde);
            a.TargetPath = programa;
            a.WorkingDirectory = pasta;
            a.IconLocation = Path.Combine(pasta, Motor.Jogo) + ",0";
            a.Description = "OmniDeck";
            a.Save();
        }

        static int Desinstalar(string pasta, Fonte fonte, bool silencioso)
        {
            if (Motor.JogoAberto(pasta))
            {
                if (!silencioso)
                    MessageBox.Show("Feche o OmniDeck antes de desinstalar.", "OmniDeck");
                return 4;
            }
            if (!silencioso && MessageBox.Show("Desinstalar o OmniDeck?\n\nSeus decks, seu progresso e seus ajustes ficam guardados na pasta do jogo.", "OmniDeck", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return 0;
            var vazia = new Motor(pasta, fonte, ChavePublica).Desinstalar();
            foreach (var lugar in new[] { Environment.SpecialFolder.Programs, Environment.SpecialFolder.DesktopDirectory })
            {
                var atalho = Path.Combine(Environment.GetFolderPath(lugar), "OmniDeck.lnk");
                if (File.Exists(atalho) && Path.GetDirectoryName(Destino(atalho)).Equals(pasta.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                    File.Delete(atalho);
            }
            using (var k = Registry.CurrentUser.OpenSubKey(Registro))
                if (pasta.Equals(k?.GetValue("InstallLocation") as string, StringComparison.OrdinalIgnoreCase))
                    Registry.CurrentUser.DeleteSubKey(Registro, false);
            // Este programa nao consegue se apagar enquanto roda: o Windows apaga logo depois que ele fecha.
            var depois = $"/c ping -n 3 127.0.0.1 >nul & del \"{Path.Combine(pasta, Motor.Atualizador)}\"" + (vazia ? $" & rmdir \"{pasta}\"" : "");
            Process.Start(new ProcessStartInfo("cmd.exe", depois) { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
            if (!silencioso)
                MessageBox.Show(vazia ? "OmniDeck desinstalado." : "OmniDeck desinstalado. Seus decks e seu progresso continuam em:\n" + pasta, "OmniDeck");
            return 0;
        }

        static string Destino(string atalho)
        {
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            return (string)shell.CreateShortcut(atalho).TargetPath;
        }

        public static void AbrirJogo(string pasta) => Process.Start(new ProcessStartInfo(Path.Combine(pasta, Motor.Jogo)) { WorkingDirectory = pasta, UseShellExecute = false });

        /// <summary>Mensagem para o jogador, sem termos tecnicos.</summary>
        public static string Explicar(Exception e) =>
            e is System.Net.WebException || e is TimeoutException ? "Não foi possível falar com o servidor. Confira a internet e tente de novo."
            : e is CryptographicException ? "Esta atualização não passou na conferência de segurança e não foi instalada."
            : e is UnauthorizedAccessException ? "O Windows não deixou gravar nessa pasta. Escolha outra pasta."
            : e.Message;
    }
}
