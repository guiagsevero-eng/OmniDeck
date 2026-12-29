using System;
using System.IO;
using System.Threading;
using WindBot.Game;
using WindBot.Game.AI;
using YGOSharp.OCGWrapper;
using MDPro3;

namespace WindBot
{
    /// <summary>Entrada do WindBot dentro do jogo: sem modo servidor, com o banco de cartas e as pastas do OmniDeck.</summary>
    public class Program
    {
        private static readonly ThreadLocal<Random> _random = new ThreadLocal<Random>(() => new Random(Guid.NewGuid().GetHashCode()));

        internal static Random Rand => _random.Value;

        static readonly object trava = new object();

        /// <summary>
        /// Falso quando nao ha robo para o deck, porque o WindBot entraria com um deck sorteado,
        /// ou quando o deck usa carta que o banco instalado ainda nao tem, porque o servidor o recusaria.
        /// </summary>
        public static bool SabeJogar(string deck)
        {
            lock (trava)
                DecksManager.Init();
            return DecksManager.HasDeck(deck) && TemAsCartas(DecksManager.ArquivoDe(deck));
        }

        static bool TemAsCartas(string arquivo)
        {
            try
            {
                using (var leitor = new StreamReader(ReadFile("Decks", arquivo, "ydk")))
                    while (leitor.ReadLine() is string linha)
                        if (int.TryParse(linha.Trim(), out var id) && MDPro3.YGOSharp.CardsManager.GetCardRaw(id) == null)
                            return false;
                return true;
            }
            catch (IOException)
            {
                return false;
            }
        }

        /// <summary>Entra na sala e joga ate a conexao fechar. Roda na thread de quem chama.</summary>
        internal static void Main(string[] args)
        {
            WindBotInfo info;
            try
            {
                lock (trava)
                {
                    Preparar(args);
                    info = new WindBotInfo();
                }
            }
            catch (Exception ex)
            {
                Logger.WriteErrorLine("O robo nao pode comecar", ex);
                return;
            }
            Run(info);
        }

        /// <summary>Le os argumentos e o banco de cartas.</summary>
        internal static void Preparar(string[] args)
        {
            Config.Init(args);
            DecksManager.Init();
            var cartas = Path.GetFullPath("Data/locales/" + MDPro3.Utility.Language.GetConfig() + "/" + Config.DbPath);
            if (!File.Exists(cartas))
                throw new FileNotFoundException("Banco de cartas ausente", cartas);
            var paths = ZipHelper.GetAllCdbTempPath();
            paths.Add(cartas);
            foreach (var cdb in Directory.GetFiles(MDPro3.Program.expansionsPath, "*.cdb"))
                paths.Add(cdb);
            NamedCardsManager.InitForMulti(paths);
        }

        internal static void Run(object o)
        {
            GameClient client = null;
            try
            {
                WindBotInfo Info = (WindBotInfo)o;
                if (Info.Seed != 0)
                    _random.Value = new Random(Info.Seed);
                client = new GameClient(Info);
                Logger.SetContext(client.GetLogContext);
                client.Start();
                while (client.Connection.IsConnected)
                {
                    try
                    {
                        client.Tick();
                        Thread.Sleep(30);
                    }
                    catch (Exception ex)
                    {
                        client.Log?.Event("error", new { code = "Tick", detail = ex.ToString() });
                        client.Log?.AbortRequest();
                        Logger.WriteErrorLine("Tick Error", ex);
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.WriteErrorLine("Run Error", ex);
            }
            finally
            {
                try
                {
                    client?.Behavior?.FinishDuel("disconnect");
                }
                finally
                {
                    Logger.ClearContext();
                }
            }
        }

        /// <summary>Decks e falas do proprio WindBot; com allowPath, um deck do jogador.</summary>
        public static Stream ReadFile(string directory, string filename, string extension, bool allowPath = false)
        {
            var arquivo = filename.EndsWith("." + extension, StringComparison.OrdinalIgnoreCase) ? filename : filename + "." + extension;
            var caminho = Path.Combine("Data/Windbot/" + directory, arquivo);
            if (allowPath && !File.Exists(caminho))
                caminho = Path.Combine(MDPro3.Program.deckPath, arquivo);
            return new FileStream(caminho, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        }
    }
}
