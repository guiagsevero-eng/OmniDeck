using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using MDPro3;
using MDPro3.YGOSharp.Network.Enums;
using MDPro3.YGOSharp.OCGWrapper.Enums;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using OmniDeck.Acesso;
using OmniDeck.Economia;
using UnityEngine;
using UnityEngine.Networking;

namespace OmniDeck.Online
{
    public sealed class SalaNaLista
    {
        public string codigo, nome, dono, acesso, estado, lista;
        public int foto, vida, mao, compra, tempo, lugares, plateia, maxPlateia;
        public bool duplas;
        public long criada;
        public string[] jogadores = Array.Empty<string>();
        public bool Esperando => estado == "esperando";
        public bool TemVaga => Esperando && jogadores.Length < lugares;
        public bool TemPlateia => plateia < maxPlateia;
    }

    public sealed class Partida
    {
        public sealed class Gente { public string nome; public int foto; }
        public string codigo, sala, lista;
        public long inicio, fim;
        public int turnos, motivo, eu;
        public int? vencedor;
        public bool duplas;
        public Gente[] jogadores = Array.Empty<Gente>();
        public bool Empate => vencedor == null;
        public int Time(int lugar) => duplas ? lugar / 2 : lugar;
        public bool Venci => vencedor == Time(eu);
    }

    public sealed class RegrasDaSala
    {
        public string nome = string.Empty, acesso = "publica", senha = string.Empty, lista = "TCG";
        public bool duplas;
        public int vida = 8000, mao = 5, compra = 1, tempo = 240, plateia = 10, atraso;
    }

    public enum EstadoPraca { Desligada, Ligando, Ligada, SemConta, SemConexao, Recusada }

    /// <summary>
    /// OmniDeck Online: a lista de salas e a sala em que o jogador esta. O duelo roda no servidor; aqui so entram e saem mensagens,
    /// as mesmas que a sala e o duelo do jogo ja entendem.
    /// </summary>
    public static class Nuvem
    {
        const string Oficial = "https://omnideck-online.guiagsevero.workers.dev", Versao = "1";
        const float Prazo = 120f;

        static readonly Uri endereco = Endereco();
        static CancellationTokenSource pedidos = new CancellationTokenSource();

        // -onlineteste <endereco>: servidor local dos testes. So aceita esta propria maquina.
        static Uri Endereco()
        {
            var args = Environment.GetCommandLineArgs();
            var i = Array.IndexOf(args, "-onlineteste");
            return i >= 0 && i + 1 < args.Length && Uri.TryCreate(args[i + 1], UriKind.Absolute, out var local) && local.Host == "127.0.0.1" ? local : new Uri(Oficial);
        }

        static Uri Rota(string caminho) => new UriBuilder(new Uri(endereco, caminho)) { Scheme = endereco.Scheme == "https" ? "wss" : "ws" }.Uri;

        static Dictionary<string, string> Cabecalhos(string token) => new Dictionary<string, string>
        {
            ["Authorization"] = "Bearer " + token,
            ["x-versao"] = Versao,
            ["x-nome"] = Uri.EscapeDataString(Config.Get("DuelPlayerName0", "Duelista"))
        };

        static bool expirou;
        /// <summary>Quem entrou pelo Discord esta logado no jogo, mas o servidor ainda nao tem como confirmar essa conta.</summary>
        public static bool PeloDiscord => Contas.Atual.Id?.StartsWith("discord-") == true;

        /// <summary>Texto para o jogador de cada recusa do servidor.</summary>
        public static string Dizer(string motivo) => InterString.Get(motivo switch
        {
            "conta" => PeloDiscord ? "O Online ainda não aceita contas do Discord." : expirou ? "Sua sessão expirou. Feche e abra o jogo para entrar de novo." : "Não foi possível confirmar sua conta. Tente de novo.",
            "versao" => "Atualize o OmniDeck para jogar online.",
            "inexistente" => "Essa sala não existe mais.",
            "terminou" => "O duelo terminou enquanto você estava fora. Veja o resultado no Histórico.",
            "cheia" => "Essa sala está cheia.",
            "sem-plateia" => "Não há mais lugar para assistir.",
            "senha" => "Senha incorreta.",
            "expulso" => "Você foi removido dessa sala.",
            "espere" => "Muitas tentativas. Espere alguns minutos.",
            "ocupado" => "Você já está em um duelo.",
            "outro-lugar" => "Sua conta entrou por outro lugar.",
            "interrompido" => "O duelo foi interrompido por uma falha do servidor. Ninguém perdeu.",
            "excesso" => "O servidor recusou mensagens demais.",
            "sem-conexao" => "Não foi possível falar com o servidor.",
            _ => "O servidor não aceitou o pedido."
        });

