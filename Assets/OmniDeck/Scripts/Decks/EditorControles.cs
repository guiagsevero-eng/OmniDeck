using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

namespace OmniDeck.Decks
{
    /// <summary>Arrastar, atalhos do teclado e controle. O foco e proprio: as telas do jogo usam outro sistema de botoes.</summary>
    public sealed partial class EditorTela
    {
        // ---------------------------------------------------------------- arrastar

        RectTransform areaArraste;
        RawImage fantasma;
        int arrastada, lugarArrastado;
        internal bool Arrastando => fantasma != null;
        Zona? origem;
        readonly Dictionary<Zona, (Image peca, Rect area, string recusa)> alvos = new Dictionary<Zona, (Image, Rect, string)>();
        Zona? sobre;
        Vector2 ponta;

        internal void ComecarArraste(int id, Zona? zona, float w, int copia = -1)
        {
            CancelarArraste();
            if (banco.De(id) == null && zona == null)
                return;
            (arrastada, origem, sobre) = (id, zona, null);
            lugarArrastado = lugarClicado = zona.HasValue ? copia : -1;
            Ver(id, zona);
            foreach (var destino in new[] { Zona.Principal, Zona.Adicional, Zona.Side })
            {
                var area = zonas[destino].Area;
                float x = L.paineis["deck"].x + L.medidas.respiroPainel, y = L.paineis["deck"].y + L.medidas.respiroPainel - area.anchoredPosition.y - L.medidas.alturaFaixa - 6f;
                var lugar = new Rect(x, y, area.sizeDelta.x, area.sizeDelta.y + L.medidas.alturaFaixa + 6f);
                var recusa = zona.HasValue ? Editor.MotivoRecusaMover(id, zona.Value, destino) : Editor.MotivoRecusa(id, destino);
                var peca = p.Peca(areaArraste, recusa == null ? "zona_aceita" : "zona_recusa", lugar.x, lugar.y, lugar.width, lugar.height);
                peca.color = new Color(1f, 1f, 1f, 0.3f);
                alvos[destino] = (peca, lugar, recusa);
            }
            w = Mathf.Max(w, 90f);
            fantasma = Arte(areaArraste, w, w / L.medidas.proporcaoCarta, pecas.carta);
            contexto.Arte(fantasma, id);
        }

        internal void Arrastar(Vector2 naTela, Camera camera)
        {
            if (fantasma == null)
                return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(palco, naTela, camera, out var ponto);
            Levar(new Vector2(ponto.x + 960f, 540f - ponto.y));
        }

        void Levar(Vector2 ponto)
        {
            ponta = ponto;
            var tamanho = fantasma.rectTransform.sizeDelta;
            fantasma.rectTransform.anchoredPosition = new Vector2(ponta.x - tamanho.x / 2f, -(ponta.y - tamanho.y / 2f));
            sobre = null;
            foreach (var par in alvos)
            {
                var dentro = par.Value.area.Contains(ponta);
                par.Value.peca.color = new Color(1f, 1f, 1f, dentro ? 1f : 0.3f);
                if (dentro)
                    sobre = par.Key;
            }
        }

        /// <summary>Uma carta da colecao no meio do arraste, parada em um ponto da tela de 1920 x 1080. Para as capturas.</summary>
        public void MostrarArraste(int id, Vector2 ponto)
        {
            ComecarArraste(id, null, 95f);
            Levar(ponto);
        }

        internal void Soltar()
        {
            var (id, de, para, lugar) = (arrastada, origem, sobre, lugarArrastado);
            var recusa = para.HasValue ? alvos[para.Value].recusa : null;
            var posicao = para.HasValue ? PosicaoEm(para.Value) : 0;
            CancelarArraste();
            if (id == 0)
                return;
            if (!para.HasValue)
            {
                if (de.HasValue && Editor.Remover(id, de.Value, lugar))
                    ZonaSelecionada = Editor.Deck.Da(de.Value).Contains(id) ? de : null;
                Marcar();
                return;
            }
            Mexer(recusa, () =>
            {
                ZonaSelecionada = para;
                if (de.HasValue)
                    Editor.Mover(id, de.Value, para.Value, posicao, lugar);
                else
                    Editor.Adicionar(id, para.Value, posicao);
                Marcar();
            });
        }

