using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using MDPro3;
using OmniDeck.Economia;
using OmniDeck.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OmniDeck.Perfil
{
    /// <summary>Primeira entrada na conta: foto e nome. So sai daqui com um nome valido.</summary>
    public class TelaPerfil : TelaBase
    {
        static readonly Color Bom = new Color(0.45f, 0.95f, 0.6f), Ruim = new Color(1f, 0.5f, 0.5f), Neutro = new Color(0.75f, 0.8f, 0.88f);

        protected override string Titulo => "Seu perfil";
        protected override IReadOnlyList<string> Abas => Array.Empty<string>();
        protected override bool MostraSaldo => false;

        public TMP_InputField Entrada { get; private set; }
        public TextMeshProUGUI Aviso { get; private set; }
        public bool Ocupado { get; private set; }
        public int Foto { get; private set; }
        /// <summary>Personagem escolhido como foto. Vazio quando a foto e um icone.</summary>
        public string Personagem { get; private set; } = string.Empty;

        const int Opcoes = 12, MinimoDeIcones = 3;

        string nome = string.Empty, motivo;
        float consultarEm;
        int consulta;
        BotaoKit campo, confirmar;
        TextMeshProUGUI amostra;
        RectTransform retrato;
        Action depois;
        CancellationTokenSource fim;

        public override void Initialize()
        {
            needExit = false;
            base.Initialize();
        }

        public void Abrir(string porque, Action aoConcluir)
        {
            motivo = porque;
            depois = aoConcluir;
            nome = string.Empty;
            Foto = PerfilDoJogador.TemNome ? Conta.Atual.foto : PerfilDoJogador.Fotos[0].id;
            Personagem = PerfilDoJogador.TemNome ? Conta.Atual.personagem : Personagens.Todos.First(p => Personagens.Possui(p.id)).id;
            Program.instance.ShiftToServant(this);
        }

        protected override void ApplyShowArrangement(int preDepth)
        {
            fim = new CancellationTokenSource();
            base.ApplyShowArrangement(preDepth);
        }

        protected override void ApplyHideArrangement(int preDepth)
        {
            fim?.Cancel();
            base.ApplyHideArrangement(preDepth);
        }

        protected override void MontarPagina()
        {
            Kit.Painel(palco, "Cartao", 100f, Y, 400f, 480f);
            retrato = Kit.Caixa(palco, "Retrato", 160f, Y + 40f, 280f, 280f);
            amostra = Kit.Texto(palco, "Amostra", 120f, Y + 350f, 360f, 70f, string.Empty, 38f, HorizontalAlignmentOptions.Center, true);

            Kit.BotaoTexto(palco, "OutraConta", 100f, Y + 504f, 400f, 72f, InterString.Get("Usar outra conta"), () =>
            {
                if (!Ocupado)
                    Acesso.SaidaDaConta.Perguntar();
            });

            Kit.Texto(pagina, "RotuloNome", 0f, 0f, 900f, 44f, InterString.Get("Escolha um nome"), 32f, HorizontalAlignmentOptions.Left, true);
            campo = Kit.Botao(pagina, "Nome", 0f, 56f, 860f, 80f, () => Entrada.ActivateInputField());
            CriarEntrada(campo.transform);
            Kit.BotaoTexto(pagina, "Sugerir", 884f, 56f, 240f, 80f, InterString.Get("Sugerir"), () => Entrada.text = NomeDeJogador.Sugerir());
            Aviso = Kit.Texto(pagina, "Aviso", 0f, 146f, 1124f, 64f, string.Empty, 25f);

            Kit.Texto(pagina, "RotuloFoto", 0f, 226f, 900f, 44f, InterString.Get("Escolha uma foto"), 32f, HorizontalAlignmentOptions.Left, true);
            // Primeiro os personagens que o jogador ja tem, com o escolhido na frente; os icones completam as duas linhas.
            var i = 0;
            BotaoKit Opcao(string nome, Action escolher)
            {
                var botao = Kit.Botao(pagina, nome, i % 6 * 190f, 284f + i / 6 * 190f, 174f, 174f, escolher);
                i++;
                return botao;
            }
            foreach (var p in Personagens.Todos.Where(p => Personagens.Possui(p.id)).OrderBy(p => p.id != Personagem).Take(Opcoes - MinimoDeIcones))
            {
                var id = p.id;
                Rosto(Opcao("Personagem_" + id, () => EscolherPersonagem(id)).transform, 12f, 150f, id);
            }
            foreach (var foto in PerfilDoJogador.Fotos.Take(Opcoes - i).ToList())
            {
                var id = foto.id;
                ImagemDeItem(Opcao("Foto_" + id, () => EscolherFoto(id)).transform, 12f, 12f, 150f, 150f, id);
            }
            confirmar = Kit.BotaoTexto(pagina, "Confirmar", 784f, 700f, 340f, 84f, InterString.Get("Confirmar"), Confirmar, true);
            Kit.Texto(pagina, "Nota", 0f, 700f, 760f, 84f, InterString.Get("Cada nome pertence a um só jogador e não pode ser trocado depois."), 25f, HorizontalAlignmentOptions.Left, false, Neutro);

            if (Personagem.Length > 0)
                EscolherPersonagem(Personagem);
            else
                EscolherFoto(Foto);
            Mudou(nome);
            if (motivo != null)
                Avisar(motivo, Ruim);
            Selected = campo;
            if (ElementoHome.PorTeclado || Cursor.lockState == CursorLockMode.Locked)
                EventSystem.current.SetSelectedGameObject(campo.gameObject);
        }

        void CriarEntrada(Transform pai)
        {
            var area = Kit.Caixa(pai, "Area", 24f, 8f, 812f, 64f);
            // Desligado ate as referencias existirem: o campo se prepara ao acordar.
            area.gameObject.SetActive(false);
            var alvo = area.gameObject.AddComponent<Image>();
            alvo.color = Color.clear;
            var janela = Kit.Caixa(area, "Texto", 0f, 0f, 812f, 64f);
            janela.gameObject.AddComponent<RectMask2D>();
            var texto = Kit.Texto(janela, "Digitado", 0f, 0f, 812f, 64f, string.Empty, 34f);
            var dica = Kit.Texto(janela, "Dica", 0f, 0f, 812f, 64f, InterString.Get("Digite seu nome de duelista"), 34f, HorizontalAlignmentOptions.Left, false, new Color(1f, 1f, 1f, 0.45f));
            texto.enableAutoSizing = dica.enableAutoSizing = false;
            texto.fontSize = dica.fontSize = 34f;
            texto.overflowMode = TextOverflowModes.Overflow;
            texto.richText = false;
            Entrada = area.gameObject.AddComponent<TMP_InputField>();
            Entrada.targetGraphic = alvo;
            Entrada.transition = Selectable.Transition.None;
            Entrada.navigation = new Navigation { mode = Navigation.Mode.None };
            Entrada.textViewport = janela;
            Entrada.textComponent = texto;
            Entrada.placeholder = dica;
            Entrada.pointSize = 34f;
            Entrada.lineType = TMP_InputField.LineType.SingleLine;
            Entrada.characterLimit = NomeDeJogador.Maximo;
            Entrada.restoreOriginalTextOnEscape = false;
            Entrada.richText = false;
            Entrada.customCaretColor = true;
            Entrada.caretColor = Color.white;
            Entrada.caretWidth = 3;
            Entrada.selectionColor = Kit.Tom(0.8f, 0.8f, 0.6f);
            area.gameObject.SetActive(true);
            Entrada.text = nome;
            Entrada.onValueChanged.AddListener(Mudou);
            // Enter ou Esc terminam a digitacao e devolvem as setas e o controle para a tela.
            Entrada.onEndEdit.AddListener(_ =>
            {
                if (EventSystem.current.currentSelectedGameObject == Entrada.gameObject && !EventSystem.current.alreadySelecting)
                {
                    ElementoHome.PorTeclado = true;
                    EventSystem.current.SetSelectedGameObject(campo.gameObject);
                }
            });
        }

        void Mudou(string texto)
        {
            nome = texto;
            consulta++;
            consultarEm = 0f;
            amostra.text = nome.Length > 0 ? nome : InterString.Get("Duelista");
            var recusa = nome.Length == 0 ? null : NomeDeJogador.Recusar(nome);
            confirmar.interactable = nome.Length > 0 && recusa == null && !Ocupado;
            Avisar(recusa ?? string.Empty, Ruim);
            if (confirmar.interactable)
                consultarEm = Time.unscaledTime + 0.6f;
        }

        void Avisar(string texto, Color cor)
        {
            Aviso.text = texto;
            Aviso.color = cor;
        }

        void EscolherFoto(int id)
        {
            if (Ocupado)
                return;
            Foto = id;
            Personagem = string.Empty;
            Marcar("Foto_" + id);
            ImagemDeItem(retrato, 0f, 0f, 280f, 280f, id);
        }

        // O icone continua guardado: e ele que aparece onde o personagem nao vai, como na lista do Online.
        void EscolherPersonagem(string id)
        {
            if (Ocupado)
                return;
            Personagem = id;
            Marcar("Personagem_" + id);
            Rosto(retrato, 0f, 280f, id);
        }

        void Marcar(string escolhida)
        {
            foreach (var botao in Botoes.Where(b => b.name.StartsWith("Foto_") || b.name.StartsWith("Personagem_")))
                botao.Destacar(botao.name == escolhida);
            for (var i = retrato.childCount - 1; i >= 0; i--)
                Destroy(retrato.GetChild(i).gameObject);
        }

        static void Rosto(Transform pai, float margem, float lado, string id)
        {
            var imagem = Kit.Caixa(pai, "Rosto", margem, margem, lado, lado).gameObject.AddComponent<Image>();
            imagem.raycastTarget = false;
            imagem.sprite = Personagens.Rosto(id);
            imagem.enabled = imagem.sprite != null;
        }

        async void Consultar()
        {
            consultarEm = 0f;
            var esta = consulta;
            try
            {
                var estado = await PerfilDoJogador.ConsultarAsync(nome, fim.Token);
                if (esta != consulta || Ocupado || !showing)
                    return;
                if (estado == EstadoNome.EmUso)
                {
                    confirmar.interactable = false;
                    Avisar(InterString.Get("Esse nome já tem dono. Escolha outro."), Ruim);
                }
                else if (estado != EstadoNome.SemServico)
                    Avisar(InterString.Get("Nome disponível."), Bom);
            }
            catch (OperationCanceledException) { }
        }

        async void Confirmar()
        {
            if (Ocupado || NomeDeJogador.Recusar(nome) != null)
                return;
            Ocupado = true;
            consulta++;
            consultarEm = 0f;
            confirmar.interactable = Entrada.interactable = false;
            Avisar(InterString.Get("Reservando seu nome..."), Neutro);
            var estado = EstadoNome.SemServico;
            try
            {
                estado = await PerfilDoJogador.ReservarAsync(nome, Foto, fim.Token);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            finally
            {
                Ocupado = false;
                if (Entrada != null)
                    Entrada.interactable = true;
            }
            if (estado == EstadoNome.EmUso)
            {
                Avisar(InterString.Get("Esse nome já tem dono. Escolha outro."), Ruim);
                EventSystem.current.SetSelectedGameObject(campo.gameObject);
                return;
            }
            if (estado == EstadoNome.SemServico)
                MessageManager.Toast(InterString.Get("Nome salvo neste computador. Ele será reservado quando o serviço de contas responder."));
            Conta.Atual.personagem = Personagem;
            Conta.Alterar();
            Program.instance.menu.Home.Jogador.Atualizar();
            Program.instance.ShiftToServant(Program.instance.menu);
            depois?.Invoke();
        }

        public override void PerFrameFunction()
        {
            base.PerFrameFunction();
            if (showing && consultarEm > 0f && Time.unscaledTime >= consultarEm)
                Consultar();
        }

        // O nome e obrigatorio: nao ha como voltar sem ele.
        public override void OnReturn() { }

        protected override bool NeedResponseInput() => base.NeedResponseInput() && (Entrada == null || !Entrada.isFocused);
    }
}
