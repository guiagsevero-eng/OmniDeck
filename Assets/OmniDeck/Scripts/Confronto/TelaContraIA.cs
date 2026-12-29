using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MDPro3;
using MDPro3.Net;
using MDPro3.UI;
using MDPro3.Utility;
using MDPro3.YGOSharp;
using MDPro3.YGOSharp.Network.Enums;
using MDPro3.YGOSharp.OCGWrapper.Enums;
using OmniDeck.Decks;
using OmniDeck.Economia;
using UnityEngine;
using UnityEngine.UI;

namespace OmniDeck.Confronto
{
    /// <summary>Contra a IA: escolha do oponente, do deck e das regras, e a abertura da sala local.</summary>
    public sealed class TelaContraIA : Servant
    {
        const int PrimeiraPorta = 7911, Portas = 20;

        RectTransform janela;
        Contexto contexto;
        Vector2 tamanho;
        static ResourceRequest carregando;

        public EscolhaTela Tela { get; private set; }
        public ConfrontoTela Confronto { get; private set; }
        /// <summary>Do botao Duelar ate o duelo abrir: a sala nao aparece e as mensagens do duelo esperam.</summary>
        public bool EmConfronto { get; private set; }
        public bool Pronta { get; private set; }
        /// <summary>Id do oponente do duelo em andamento, para o relatorio. Nulo fora do modo contra a IA.</summary>
        public static string OponenteAtual { get; private set; }

        public static TelaContraIA Criar()
        {
            var tela = TelaEditorDeck.Nova<TelaContraIA>("ContraIA", out var janela);
            tela.janela = janela;
            return tela;
        }

        /// <summary>Adianta o que demora. Pode ser chamado antes de o jogador abrir a tela.</summary>
        public static void Preparar() => carregando ??= Resources.LoadAsync<GameObject>(EscolhaTela.Recurso);

        public override void Initialize()
        {
            depth = 1;
            needExit = false;
            showLine = false;
            returnServant = Program.instance.menu;
            base.Initialize();
            janela.gameObject.SetActive(false);
        }

        protected override void ApplyShowArrangement(int preDepth)
        {
            base.ApplyShowArrangement(preDepth);
            YgoServer.StopServer();
            desligouEm = Time.realtimeSinceStartup;
            EmConfronto = false;
            if (Confronto != null)
                Confronto.Fechar();
            OponenteAtual = null;
            StopAllCoroutines();
            StartCoroutine(Carregar());
        }

        protected override void ApplyHideArrangement(int nextDepth)
        {
            base.ApplyHideArrangement(nextDepth);
            Pronta = false;
        }

        IEnumerator Carregar()
        {
            Preparar();
            while (!carregando.isDone)
                yield return null;
            var primeira = Tela == null;
            if (primeira)
            {
                var rect = (RectTransform)Instantiate((GameObject)carregando.asset, janela, false).transform;
                TelaEditorDeck.Esticar(rect);
                rect.localScale = Vector3.one;
                rect.localPosition = Vector3.zero;
                Tools.ChangeLayer(rect.gameObject, gameObject.layer);
                Tela = rect.GetComponent<EscolhaTela>();
                Tela.Voltar += OnReturn;
                Tela.Duelar += Duelar;
                Confronto = ConfrontoTela.Criar(Tela, (frase, valores) => ContextoDoJogo.Frase(frase, valores.Select(v => v.ToString()).ToArray()));
                Confronto.Jogar += TcpHelper.CtosMessage_HandResult;
                Confronto.Ordenar += TcpHelper.CtosMessage_TpResult;
                Confronto.Sair += Desistir;
                Confronto.TentarDeNovo += () => { Desligar(); ligando = StartCoroutine(Ligar()); };
                Confronto.AbrirDuelo += () => EmConfronto = false; // a fila guardada abre o duelo no proximo quadro
                Confronto.Som += evento => AudioManager.PlaySE(Sons[evento]);
            }
            contexto ??= new Contexto(this);
            contexto.Renovar(Tela.oponentes.text);
            Encaixar();
            Tela.Abrir(contexto);
            if (primeira && contexto.Oponentes.De(Conta.Atual.ultimoOponente) != null)
                Tela.Mostrar(Conta.Atual.ultimoOponente);
            // O que foi montado agora nasce na camada padrao.
            Tools.ChangeLayer(Tela.gameObject, gameObject.layer);
            Pronta = true;
        }

