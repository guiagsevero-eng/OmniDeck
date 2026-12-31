using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MDPro3;
using MDPro3.UI;
using OmniDeck.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using YgomSystem.ElementSystem;

namespace OmniDeck.Economia
{
    /// <summary>Base das telas novas: titulo, saldo, abas a esquerda, pagina a direita e foco por teclado ou controle.</summary>
    public abstract class TelaBase : Servant
    {
        protected const float X = 540f, Y = 134f, L = 1260f, A = 850f;

        protected RectTransform palco, pagina, camada;
        protected int aba, folha, folhas = 1;
        RectTransform cabecalho;
        Vector2 tamanho;
        readonly List<Texture2D> texturas = new List<Texture2D>(), texturasDaCamada = new List<Texture2D>();
        Queue<IEnumerator> fila = new Queue<IEnumerator>();
        bool carregando;

        protected abstract string Titulo { get; }
        protected abstract IReadOnlyList<string> Abas { get; }
        protected abstract void MontarPagina();
        protected virtual bool MostraSaldo => true;
        protected virtual int AvisosDaAba(int indice) => 0;
        /// <summary>Aba escondida nao ocupa lugar na lista, e as outras mantem o numero delas.</summary>
        protected virtual bool AbaVisivel(int indice) => true;

        public int Aba => aba;
        public int Folha => folha;
        public int Folhas => folhas;
        public bool CamadaAberta => camada != null;
        public bool Carregando => carregando;
        public IEnumerable<BotaoKit> Botoes => (camada != null ? camada : palco).GetComponentsInChildren<BotaoKit>(false);

        public static T Criar<T>(string nome) where T : TelaBase
        {
            var modelo = Program.instance.mate.transform;
            var objeto = new GameObject(nome, typeof(RectTransform), typeof(CanvasGroup), typeof(ElementObjectManager)) { layer = modelo.gameObject.layer };
            objeto.GetComponent<ElementObjectManager>().serializedElements = Array.Empty<ElementObject>();
            var rect = (RectTransform)objeto.transform;
            rect.SetParent(modelo.parent, false);
            rect.SetSiblingIndex(modelo.GetSiblingIndex() + 1);
            Esticar(rect);
            var janela = Kit.Caixa(rect, "Window", 0f, 0f, 0f, 0f);
            Esticar(janela);
            var tela = objeto.AddComponent<T>();
            tela.palco = Kit.Caixa(janela, "Palco", 0f, 0f, 1920f, 1080f);
            tela.palco.anchorMin = tela.palco.anchorMax = tela.palco.pivot = new Vector2(0.5f, 0.5f);
            tela.palco.anchoredPosition = Vector2.zero;
            return tela;
        }

