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

        public class Dados
        {
            public int versao = Versao;
            public int moedas;
            public int bilhetes;
            public HashSet<int> itens = new HashSet<int>();
            public Dictionary<int, int> cartas = new Dictionary<int, int>();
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
        }

        public const int MoedasIniciais = 0;
        // 3: quem recebeu o primeiro deck antes de ele vir com as moedas de boas-vindas ganha as moedas uma vez.
        const int Versao = 3;
        const string Perfis = "Data/perfis/", Visitante = "visitante";

        static string caminho = Perfis + Visitante + "/economia.json";
        static bool pendente;

        public static Dados Atual { get; private set; } = new Dados();
        public static event Action Mudou;

        /// <summary>
        /// Cada conta tem a propria pasta de progresso e decks; sem conta, vale a do visitante.
        /// Precisa rodar com Program.items ja carregado e antes de qualquer tela.
        /// </summary>
        public static void Iniciar()
        {
            var args = Environment.GetCommandLineArgs();
            var i = Array.IndexOf(args, "-economia");
            EmTeste = i >= 0 && i + 1 < args.Length;
            var id = Acesso.Contas.Atual.Id;
            caminho = EmTeste ? args[i + 1] : $"{Perfis}{(string.IsNullOrEmpty(id) ? Visitante : Regex.Replace(id, "[^A-Za-z0-9_-]", "_"))}/economia.json";
            Program.deckPath = Path.GetDirectoryName(caminho).Replace('\\', '/') + "/Deck/";
            Directory.CreateDirectory(Program.deckPath);
            Carregar();
            Cosmeticos.AjustarAparencia();
            Perfil.PerfilDoJogador.Aplicar();
            if (!File.Exists(Program.deckPath + Config.Get("DeckInUse", string.Empty) + Program.ydkExpansion))
                Config.Set("DeckInUse", "@ui");
            Application.quitting += () =>
            {
                Perfil.PerfilDoJogador.LerFoto();
                Salvar();
            };
        }

        public static bool EmTeste { get; private set; }
        public static string Caminho => caminho;

        public static void Carregar()
        {
            pendente = false;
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
                    lido.moedas += Recompensas.BoasVindas;
                lido.versao = Versao;
                pendente = true;
            }
            Atual = lido;
            Colecao.Esquecer();
            Cosmeticos.LiberarIniciais();
            Missoes.Renovar();
            Salvar();
            Debug.Log($"[Economia] {Atual.moedas} moedas, {Atual.itens.Count} itens, {Atual.cartas.Count} cartas");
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

        public static bool Gastar(int valor)
        {
            if (valor < 0 || Atual.moedas < valor)
                return false;
            Atual.moedas -= valor;
            return true;
        }

        /// <summary>Entrega um premio. Item que ja e seu vira o preco dele em moedas.</summary>
        public static void Entregar(Premio premio)
        {
            switch (premio.tipo)
            {
                case Premio.Tipo.Moedas:
                    Atual.moedas += premio.valor;
                    break;
                case Premio.Tipo.Bilhetes:
                    Atual.bilhetes += premio.valor;
                    break;
                case Premio.Tipo.Item:
                    if (!Atual.itens.Add(premio.valor))
                        Atual.moedas += Cosmeticos.Preco(premio.valor);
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