        #region Praca

        static Fio praca;
        static bool querPraca, ligandoPraca;
        static float pracaEm;
        static int falhas;

        public static readonly Dictionary<string, SalaNaLista> Salas = new Dictionary<string, SalaNaLista>();
        public static List<Partida> Historico { get; private set; }
        public static EstadoPraca Estado { get; private set; }
        public static int Jogadores { get; private set; }
        public static string Nome { get; private set; }
        public static int Foto { get; private set; }
        /// <summary>Codigo do duelo em andamento desta conta, para voltar a ele.</summary>
        public static string Retomar { get; private set; }
        public static string Recusa { get; private set; }
        public static event Action Mudou;

        public static void AbrirPraca()
        {
            querPraca = true;
            falhas = 0;
            pracaEm = 0f;
            if (praca == null)
                Passar(EstadoPraca.Ligando);
        }

        public static void FecharPraca()
        {
            querPraca = false;
            praca?.Fechar();
            praca = null;
            Salas.Clear();
            Historico = null;
            Retomar = null;
            Passar(EstadoPraca.Desligada);
        }

        public static void PedirHistorico() => praca?.Mandar("{\"t\":\"historico\"}");

        static void Passar(EstadoPraca novo)
        {
            Estado = novo;
            Mudou?.Invoke();
        }

        static async void LigarPraca()
        {
            ligandoPraca = true;
            try
            {
                // O jogo abriu sem internet: a conta guardada e confirmada aqui, sem voltar ao login.
                if (!Contas.Atual.Conectado && !string.IsNullOrEmpty(Contas.Atual.Id))
                {
                    var sessao = await Contas.Atual.RestaurarSessaoAsync(pedidos.Token);
                    expirou = sessao == SessaoSalva.Expirada;
                    if (sessao == SessaoSalva.SemConexao)
                    {
                        if (querPraca && praca == null)
                            CaiuPraca();
                        return;
                    }
                }
                var token = await Contas.Atual.TokenAsync(pedidos.Token);
                if (!querPraca || praca != null)
                    return;
                if (token == null)
                {
                    // Sem conta nao adianta insistir; com conta, foi a rede.
                    if (Contas.Atual.PodeJogarOnline)
                        CaiuPraca();
                    else
                    {
                        pracaEm = float.MaxValue;
                        Passar(EstadoPraca.SemConta);
                    }
                    return;
                }
                praca = new Fio(Rota("praca"), Cabecalhos(token));
            }
            catch (OperationCanceledException) { }
            finally { ligandoPraca = false; }
        }

        static void CaiuPraca()
        {
            praca = null;
            falhas++;
            pracaEm = Time.realtimeSinceStartup + Mathf.Min(30f, 2f * falhas);
            Salas.Clear();
            Passar(falhas > 1 ? EstadoPraca.SemConexao : EstadoPraca.Ligando);
        }

        static void QuadroDaPraca()
        {
            if (!querPraca)
                return;
            if (praca == null)
            {
                if (!ligandoPraca && Time.realtimeSinceStartup >= pracaEm)
                    LigarPraca();
                return;
            }
            var mudou = false;
            while (praca != null && praca.Proximo(out _, out var texto))
                if (texto != null)
                {
                    LerPraca(JObject.Parse(texto));
                    mudou = true;
                }
            if (praca != null && praca.Acabou)
                CaiuPraca();
            else if (mudou)
                Mudou?.Invoke();
        }

        static void LerPraca(JObject o)
        {
            switch ((string)o["t"])
            {
                case "oi":
                    falhas = 0;
                    Nome = (string)o["eu"]["nome"];
                    Foto = (int)o["eu"]["foto"];
                    Jogadores = (int)o["online"];
                    Retomar = (string)o["retomar"];
                    Salas.Clear();
                    foreach (var s in o["salas"].ToObject<List<SalaNaLista>>())
                        Salas[s.codigo] = s;
                    Estado = EstadoPraca.Ligada;
                    break;
                case "online": Jogadores = (int)o["n"]; break;
                case "mudou":
                    var sala = o["sala"].ToObject<SalaNaLista>();
                    Salas[sala.codigo] = sala;
                    break;
                case "fechou":
                    Salas.Remove((string)o["codigo"]);
                    if (Retomar == (string)o["codigo"])
                        Retomar = null;
                    break;
                case "historico": Historico = o["partidas"].ToObject<List<Partida>>(); break;
                case "erro":
                case "fim":
                    Recusa = Dizer((string)o["motivo"]);
                    praca.Fechar();
                    praca = null;
                    pracaEm = float.MaxValue;
                    Estado = (string)o["motivo"] == "conta" ? EstadoPraca.SemConta : EstadoPraca.Recusada;
                    break;
            }
        }