        internal void CancelarArraste()
        {
            arrastada = 0;
            fantasma = null;
            alvos.Clear();
            if (areaArraste != null)
                p.Limpar(areaArraste);
        }

        // Onde a carta entra na lista: antes da carta que esta debaixo do ponteiro.
        int PosicaoEm(Zona zona)
        {
            var ids = Editor.Deck.Da(zona);
            var z = zonas[zona];
            if (ids.Count == 0 || z.Passo.x <= 0f)
                return ids.Count;
            var area = alvos[zona].area;
            var coluna = Mathf.Clamp(Mathf.FloorToInt((ponta.x - area.x) / z.Passo.x + 0.5f), 0, z.Colunas);
            var linha = Mathf.Max(0, Mathf.FloorToInt((ponta.y - area.y - L.medidas.alturaFaixa - 6f) / z.Passo.y));
            var lugar = linha * z.Colunas + coluna;
            return Mathf.Min(lugar, ids.Count);
        }

        // ---------------------------------------------------------------- foco

        BotaoEditor foco;
        RectTransform aro;
        string nomeFoco;
        Vector2 centroFoco;
        RectTransform painelFoco;
        /// <summary>O contorno do foco so aparece para quem esta no teclado ou no controle.</summary>
        public bool PorTeclado { get; private set; }
        public BotaoEditor Focado => foco;

        /// <summary>Janela nova: o foco vai para ela.</summary>
        void Foco(BotaoEditor botao)
        {
            foco = botao;
            Guardar();
            PintarAro();
        }

        void Guardar()
        {
            if (foco == null)
                return;
            nomeFoco = foco.name;
            centroFoco = Area(foco).center;
            painelFoco = Paineis().FirstOrDefault(a => foco.transform.IsChildOf(a));
        }

        IEnumerable<RectTransform> Paineis() => JanelaAberta ? new[] { areaJanela } : NoRelatorio ? new[] { areaRelatorio, areaBarra } : new[] { areaCarta, areaDeck, areaColecao, areaBarra };

        List<BotaoEditor> Focaveis() => Paineis().SelectMany(a => a.GetComponentsInChildren<BotaoEditor>(false)).Where(b => b.Ativo && b.name != "fora" && Visivel(b)).ToList();

        // Carta que a rolagem deixou para fora da janela nao recebe foco.
        bool Visivel(BotaoEditor b)
        {
            if (b.Carta == null || b.Carta.Zona.HasValue)
                return true;
            var a = Area(b);
            var janela = Area((RectTransform)grade.transform);
            return a.yMin >= janela.yMin - 12f && a.yMax <= janela.yMax + 12f;
        }

        Rect Area(BotaoEditor b) => Area((RectTransform)b.transform);
        Rect Area(RectTransform rect)
        {
            Vector2 min = palco.InverseTransformPoint(rect.TransformPoint(rect.rect.min)), max = palco.InverseTransformPoint(rect.TransformPoint(rect.rect.max));
            return Rect.MinMaxRect(min.x + 960f, 540f - max.y, max.x + 960f, 540f - min.y);
        }

        // Uma pintura troca os botoes: o foco vai para o que tomou o lugar, pelo nome e pela posicao.
        void Refocar()
        {
            if (foco != null && foco.isActiveAndEnabled && Paineis().Any(a => foco.transform.IsChildOf(a)))
                return;
            var todos = Focaveis();
            float Longe(BotaoEditor b) => (Area(b).center - centroFoco).sqrMagnitude;
            var noPainel = painelFoco == null ? todos : todos.Where(b => b.transform.IsChildOf(painelFoco)).ToList();
            foco = noPainel.Where(b => b.name == nomeFoco).OrderBy(Longe).FirstOrDefault() ?? (noPainel.Count > 0 ? noPainel : todos).OrderBy(Longe).FirstOrDefault();
        }

