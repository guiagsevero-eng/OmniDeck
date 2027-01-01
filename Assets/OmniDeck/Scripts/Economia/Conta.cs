using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using MDPro3;
using Newtonsoft.Json;
using UnityEngine;

namespace OmniDeck.Economia
{
    /// <summary>Saldo, itens, album, missoes e passe do jogador, gravados neste computador.</summary>
    public static class Conta
    {
        public class Periodo
        {
            public string chave = string.Empty;
            public Dictionary<string, int> progresso = new Dictionary<string, int>();
            public HashSet<string> resgatadas = new HashSet<string>();
        }

        /// <summary>Um ganho ou gasto de Omnis, com o saldo que ficou.</summary>
        public class Lancamento
        {
            public string id, quando, motivo;
            public int valor, saldo;
        }

        public class Dados
        {
            public int versao = Versao;
            public int moedas;
            public int bilhetes;
            /// <summary>Os ultimos ganhos e gastos, o mais novo por ultimo.</summary>
            public List<Lancamento> extrato = new List<Lancamento>();
            /// <summary>Por pacote, boosters seguidos sem Ultra ou melhor.</summary>
            public Dictionary<string, int> semUltra = new Dictionary<string, int>();
            public HashSet<int> itens = new HashSet<int>();
            public Dictionary<int, int> cartas = new Dictionary<int, int>();
            /// <summary>Por arte da carta, quantas copias sao de cada raridade fora da comum. As outras copias dela sao comuns.</summary>
            public Dictionary<int, Dictionary<string, int>> raridades = new Dictionary<int, Dictionary<string, int>>();
            /// <summary>Raizes na ordem em que as cartas chegaram, a mais nova por ultimo.</summary>
            public List<int> chegadas = new List<int>();
            /// <summary>Raizes que sairam de um booster pela primeira vez e o jogador ainda nao abriu no editor.</summary>
            public HashSet<int> novas = new HashSet<int>();
            public Dictionary<string, int> essencias = new Dictionary<string, int>();
            /// <summary>Ultimas cartas abertas no editor, a mais nova primeiro.</summary>
            public List<int> recentes = new List<int>();
            public List<string> oponentesFavoritos = new List<string>();
            /// <summary>Ultimo oponente escolhido contra a IA.</summary>
            public string ultimoOponente = string.Empty;
            public Dictionary<string, Periodo> missoes = new Dictionary<string, Periodo>();
            public string passeMes = string.Empty;
            public int passePontos;
            public HashSet<int> passeResgatadas = new HashSet<int>();
            public int loginDias;
            public string loginUltimo = string.Empty;
            public string nome = string.Empty;
            public bool nomeReservado;
            public int foto, fotoEnviada;
            /// <summary>Personagem escolhido no perfil, que representa o jogador. Para usar, leia Personagens.Atual: aqui fica vazio ate a primeira escolha.</summary>
            public string personagem = string.Empty;
            /// <summary>Personagens comprados na loja.</summary>
            public HashSet<string> personagens = new HashSet<string>();
            public Confronto.RegrasDoDuelo regrasContraIA = new Confronto.RegrasDoDuelo();
            public string deckEmUso = string.Empty;
            /// <summary>Resumo da ultima copia da colecao que chegou ao site.</summary>
            public string colecaoEnviada = string.Empty;
        }

        public const int MoedasIniciais = 0, MaximoDeLancamentos = 300;
        // 3: quem recebeu o primeiro deck antes de ele vir com as moedas de boas-vindas ganha as moedas uma vez.
        internal const int Versao = 5;
        const string Perfis = "Data/perfis/", Visitante = "visitante", DonoDoDeck = "DeckInUseDaConta";

        static string caminho = Perfis + Visitante + "/economia.json";
        static bool pendente;

        public static Dados Atual { get; private set; } = new Dados();
        public static event Action Mudou;

