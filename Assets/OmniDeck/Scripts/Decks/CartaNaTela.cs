using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OmniDeck.Decks
{
    public sealed partial class EditorTela
    {
        /// <summary>Uma carta em miniatura. E reaproveitada na rolagem e a cada mudanca do deck: so refaz a parte que mudou.</summary>
        internal sealed class CartaNaTela
        {
            readonly EditorTela tela;
            readonly Pincel p;
            readonly float h;
            readonly RawImage arte;
            /// <summary>Na colecao, a raridade das copias deste quadro. Nula quando o jogador nao tem a carta.</summary>
            public string Raridade { get; private set; }
            string seloRaridade;
            RectTransform gema;
            Image limite, marca, hover, regiao, nova;
            RectTransform selo;
            string textoSelo;
            CanvasGroup grupo;

            public readonly RectTransform Rect;
            public readonly BotaoEditor Botao;
            public readonly float W;
            public int Id { get; private set; }
            public Zona? Zona { get; private set; }
            /// <summary>Lugar na grade da colecao, ou na lista da parte do deck.</summary>
            public int Lugar;
            /// <summary>Quanto da direita desta carta fica debaixo da seguinte.</summary>
            public float Coberta;
            public bool Escolhida { get; private set; }
            /// <summary>No deck, uma copia que o jogador nao tem.</summary>
            public bool Falta { get; private set; }

            public CartaNaTela(EditorTela tela, Transform pai, float w)
            {
                (this.tela, p, W, h) = (tela, tela.p, w, w / tela.L.medidas.proporcaoCarta);
                Botao = p.Vazio(pai, "carta", null, 0f, 0f, w, h, () => tela.Clicar(this));
                Botao.Direito = () => tela.PorOuTirar(Id, Zona, Lugar);
                Botao.Segurado = () => tela.PorMaisUma(Id, Zona);
                Botao.Carta = this;
                Botao.Passou = dentro => Ligar(ref hover, dentro, () =>
                {
                    var peca = p.Peca(Rect, "carta_hover", 0f, 0f, w, h);
                    peca.fillCenter = false;
                    return peca;
                });
                Botao.gameObject.AddComponent<ArrasteCarta>().Ligar(tela, this);
                Rect = (RectTransform)Botao.transform;
                arte = tela.Arte(Rect, w, h, tela.pecas.carta);
            }

            /// <param name="falta">No deck: o jogador nao tem esta copia. Ela fica apagada, como na colecao.</param>
            public void Por(int id, float x, float y, Zona? zona, bool falta = false, string raridade = null)
            {
                var c = tela.Ficha(id);
                bool outra = id != Id || Zona != zona;
                (Id, Zona, Falta, Raridade) = (id, zona, falta, raridade);
                Rect.anchoredPosition = new Vector2(x, -y);
                if (!Rect.gameObject.activeSelf)
                    Rect.gameObject.SetActive(true);
                var precisa = zona.HasValue ? 0 : tela.PrecisaNosDecks(c.Raiz);
                int tenho = zona.HasValue || precisa > 0 ? tela.contexto.Copias(c.Raiz) : raridade != null ? tela.contexto.Copias(id, raridade) : tela.contexto.Artes(id), maximo = tela.Editor.Limite(id);
                if (outra)
                {
                    Rect.name = c.Nome;
                    tela.contexto.Arte(arte, id);
                    if (regiao != null)
                        p.Tirar(regiao.rectTransform);
                    regiao = c.SoEm == null ? null : tela.SeloRegiao(Rect, c.SoEm, W < 80f ? 11f : 13f, W);
                }
                // No filtro OverFrame o jogador quer ver as artes: ficam em cor cheia, mesmo sem ter a carta.
                arte.material = (zona.HasValue ? falta : tenho == 0 && !tela.Filtro.OverFrame) ? tela.pecas.cartaApagada : tela.pecas.carta;
                Ligar(ref limite, maximo < tela.L.regras.maximoCopias, () => p.Imagem(Rect, "selos/limite_" + maximo, -7f, -7f, 32f, 32f));
                if (maximo < tela.L.regras.maximoCopias)
                    limite.sprite = tela.pecas["selos/limite_" + maximo];
                Gema(raridade == tela.pecas.Economia.raridades[0].id ? null : raridade);
                Texto(zona.HasValue ? null : precisa > 0 ? tenho + "/" + precisa : tenho.ToString(), tenho < Mathf.Max(1, precisa));
                Marcar();
            }

            // Embaixo, a esquerda: qual das raridades e esta. A comum fica sem nada.
            void Gema(string raridade)
            {
                if (raridade == seloRaridade)
                    return;
                seloRaridade = raridade;
                p.Tirar(gema);
                gema = null;
                if (raridade == null)
                    return;
                var lado = W < 80f ? 22f : 28f;
                gema = p.Forma(Rect, "raridade_da_copia", 0f, h - lado, lado, lado, new Color32(5, 9, 20, 230), new Vector4(0f, 7f, 0f, 5f)).rectTransform;
                p.Imagem(gema, "essencias/" + raridade, 2f, 2f, lado - 4f, lado - 4f);
            }

            static void Ligar(ref Image parte, bool ligada, Func<Image> criar)
            {
                if (ligada && parte == null)
                    parte = criar();
                if (parte != null && parte.gameObject.activeSelf != ligada)
                    parte.gameObject.SetActive(ligada);
            }

            void Texto(string texto, bool nenhuma)
            {
                if (texto == textoSelo && selo != null || texto == null && selo == null)
                    return;
                textoSelo = texto;
                p.Tirar(selo);
                selo = texto == null ? null : tela.SeloTenho(Rect, W, h, texto, nenhuma);
            }

            /// <summary>Selecao e destaque por tipo, sem mexer no resto.</summary>
            public void Marcar()
            {
                var escolhida = Id == tela.Selecionada && Zona == tela.ZonaSelecionada && (Zona != null || tela.RaridadeVista == null || Raridade == tela.RaridadeVista) && (Zona == null || Lugar == tela.LugarSelecionado);
                Escolhida = escolhida && Rect.gameObject.activeSelf;
                Ligar(ref marca, escolhida, () =>
                {
                    var peca = p.Peca(Rect, "carta_selecionada", 0f, 0f, W, h);
                    peca.fillCenter = false;
                    return peca;
                });
                if (escolhida)
                {
                    marca.transform.SetAsLastSibling();
                    Rect.SetAsLastSibling();
                }
                var eNova = !Zona.HasValue && tela.contexto.Nova(Id);
                Ligar(ref nova, eNova, () => BalaoNova(p, Rect, W, 15f));
                if (regiao != null) // os dois moram no mesmo canto
                    regiao.rectTransform.anchoredPosition = new Vector2(W - regiao.rectTransform.sizeDelta.x - (escolhida ? 0f : Coberta), eNova ? -18f : 0f);
                var apagada = Zona.HasValue && tela.destaque.HasValue && !(tela.destaque.Value.zona == Zona && DoTipo(tela.Ficha(Id), tela.destaque.Value.chave));
                if (apagada && grupo == null)
                    grupo = Rect.gameObject.AddComponent<CanvasGroup>();
                if (grupo != null)
                    grupo.alpha = apagada ? 0.22f : 1f;
            }

            public void Guardar()
            {
                Botao.Focar(false);
                Rect.gameObject.SetActive(false);
            }
        }
    }

    /// <summary>Arraste de uma carta. Comeca depois de 7 px, para um clique tremido nao virar arraste.</summary>
    public sealed class ArrasteCarta : MonoBehaviour, IInitializePotentialDragHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        const float Minimo = 7f;
        EditorTela tela;
        EditorTela.CartaNaTela carta;
        bool andando;

        internal void Ligar(EditorTela dono, EditorTela.CartaNaTela qual) => (tela, carta) = (dono, qual);

        public void OnInitializePotentialDrag(PointerEventData e)
        {
            e.useDragThreshold = false;
            // Outro botao apertado no meio do arraste nao pode largar a imagem da carta na tela.
            if (e.button == PointerEventData.InputButton.Left)
                andando = false;
        }

        public void OnBeginDrag(PointerEventData e) { }

        public void OnDrag(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left)
                return;
            if (carta.Botao.Segurou) // este aperto ja pos uma copia
                return;
            if (!andando && (e.position - e.pressPosition).magnitude >= Minimo)
            {
                andando = true;
                carta.Botao.PararDeSegurar();
                e.eligibleForClick = false;
                tela.ComecarArraste(carta.Id, carta.Zona, carta.W, carta.Lugar);
            }
            if (andando)
                tela.Arrastar(e.position, e.pressEventCamera);
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left)
                return;
            if (andando)
                tela.Soltar();
            andando = false;
        }

        // A carta pode sumir no meio do arraste, por exemplo ao fechar o editor.
        void OnDisable()
        {
            if (andando)
                tela.CancelarArraste();
            andando = false;
        }
    }
}