        void MoverFoco(Vector2 direcao)
        {
            if (!PorTeclado || foco == null)
            {
                PorTeclado = true;
                if (foco == null)
                    foco = Focaveis().OrderBy(b => b.Carta == null ? 2 : b.Carta.Id == Selecionada ? 0 : 1).FirstOrDefault();
            }
            else if (foco.Carta != null && !foco.Carta.Zona.HasValue && direcao.x == 0f && AndarNaGrade(foco.Carta.Lugar, direcao.y < 0f))
            {
            }
            else
                foco = Vizinho(foco, direcao) ?? foco;
            Guardar();
            PintarAro();
        }

        BotaoEditor Vizinho(BotaoEditor de, Vector2 direcao)
        {
            BotaoEditor melhor = null;
            var menor = float.MaxValue;
            var a = Area(de);
            foreach (var b in Focaveis())
            {
                if (b == de)
                    continue;
                var r = Area(b);
                var d = r.center - a.center;
                d.y = -d.y; // area mede para baixo; a direcao, para cima
                var avanco = Vector2.Dot(d, direcao);
                var lateral = Mathf.Abs(direcao.x) > 0.5f ? Mathf.Max(0f, Mathf.Abs(d.y) - (a.height + r.height) / 2f + 4f) : Mathf.Max(0f, Mathf.Abs(d.x) - (a.width + r.width) / 2f + 4f);
                var desvio = Mathf.Abs(d.x * direcao.y) + Mathf.Abs(d.y * direcao.x);
                var custo = avanco + lateral * 6f + desvio * 0.5f;
                if (avanco > 6f && custo < menor)
                    (menor, melhor) = (custo, b);
            }
            return melhor;
        }

        void TrocarPainel(int passo)
        {
            if (JanelaAberta || NoRelatorio)
                return;
            var paineis = new[] { areaCarta, areaDeck, areaColecao };
            var atual = Array.IndexOf(paineis, painelFoco);
            var novo = paineis[atual < 0 ? 1 : (atual + passo + paineis.Length) % paineis.Length];
            var opcoes = Focaveis().Where(b => b.transform.IsChildOf(novo)).ToList();
            PorTeclado = true;
            foco = opcoes.FirstOrDefault(b => b.Carta != null) ?? opcoes.FirstOrDefault() ?? foco;
            Guardar();
            PintarAro();
        }

        void PintarAro()
        {
            var ligado = PorTeclado && foco != null && foco.isActiveAndEnabled;
            if (aro == null)
            {
                if (!ligado)
                    return;
                aro = p.Forma(palco, "foco", 0f, 0f, 60f, 60f, Color.clear, 8f, p.Do("destaque"), 3f).rectTransform;
            }
            aro.gameObject.SetActive(ligado);
            if (!ligado)
                return;
            aro.SetAsLastSibling();
            var a = Area(foco);
            aro.anchoredPosition = new Vector2(a.x - 5f, -(a.y - 5f));
            aro.sizeDelta = ((RectTransform)aro.GetChild(0)).sizeDelta = new Vector2(a.width + 10f, a.height + 10f);
        }

        // ---------------------------------------------------------------- teclado e controle

        readonly List<char> letras = new List<char>();
        Keyboard ouvindo;
        float proximoPasso;
        Vector2 ultimaDirecao;
        int focarBusca;
        bool digitava;

        bool Digitando => EventSystem.current != null && EventSystem.current.currentSelectedGameObject is GameObject alvo && alvo != null && alvo.TryGetComponent<TMP_InputField>(out var campo) && campo.isFocused;