        /// <summary>
        /// Cada conta tem a propria pasta de progresso e decks. A do visitante so existe nos testes.
        /// Precisa rodar com Program.items ja carregado e antes de qualquer tela.
        /// </summary>
        public static void Iniciar()
        {
            EmTeste = CaminhoDeTeste() != null;
            caminho = CaminhoDe(Acesso.Contas.Atual.Id);
            Program.deckPath = Path.GetDirectoryName(caminho).Replace('\\', '/') + "/Deck/";
            Directory.CreateDirectory(Program.deckPath);
            PrepararReplays();
            Carregar();
            Cosmeticos.AjustarAparencia();
            Perfil.PerfilDoJogador.Aplicar();
            // O deck em uso fica na configuracao do computador; ao trocar de conta, volta o desta.
            if (Config.Get(DonoDoDeck, caminho) != caminho)
                Config.Set("DeckInUse", Atual.deckEmUso);
            Config.Set(DonoDoDeck, caminho);
            if (!File.Exists(Program.deckPath + Config.Get("DeckInUse", string.Empty) + Program.ydkExpansion))
                Config.Set("DeckInUse", "@ui");
            Application.quitting += GuardarPreferencias;
        }

        // Os replays eram de todas as contas deste computador: a pasta da conta comeca com uma copia deles.
        static void PrepararReplays()
        {
            var antiga = Program.replayPath;
            Program.replayPath = Path.GetDirectoryName(caminho).Replace('\\', '/') + "/Replay/";
            if (Directory.Exists(Program.replayPath))
                return;
            Directory.CreateDirectory(Program.replayPath);
            if (!EmTeste && Directory.Exists(antiga))
                foreach (var replay in Directory.GetFiles(antiga))
                    File.Copy(replay, Program.replayPath + Path.GetFileName(replay));
        }

        /// <summary>O arquivo da conta foi trocado: le de novo e refaz o que depende dele. So antes de qualquer tela.</summary>
        public static void Recarregar()
        {
            Carregar();
            SepararArtes();
            Cosmeticos.AjustarAparencia();
            Perfil.PerfilDoJogador.Restaurar();
            Config.Set("DeckInUse", File.Exists(Program.deckPath + Atual.deckEmUso + Program.ydkExpansion) ? Atual.deckEmUso : "@ui");
            Config.Save();
            Mudou?.Invoke();
        }

        public static void GuardarPreferencias()
        {
            Perfil.PerfilDoJogador.LerFoto();
            var deck = Config.Get("DeckInUse", string.Empty);
            pendente |= deck != Atual.deckEmUso;
            Atual.deckEmUso = deck;
            Salvar();
        }