        #endregion

        #region Sala

        static Fio sala;
        static string senha;
        static bool assistir, entrou, comecou, ligandoSala, retomando;
        static float caiuEm, tentarEm;
        static uint pergunta;

        public static string Codigo { get; private set; }
        public static string NomeDaSala { get; private set; }
        public static bool Privada { get; private set; }
        /// <summary>Ha uma sala do OmniDeck Online aberta, mesmo que a internet tenha caido por um instante.</summary>
        public static bool NaSala => Codigo != null;
        /// <summary>A sala ou o duelo na tela e daqui; continua valendo depois do fim, para saber aonde voltar.</summary>
        public static bool Nossa { get; private set; }
        public static bool Reconectando => NaSala && entrou && caiuEm > 0f;
        public static int Restam => Mathf.Max(0, Mathf.CeilToInt(Prazo - (Time.realtimeSinceStartup - caiuEm)));
        /// <summary>Turno do duelo quando o campo foi enviado inteiro.</summary>
        public static int TurnoDoCampo { get; private set; }
        /// <summary>Quem caiu e ate quando se espera por ele.</summary>
        public static readonly Dictionary<int, (string nome, float ate)> Ausentes = new Dictionary<int, (string, float)>();
        /// <summary>A entrada foi recusada antes de a sala abrir. Recebe o motivo cru.</summary>
        public static event Action<string> NaoEntrou;