        void OnEnable()
        {
            if (!Application.isPlaying || Keyboard.current == null)
                return;
            ouvindo = Keyboard.current;
            ouvindo.onTextInput += Letra;
        }

        void OnDisable()
        {
            if (ouvindo != null)
                ouvindo.onTextInput -= Letra;
            ouvindo = null;
            CancelarArraste();
        }

        void Letra(char letra) => letras.Add(char.ToLowerInvariant(letra));

        /// <summary>Um quadro de teclado e controle. Falso quando outra janela do jogo esta na frente.</summary>
        public void Controles(bool livre)
        {
            var digitadas = letras.ToArray();
            letras.Clear();
            // O campo se fecha sozinho com Esc e Enter antes de esta funcao rodar: a tecla ainda era dele.
            var noCampo = digitava || Digitando;
            digitava = Digitando;
            var mouse = Mouse.current;
            if (PorTeclado && mouse != null && mouse.delta.ReadValue().sqrMagnitude > 4f)
                PorTeclado = false;
            if (focarBusca > 0 && --focarBusca == 0)
                busca.ActivateInputField();
            if (!livre)
                return;

            var teclado = Keyboard.current;
            var controle = Gamepad.current;
            bool Apertou(ButtonControl botao) => botao != null && botao.wasPressedThisFrame;
            bool Ctrl(string tecla) => teclado != null && teclado.ctrlKey.isPressed && teclado.FindKeyOnCurrentKeyboardLayout(tecla) is KeyControl k && k.wasPressedThisFrame;

            if (Ctrl("s") || Apertou(controle?.startButton))
                PedirSalvar();
            if (MDPro3.UserInput.WasCancelPressed)
            {
                if (noCampo && !JanelaAberta)
                    EventSystem.current.SetSelectedGameObject(null);
                else
                    Cancelar();
                return;
            }
            if (noCampo)
                return;

            Direcoes(teclado, controle);
            if (teclado != null && (teclado.enterKey.wasPressedThisFrame || teclado.numpadEnterKey.wasPressedThisFrame) || Apertou(controle?.buttonSouth))
                Acionar();
            if (JanelaAberta)
                return;
            if (Apertou(controle?.leftShoulder))
                TrocarPainel(-1);
            if (Apertou(controle?.rightShoulder))
                TrocarPainel(1);
            var rolar = controle == null ? 0f : controle.rightStick.ReadValue().y;
            if (Mathf.Abs(rolar) > 0.3f && !NoRelatorio)
            {
                var texto = painelFoco == areaCarta ? areaCarta.GetComponentInChildren<RolagemEditor>() : null;
                (texto != null ? texto : grade).Ir((texto != null ? texto : grade).Valor - rolar * 1400f * Time.unscaledDeltaTime, true);
            }
            if (NoRelatorio)
                return;
            if (Ctrl("z"))
                Editor.Desfazer();
            if (Ctrl("y"))
                Editor.Refazer();
            if (Apertou(controle?.buttonWest))
                Mais();
            if (Apertou(controle?.buttonNorth) || Apertou(teclado?.deleteKey))
                Menos();
            foreach (var letra in digitadas)
                Atalho(letra);
        }

        /// <summary>Atalhos de uma letra, pela tecla que o jogador digitou no teclado dele.</summary>
        public void Atalho(char letra)
        {
            switch (letra)
            {
                case '/': focarBusca = 2; break; // no quadro seguinte, para a barra nao cair no campo
                case '+': Mais(); break;
                case '-': Menos(); break;
                case 's': AoSide(Alvo().id, Alvo().zona); break;
                case 'f': Favoritar(Ficha(Alvo().id).Raiz); break;
                case 't': TestarMao(); break;
            }
        }

        (int id, Zona? zona) Alvo() => PorTeclado && foco != null && foco.Carta != null ? (foco.Carta.Id, foco.Carta.Zona) : (Selecionada, ZonaSelecionada);