        static string CaminhoDeTeste()
        {
            var args = Environment.GetCommandLineArgs();
            var i = Array.IndexOf(args, "-economia");
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        static string CaminhoDe(string id) =>
            CaminhoDeTeste() ?? $"{Perfis}{(string.IsNullOrEmpty(id) ? Visitante : Regex.Replace(id, "[^A-Za-z0-9_-]", "_"))}/economia.json";

        /// <summary>A conta ja escolheu nome e foto nesta instalacao. Pode ser chamado antes de Iniciar.</summary>
        public static bool TemPerfil(string id) =>
            !string.IsNullOrEmpty(id) && !string.IsNullOrEmpty((Ler(CaminhoDe(id)) ?? Ler(CaminhoDe(id) + ".bak"))?.nome);

        public static bool EmTeste { get; private set; }
        public static string Caminho => caminho;

        public static void Carregar()
        {
            pendente = false;
            Perfil.ProgressoNaConta.AoLer(caminho);
            var lido = Ler(caminho) ?? Ler(caminho + ".bak");
            if (lido == null)
            {
                Preservar(caminho);
                lido = new Dados { moedas = MoedasIniciais };
                pendente = true;
            }
            if (lido.versao < Versao)
            {
                if (lido.loginDias > 0)
                    Lancar(lido, Recompensas.BoasVindas - Recompensas.JaPago(lido.versao), InterString.Get("Presente de boas-vindas"));
                lido.versao = Versao;
                pendente = true;
            }
            pendente |= Oficina.SepararArtes(lido);
            Atual = lido;
            Colecao.Esquecer();
            Cosmeticos.LiberarIniciais();
            Missoes.Renovar();
            Salvar();
            Debug.Log($"[Economia] {Atual.moedas} moedas, {Atual.itens.Count} itens, {Atual.cartas.Count} cartas");
        }

        public static void SepararArtes()
        {
            if (Oficina.SepararArtes(Atual))
                Alterar();
        }

        static Dados Ler(string arquivo)
        {
            if (!File.Exists(arquivo))
                return null;
            try
            {
                return JsonConvert.DeserializeObject<Dados>(File.ReadAllText(arquivo));
            }
            catch (Exception erro) when (erro is JsonException || erro is IOException)
            {
                Debug.LogWarning($"[Economia] {arquivo} ilegivel: {erro.Message}");
                return null;
            }
        }

        // Um arquivo que nao deu para ler e guardado, nunca apagado.
        static void Preservar(string arquivo)
        {
            if (File.Exists(arquivo))
                File.Copy(arquivo, $"{arquivo}.{DateTime.Now:yyyyMMddHHmmss}.ilegivel", true);
        }

        /// <summary>Marca que algo mudou e avisa as telas. Grava na hora, menos durante o duelo.</summary>
        public static void Alterar(bool gravar = true)
        {
            pendente = true;
            Colecao.Esquecer();
            if (gravar)
                Salvar();
            Mudou?.Invoke();
        }

        /// <summary>Grava uma preferencia que nenhuma tela precisa saber que mudou.</summary>
        public static void Guardar()
        {
            pendente = true;
            Salvar();
        }

        /// <summary>Grava em arquivo novo e so entao troca, para uma queda no meio nao perder o progresso.</summary>
        public static void Salvar()
        {
            if (!pendente)
                return;
            try
            {
                var novo = caminho + ".tmp";
                File.WriteAllText(novo, JsonConvert.SerializeObject(Atual, Formatting.Indented));
                if (File.Exists(caminho))
                    File.Replace(novo, caminho, caminho + ".bak");
                else
                    File.Move(novo, caminho);
                pendente = false;
            }
            catch (Exception erro) when (erro is IOException || erro is UnauthorizedAccessException)
            {
                Debug.LogError("[Economia] nao foi possivel gravar: " + erro.Message);
            }
        }

        /// <summary>Unico caminho por onde os Omnis entram.</summary>
        public static void Creditar(int valor, string motivo) => Lancar(Atual, valor, motivo);

        static void Lancar(Dados dados, int valor, string motivo)
        {
            if (valor == 0)
                return;
            dados.moedas += valor;
            dados.extrato.Add(new Lancamento { id = Guid.NewGuid().ToString("N"), quando = DateTime.Now.ToString("yyyy-MM-dd HH:mm"), motivo = motivo, valor = valor, saldo = dados.moedas });
            if (dados.extrato.Count > MaximoDeLancamentos)
                dados.extrato.RemoveRange(0, dados.extrato.Count - MaximoDeLancamentos);
        }

        public static bool Gastar(int valor, string motivo)
        {
            if (valor < 0 || Atual.moedas < valor)
                return false;
            Lancar(Atual, -valor, motivo);
            return true;
        }

        /// <summary>Entrega um premio. Item que ja e seu vira o preco dele em moedas.</summary>
        public static void Entregar(Premio premio, string motivo)
        {
            switch (premio.tipo)
            {
                case Premio.Tipo.Moedas:
                    Creditar(premio.valor, motivo);
                    break;
                case Premio.Tipo.Bilhetes:
                    Atual.bilhetes += premio.valor;
                    break;
                case Premio.Tipo.Item:
                    if (!Atual.itens.Add(premio.valor))
                        Creditar(Cosmeticos.Preco(premio.valor), motivo + " · " + InterString.Get("item repetido"));
                    break;
            }
        }
    }

    public struct Premio
    {
        public enum Tipo { Moedas, Bilhetes, Item }
        public Tipo tipo;
        public int valor;
        public Premio(Tipo tipo, int valor) { this.tipo = tipo; this.valor = valor; }
    }
}