        void Encaixar()
        {
            var rect = ((RectTransform)Tela.transform).rect.size;
            if (rect == tamanho || rect.x <= 0f)
                return;
            tamanho = rect;
            Tela.palco.localScale = Tela.barra.parent.localScale = Vector3.one * Mathf.Min(rect.x / 1920f, rect.y / 1080f);
        }

        public override void PerFrameFunction()
        {
            if (!showing || !Pronta)
                return;
            Encaixar();
            if (Confronto.Aberto)
                Confronto.Controles(NeedResponseInput() && !inTransition);
            else
                Tela.Controles(NeedResponseInput() && !inTransition);
        }

        // O foco e proprio da tela: nao ha botao do jogo para selecionar.
        public override void SelectLastSelectable() { }

        public override void OnReturn()
        {
            if (inTransition)
                return;
            AudioManager.PlaySE("SE_MENU_CANCEL");
            OnExit();
        }

        internal void Duelar()
        {
            if (inTransition || !TcpHelper.canJoin)
                return;
            var lista = contexto.Oponentes;
            var sorteio = Tela.Achados;
            var oponente = Tela.Escolhido == EscolhaTela.Surpresa ? sorteio[UnityEngine.Random.Range(0, sorteio.Count)] : lista.De(Tela.Escolhido);
            var comando = oponente.comando;
            if (Tela.DeckDele != null)
            {
                if (!File.Exists(Program.deckPath + Tela.DeckDele.Nome + Program.ydkExpansion))
                {
                    MessageManager.Toast(InterString.Get("Esse deck não existe mais."));
                    return;
                }
                comando = $"Name='{oponente.nome}' {lista.Generico} DeckFile=\"{Tela.DeckDele.Nome}\"";
            }
            OponenteAtual = oponente.id;
            if (Conta.Atual.ultimoOponente != Tela.Escolhido)
            {
                Conta.Atual.ultimoOponente = Tela.Escolhido;
                Conta.Salvar();
            }
            this.comando = comando;
            var meu = contexto.MeuDeck;
            meuDeck = new Deck(Program.deckPath + meu.Nome + Program.ydkExpansion);
            if (Tela.Escolhido == EscolhaTela.Surpresa)
                contexto.Retrato(Tela.RetratoDoPainel, oponente.retrato);
            Confronto.Abrir(new DadosDoConfronto
            {
                Eu = Config.Get("DuelPlayerName0", "@ui"), MeuDeck = meu.Nome, MinhaCaixa = meu.Caixa, Ele = oponente, DeckDele = Tela.DeckDele?.Nome, Regras = Tela.Regras,
                EscolherSozinho = Config.Get("AutoRPS", "0") != "0"
            }, Tela.RetratoDoPainel);
            Tools.ChangeLayer(Confronto.gameObject, gameObject.layer);
            ligando = StartCoroutine(Ligar());
            OcgCore.AdiantarCampo(meuDeck);
            Program.instance.StartCoroutine(Program.instance.appearance.Adiantar());
        }

        // ---------------------------------------------------------------- sala local

        static readonly Dictionary<string, string> Sons = new Dictionary<string, string>
        {
            ["confronto_vs"] = "SE_LAND_ADVANCE_HIGH", ["batida"] = "SE_CARD_MOVE_01", ["virar"] = "SE_CARDVIEW_01", ["corte"] = "SE_MENU_SLIDE_03", ["quebra"] = "SE_CARDBREAK_01",
            ["embrulho"] = "SE_CARD_MOVE_03", ["empate"] = "SE_ATTACK_GUARD", ["venceu"] = "SE_COIN_DECIDE_02", ["perdeu"] = "SE_DEBUFF_ATTACK"
        };

        /// <summary>Troca o robo no teste do oponente que nao entra.</summary>
        internal string ComandoDeTeste { get; set; }
        string comando;
        Deck meuDeck;
        Coroutine ligando;
        float desligouEm = -1f;
        bool mandouDeck, mandouInicio, eleEntrou;

        /// <summary>Porta da sala aberta agora.</summary>
        public int Porta { get; private set; }