        public static async Task<(string codigo, string erro)> CriarAsync(RegrasDaSala regras)
        {
            try
            {
                var token = await Contas.Atual.TokenAsync(pedidos.Token);
                if (token == null)
                    return (null, Contas.Atual.PodeJogarOnline ? "sem-conexao" : "conta");
                using var pedido = new UnityWebRequest(new Uri(endereco, "salas"), "POST")
                {
                    uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(regras))) { contentType = "application/json" },
                    downloadHandler = new DownloadHandlerBuffer(),
                    redirectLimit = 0
                };
                foreach (var par in Cabecalhos(token))
                    pedido.SetRequestHeader(par.Key, par.Value);
                await Rede.EnviarAsync(pedido, 15, pedidos.Token);
                JObject corpo = null;
                try { corpo = JObject.Parse(pedido.downloadHandler.text); }
                catch (JsonException) { }
                return ((string)corpo?["codigo"], (string)corpo?["codigo"] != null ? null : (string)corpo?["erro"] ?? "sem-conexao");
            }
            catch (OperationCanceledException) { return (null, "sem-conexao"); }
        }

        public static void Entrar(string codigo, string comSenha = null, bool soAssistir = false)
        {
            if (NaSala)
                return;
            TcpHelper.Esquecer();
            (Codigo, senha, assistir) = (codigo, comSenha, soAssistir);
            entrou = comecou = retomando = false;
            caiuEm = tentarEm = 0f;
            pergunta = 0;
            Ausentes.Clear();
            LigarSala();
        }

        static async void LigarSala()
        {
            ligandoSala = true;
            var codigo = Codigo;
            try
            {
                var token = await Contas.Atual.TokenAsync(pedidos.Token);
                if (Codigo != codigo)
                    return;
                if (token == null)
                {
                    CaiuSala(Contas.Atual.PodeJogarOnline ? "sem-conexao" : "conta");
                    return;
                }
                var cabecalhos = Cabecalhos(token);
                if (!string.IsNullOrEmpty(senha))
                    cabecalhos["x-senha"] = Uri.EscapeDataString(senha);
                sala = new Fio(Rota("salas/" + codigo + (assistir ? "?assistir=1" : string.Empty)), cabecalhos);
            }
            catch (OperationCanceledException) { }
            finally { ligandoSala = false; }
        }

        /// <summary>Sai da sala por vontade do jogador. O que ele mandou por ultimo ainda segue.</summary>
        public static void Sair()
        {
            sala?.Fechar();
            sala = null;
            Codigo = null;
            Ausentes.Clear();
        }

        public static void Mandar(Package mensagem)
        {
            if (sala == null || !sala.Aberto)
                return; // caiu: na volta o servidor repete a pergunta
            var corpo = mensagem.Data.Get();
            using var memoria = new MemoryStream();
            using var escrita = new BinaryWriter(memoria);
            escrita.Write(pergunta);
            escrita.Write((ushort)(corpo.Length + 1));
            escrita.Write((byte)mensagem.Function);
            escrita.Write(corpo);
            sala.Mandar(memoria.ToArray());
        }

        static void CaiuSala(string motivo)
        {
            sala = null;
            if (!entrou)
            {
                Codigo = null;
                NaoEntrou?.Invoke(motivo);
                return;
            }
            var agora = Time.realtimeSinceStartup;
            if (caiuEm <= 0f)
                caiuEm = agora;
            // Fora do duelo o lugar fica vago na hora; dentro dele ha o prazo do servidor.
            if (agora - caiuEm > (comecou ? Prazo : 20f))
            {
                Encerrar("sem-conexao");
                return;
            }
            tentarEm = agora + 2f;
        }

        // Fim sem volta: a tela do duelo ou da sala trata como a conexao que caiu.
        static void Encerrar(string motivo)
        {
            Sair();
            MessageManager.Cast(Dizer(motivo));
            TcpHelper.onDisConnected = true;
        }

        static void QuadroDaSala()
        {
            if (!NaSala)
                return;
            if (sala == null)
            {
                if (!ligandoSala && Time.realtimeSinceStartup >= tentarEm)
                    LigarSala();
                return;
            }
            while (sala != null && sala.Proximo(out var quadro, out var texto))
                if (texto != null)
                    LerSala(JObject.Parse(texto));
                else
                    Repartir(quadro);
            if (sala == null || !sala.Acabou)
                return;
            if (Program.instance.room.duelEnded)
                Sair();
            else
                CaiuSala("sem-conexao");
        }

        static void LerSala(JObject o)
        {
            switch ((string)o["t"])
            {
                case "sala":
                    NomeDaSala = (string)o["nome"];
                    Privada = (string)o["regras"]["acesso"] != "publica";
                    if (!entrou)
                    {
                        Nossa = true;
                        Room.fromSolo = Room.fromLocalHost = false;
                        TcpHelper.deckStrings.Clear();
                    }
                    retomando = entrou && comecou && Program.instance.ocgcore.showing;
                    entrou = true;
                    caiuEm = 0f;
                    Ausentes.Clear();
                    break;
                case "pergunta": pergunta = (uint)o["n"]; break;
                case "campo":
                    TurnoDoCampo = (int)o["turno"];
                    break;
                case "caiu": Ausentes[(int)o["lugar"]] = ((string)o["nome"], Time.realtimeSinceStartup + (int)o["segundos"]); break;
                case "voltou": Ausentes.Remove((int)o["lugar"]); break;
                case "erro":
                case "fim":
                    var motivo = (string)o["motivo"];
                    if (motivo == "sem-sinal" || motivo == "saiu")
                        break; // a conexao vai cair: uma se refaz, a outra foi pedida
                    if (motivo == "inexistente" && comecou)
                        motivo = "terminou";
                    if (motivo == "interrompido")
                        MessageManager.Cast(Dizer(motivo));
                    else if (Program.instance.room.duelEnded)
                        Sair();
                    else if (entrou)
                        Encerrar(motivo);
                    else
                    {
                        sala.Fechar();
                        CaiuSala(motivo);
                    }
                    break;
            }
        }

        // O quadro traz varias mensagens: tamanho, tipo e corpo.
        static void Repartir(byte[] quadro)
        {
            // Voltou com o duelo na tela: o campo chega inteiro e toma o lugar do que ficou pela metade.
            var refazer = retomando;
            retomando = false;
            if (refazer)
            {
                TcpHelper.Esquecer();
                Program.instance.ocgcore.Retomar();
            }
            for (var i = 0; i + 3 <= quadro.Length;)
            {
                var tamanho = BitConverter.ToUInt16(quadro, i);
                if (tamanho == 0 || i + 2 + tamanho > quadro.Length)
                {
                    Debug.LogError("[Online] quadro cortado");
                    return;
                }
                var mensagem = new byte[tamanho];
                Buffer.BlockCopy(quadro, i + 2, mensagem, 0, tamanho);
                i += 2 + tamanho;
                var tipo = (StocMessage)mensagem[0];
                if (tipo == StocMessage.DuelStart)
                    comecou = true;
                if (refazer && tipo != StocMessage.TimeLimit && tipo != StocMessage.Chat && (tipo != StocMessage.GameMsg || mensagem[1] == (byte)GameMessage.Start))
                    continue;
                TcpHelper.AddDateJumoLine(mensagem);
            }
        }

        /// <summary>So para os testes: a internet cai sem aviso.</summary>
        internal static void Cortar() => sala?.Cortar();

        #endregion

        public static void PorQuadro()
        {
            QuadroDaPraca();
            QuadroDaSala();
        }

        /// <summary>Outro tipo de sala foi aberto.</summary>
        public static void Deixar()
        {
            Sair();
            Nossa = false;
        }

        public static void Desligar()
        {
            pedidos.Cancel();
            praca?.Fechar();
            sala?.Fechar();
        }
    }
}
