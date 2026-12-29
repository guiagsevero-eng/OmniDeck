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
            readonly Image icone;
            Image limite, faltando, marca, hover, regiao;
            RectTransform selo;
            string textoSelo;
            RectTransform noDeck;
            int contagem;
            CanvasGroup grupo;

            public readonly RectTransform Rect;
            public readonly BotaoEditor Botao;
            public readonly float W;
            public int Id { get; private set; }
            public Zona? Zona { get; private set; }
            /// <summary>Lugar na grade da colecao, ou na lista da parte do deck.</summary>
            public int Lugar;
            /// <summary>No deck, uma copia que o jogador nao tem.</summary>
            public bool Falta { get; private set; }

            public CartaNaTela(EditorTela tela, Transform pai, float w)
            {
                (this.tela, p, W, h) = (tela, tela.p, w, w / tela.L.medidas.proporcaoCarta);
                Botao = p.Vazio(pai, "carta", null, 0f, 0f, w, h, () => tela.Clicar(this));
                Botao.Direito = () => tela.PorOuTirar(Id, Zona, Lugar);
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
                var lado = Mathf.Round(Mathf.Clamp(w * 0.36f, 24f, 36f));
                icone = SeloRaridade(p, Rect, tela.pecas.Economia.raridades[0].id, w, lado);
            }

            /// <param name="falta">No deck: o jogador nao tem esta copia. Ela fica apagada, como na colecao.</param>
            public void Por(int id, float x, float y, Zona? zona, bool falta = false)
            {
                var c = tela.Ficha(id);
                bool outra = id != Id || Zona != zona;
                (Id, Zona, Falta) = (id, zona, falta);
                Rect.anchoredPosition = new Vector2(x, -y);
                if (!Rect.gameObject.activeSelf)
                    Rect.gameObject.SetActive(true);
                int tenho = tela.contexto.Copias(c.Raiz), maximo = tela.Editor.Limite(id), quantas = tela.Editor.Contar(id);
                if (outra)
                {
                    Rect.name = c.Nome;
                    tela.contexto.Arte(arte, id);
                    icone.sprite = tela.pecas["essencias/" + c.Raridade];
                    if (regiao != null)
                        p.Tirar(regiao.rectTransform);
                    regiao = c.SoEm == null ? null : tela.SeloRegiao(Rect, c.SoEm, W < 80f ? 11f : 13f, 27f);
                }
                arte.material = (zona.HasValue ? falta : tenho == 0) ? tela.pecas.cartaApagada : tela.pecas.carta;
                Ligar(ref limite, maximo < tela.L.regras.maximoCopias, () => p.Imagem(Rect, "selos/limite_" + maximo, -7f, -7f, 32f, 32f));
                if (maximo < tela.L.regras.maximoCopias)
                    limite.sprite = tela.pecas["selos/limite_" + maximo];
                Ligar(ref faltando, falta, () => p.Imagem(Rect, "selos/faltando", -6f, h - 24f, 30f, 30f));
                Texto(zona.HasValue ? null : tenho.ToString(), tenho == 0);
                Contagem(zona.HasValue ? 0 : quantas);
                Marcar();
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

            void Contagem(int quantas)
            {
                if (quantas == contagem)
                    return;
                contagem = quantas;
                p.Tirar(noDeck);
                noDeck = quantas == 0 ? null : tela.SeloNoDeck(Rect, h, quantas.ToString());
            }

            /// <summary>Selecao e destaque por tipo, sem mexer no resto.</summary>
            public void Marcar()
            {
                var escolhida = Id == tela.Selecionada && Zona == tela.ZonaSelecionada && (Zona == null || Lugar == tela.LugarSelecionado);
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
            andando = false;
        }

        public void OnBeginDrag(PointerEventData e) { }

        public void OnDrag(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left)
                return;
            if (!andando && (e.position - e.pressPosition).magnitude >= Minimo)
            {
                andando = true;
                e.eligibleForClick = false;
                tela.ComecarArraste(carta.Id, carta.Zona, carta.W, carta.Lugar);
            }
            if (andando)
                tela.Arrastar(e.position, e.pressEventCamera);
        }

        public void OnEndDrag(PointerEventData e)
        {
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