        IEnumerator Ligar()
        {
            (mandouDeck, mandouInicio, eleEntrou) = (false, false, false);
            Room.players[0] = Room.players[1] = null;
            // A conexao anterior termina de fechar em outra linha de execucao, e o aviso dela nao pode cair na sala nova.
            while (Time.realtimeSinceStartup < desligouEm + 0.4f)
                yield return null;
            EmConfronto = true;
            // A limpeza do duelo anterior apagaria as mensagens deste.
            while (Program.instance.ocgcore.Descarregando)
                yield return null;
            var limite = Time.realtimeSinceStartup + 3f;
            while (!TcpHelper.canJoin && Time.realtimeSinceStartup < limite)
                yield return null;
            while (!TcpHelper.IsPortAvailable(PrimeiraPorta) && Time.realtimeSinceStartup < limite)
                yield return null;
            TcpHelper.Esquecer();
            Porta = Enumerable.Range(PrimeiraPorta, Portas).FirstOrDefault(TcpHelper.IsPortAvailable);
            if (Porta == 0)
            {
                Confronto.Falhar(InterString.Get("Não foi possível abrir a sala neste computador. Feche outros programas de duelo e tente de novo."));
                yield break;
            }
            Program.instance.room.duelEnded = false;
            Program.instance.solo.Launch(ComandoDeTeste ?? comando, Porta, false, false, !Tela.Regras.Embaralhar, Tela.Regras.Mao, Tela.Regras.Compra);
        }

        // Fecha a conexao, o servidor e, com eles, o robo.
        void Desligar()
        {
            EmConfronto = false;
            if (ligando != null)
                StopCoroutine(ligando);
            ligando = null;
            desligouEm = Time.realtimeSinceStartup;
            Program.instance.ocgcore.CloseConnection();
            YgoServer.StopServer();
            TcpHelper.Esquecer();
        }

        internal void Desistir()
        {
            if (!Confronto.Aberto)
                return;
            AudioManager.PlaySE("SE_MENU_CANCEL");
            Desligar();
            Program.instance.appearance.UsarAdiantado(); // o jogador pode mudar a aparencia antes do proximo duelo
            OponenteAtual = null;
            Confronto.Fechar();
            Tela.PintarPainel();
            Tools.ChangeLayer(Tela.gameObject, gameObject.layer);
        }

        /// <summary>O servidor disse a posicao do jogador: hora de mandar o deck e ficar pronto, uma vez so.</summary>
        public void PosicaoRecebida()
        {
            if (mandouDeck || Room.selfType > 3)
                return;
            mandouDeck = true;
            TcpHelper.CtosMessage_UpdateDeck(meuDeck);
            TcpHelper.CtosMessage_HsReady();
        }

        /// <summary>Alguem entrou, saiu ou mudou de estado. Com os dois prontos, o anfitriao comeca.</summary>
        public void SalaMudou()
        {
            var ele = Room.selfType < 2 ? Room.players[1 - Room.selfType] : null;
            if (ele == null && eleEntrou && !mandouInicio)
            {
                eleEntrou = false;
                Confronto.Falhar(InterString.Get("O oponente saiu da sala."));
            }
            if (ele == null || !mandouDeck)
                return;
            eleEntrou = true;
            var eu = Room.players[Room.selfType];
            if (mandouInicio || !Room.isHost || eu == null || !eu.ready || !ele.ready)
                return;
            mandouInicio = true;
            TcpHelper.CtosMessage_HsStart();
        }

        public void Recusou(int tipo, int codigo)
        {
            var carta = CardsManager.Get(codigo & 0xFFFFFFF);
            Confronto.Falhar(tipo == 2 ? carta != null && carta.Id != 0 ? InterString.Get("O servidor recusou o deck por causa da carta [?].", carta.Name) : InterString.Get("O servidor recusou o deck.")
                : InterString.Get("O servidor recusou a entrada na sala."));
        }

        public void Caiu() => Confronto.Falhar(InterString.Get("A conexão com o oponente caiu."));

        /// <summary>Uma mensagem do duelo ficou guardada. A primeira e Start, que diz quem comeca.</summary>
        public void Retida(byte[] mensagem)
        {
            if (mensagem.Length > 2 && mensagem[0] == (byte)StocMessage.GameMsg && mensagem[1] == (byte)GameMessage.Start)
                Confronto.ChegouInicio((mensagem[2] & 0xF) == 0);
        }

        /// <summary>Oponentes, decks, favoritos e historico reais do jogador.</summary>
        sealed class Contexto : IContextoEscolha
        {
            const int RetratosNaMemoria = 3;
            readonly MonoBehaviour dono;
            readonly List<(string arquivo, Texture2D textura)> retratos = new List<(string, Texture2D)>();
            readonly Dictionary<string, (int, int)> historico = new Dictionary<string, (int, int)>();
            string idioma, pedido;
            List<DeckGuardado> decks;