        static void Esticar(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        public override void Initialize()
        {
            depth = 1;
            blackAlpha = 0.6f;
            returnServant = Program.instance.menu;
            base.Initialize();
            transform.GetChild(0).gameObject.SetActive(false);
        }

        protected override void ApplyShowArrangement(int preDepth)
        {
            base.ApplyShowArrangement(preDepth);
            Missoes.Renovar();
            Conta.Mudou += AtualizarSaldo;
            Remontar();
        }

        protected override void ApplyHideArrangement(int preDepth)
        {
            base.ApplyHideArrangement(preDepth);
            Conta.Mudou -= AtualizarSaldo;
            StartCoroutine(LimparDepois());
        }

        IEnumerator LimparDepois()
        {
            yield return new WaitForSecondsRealtime(transitionTime);
            if (showing)
                yield break;
            FecharCamada();
            Limpar();
        }

        public void IrPara(int novaAba, int novaFolha = 0)
        {
            aba = novaAba;
            folha = novaFolha;
            if (showing)
                Remontar();
        }

        protected void Remontar()
        {
            var foco = EventSystem.current.currentSelectedGameObject;
            var nome = foco != null && foco.transform.IsChildOf(palco) ? foco.name : null;
            Limpar();
            palco.gameObject.SetActive(true);

            Kit.Imagem(palco, "Lateral", -400f, 0f, 900f, 1080f, null, Kit.Tom(0.7f, 0.10f, 0.72f));
            Kit.Texto(palco, "Titulo", 122f, 26f, 620f, 68f, InterString.Get(Titulo).ToUpper(), 42f, HorizontalAlignmentOptions.Left, true);
            if (!AbaVisivel(aba))
                aba = folha = 0;
            var linha = 0;
            for (var i = 0; i < Abas.Count; i++)
            {
                if (!AbaVisivel(i))
                    continue;
                var indice = i;
                var botao = Kit.Botao(palco, "Aba" + i, 120f, Y + linha++ * 82f, 320f, 68f, () => IrPara(indice), i == aba);
                Kit.Texto(botao.transform, "Rotulo", 24f, 0f, 250f, 68f, InterString.Get(Abas[i]), 28f);
                if (AvisosDaAba(i) > 0)
                    Aviso(botao.transform, 282f, 22f);
            }
            pagina = Kit.Caixa(palco, "Pagina", X, Y, L, A);
            folhas = 1;
            MontarPagina();
            folha = Mathf.Clamp(folha, 0, folhas - 1);
            if (folhas > 1)
            {
                Seta(palco, "Anterior", X + L / 2f - 190f, 1000f, -1);
                Kit.Texto(palco, "Folha", X + L / 2f - 110f, 1000f, 220f, 56f, $"{folha + 1} / {folhas}", 28f, HorizontalAlignmentOptions.Center);
                Seta(palco, "Proxima", X + L / 2f + 122f, 1000f, 1);
            }
            AtualizarSaldo();

            var alvo = Botoes.FirstOrDefault(b => b.name == nome) ?? Botoes.FirstOrDefault(b => b.name == "Aba" + aba);
            if (alvo != null)
            {
                Selected = alvo;
                if (ElementoHome.PorTeclado || Cursor.lockState == CursorLockMode.Locked)
                    EventSystem.current.SetSelectedGameObject(alvo.gameObject);
            }
        }

        protected void Seta(Transform pai, string nome, float x, float y, int passo)
        {
            var botao = Kit.Botao(pai, nome, x, y, 68f, 56f, () => Virar(passo));
            var seta = Kit.Imagem(botao.transform, "Seta", 19f, 11f, 30f, 34f, EstiloOmni.Atual.seta, Color.white);
            seta.preserveAspect = true;
            seta.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            seta.rectTransform.anchoredPosition = new Vector2(34f, -28f);
            seta.rectTransform.localScale = new Vector3(passo, 1f, 1f);
        }

        public virtual void Virar(int passo)
        {
            if (folhas < 2 || camada != null)
                return;
            folha = (folha + passo + folhas) % folhas;
            Remontar();
        }

        protected static void Aviso(Transform pai, float x, float y) =>
            Kit.Imagem(pai, "Aviso", x, y, 18f, 18f, Kit.Disco, new Color(1f, 0.25f, 0.3f));

        void AtualizarSaldo()
        {
            if (palco == null || !showing || !MostraSaldo)
                return;
            if (cabecalho != null)
                Destruir(cabecalho.gameObject);
            cabecalho = Kit.Caixa(palco, "Saldo", 1260f, 30f, 540f, 60f);
            if (camada != null)
                cabecalho.SetSiblingIndex(camada.GetSiblingIndex());
            var bilhetes = Conta.Atual.bilhetes;
            if (bilhetes > 0)
            {
                Kit.Painel(cabecalho, "Bilhetes", 100f, 0f, 170f, 60f);
                Kit.Imagem(cabecalho, "Icone", 118f, 12f, 40f, 36f, EstiloOmni.Atual.cartas, Color.white).preserveAspect = true;
                Kit.Texto(cabecalho, "Numero", 172f, 0f, 84f, 60f, bilhetes.ToString("N0"), 28f, HorizontalAlignmentOptions.Left, true);
            }
            Kit.Painel(cabecalho, "Moedas", 284f, 0f, 256f, 60f);
            Kit.Moeda(cabecalho, 298f, 10f, 40f);
            Kit.Texto(cabecalho, "Numero", 350f, 0f, 180f, 60f, InterString.Get("[?] Omnis", Conta.Atual.moedas.ToString("N0")), 28f, HorizontalAlignmentOptions.Left, true, Kit.Dourado);
        }

        protected void Limpar()
        {
            fila = new Queue<IEnumerator>();
            carregando = false;
            for (var i = palco.childCount - 1; i >= 0; i--)
                if (palco.GetChild(i) != camada)
                    Destruir(palco.GetChild(i).gameObject);
            cabecalho = null;
            Soltar(texturas);
        }

        static void Soltar(List<Texture2D> lista)
        {
            foreach (var textura in lista)
                Destroy(textura);
            lista.Clear();
        }

        protected static void Destruir(GameObject objeto)
        {
            objeto.SetActive(false);
            objeto.transform.SetParent(null, false);
            Destroy(objeto);
        }

        /// <summary>Janela por cima da pagina. Enquanto existe, so os botoes dela recebem foco.</summary>
        protected RectTransform AbrirCamada(float w, float h)
        {
            FecharCamada();
            var veu = Kit.Imagem(palco, "Camada", -960f, -540f, 3840f, 2160f, null, new Color(0f, 0f, 0f, 0.82f));
            veu.raycastTarget = true;
            camada = veu.rectTransform;
            return Kit.Painel(camada, "Janela", 960f + (1920f - w) / 2f, 540f + (1080f - h) / 2f, w, h);
        }

        protected void FecharCamada()
        {
            if (camada == null)
                return;
            Destruir(camada.gameObject);
            camada = null;
            Soltar(texturasDaCamada);
        }

        protected void FocarCamada(string nome = null)
        {
            var primeiro = Botoes.FirstOrDefault(b => b.name == nome) ?? Botoes.FirstOrDefault();
            if (primeiro == null)
                return;
            Selected = primeiro;
            if (ElementoHome.PorTeclado || Cursor.lockState == CursorLockMode.Locked)
                EventSystem.current.SetSelectedGameObject(primeiro.gameObject);
        }

        // Com o detalhe da carta aberto, Esc, botao direito e roda sao dele.
        protected override bool NeedResponseInput() => base.NeedResponseInput() && !Program.instance.ui_.cardDetail.showing && !digitava && !Digitando;

        // O Esc que sai do campo de busca nao pode tambem fechar a tela: vale o quadro anterior.
        bool digitava;
        static bool Digitando => EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null
            && EventSystem.current.currentSelectedGameObject.TryGetComponent<TMP_InputField>(out var campo) && campo.isFocused;

        public override void OnReturn()
        {
            if (inTransition)
                return;
            if (camada != null)
            {
                AudioManager.PlaySE("SE_MENU_CANCEL");
                FecharCamada();
                Remontar();
                return;
            }
            base.OnReturn();
        }

        public override void PerFrameFunction()
        {
            if (!showing)
                return;
            var espaco = ((RectTransform)transform).rect.size;
            if (espaco != tamanho && espaco.x > 0f)
            {
                tamanho = espaco;
                palco.localScale = Vector3.one * Mathf.Min(espaco.x / 1920f, espaco.y / 1080f);
            }
            if (NeedResponseInput())
            {
                var roda = UnityEngine.InputSystem.Mouse.current?.scroll.ReadValue().y ?? 0f;
                if (UserInput.WasLeftShoulderPressed || roda > 0f)
                    Virar(-1);
                else if (UserInput.WasRightShoulderPressed || roda < 0f)
                    Virar(1);
            }
            base.PerFrameFunction();
            digitava = Digitando;
        }

        public override void SelectLastSelectable()
        {
            ElementoHome.PorTeclado = true;
            var alvo = Selected != null && Selected.IsActive() ? Selected : Botoes.FirstOrDefault();
            if (alvo != null)
                EventSystem.current.SetSelectedGameObject(alvo.gameObject);
        }

        public BotaoKit Vizinho(BotaoKit origem, Vector2 direcao)
        {
            BotaoKit melhor = null;
            var menor = float.MaxValue;
            var a = Area(origem);
            foreach (var candidato in Botoes)
            {
                if (candidato == origem || !candidato.IsInteractable())
                    continue;
                var b = Area(candidato);
                var d = b.center - a.center;
                var avanco = Vector2.Dot(d, direcao);
                // Quem esta na mesma faixa (linha ou coluna) nao tem desvio.
                var lateral = Mathf.Abs(direcao.x) > 0.5f
                    ? Mathf.Max(0f, Mathf.Abs(d.y) - (a.height + b.height) / 2f + 4f)
                    : Mathf.Max(0f, Mathf.Abs(d.x) - (a.width + b.width) / 2f + 4f);
                var desvio = Mathf.Abs(d.x * direcao.y) + Mathf.Abs(d.y * direcao.x);
                var custo = avanco + lateral * 6f + desvio * 0.5f;
                if (avanco > 8f && custo < menor)
                {
                    menor = custo;
                    melhor = candidato;
                }
            }
            return melhor;
        }

        Rect Area(BotaoKit botao)
        {
            var rect = (RectTransform)botao.transform;
            var min = palco.InverseTransformPoint(rect.TransformPoint(rect.rect.min));
            var max = palco.InverseTransformPoint(rect.TransformPoint(rect.rect.max));
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        #region Imagens

        // Uma imagem por vez. Trocar de pagina abandona a fila, mas a leitura em curso sempre termina:
        // interrompe-la no meio deixaria presa a trava de leitura dos protetores.
        IEnumerator Carregar(Queue<IEnumerator> minha)
        {
            yield return null;
            while (minha == fila && minha.Count > 0)
                yield return minha.Dequeue();
            if (minha == fila)
                carregando = false;
        }

        void Enfileirar(IEnumerator tarefa)
        {
            fila.Enqueue(tarefa);
            if (carregando)
                return;
            carregando = true;
            Program.instance.StartCoroutine(Carregar(fila));
        }

        protected void ImagemDeItem(Transform pai, float x, float y, float w, float h, int id, float alfa = 1f)
        {
            if (Cosmeticos.TipoDe(id) == Items.ItemType.Protector)
            {
                var lado = Mathf.Min(w, h * 0.7f);
                var bruta = Kit.Caixa(pai, "Item", x + (w - lado) / 2f, y + (h - lado / 0.7f) / 2f, lado, lado / 0.7f).gameObject.AddComponent<RawImage>();
                bruta.raycastTarget = false;
                bruta.enabled = false;
                Enfileirar(CarregarProtetor(bruta, id));
                return;
            }
            var imagem = Kit.Imagem(pai, "Item", x, y, w, h, null, new Color(1f, 1f, 1f, alfa));
            imagem.preserveAspect = true;
            imagem.enabled = false;
            Enfileirar(CarregarItem(imagem, id));
        }

        static IEnumerator CarregarProtetor(RawImage imagem, int id)
        {
            var leitura = ABLoader.LoadProtectorMaterial(id.ToString());
            while (leitura.MoveNext())
                yield return null;
            if (imagem == null || leitura.Current == null)
                yield break;
            imagem.material = leitura.Current;
            imagem.material.renderQueue = 3000;
            imagem.enabled = true;
        }

        static IEnumerator CarregarItem(Image imagem, int id)
        {
            var leitura = Program.items.LoadItemIconAsync(id.ToString(), Items.ItemType.Unknown);
            while (leitura.MoveNext())
                yield return null;
            if (imagem == null || leitura.Current == null)
                yield break;
            imagem.sprite = leitura.Current;
            var tipo = Cosmeticos.TipoDe(id);
            if (tipo == Items.ItemType.Face)
                imagem.material = Appearance.matForFace;
            else if (tipo == Items.ItemType.Frame)
            {
                var moldura = ABLoader.LoadFrameMaterial(id.ToString());
                while (moldura.MoveNext())
                    yield return null;
                if (imagem == null || moldura.Current == null)
                    yield break;
                imagem.material = moldura.Current;
                imagem.material.SetTexture("_ProfileFrameTex", imagem.sprite.texture);
                imagem.sprite = TextureManager.container.black;
            }
            imagem.enabled = true;
        }

        /// <summary>Desenho da carta, sem moldura, cortado para preencher o retangulo.</summary>
        public void Arte(Transform pai, float x, float y, float w, float h, int carta)
        {
            var imagem = Kit.Caixa(pai, "Arte", x, y, w, h).gameObject.AddComponent<RawImage>();
            imagem.raycastTarget = false;
            imagem.enabled = false;
            Enfileirar(CarregarTextura(imagem, () => TextureManager.LoadArtAsync(carta), true, null));
        }

        /// <summary>Capa do pacote, inteira, no meio do retangulo. Pacote sem capa usa a arte propria do OmniDeck.</summary>
        public void Capa(Transform pai, float x, float y, float w, float h, Booster booster)
        {
            var imagem = Kit.Caixa(pai, "Capa", x, y, w, h).gameObject.AddComponent<RawImage>();
            imagem.raycastTarget = false;
            imagem.enabled = false;
            var arquivo = Boosters.Capa(booster);
            if (arquivo == null)
            {
                Enfileirar(CapaPropria(imagem));
                return;
            }
            Enfileirar(CarregarTextura(imagem, () => LerCapa(arquivo, true), false, () => Caber(imagem, imagem.texture.width / (float)imagem.texture.height)));
        }

        static void Caber(RawImage imagem, float proporcao)
        {
            var rect = imagem.rectTransform;
            var espaco = rect.sizeDelta;
            var w = Mathf.Min(espaco.x, espaco.y * proporcao);
            rect.sizeDelta = new Vector2(w, w / proporcao);
            rect.anchoredPosition += new Vector2((espaco.x - w) / 2f, (w / proporcao - espaco.y) / 2f);
        }

        static IEnumerator CapaPropria(RawImage imagem)
        {
            OmniDeck.Decks.TelaEditorDeck.Preparar();
            while (OmniDeck.Decks.TelaEditorDeck.Telas == null)
                yield return null;
            if (imagem == null)
                yield break;
            imagem.texture = OmniDeck.Decks.TelaEditorDeck.Telas.abertura.GetComponentInChildren<OmniDeck.Decks.AberturaPacoteController>(true).pecas.folhaPacote;
            imagem.uvRect = new Rect(0.5f, 0f, 0.25f, 1f);
            Caber(imagem, 500f / 720f);
            imagem.enabled = true;
        }

        /// <summary>Nula quando o arquivo nao pode ser lido. Quem chama destroi a textura.</summary>
        internal static async System.Threading.Tasks.Task<Texture2D> LerCapa(string arquivo, bool soMostrar)
        {
            try
            {
                var bytes = await System.IO.File.ReadAllBytesAsync(arquivo);
                var textura = new Texture2D(2, 2, TextureFormat.RGBA32, soMostrar) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
                if (textura.LoadImage(bytes, soMostrar))
                    return textura;
                Destroy(textura);
            }
            catch (System.IO.IOException erro)
            {
                Debug.LogWarning($"[Economia] capa {arquivo}: {erro.Message}");
            }
            return null;
        }

        protected RawImage ImagemDeCarta(Transform pai, float x, float y, float w, float h, int carta, bool tenho, Action pronta = null)
        {
            var imagem = Kit.Caixa(pai, "Carta", x, y, w, h).gameObject.AddComponent<RawImage>();
            imagem.raycastTarget = false;
            imagem.texture = TextureManager.Verso;
            imagem.enabled = imagem.texture != null;
            imagem.color = tenho ? Color.white : new Color(0.22f, 0.22f, 0.25f);
            Enfileirar(CarregarTextura(imagem, () => TextureManager.LoadCardAsync(carta), false, pronta));
            return imagem;
        }

        IEnumerator CarregarTextura(RawImage imagem, Func<System.Threading.Tasks.Task<Texture2D>> ler, bool cortar, Action pronta)
        {
            // A pagina ja foi trocada: nem comeca a ler.
            if (imagem == null)
                yield break;
            var tarefa = ler();
            while (!tarefa.IsCompleted)
                yield return null;
            var textura = tarefa.Result;
            if (textura == null)
                yield break;
            var propria = !TextureManager.EhCompartilhada(textura);
            if (imagem == null)
            {
                if (propria)
                    Destroy(textura);
                yield break;
            }
            if (propria)
                (camada != null && imagem.transform.IsChildOf(camada) ? texturasDaCamada : texturas).Add(textura);
            imagem.texture = textura;
            if (cortar)
            {
                var caixa = imagem.rectTransform.rect;
                var proporcao = caixa.width / caixa.height / ((float)textura.width / textura.height);
                imagem.uvRect = proporcao >= 1f ? new Rect(0f, (1f - 1f / proporcao) * 0.7f, 1f, 1f / proporcao) : new Rect((1f - proporcao) / 2f, 0f, proporcao, 1f);
            }
            imagem.enabled = true;
            pronta?.Invoke();
        }

        #endregion
    }
}
