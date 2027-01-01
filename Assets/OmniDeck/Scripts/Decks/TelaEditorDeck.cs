using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using MDPro3;
using MDPro3.Net;
using MDPro3.UI;
using MDPro3.YGOSharp;
using OmniDeck.Economia;
using SFB;
using UnityEngine;
using YgomSystem.ElementSystem;

namespace OmniDeck.Decks
{
    /// <summary>Liga o editor de deck ao jogo: abre e grava os arquivos, guarda o rascunho e executa os pedidos da tela.</summary>
    public sealed partial class TelaEditorDeck : Servant
    {
        const float EsperaDoRascunho = 30f;
        // O espaco no comeco nao e aceito em nome de deck: nenhum rascunho de verdade usa este.
        const string RascunhoSemNome = " novo";
        static readonly ExtensionFilter[] Ydk = { new ExtensionFilter("YDK", "ydk") };

        RectTransform janela;
        ArteDasCartas artes;
        ContextoDoJogo contexto;
        BancoDoJogo banco;
        Deck original;
        // Nulo enquanto o deck novo nao foi salvo: nada existe na pasta ate la.
        string arquivo;
        bool novo;
        // Deck pedido por outra tela. Nulo: o deck em uso.
        string pedido;
        Action aoAbrir;
        float proximoRascunho;
        int cartas;
        Vector2 tamanho;
        // Fora da tela por um instante, na loja ou na aparencia: o deck continua aberto como estava.
        bool deFora, rascunhoOferecido;
        int recebidas; // Colecao.Recebidas ao sair para outra tela
        static ResourceRequest carregando;

        public EditorTela Tela { get; private set; }
        public ArteDasCartas Artes => artes;
        /// <summary>O deck esta na tela e pode ser editado.</summary>
        public bool Pronta { get; private set; }

        public static TelaEditorDeck Criar()
        {
            ArquivoDeck.Oficial = Codigos.Oficial;
            var tela = Nova<TelaEditorDeck>("EditorDeck", out var janela);
            tela.janela = janela;
            tela.artes = tela.gameObject.AddComponent<ArteDasCartas>();
            return tela;
        }

        /// <summary>Objeto de uma tela montada por prefab, ao lado das telas do jogo.</summary>
        internal static T Nova<T>(string nome, out RectTransform janela) where T : Servant
        {
            var modelo = Program.instance.mate.transform;
            var objeto = new GameObject(nome, typeof(RectTransform), typeof(CanvasGroup), typeof(ElementObjectManager)) { layer = modelo.gameObject.layer };
            objeto.GetComponent<ElementObjectManager>().serializedElements = Array.Empty<ElementObject>();
            var rect = (RectTransform)objeto.transform;
            rect.SetParent(modelo.parent, false);
            rect.SetSiblingIndex(modelo.GetSiblingIndex() + 1);
            Esticar(rect);
            janela = (RectTransform)new GameObject("Window", typeof(RectTransform)) { layer = objeto.layer }.transform;
            janela.SetParent(rect, false);
            Esticar(janela);
            return objeto.AddComponent<T>();
        }