            public Contexto(MonoBehaviour dono) => this.dono = dono;

            public ListaDeOponentes Oponentes { get; private set; }
            public ICollection<string> Favoritos => Conta.Atual.oponentesFavoritos;
            public IReadOnlyList<DeckGuardado> Decks => decks;
            public DeckGuardado MeuDeck => decks.FirstOrDefault(d => d.Nome == Config.Get("DeckInUse", string.Empty));
            public (int vitorias, int derrotas) Historico(string id) => historico.TryGetValue(id, out var h) ? h : (0, 0);
            public string Traduzir(string frase, params string[] valores) => ContextoDoJogo.Frase(frase, valores);
            public void UsarDeck(string nome) => Config.Set("DeckInUse", nome);

            public void AlternarFavorito(string id)
            {
                if (!Favoritos.Remove(id))
                    Favoritos.Add(id);
                Conta.Salvar();
            }

            /// <summary>Le de novo o que pode ter mudado fora desta tela.</summary>
            public void Renovar(string json)
            {
                var atual = Language.GetConfig();
                if (Oponentes == null || idioma != atual)
                {
                    idioma = atual;
                    Oponentes = new ListaDeOponentes(json, File.ReadAllLines(Program.localesPath + atual + "/bot.conf"), WindBot.Program.SabeJogar);
                    if (Oponentes.SemEntrada.Count > 0)
                        Debug.Log("[Contra a IA] sem dados proprios: " + string.Join(", ", Oponentes.SemEntrada));
                    if (Oponentes.SemRobo.Count > 0)
                        Debug.Log("[Contra a IA] fora da lista, sem robo para o deck ou com carta que falta no banco: " + string.Join(", ", Oponentes.SemRobo));
                }
                decks = Directory.GetFiles(Program.deckPath, "*" + Program.ydkExpansion).Select(Ler).OrderBy(d => d.Nome, StringComparer.CurrentCultureIgnoreCase).ToList();
                historico.Clear();
                foreach (var duelo in DiarioDuelos.Ler(RegistroDuelo.ArquivoDosDuelos).Where(d => !string.IsNullOrEmpty(d.oponente) && !d.empatou))
                {
                    var (v, d) = Historico(duelo.oponente);
                    historico[duelo.oponente] = duelo.venceu ? (v + 1, d) : (v, d + 1);
                }
            }

            static DeckGuardado Ler(string arquivo)
            {
                var guardado = new DeckGuardado { Nome = Path.GetFileNameWithoutExtension(arquivo) };
                var deck = new Deck(arquivo);
                guardado.Cartas = deck.Main.Count;
                guardado.Motivo = Colecao.Pendencia(deck);
                return guardado;
            }

            /// <summary>So tres retratos grandes ficam na memoria.</summary>
            public void Retrato(RawImage destino, string arquivo)
            {
                pedido = arquivo;
                var i = retratos.FindIndex(r => r.arquivo == arquivo);
                if (i >= 0)
                {
                    var guardado = retratos[i];
                    retratos.RemoveAt(i);
                    retratos.Add(guardado);
                    (destino.texture, destino.enabled) = (guardado.textura, true);
                    return;
                }
                destino.enabled = false;
                dono.StartCoroutine(Buscar(destino, arquivo));
            }

            IEnumerator Buscar(RawImage destino, string arquivo)
            {
                var leitura = Resources.LoadAsync<Texture2D>("Oponentes/" + Path.GetFileNameWithoutExtension(arquivo));
                yield return leitura;
                var textura = (Texture2D)leitura.asset;
                if (textura == null)
                {
                    Debug.LogError("[Contra a IA] retrato ausente: " + arquivo);
                    yield break;
                }
                // Quem trocou de oponente antes de carregar ja pediu outro.
                if (retratos.All(r => r.arquivo != arquivo))
                    retratos.Add((arquivo, textura));
                if (destino != null && pedido == arquivo)
                    (destino.texture, destino.enabled) = (textura, true);
                while (retratos.Count > RetratosNaMemoria)
                {
                    var velho = retratos.FindIndex(r => r.arquivo != pedido);
                    Resources.UnloadAsset(retratos[velho].textura);
                    retratos.RemoveAt(velho);
                }
            }
        }
    }
}
