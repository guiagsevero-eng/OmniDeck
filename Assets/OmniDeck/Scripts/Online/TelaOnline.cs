using System;
using System.Collections.Generic;
using System.Linq;
using DG.Tweening;
using MDPro3;
using MDPro3.UI;
using OmniDeck.Economia;
using OmniDeck.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace OmniDeck.Online
{
    /// <summary>OmniDeck Online: salas ao vivo, criar, entrar por codigo, assistir, voltar ao duelo e historico.</summary>
    public class TelaOnline : TelaBase
    {
        const int Colunas = 2, Linhas = 4, LinhasDoHistorico = 8;
        static readonly Color Bom = new Color(0.45f, 0.95f, 0.6f), Ruim = new Color(1f, 0.5f, 0.5f), Neutro = new Color(0.72f, 0.78f, 0.87f);

        protected override string Titulo => "OmniDeck Online";
        protected override IReadOnlyList<string> Abas => new[] { "Salas", "Histórico" };
        protected override bool MostraSaldo => false;

        enum Modo { Todos, Simples, Duplas }
        enum Ordem { Novas, Nome, Vagas }

        readonly RegrasDaSala regras = new RegrasDaSala();
        string busca = string.Empty, senhaDigitada = string.Empty, codigoDigitado = string.Empty, assinatura, entrandoEm;
        bool soComVaga, entrando, mudou, assistindo;
        Modo modo;
        Ordem ordem;
        RectTransform vivo;
        TextMeshProUGUI avisoDaCamada;
        float proxima;

        /// <summary>Salas que passam pelos filtros, na ordem da tela.</summary>
        public List<SalaNaLista> Visiveis
        {
            get
            {
                var lista = Nuvem.Salas.Values.Where(s => (modo == Modo.Todos || s.duplas == (modo == Modo.Duplas)) && (!soComVaga || s.TemVaga)
                    && (busca.Length == 0 || s.nome.IndexOf(busca, StringComparison.CurrentCultureIgnoreCase) >= 0 || s.dono.IndexOf(busca, StringComparison.CurrentCultureIgnoreCase) >= 0));
                return (ordem switch
                {
                    Ordem.Nome => lista.OrderBy(s => s.nome, StringComparer.CurrentCultureIgnoreCase),
                    Ordem.Vagas => lista.OrderByDescending(s => s.TemVaga).ThenByDescending(s => s.criada),
                    _ => lista.OrderByDescending(s => s.criada)
                }).ToList();
            }
        }

        public override void Initialize()
        {
            base.Initialize();
            Nuvem.Mudou += () => mudou = true;
            Nuvem.NaoEntrou += Recusou;
            gameObject.AddComponent<FaixaOnline>();
        }

        protected override void ApplyShowArrangement(int preDepth)
        {
            entrando = false;
            FecharCamada();
            Nuvem.AbrirPraca();
            base.ApplyShowArrangement(preDepth);
            if (aba == 1)
                Nuvem.PedirHistorico();
        }

        protected override void ApplyHideArrangement(int preDepth)
        {
            base.ApplyHideArrangement(preDepth);
            Nuvem.FecharPraca();
        }

        public override void OnReturn()
        {
            if (entrando && camada != null)
            {
                Nuvem.Sair();
                entrando = false;
            }
            base.OnReturn();
        }

        protected override void MontarPagina()
        {
            if (aba == 0)
            {
                Kit.Campo(pagina, "Busca", 0f, 0f, 420f, 60f, busca, InterString.Get("Buscar sala ou jogador"), t => { busca = t.Trim(); folha = 0; assinatura = null; mudou = true; proxima = 0f; });
                Escolha(pagina, "Modo", 436f, 0f, 256f, new[] { "Todos os modos", "1 contra 1", "Duplas" }, () => (int)modo, i => modo = (Modo)i, true);
                Escolha(pagina, "Vaga", 708f, 0f, 256f, new[] { "Todas as salas", "Com vaga" }, () => soComVaga ? 1 : 0, i => soComVaga = i == 1, true);
                Escolha(pagina, "Ordem", 980f, 0f, 280f, new[] { "Mais novas", "Por nome", "Com vaga primeiro" }, () => (int)ordem, i => ordem = (Ordem)i, true);
                Kit.BotaoTexto(palco, "Outros", 120f, 924f, 320f, 60f, InterString.Get("Outros servidores"), () => Program.instance.ShiftToServant(Program.instance.online));
            }
            else
                Nuvem.PedirHistorico();
            vivo = null;
            assinatura = null;
            Refazer();
        }

        // Botao que passa para a proxima opcao a cada clique.
        void Escolha(Transform pai, string nome, float x, float y, float w, string[] opcoes, Func<int> qual, Action<int> mudar, bool filtra = false, Action depois = null)
        {
            TextMeshProUGUI rotulo = null;
            var botao = Kit.BotaoTexto(pai, nome, x, y, w, 60f, InterString.Get(opcoes[qual()]), () =>
            {
                mudar((qual() + 1) % opcoes.Length);
                rotulo.text = InterString.Get(opcoes[qual()]);
                if (filtra)
                {
                    folha = 0;
                    Refazer();
                }
                depois?.Invoke();
            });
            rotulo = botao.GetComponentInChildren<TextMeshProUGUI>();
        }

        public override void PerFrameFunction()
        {
            base.PerFrameFunction();
            // Trocar um botao debaixo do clique perderia o clique.
            if (showing && mudou && Time.unscaledTime >= proxima && Mouse.current?.leftButton.isPressed != true)
            {
                proxima = Time.unscaledTime + 0.5f;
                mudou = false;
                Refazer();
            }
        }

        public override void Virar(int passo)
        {
            if (folhas < 2 || camada != null)
                return;
            folha = (folha + passo + folhas) % folhas;
            Refazer();
        }

        /// <summary>O que muda sozinho: cabecalho, acoes, salas. O campo de busca fica fora para nao perder a digitacao.</summary>
        void Refazer()
        {
            var salas = aba == 0 ? Visiveis : null;
            var nova = string.Join("|", aba, folha, Nuvem.Estado, Nuvem.Jogadores, Nuvem.Nome, Nuvem.Foto, Nuvem.Retomar, Nuvem.Salas.Count, Nuvem.Historico?.Count,
                salas == null ? null : string.Join(";", salas.Select(s => $"{s.codigo}{s.dono}{s.estado}{s.plateia}{string.Join(",", s.jogadores)}")));
            if (nova == assinatura && vivo != null)
                return;
            assinatura = nova;
            var foco = EventSystem.current.currentSelectedGameObject;
            var nome = vivo != null && foco != null && foco.transform.IsChildOf(vivo) ? foco.name : null;
            var primeira = vivo == null;
            if (!primeira)
                Destruir(vivo.gameObject);
            vivo = Kit.Caixa(palco, "Vivo", 0f, 0f, 1920f, 1080f);
            if (camada != null)
                vivo.SetSiblingIndex(camada.GetSiblingIndex());

            MontarCabecalho();
            var ligada = Nuvem.Estado == EstadoPraca.Ligada;
            if (ligada)
            {
                Kit.BotaoTexto(vivo, "Criar", 120f, 330f, 320f, 76f, InterString.Get("Criar sala"), AbrirCriar, true);
                Kit.BotaoTexto(vivo, "Codigo", 120f, 420f, 320f, 68f, InterString.Get("Entrar com código"), () => AbrirCodigo(null));
                if (Nuvem.Retomar != null)
                    Kit.BotaoTexto(vivo, "Retomar", 120f, 502f, 320f, 68f, InterString.Get("Voltar ao duelo"), () => Entrar(Nuvem.Retomar), true);
            }
            var lista = Kit.Caixa(vivo, "Lista", X, Y + (aba == 0 ? 80f : 0f), L, 770f);
            var total = 0;
            if (!ligada)
                MontarEstado(lista);
            else if (aba == 0)
                total = MontarSalas(lista, salas);
            else
                total = MontarHistorico(lista);
            if (total > 1)
            {
                Seta(vivo, "Anterior", X + L / 2f - 190f, 1000f, -1);
                Kit.Texto(vivo, "Folha", X + L / 2f - 110f, 1000f, 220f, 56f, $"{folha + 1} / {total}", 28f, HorizontalAlignmentOptions.Center);
                Seta(vivo, "Proxima", X + L / 2f + 122f, 1000f, 1);
            }
            if (primeira)
            {
                var grupo = lista.gameObject.AddComponent<CanvasGroup>();
                grupo.alpha = 0f;
                grupo.DOFade(1f, 0.25f).SetUpdate(true).SetLink(lista.gameObject);
            }
            var alvo = nome == null ? null : Botoes.FirstOrDefault(b => b.name == nome) ?? Botoes.FirstOrDefault();
            if (alvo != null)
                EventSystem.current.SetSelectedGameObject(alvo.gameObject);
        }

        void MontarCabecalho()
        {
            var ligada = Nuvem.Estado == EstadoPraca.Ligada;
            Kit.Painel(vivo, "Situacao", 1130f, 30f, 300f, 60f);
            Kit.Imagem(vivo, "Sinal", 1150f, 50f, 20f, 20f, Kit.Disco, ligada ? Bom : Nuvem.Estado == EstadoPraca.Ligando ? Kit.Dourado : Ruim);
            Kit.Texto(vivo, "Situacao", 1184f, 30f, 232f, 60f, ligada ? InterString.Get("[?] online", Nuvem.Jogadores.ToString("N0"))
                : InterString.Get(Nuvem.Estado == EstadoPraca.Ligando ? "Conectando..." : "Desconectado"), 26f);
            if (!ligada)
                return;
            Kit.Painel(vivo, "Eu", 1446f, 30f, 354f, 60f);
            Rosto(vivo, 1452f, 34f, 52f, Nuvem.Foto);
            Kit.Texto(vivo, "MeuNome", 1516f, 30f, 272f, 60f, Nuvem.Nome, 27f, HorizontalAlignmentOptions.Left, true, Kit.Dourado).richText = false;
        }

        void Rosto(Transform pai, float x, float y, float lado, int foto)
        {
            if (Cosmeticos.TipoDe(foto) != Items.ItemType.Face)
                foto = Perfil.PerfilDoJogador.Fotos[0].id;
            ImagemDeItem(pai, x, y, lado, lado, foto);
        }

        void MontarEstado(Transform pai)
        {
            var (texto, botao, acao) = Nuvem.Estado switch
            {
                EstadoPraca.SemConta => (Nuvem.Dizer("conta"), Nuvem.PeloDiscord ? "Trocar de conta" : "Tentar agora", Nuvem.PeloDiscord ? (Action)Acesso.SaidaDaConta.Perguntar : Nuvem.AbrirPraca),
                EstadoPraca.SemConexao => (InterString.Get("Sem conexão com o servidor. Tentando de novo..."), "Tentar agora", Nuvem.AbrirPraca),
                EstadoPraca.Recusada => (Nuvem.Recusa, "Tentar agora", Nuvem.AbrirPraca),
                _ => (InterString.Get("Conectando ao servidor..."), null, null)
            };
            Kit.Texto(pai, "Estado", 130f, 230f, 1000f, 100f, texto, 34f, HorizontalAlignmentOptions.Center);
            if (botao != null)
                Kit.BotaoTexto(pai, "Tentar", 460f, 350f, 340f, 76f, InterString.Get(botao), acao, true);
        }

        #region Salas

        int MontarSalas(Transform pai, List<SalaNaLista> salas)
        {
            const float w = 622f, h = 176f;
            if (salas.Count == 0)
            {
                Kit.Texto(pai, "Vazio", 130f, 250f, 1000f, 100f, InterString.Get(Nuvem.Salas.Count == 0 ? "Nenhuma sala aberta agora. Crie a primeira." : "Nenhuma sala combina com a busca."), 34f, HorizontalAlignmentOptions.Center);
                return folhas = 1;
            }
            folhas = (salas.Count - 1) / (Colunas * Linhas) + 1;
            folha = Mathf.Clamp(folha, 0, folhas - 1);
            var i = 0;
            foreach (var s in salas.Skip(folha * Colunas * Linhas).Take(Colunas * Linhas))
            {
                var c = Kit.Painel(pai, "Sala_" + s.codigo, i % Colunas * (w + 16f), i / Colunas * (h + 14f), w, h);
                Rosto(c, 16f, 16f, 96f, s.foto);
                Kit.Texto(c, "Nome", 128f, 12f, 330f, 40f, s.nome, 28f, HorizontalAlignmentOptions.Left, true).richText = false;
                Kit.Texto(c, "Dono", 128f, 50f, 330f, 30f, InterString.Get("por [?]", s.dono), 22f, HorizontalAlignmentOptions.Left, false, Neutro).richText = false;
                Kit.Texto(c, "Regras", 128f, 82f, 330f, 30f, string.Join("  ·  ", InterString.Get(s.duplas ? "Duplas" : "1 contra 1"), NomeDaLista(s.lista), s.vida.ToString("N0") + " LP"), 21f, HorizontalAlignmentOptions.Left, false, Neutro);
                Kit.Texto(c, "Estado", 16f, 124f, 300f, 36f, InterString.Get(s.Esperando ? "Esperando" : "Em duelo") + $"  {s.jogadores.Length}/{s.lugares}", 24f, HorizontalAlignmentOptions.Left, true, s.TemVaga ? Bom : s.Esperando ? Kit.Dourado : Ruim);
                Kit.Texto(c, "Tempo", 320f, 124f, 138f, 36f, Minutos(s.tempo), 21f, HorizontalAlignmentOptions.Right, false, Neutro);
                if (s.acesso == "senha")
                    Kit.Texto(c, "Senha", 470f, 124f, 136f, 36f, InterString.Get("Com senha"), 21f, HorizontalAlignmentOptions.Center, false, Kit.Dourado);
                var y = 16f;
                if (s.TemVaga)
                {
                    Kit.BotaoTexto(c, "Entrar_" + s.codigo, 470f, y, 136f, 50f, InterString.Get("Entrar na sala"), () => Escolher(s, false), true);
                    y += 56f;
                }
                if (s.TemPlateia)
                    Kit.BotaoTexto(c, "Assistir_" + s.codigo, 470f, y, 136f, 50f, InterString.Get("Assistir"), () => Escolher(s, true));
                i++;
            }
            return folhas;
        }

        static string NomeDaLista(string lista) => lista switch { "ALL" => InterString.Get("Sem lista"), "MD" => "Master Duel", _ => lista };
        static string Minutos(int segundos) => segundos == 0 ? InterString.Get("Sem limite") : InterString.Get("[?] min", (segundos / 60f).ToString("0.#"));

        void Escolher(SalaNaLista s, bool assistir)
        {
            if (s.acesso == "senha")
                PedirSenha(s.codigo, assistir, null);
            else
                Entrar(s.codigo, null, assistir);
        }

        void Entrar(string codigo, string senha = null, bool assistir = false)
        {
            if (codigo == null || entrando)
                return;
            (entrando, entrandoEm, assistindo) = (true, codigo, assistir);
            var janela = AbrirCamada(720f, 260f);
            Kit.Texto(janela, "Texto", 40f, 40f, 640f, 90f, InterString.Get("Entrando na sala..."), 34f, HorizontalAlignmentOptions.Center, true);
            Kit.BotaoTexto(janela, "Cancelar", 230f, 160f, 260f, 68f, InterString.Get("Cancelar"), OnReturn);
            FocarCamada();
            Nuvem.Entrar(codigo, senha, assistir);
        }

        void Recusou(string motivo)
        {
            if (!entrando)
                return;
            entrando = false;
            if (!showing)
                return;
            if (motivo == "senha")
            {
                PedirSenha(entrandoEm, assistindo, senhaDigitada.Length > 0 ? Nuvem.Dizer(motivo) : string.Empty);
                return;
            }
            FecharCamada();
            MessageManager.Toast(Nuvem.Dizer(motivo));
        }

        void PedirSenha(string codigo, bool assistir, string aviso)
        {
            senhaDigitada = string.Empty;
            var janela = AbrirCamada(760f, 360f);
            Kit.Texto(janela, "Titulo", 40f, 28f, 680f, 50f, InterString.Get("Esta sala tem senha"), 34f, HorizontalAlignmentOptions.Left, true);
            var campo = Kit.Campo(janela, "Senha", 40f, 100f, 680f, 68f, string.Empty, InterString.Get("Senha da sala"), t => senhaDigitada = t);
            campo.contentType = TMP_InputField.ContentType.Password;
            campo.onSubmit.AddListener(_ => Entrar(codigo, senhaDigitada, assistir));
            Kit.Texto(janela, "Aviso", 40f, 180f, 680f, 44f, aviso ?? string.Empty, 24f, HorizontalAlignmentOptions.Left, false, Ruim);
            Kit.BotaoTexto(janela, "Entrar", 390f, 254f, 330f, 72f, InterString.Get("Entrar na sala"), () => Entrar(codigo, senhaDigitada, assistir), true);
            Kit.BotaoTexto(janela, "Cancelar", 40f, 254f, 330f, 72f, InterString.Get("Cancelar"), OnReturn);
            FocarCamada("Entrar");
            campo.ActivateInputField();
        }

        void AbrirCodigo(string aviso)
        {
            codigoDigitado = string.Empty;
            var janela = AbrirCamada(760f, 360f);
            Kit.Texto(janela, "Titulo", 40f, 28f, 680f, 50f, InterString.Get("Entrar com código"), 34f, HorizontalAlignmentOptions.Left, true);
            var campo = Kit.Campo(janela, "CodigoDaSala", 40f, 100f, 680f, 68f, string.Empty, InterString.Get("Código de 6 letras e números"), t => codigoDigitado = t);
            var texto = Kit.Texto(janela, "Aviso", 40f, 180f, 680f, 44f, aviso ?? string.Empty, 24f, HorizontalAlignmentOptions.Left, false, Ruim);
            void Ir(bool assistir)
            {
                var codigo = new string(codigoDigitado.ToUpperInvariant().Where(c => c >= 'A' && c <= 'Z' || c >= '0' && c <= '9').ToArray());
                if (codigo.Length != 6)
                    texto.text = InterString.Get("O código tem 6 letras e números.");
                else
                {
                    senhaDigitada = string.Empty;
                    Entrar(codigo, null, assistir);
                }
            }
            campo.onSubmit.AddListener(_ => Ir(false));
            Kit.BotaoTexto(janela, "Entrar", 500f, 254f, 220f, 72f, InterString.Get("Entrar na sala"), () => Ir(false), true);
            Kit.BotaoTexto(janela, "Assistir", 270f, 254f, 214f, 72f, InterString.Get("Assistir"), () => Ir(true));
            Kit.BotaoTexto(janela, "Cancelar", 40f, 254f, 214f, 72f, InterString.Get("Cancelar"), OnReturn);
            FocarCamada("Entrar");
            campo.ActivateInputField();
        }

        #endregion

        #region Criar

        static readonly string[] acessos = { "publica", "privada", "senha" }, listas = { "TCG", "OCG", "MD", "ALL" };
        static readonly int[] vidas = { 8000, 16000, 4000 }, maos = { 5, 6, 7, 4 }, tempos = { 240, 300, 480, 600, 900, 0, 120, 180 }, plateias = { 10, 20, 0, 5 }, atrasos = { 0, 30, 60 };

        public void AbrirCriar()
        {
            var janela = AbrirCamada(1100f, 790f);
            Kit.Texto(janela, "Titulo", 40f, 24f, 800f, 54f, InterString.Get("Criar sala"), 38f, HorizontalAlignmentOptions.Left, true);
            Rotulo(janela, 0, 0, "Nome da sala");
            Kit.Campo(janela, "NomeDaSala", 40f, 134f, 490f, 60f, regras.nome, InterString.Get("Sala de [?]", Nuvem.Nome), t => regras.nome = t).characterLimit = 30;
            Rotulo(janela, 1, 0, "Quem pode entrar");
            Escolha(janela, "Acesso", 570f, 134f, 490f, new[] { "Pública", "Privada, só com o código", "Pública com senha" }, () => Array.IndexOf(acessos, regras.acesso), i => regras.acesso = acessos[i], false, () => { AbrirCriar(); FocarCamada("Acesso"); });
            Numeros(janela, 0, 1, "Modo", new[] { 0, 1 }, v => InterString.Get(v == 0 ? "1 contra 1" : "Duplas"), () => regras.duplas ? 1 : 0, v => regras.duplas = v == 1);
            Rotulo(janela, 1, 1, "Lista de proibidos");
            Escolha(janela, "Lista", 570f, 244f, 490f, listas.Select(NomeDaLista).ToArray(), () => Array.IndexOf(listas, regras.lista), i => regras.lista = listas[i]);
            Numeros(janela, 0, 2, "Pontos de vida", vidas, v => v.ToString("N0"), () => regras.vida, v => regras.vida = v);
            Numeros(janela, 1, 2, "Cartas na mão inicial", maos, v => v.ToString(), () => regras.mao, v => regras.mao = v);
            Numeros(janela, 0, 3, "Tempo por turno", tempos, Minutos, () => regras.tempo, v => regras.tempo = v);
            Numeros(janela, 1, 3, "Lugares para assistir", plateias, v => v.ToString(), () => regras.plateia, v => regras.plateia = v);
            Numeros(janela, 0, 4, "Atraso para quem assiste", atrasos, v => v == 0 ? InterString.Get("Sem atraso") : InterString.Get("[?] segundos", v.ToString()), () => regras.atraso, v => regras.atraso = v);
            if (regras.acesso == "senha")
            {
                Rotulo(janela, 1, 4, "Senha da sala");
                Kit.Campo(janela, "SenhaDaSala", 570f, 574f, 490f, 60f, regras.senha, InterString.Get("De 1 a 30 letras"), t => regras.senha = t).characterLimit = 30;
            }
            avisoDaCamada = Kit.Texto(janela, "Aviso", 40f, 644f, 1020f, 40f, string.Empty, 24f, HorizontalAlignmentOptions.Left, false, Ruim);
            Kit.BotaoTexto(janela, "Cancelar", 40f, 692f, 330f, 72f, InterString.Get("Cancelar"), OnReturn);
            Kit.BotaoTexto(janela, "Confirmar", 730f, 692f, 330f, 72f, InterString.Get("Criar sala"), Criar, true);
            FocarCamada("Confirmar");
        }

        static void Rotulo(Transform janela, int coluna, int linha, string texto) =>
            Kit.Texto(janela, "Rotulo", 40f + coluna * 530f, 98f + linha * 110f, 490f, 34f, InterString.Get(texto), 23f, HorizontalAlignmentOptions.Left, false, Neutro);

        void Numeros(Transform janela, int coluna, int linha, string rotulo, int[] valores, Func<int, string> dizer, Func<int> qual, Action<int> mudar)
        {
            Rotulo(janela, coluna, linha, rotulo);
            Escolha(janela, rotulo, 40f + coluna * 530f, 134f + linha * 110f, 490f, valores.Select(dizer).ToArray(), () => Mathf.Max(0, Array.IndexOf(valores, qual())), i => mudar(valores[i]));
        }

        async void Criar()
        {
            if (entrando)
                return;
            if (regras.acesso == "senha" && regras.senha.Trim().Length == 0)
            {
                avisoDaCamada.text = InterString.Get("Escolha uma senha para a sala.");
                return;
            }
            entrando = true;
            var aviso = avisoDaCamada;
            aviso.color = Neutro;
            aviso.text = InterString.Get("Criando a sala...");
            var (codigo, erro) = await Nuvem.CriarAsync(regras);
            var desistiu = !entrando || !showing || aviso == null;
            entrando = false;
            if (desistiu)
                return;
            if (codigo != null)
            {
                Entrar(codigo);
                return;
            }
            aviso.color = Ruim;
            aviso.text = Nuvem.Dizer(erro);
        }

        #endregion

        int MontarHistorico(Transform pai)
        {
            var partidas = Nuvem.Historico;
            if (partidas == null || partidas.Count == 0)
            {
                Kit.Texto(pai, "Vazio", 130f, 330f, 1000f, 100f, InterString.Get(partidas == null ? "Buscando suas partidas..." : "Você ainda não jogou nenhuma partida online."), 34f, HorizontalAlignmentOptions.Center);
                return folhas = 1;
            }
            folhas = (partidas.Count - 1) / LinhasDoHistorico + 1;
            folha = Mathf.Clamp(folha, 0, folhas - 1);
            var i = 0;
            foreach (var p in partidas.Skip(folha * LinhasDoHistorico).Take(LinhasDoHistorico))
            {
                var c = Kit.Painel(pai, "Partida" + i, 0f, i * 102f, L, 92f);
                Kit.Texto(c, "Resultado", 24f, 0f, 170f, 92f, InterString.Get(p.Empate ? "Empate" : p.Venci ? "Vitória" : "Derrota"), 30f, HorizontalAlignmentOptions.Left, true, p.Empate ? Neutro : p.Venci ? Bom : Ruim);
                var rivais = p.jogadores.Where((_, k) => p.Time(k) != p.Time(p.eu)).ToList();
                if (rivais.Count > 0)
                    Rosto(c, 204f, 12f, 68f, rivais[0].foto);
                Kit.Texto(c, "Rivais", 290f, 8f, 540f, 42f, InterString.Get("contra [?]", string.Join(", ", rivais.Select(r => r.nome))), 27f, HorizontalAlignmentOptions.Left, true).richText = false;
                Kit.Texto(c, "Sala", 290f, 48f, 540f, 34f, $"{p.sala}  ·  {NomeDaLista(p.lista)}", 22f, HorizontalAlignmentOptions.Left, false, Neutro).richText = false;
                Kit.Texto(c, "Turnos", 840f, 0f, 160f, 92f, InterString.Get("[?] turnos", p.turnos.ToString()), 24f, HorizontalAlignmentOptions.Right);
                Kit.Texto(c, "Quando", 1010f, 0f, 226f, 92f, DateTimeOffset.FromUnixTimeMilliseconds(p.fim).LocalDateTime.ToString("g"), 22f, HorizontalAlignmentOptions.Right, false, Neutro);
                i++;
            }
            return folhas;
        }
    }
}