        internal static void Esticar(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        /// <summary>Adianta o que demora: as cartas e a tela. Pode ser chamado antes de o jogador abrir o editor.</summary>
        public static Task<BancoDoJogo> Preparar()
        {
            carregando ??= Resources.LoadAsync<TelasOmni>(TelasOmni.Nome);
            return BancoDoJogo.Obter();
        }

        /// <summary>Nulo ate Preparar terminar a leitura.</summary>
        internal static TelasOmni Telas => carregando != null && carregando.isDone ? (TelasOmni)carregando.asset : null;

        public override void Initialize()
        {
            depth = 5;
            needExit = false;
            showLine = false;
            returnServant = Program.instance.selectDeck;
            base.Initialize();
            janela.gameObject.SetActive(false);
        }

        /// <summary>Abre o deck em uso (Config "DeckInUse").</summary>
        public void Abrir() => Abrir(false, null);

        /// <summary>Abre um deck vazio e sem nome. O arquivo so passa a existir quando o jogador salvar.</summary>
        /// <param name="depois">Chamado com o editor pronto, para importar.</param>
        public void AbrirNovo(Action depois = null) => Abrir(true, depois);

        /// <summary>Abre um deck, ou um vazio se nao houver nome, e volta para a tela que pediu.</summary>
        public void AbrirDe(Servant tela, string nome)
        {
            pedido = nome;
            Abrir(nome == null, null, tela);
        }

        void Abrir(bool vazio, Action depois, Servant volta = null)
        {
            novo = vazio;
            aoAbrir = depois;
            if (volta == null)
                pedido = null;
            returnServant = volta != null ? volta : Program.instance.selectDeck;
            Program.instance.ShiftToServant(this);
        }

        protected override void ApplyShowArrangement(int preDepth)
        {
            base.ApplyShowArrangement(preDepth);
            StopAllCoroutines();
            if (deFora)
            {
                deFora = false;
                Conta.Mudou += ContaMudou;
                Pronta = true;
                ContaMudou();
                if (recebidas != Colecao.Recebidas)
                    Tela.MostrarNovas();
                return;
            }
            Pronta = false;
            StartCoroutine(Carregar(novo ? null : pedido ?? Config.Get("DeckInUse", "@ui")));
        }

        protected override void ApplyHideArrangement(int nextDepth)
        {
            base.ApplyHideArrangement(nextDepth);
            Pronta = false;
            Conta.Mudou -= ContaMudou;
            if (contexto != null && contexto.RecentesMudaram)
                Conta.Alterar();
            if (deFora)
                return;
            // Quem fechou o editor ja viu as novas.
            if (Conta.Atual.novas.Count > 0)
            {
                Conta.Atual.novas.Clear();
                Conta.Guardar();
            }
            StartCoroutine(Soltar());
        }

        IEnumerator Soltar()
        {
            yield return new WaitForSecondsRealtime(transitionTime);
            if (showing || Tela == null)
                yield break;
            Tela.Encerrar();
            artes.Limpar();
        }

        IEnumerator Carregar(string nome)
        {
            var preparo = Preparar();
            while (!preparo.IsCompleted || !carregando.isDone)
                yield return null;
            if (preparo.IsFaulted)
            {
                Debug.LogException(preparo.Exception);
                MessageManager.Toast(InterString.Get("Não foi possível ler as cartas do jogo."));
                OnExit();
                yield break;
            }
            banco = preparo.Result;
            if (Tela == null)
            {
                var rect = (RectTransform)Instantiate(((TelasOmni)carregando.asset).editorDeck, janela, false).transform;
                Esticar(rect);
                rect.localScale = Vector3.one;
                rect.localPosition = Vector3.zero;
                // A camera da interface so desenha a camada da tela que nos recebe.
                Tools.ChangeLayer(rect.gameObject, gameObject.layer);
                Tela = rect.GetComponent<EditorTela>();
                Tela.Pediu += Atender;
                (Tela.FichasDe, Tela.NomeDaFicha) = (FichasDe, id => MDPro3.YGOSharp.CardsManager.Get(id, true).Name);
                Tela.ListaEscrita += texto => StartCoroutine(ImportarTexto(texto));
                Tela.NomeOcupado = novo => !string.Equals(novo, arquivo, StringComparison.OrdinalIgnoreCase) && File.Exists(Caminho(novo));
                artes.Verso = Tela.pecas["verso_carta"].texture;
            }
            AbrirDeck(nome);
        }

        static string Caminho(string nome) => Program.deckPath + nome + Program.ydkExpansion;
        static string CaminhoDoRascunho(string nome) => Path.Combine(Path.GetDirectoryName(Conta.Caminho), "Rascunhos", (nome ?? RascunhoSemNome) + ".json");

        void AbrirDeck(string nome)
        {
            arquivo = nome;
            original = nome == null ? new Deck() : new Deck(Caminho(nome));
            var deck = new DeckAtual { Nome = nome ?? string.Empty };
            deck.Principal.AddRange(original.Main);
            deck.Adicional.AddRange(original.Extra);
            deck.Side.AddRange(original.Side);
            deck.Iniciadoras.UnionWith(original.Iniciadoras);
            deck.Capa.AddRange(original.Pickup);
            new[] { original.Case, original.Protector, original.Field, original.Grave, original.Stand, original.Mate }.CopyTo(deck.Aparencia, 0);
            contexto = new ContextoDoJogo(artes) { Arquivo = nome ?? string.Empty };
            var listas = banco.Listas();
            var editor = new EditorDeck(deck, banco, Tela.pecas.Layout.regras, listas.First(l => l.Id == DeckNaLista.Regiao), contexto.Traduzir);
            Encaixar();
            Tela.Novo = nome == null;
            Tela.Abrir(editor, banco.Consulta, banco, listas, contexto, deck.Todas.FirstOrDefault());
            cartas = deck.Todas.Count();
            editor.Mudou += Som;
            Conta.Mudou -= ContaMudou;
            Conta.Mudou += ContaMudou;
            proximoRascunho = Time.unscaledTime + EsperaDoRascunho;
            Pronta = true;
            var depois = aoAbrir;
            aoAbrir = null;
            if (depois != null)
                depois();
            else
                OferecerRascunho();
        }

        void Som()
        {
            var agora = Tela.Editor.Deck.Todas.Count();
            if (agora != cartas)
                AudioManager.PlaySE(agora > cartas ? "SE_DECK_PLUS" : "SE_DECK_MINUS");
            cartas = agora;
        }

        void ContaMudou()
        {
            contexto.Esquecer();
            if (Pronta)
                Tela.Pintar();
        }

        // O palco fica inteiro no meio e a barra cola no topo, em qualquer proporcao de tela.
        void Encaixar()
        {
            var rect = ((RectTransform)Tela.transform).rect.size;
            if (rect == tamanho || rect.x <= 0f)
                return;
            tamanho = rect;
            var escala = Vector3.one * Mathf.Min(rect.x / 1920f, rect.y / 1080f);
            Tela.palco.localScale = escala;
            Tela.barra.parent.localScale = escala;
        }

        // ---------------------------------------------------------------- quadro a quadro

        public override void PerFrameFunction()
        {
            if (!showing || !Pronta)
                return;
            Encaixar();
            Tela.Controles(NeedResponseInput() && !inTransition && !Program.instance.ui_.cardDetail.showing);
            if (!Pronta || Time.unscaledTime < proximoRascunho)
                return;
            proximoRascunho = Time.unscaledTime + EsperaDoRascunho;
            if (Tela.Editor.TemAlteracoes)
                GuardarRascunho();
        }

        // O foco do editor e proprio: nao ha botao do jogo para selecionar.
        public override void SelectLastSelectable() { }

        public override void OnReturn()
        {
            if (inTransition)
                return;
            if (!Pronta || !Tela.Editor.TemAlteracoes)
            {
                if (Pronta && !rascunhoOferecido)
                    ApagarRascunho(arquivo);
                AudioManager.PlaySE("SE_MENU_CANCEL");
                OnExit();
                return;
            }
            // Esc ou clicar fora fecha a pergunta e continua no editor.
            Tela.Perguntar(T("Salvar o deck?"), arquivo == null ? T("Se você não salvar, este deck não será criado.") : T("O deck [?] tem mudanças que não foram salvas.", Tela.Editor.Deck.Nome),
                (T("Sim"), () => Salvar(OnExit)),
                (T("Não"), () => { ApagarRascunho(arquivo); OnExit(); }));
        }

        public override void OnExit()
        {
            if (Program.exitOnReturn)
                Program.GameQuit();
            else
                base.OnExit();
        }

        string T(string frase, params object[] valores) => contexto.Traduzir(frase, valores.Select(v => v.ToString()).ToArray());

        // ---------------------------------------------------------------- arquivos

        /// <summary>Falso, com aviso na tela, quando nao deu para gravar. O arquivo anterior continua inteiro.</summary>
        /// <param name="depois">Chamado quando o deck estiver gravado. Sem nome, isso so acontece depois que o jogador escrever um.</param>
        public bool Salvar(Action depois = null)
        {
            var deck = Tela.Editor.Deck;
            var nome = deck.Nome;
            if (!ArquivoDeck.NomeValido(nome) && nome != arquivo)
            {
                Tela.PedirNome(() => Salvar(depois));
                return false;
            }
            var trocou = nome != arquivo;
            var soMaiusculas = trocou && string.Equals(nome, arquivo, StringComparison.OrdinalIgnoreCase);
            if (trocou && !soMaiusculas && File.Exists(Caminho(nome)))
            {
                Tela.Recado(T("Você já tem um deck com esse nome."));
                return false;
            }
            original.Main = deck.Principal.ToList();
            original.Extra = deck.Adicional.ToList();
            original.Side = deck.Side.ToList();
            original.Iniciadoras = deck.Iniciadoras.OrderBy(id => id).ToList();
            original.Pickup = deck.Capa.ToList();
            original.Case = deck.Aparencia[(int)Acessorio.Caixa];
            original.Protector = deck.Aparencia[(int)Acessorio.Protetor];
            original.Field = deck.Aparencia[(int)Acessorio.Campo];
            original.Grave = deck.Aparencia[(int)Acessorio.Cemiterio];
            original.Stand = deck.Aparencia[(int)Acessorio.Pedestal];
            original.Mate = deck.Aparencia[(int)Acessorio.Colega];
            if (!original.Save(nome, DateTime.Now))
            {
                Tela.Recado(T("Não foi possível salvar. O arquivo anterior continua como estava."));
                return false;
            }
            ApagarRascunho(arquivo);
            contexto.EsquecerDecks();
            if (trocou)
                Trocar(arquivo, nome, soMaiusculas);
            Tela.Editor.MarcarSalvo();
            Tela.Recado(T("Deck salvo."));
            depois?.Invoke();
            return true;
        }

        // O novo ja esta gravado: uma falha daqui em diante deixa no maximo uma copia com o nome antigo.
        void Trocar(string de, string para, bool soMaiusculas)
        {
            try
            {
                if (de == null)
                    Tela.Novo = novo = false;
                else if (soMaiusculas)
                    File.Move(Caminho(de), Caminho(para));
                else
                    File.Delete(Caminho(de));
                if (de != null)
                    DiarioDuelos.Renomear(RegistroDuelo.ArquivoDosDuelos, de, para);
            }
            catch (Exception erro) when (erro is IOException || erro is UnauthorizedAccessException)
            {
                Debug.LogWarning("[Editor] trocar nome: " + erro.Message);
            }
            arquivo = contexto.Arquivo = para;
            // Mudar o nome de um deck que so foi aberto para editar nao troca o deck em uso.
            if (de == null || pedido == null || Config.Get("DeckInUse", string.Empty) == de)
                Config.Set("DeckInUse", para);
            if (pedido != null)
                pedido = para;
            Config.Save();
        }

        public void GuardarRascunho()
        {
            try
            {
                var caminho = CaminhoDoRascunho(arquivo);
                Directory.CreateDirectory(Path.GetDirectoryName(caminho));
                RascunhoDeck.De(Tela.Editor.Deck, arquivo).Gravar(caminho);
            }
            catch (Exception erro) when (erro is IOException || erro is UnauthorizedAccessException)
            {
                Debug.LogWarning("[Editor] rascunho: " + erro.Message);
            }
        }

        internal static void ApagarRascunho(string nome)
        {
            try
            {
                File.Delete(CaminhoDoRascunho(nome));
            }
            catch (Exception erro) when (erro is IOException || erro is UnauthorizedAccessException)
            {
                // Sem a pasta nao ha rascunho; preso por outro programa, ele so volta a ser oferecido.
            }
        }

        void OferecerRascunho()
        {
            rascunhoOferecido = false;
            var rascunho = RascunhoDeck.Ler(CaminhoDoRascunho(arquivo));
            if (rascunho == null)
                return;
            var qual = arquivo;
            rascunhoOferecido = true;
            Tela.Perguntar(T("Recuperar o rascunho?"), T(qual == null ? "O jogo fechou em [?] com um deck novo que não foi salvo." : "O jogo fechou em [?] com mudanças neste deck que não foram salvas.", rascunho.quando.ToString("dd/MM/yyyy HH:mm")),
                (T("Recuperar"), () =>
                {
                    rascunhoOferecido = false;
                    Tela.Editor.Trocar(rascunho.principal, rascunho.adicional, rascunho.side);
                    foreach (var id in rascunho.iniciadoras.Where(id => !Tela.Editor.Iniciadora(id)).Concat(Tela.Editor.Deck.Iniciadoras.Except(rascunho.iniciadoras)).ToList())
                        Tela.Editor.AlternarIniciadora(id);
                    foreach (var id in Tela.Editor.Deck.Capa.Concat(rascunho.capa).ToList())
                        Tela.Editor.AlternarCapa(id);
                    for (var i = 0; i < rascunho.aparencia.Count && i < Tela.Editor.Deck.Aparencia.Length; i++)
                        Tela.Editor.Vestir((Acessorio)i, rascunho.aparencia[i]);
                    if (ArquivoDeck.NomeValido(rascunho.nome) && !Tela.NomeOcupado(rascunho.nome))
                        Tela.Editor.Renomear(rascunho.nome);
                }),
                (T("Descartar"), () =>
                {
                    rascunhoOferecido = false;
                    ApagarRascunho(qual);
                }));
        }

        public void Importar(string caminho)
        {
            ArquivoDeck.Lido lido;
            try
            {
                lido = ArquivoDeck.Ler(File.ReadAllText(caminho), banco);
            }
            catch (Exception erro) when (erro is IOException || erro is UnauthorizedAccessException)
            {
                Tela.Recado(T("Não foi possível abrir o arquivo."));
                return;
            }
            Receber(lido, Path.GetFileNameWithoutExtension(caminho));
        }

        IEnumerator ImportarTexto(string texto)
        {
            var nomes = banco.Nomes();
            while (!nomes.IsCompleted)
                yield return null;
            if (!Pronta)
                yield break;
            if (nomes.IsFaulted)
            {
                Debug.LogException(nomes.Exception);
                Tela.Recado(T("Não foi possível ler as cartas do jogo."));
                yield break;
            }
            Receber(DeLink(texto) ?? ArquivoDeck.LerTexto(texto, banco, nome => nomes.Result.TryGetValue(ArquivoDeck.Chave(nome), out var id) ? id : 0), null);
        }

        /// <summary>Endereco de deck compartilhado (ygotype=deck). O deck esta inteiro no proprio endereco: nada e baixado.</summary>
        ArquivoDeck.Lido DeLink(string texto)
        {
            if (!EhLink(texto))
                return null;
            try
            {
                return ArquivoDeck.Ler(DeckShareURL.UriToDeck(new Uri(texto.Trim())).GetYDK(), banco);
            }
            catch (Exception erro)
            {
                Debug.LogWarning("[Editor] endereco de deck: " + erro.Message);
                return null;
            }
        }

        static bool EhLink(string texto) => texto.Contains("ygotype=deck") && Uri.IsWellFormedUriString(texto.Trim(), UriKind.Absolute);

        /// <summary>Abre a janela da lista. Se o que esta copiado ja e um deck, ele vem no campo.</summary>
        public void PedirLista()
        {
            _ = banco.Nomes();
            var copiado = GUIUtility.systemCopyBuffer ?? string.Empty;
            Tela.PedirLista(copiado.Contains("#main") || copiado.Contains("ydke://") || EhLink(copiado) ? copiado : string.Empty);
        }

        string NomeLivre(string nome)
        {
            if (!ArquivoDeck.NomeValido(nome))
                return string.Empty;
            var livre = nome;
            for (var i = 2; Tela.NomeOcupado(livre); i++)
                livre = $"{nome} ({i})";
            return ArquivoDeck.NomeValido(livre) ? livre : string.Empty;
        }

        void Receber(ArquivoDeck.Lido lido, string nome)
        {
            if (lido == null || lido.Total + lido.Desconhecidos.Count + lido.NaoAchadas.Count == 0)
            {
                Tela.Recado(T(nome != null ? "Este arquivo não tem cartas de deck." : "Este texto não tem cartas de deck."));
                return;
            }
            if (lido.Total == 0)
            {
                Tela.Perguntar(T("Nenhuma carta encontrada"), string.Join("\n", lido.NaoAchadas.Concat(lido.Desconhecidos.Distinct().Select(id => id.ToString()))), (T("Entendi"), null));
                return;
            }
            if (arquivo == null && Tela.Editor.Deck.Nome.Length == 0)
                Tela.Editor.Renomear(NomeLivre((lido.Nome ?? nome ?? string.Empty).Trim()));
            Tela.Editor.Trocar(lido.Principal, lido.Adicional, lido.Side);
            var avisos = new List<string>();
            if (lido.Desconhecidos.Count > 0)
                avisos.Add(T("Ficaram de fora [?] códigos que o jogo não conhece: [?].", lido.Desconhecidos.Count, string.Join(", ", lido.Desconhecidos.Distinct())));
            if (lido.Trocadas.Count > 0)
                avisos.Add(T("Estavam na parte errada e foram corrigidas: [?].", string.Join(", ", lido.Trocadas.Distinct().Select(id => banco.De(id).Nome))));
            if (lido.NaoAchadas.Count > 0)
                avisos.Add(T("Não encontrei [?] linhas da lista:", lido.NaoAchadas.Count) + "\n" + string.Join("\n", lido.NaoAchadas));
            var feito = arquivo == null ? T("[?] cartas importadas.", lido.Total) : T("[?] cartas importadas. Ctrl+Z traz o deck anterior de volta.", lido.Total);
            if (avisos.Count == 0)
                Tela.Recado(feito);
            else
                Tela.Perguntar(T("Deck importado com avisos"), feito + "\n\n" + string.Join("\n\n", avisos), (T("Entendi"), null));
        }

        public void Exportar(string caminho)
        {
            try
            {
                ArquivoDeck.Gravar(caminho, ArquivoDeck.Ydk(Tela.Editor.Deck));
                Tela.Recado(T("Deck exportado."));
            }
            catch (Exception erro) when (erro is IOException || erro is UnauthorizedAccessException)
            {
                Tela.Recado(T("Não foi possível gravar nesse lugar."));
            }
        }

        // ---------------------------------------------------------------- pedidos da tela

        void Atender(string acao, int id)
        {
            switch (acao)
            {
                case "voltar": OnReturn(); break;
                case "salvar": Salvar(); break;
                case "lista": DeckNaLista.Regiao = Tela.Editor.Lista.Id; break;
                case "aparencia": AbrirAparencia(); break;
                case "excluir": Excluir(); break;
                case "importar_lista": PedirLista(); break;
                case "importar":
                    StandaloneFileBrowser.OpenFilePanelAsync(T("Importar .ydk"), string.Empty, Ydk, false, caminhos =>
                    {
                        if (Pronta && caminhos != null && caminhos.Length > 0 && !string.IsNullOrEmpty(caminhos[0]))
                            Importar(caminhos[0]);
                    });
                    break;
                case "exportar":
                    StandaloneFileBrowser.SaveFilePanelAsync(T("Exportar .ydk"), string.Empty, Tela.Editor.Deck.Nome, Ydk, caminho =>
                    {
                        if (Pronta && !string.IsNullOrEmpty(caminho))
                            Exportar(caminho);
                    });
                    break;
                case "verso_do_deck": StartCoroutine(LerVersoDoDeck()); break;
                case "exportar_selecao":
                    StandaloneFileBrowser.SaveFilePanelAsync(T("Exportar YDK"), string.Empty, NomeParaExportar(string.Empty), Ydk, caminho =>
                    {
                        if (Pronta && !string.IsNullOrEmpty(caminho))
                            ExportarSelecao(caminho);
                    });
                    break;
                case "exportar_pdf":
                    StandaloneFileBrowser.SaveFilePanelAsync(T("Gerar PDF"), string.Empty, NomeParaExportar("_Cartas"), new[] { new ExtensionFilter("PDF", "pdf") }, caminho =>
                    {
                        if (Pronta && !string.IsNullOrEmpty(caminho))
                            _ = ExportarPdf(caminho);
                    });
                    break;
                case "copiar_lista":
                    GUIUtility.systemCopyBuffer = ArquivoDeck.Lista(Tela.Editor.Deck, banco, Tela.Editor.NomeDa);
                    Tela.Recado(T("Lista copiada."));
                    break;
                case var a when a.StartsWith("desmontar:"): Desmontar(id, Depois(a)); break;
                case var a when a.StartsWith("fabricar:"): Fabricar(new[] { (id, 1) }, Depois(a)); break;
                case var a when a.StartsWith("melhorar:"): Melhorar(id, Depois(a)); break;
                case "ampliar": Ampliar(id); break;
                case "boosters": IrParaLoja(id); break;
                case "excedentes": Excedentes(); break;
                case "fabricar_faltam": Fabricar(Faltam().Where(f => f.Item1 == id).ToArray()); break;
                case "fabricar_tudo": Fabricar(Faltam()); break;
            }
        }

        void AbrirAparencia()
        {
            if (Tela.Editor.TemAlteracoes)
                GuardarRascunho();
            deFora = true;
            recebidas = Colecao.Recebidas;
            Program.instance.appearance.SwitchCondition(Appearance.Condition.DeckEditor);
            Program.instance.ShiftToServant(Program.instance.appearance);
        }

        void Excluir()
        {
            if (arquivo == null)
                return;
            Tela.Perguntar(T("Excluir o deck?"), T("O deck [?] será apagado. Não dá para desfazer.", arquivo), (T("Excluir"), () =>
            {
                if (PastaDeDecks.Excluir(new[] { arquivo }) > 0)
                    OnExit();
                else
                    Tela.Recado(T("Não foi possível excluir o deck."));
            }), (T("Cancelar"), null));
        }

        void Ampliar(int id)
        {
            var carta = CardsManager.Get(id);
            if (banco.De(id) == null)
                return;
            var vizinhas = Tela.ZonaSelecionada.HasValue ? Tela.Editor.Deck.Da(Tela.ZonaSelecionada.Value).Where(c => banco.De(c) != null).Distinct().ToList() : Tela.Achadas.Select(c => c.Id).Distinct().ToList();
            if (!vizinhas.Contains(id))
                vizinhas = new List<int> { id };
            Program.instance.ui_.cardDetail.Show(carta, null, null, vizinhas, vizinhas.IndexOf(id));
        }

        (int, int)[] Faltam() => Tela.Editor.Validar(Tela.Editor.Lista, contexto).Where(p => p.Tipo == TipoProblema.FaltaNaColecao).Select(p => (banco.De(p.CartaId)?.Raiz ?? p.CartaId, p.Quantidade)).ToArray();

        // "fabricar:ultra" pede a Ultra Rara.
        EconomiaCartas.Raridade Depois(string acao) => Tela.pecas.Economia.De(acao.Substring(acao.IndexOf(':') + 1));

        void Melhorar(int id, EconomiaCartas.Raridade raridade)
        {
            if (Oficina.Melhorar(id, raridade))
                Tela.Recado(T("[?] agora é [?].", banco.De(id).Nome, raridade.nome));
        }

        /// <param name="raridade">Nula fabrica em comum, a raridade que toda carta aceita.</param>
        void Fabricar((int id, int quantas)[] pedido, EconomiaCartas.Raridade raridade = null)
        {
            raridade ??= Tela.pecas.Economia.De(Oficina.Comum);
            var completo = pedido.Where(x => banco.De(x.id) != null).Select(x => (x.id, x.quantas, raridade)).ToList();
            if (completo.Count == 0)
                return;
            // A copia a mais viraria essencia por menos do que custa fabricar.
            var cheia = completo.GroupBy(x => x.id).FirstOrDefault(g => Colecao.TenhoArte(g.Key) + g.Sum(x => x.quantas) > Boosters.MaximoDeCopias);
            if (cheia != null)
            {
                Tela.Recado(T("[?] já está no máximo de [?] cópias.", banco.De(cheia.Key).Nome, Boosters.MaximoDeCopias));
                return;
            }
            foreach (var g in completo.GroupBy(x => x.raridade))
            {
                var falta = g.Sum(x => x.quantas) * g.Key.fabricar - Oficina.Essencias(g.Key.id);
                if (falta > 0)
                {
                    OndeConseguir(completo[0].id, T("Faltam [?] essências [?].", falta, g.Key.nome));
                    return;
                }
            }
            void Fazer()
            {
                if (Oficina.Fabricar(completo))
                    Tela.Recado(completo.Count == 1 ? T("Fabricada: [?].", banco.De(completo[0].id).Nome) : T("[?] cópias fabricadas.", completo.Sum(x => x.quantas)));
            }
            var avisos = completo.Where(x => Tela.Editor.Limite(x.id) == 0).Select(x => T("[?] está proibida nesta lista.", banco.De(x.id).Nome))
                .Concat(completo.Where(x => contexto.Copias(banco.De(x.id).Raiz) >= Boosters.MaximoDeCopias).Select(x => T("Você já tem [?] cópias de [?].", contexto.Copias(banco.De(x.id).Raiz), banco.De(x.id).Nome))).ToList();
            if (avisos.Count == 0)
                Fazer();
            else
                Tela.Perguntar(T("Fabricar mesmo assim?"), string.Join("\n", avisos), (T("Fabricar"), Fazer), (T("Cancelar"), null));
        }

        /// <summary>Sem essencia, o caminho e a loja, ja no booster em que a carta sai.</summary>
        void OndeConseguir(int id, string motivo)
        {
            Tela.Perguntar(T("Onde conseguir [?]", banco.De(id).Nome), motivo + "\n\n" + T("Desmonte cartas que não usa ou abra um booster em que ela sai."),
                (T("Ver nos boosters"), () => IrParaLoja(id)), (T("Agora não"), null));
        }

        void IrParaLoja(int id)
        {
            if (Colecao.Onde(id).Count == 0)
            {
                Tela.Recado(T("Esta carta não sai em nenhum booster."));
                return;
            }
            if (Tela.Editor.TemAlteracoes)
                GuardarRascunho();
            deFora = true;
            recebidas = Colecao.Recebidas;
            Program.instance.loja.AbrirPelaCarta(id);
        }

        void Desmontar(int id, EconomiaCartas.Raridade raridade)
        {
            var carta = banco.De(id);
            if (carta == null)
                return;
            if (contexto.Favorita(carta.Raiz))
            {
                Tela.Recado(T("[?] é favorita. Tire das favoritas para desmontar.", carta.Nome));
                return;
            }
            var sobram = contexto.Copias(carta.Raiz) - 1;
            var texto = T("Você recebe [?] essências [?] e fica com [?] cópias.", raridade.desmontar, raridade.nome, sobram);
            var decks = Oficina.DecksQueUsam(carta.Raiz, sobram).Where(d => d != arquivo).ToList();
            if (Tela.Editor.Contar(id) > sobram)
                texto += "\n\n" + T("Este deck usa essa cópia.");
            if (decks.Count > 0)
                texto += "\n\n" + T("Também é usada em: [?].", string.Join(", ", decks));
            Tela.Perguntar(T("Desmontar [?]?", carta.Nome), texto, (T("Desmontar [?]", raridade.nome), () =>
            {
                if (Oficina.Desmontar(new[] { (id, 1, raridade) }))
                    Tela.Recado(T("+[?] essências [?].", raridade.desmontar, raridade.nome));
            }), (T("Cancelar"), null));
            Tela.EnterConfirma();
        }

        void Excedentes()
        {
            var lista = Oficina.Excedentes(contexto.Favorita).Where(x => banco.De(x.id) != null).Select(x => (x.id, x.quantas, raridade: Tela.pecas.Economia.De(x.raridade))).ToList();
            if (lista.Count == 0)
            {
                Tela.Recado(T("Nenhuma carta passa de [?] cópias.", Boosters.MaximoDeCopias));
                return;
            }
            var ganho = string.Join("\n", lista.GroupBy(x => x.raridade).OrderBy(g => g.Key.Ordem).Select(g => T("+[?] essências [?]", g.Sum(x => x.quantas) * g.Key.desmontar, g.Key.nome)));
            var nomes = string.Join("\n", lista.Select(x => $"{x.quantas}x {banco.De(x.id).Nome}"));
            Tela.Perguntar(T("Desmontar [?] cópias excedentes?", lista.Sum(x => x.quantas)), ganho + "\n\n" + nomes, (T("Desmontar"), () =>
            {
                if (Oficina.Desmontar(lista))
                    Tela.Recado(T("Excedentes desmontados."));
            }), (T("Cancelar"), null));
            Tela.EnterConfirma();
        }
    }
}