        void Mais()
        {
            var id = Alvo().id;
            Mexer(Editor.MotivoRecusa(id, Ficha(id).ZonaPropria), () => Editor.Adicionar(id, Ficha(id).ZonaPropria));
        }

        void Menos()
        {
            var (id, zona) = Alvo();
            var c = Ficha(id);
            foreach (var z in zona.HasValue ? new[] { zona.Value } : new[] { c.ZonaPropria, Zona.Side })
                if (Editor.Contar(id, z) > 0)
                {
                    Editor.Remover(NoDeck(c, z), z, PorTeclado && foco != null && foco.Carta != null ? foco.Carta.Lugar : LugarSelecionado);
                    return;
                }
            Recado(T("[?] não está no deck.", c.Nome));
        }

        void AoSide(int id, Zona? zona)
        {
            if (zona == null)
                Mexer(Editor.MotivoRecusa(id, Zona.Side), () => Editor.Adicionar(id, Zona.Side));
            else if (zona != Zona.Side)
                Mexer(Editor.MotivoRecusaMover(id, zona.Value, Zona.Side), () => Editor.Mover(id, zona.Value, Zona.Side));
        }

        // Botao que o Enter aperta na janela aberta, mesmo para quem chegou nela com o mouse. So existe nas janelas de desmontar.
        BotaoEditor enterDaJanela;

        /// <summary>O Enter passa a valer como o botao principal da janela que acabou de abrir.</summary>
        public void EnterConfirma() => enterDaJanela = foco;

        void Acionar()
        {
            if (!PorTeclado && JanelaAberta && enterDaJanela != null)
            {
                enterDaJanela.Acionar();
                return;
            }
            if (!PorTeclado || foco == null)
                return;
            if (foco.Carta != null)
                Ver(foco.Carta.Id, foco.Carta.Zona);
            else
                foco.Acionar();
        }

        void PedirSalvar()
        {
            if (Editor.TemAlteracoes)
                Pedir("salvar");
        }

        /// <summary>Esc ou B: fecha o que estiver aberto, do mais de cima para o mais de baixo, e por fim sai do editor.</summary>
        public void Cancelar()
        {
            if (fantasma != null)
                CancelarArraste();
            else if (JanelaAberta)
                Fechar();
            else if (NoRelatorio)
                MostrarRelatorio(false);
            else
                Pedir("voltar");
        }

        void Direcoes(Keyboard teclado, Gamepad controle)
        {
            var d = Vector2.zero;
            if (teclado != null)
                d = new Vector2((teclado.rightArrowKey.isPressed ? 1f : 0f) - (teclado.leftArrowKey.isPressed ? 1f : 0f), (teclado.upArrowKey.isPressed ? 1f : 0f) - (teclado.downArrowKey.isPressed ? 1f : 0f));
            if (d == Vector2.zero && controle != null)
                d = controle.dpad.ReadValue().sqrMagnitude > 0.2f ? controle.dpad.ReadValue() : controle.leftStick.ReadValue();
            d = d.magnitude < 0.5f ? Vector2.zero : Mathf.Abs(d.x) > Mathf.Abs(d.y) ? new Vector2(Mathf.Sign(d.x), 0f) : new Vector2(0f, Mathf.Sign(d.y));
            var agora = Time.unscaledTime;
            if (d != ultimaDirecao)
                proximoPasso = agora;
            if (d != Vector2.zero && agora >= proximoPasso)
            {
                proximoPasso = agora + (d != ultimaDirecao ? 0.35f : 0.08f);
                MoverFoco(d);
            }
            ultimaDirecao = d;
        }

        void LateUpdate()
        {
            if (Editor == null)
                return;
            if (PorTeclado)
            {
                Refocar();
                Guardar();
            }
            PintarAro();
        }
    }
}
