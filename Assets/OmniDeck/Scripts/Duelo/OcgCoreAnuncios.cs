using System;
using System.Collections.Generic;
using System.Linq;
using MDPro3.UI;
using MDPro3.YGOSharp.OCGWrapper.Enums;
using OmniDeck.Decks;
using OmniDeck.Duelo;
using UnityEngine;
using UnityEngine.UI;

namespace MDPro3
{
    // Anuncios, corrente e vez de responder. Nada daqui pode parar a fila do duelo.
    public partial class OcgCore
    {
        /// <summary>So os testes usam: quantos dos proximos anuncios devem falhar.</summary>
        public static int anunciosQuebrados;
        public static int anunciosComFalha;

        public AnunciosTela Anuncios { get; private set; }
        // O oponente acabou de invocar e ainda cabe uma resposta.
        bool oponenteInvocou;

        void ComAnuncios(Action<AnunciosTela> fazer)
        {
            try
            {
                if (Anuncios == null)
                    MontarAnuncios();
                fazer(Anuncios);
            }
            catch (Exception e)
            {
                anunciosComFalha++;
                Debug.LogError($"[Duelo] O anuncio falhou na mensagem {currentMessage}; o duelo segue: {e}");
            }
        }

        void MontarAnuncios()
        {
            var modelo = Resources.Load<GameObject>(AnunciosTela.Recurso);
            if (modelo == null)
                throw new InvalidOperationException("prefab ausente: " + AnunciosTela.Recurso);
            var rect = (RectTransform)Instantiate(modelo, popup.parent, false).transform;
            rect.SetSiblingIndex(popup.GetSiblingIndex()); // as janelas ficam na frente
            TelaEditorDeck.Esticar(rect);
            rect.localScale = Vector3.one;
            rect.localPosition = Vector3.zero;
            var tela = rect.GetComponent<AnunciosTela>();
            tela.Montar(new ContextoAnuncios(this));
            tela.TrocarModo += OnTiming;
            Tools.ChangeLayer(rect.gameObject, popup.gameObject.layer);
            Anuncios = tela;
        }

        void LimparAnuncios()
        {
            oponenteInvocou = false;
            if (Anuncios != null)
                ComAnuncios(a => a.Limpar());
        }

        internal void AnunciarCarta(TipoAnuncio tipo, GameCard carta)
        {
            if (carta == null || !GetAutoInfo())
                return;
            ComAnuncios(a =>
            {
                if (anunciosQuebrados > 0)
                {
                    anunciosQuebrados--;
                    throw new InvalidOperationException("erro de ensaio");
                }
                a.Anunciar(tipo, carta, carta.GetData().Name, carta.p.controller == 0);
                Tools.ChangeLayer(a.gameObject, popup.gameObject.layer);
            });
        }

        static TipoAnuncio AcaoDe(GameCard carta)
        {
            var naMesa = (carta.p.location & ((uint)CardLocation.SpellZone | (uint)CardLocation.Hand)) > 0;
            var dados = carta.GetData();
            return naMesa && dados.HasType(CardType.Spell) ? TipoAnuncio.Magia : naMesa && dados.HasType(CardType.Trap) ? TipoAnuncio.Armadilha : TipoAnuncio.Efeito;
        }

        // Chaining: codigo, lugar da carta, 3 bytes com o lugar da ativacao, a descricao do efeito e o numero do elo.
        static string EfeitoDaMensagem(Package p)
        {
            var r = p.Data.reader;
            r.BaseStream.Seek(4 + 4 + 3, 0);
            if (r.BaseStream.Length - r.BaseStream.Position < 4)
                return string.Empty;
            var descricao = r.ReadInt32();
            return descricao == 0 ? string.Empty : StringHelper.Get(descricao);
        }

        void EncadearNaColuna(Package p, GameCard carta, int codigo)
        {
            AnunciarCarta(AcaoDe(carta), carta);
            var n = cardsInChain.Count;
            NaCorrente(a => a.NovoElo(n, carta, codigo, carta.GetData().Name, EfeitoDaMensagem(p), carta.p.controller == 0));
        }

        void NaCorrente(Action<AnunciosTela> fazer) => ComAnuncios(a =>
        {
            fazer(a);
            Tools.ChangeLayer(a.gameObject, popup.gameObject.layer);
        });

        /// <summary>Pergunta na propria coluna da corrente, sem janela por cima do campo.</summary>
        void PerguntarCorrente(List<GameCard> cartas, bool obrigatorio)
        {
            var dona = pergunta;
            if (Anuncios == null)
                MontarAnuncios();
            if (janelasQuebradas > 0)
            {
                janelasQuebradas--;
                throw new InvalidOperationException("erro de ensaio");
            }
            var opcoes = new List<Candidata>();
            foreach (var carta in cartas)
            {
                var opcao = new Candidata { carta = carta, codigo = carta.GetData().Id, nome = carta.GetData().Name };
                foreach (var efeito in carta.effects)
                    opcao.efeitos.Add((efeito.desc, efeito.ptr));
                opcoes.Add(opcao);
            }
            var (titulo, texto) = TituloDaVez(obrigatorio);
            void Escolher(int resposta)
            {
                returnAction = null;
                if (pergunta != dona) // so uma resposta por pergunta
                    return;
                foreach (var opcao in opcoes.Where(o => o.efeitos.Any(e => e.resposta == resposta)))
                    lastSelectedCard = opcao.codigo;
                AudioManager.PlaySE("SE_DUEL_DECIDE");
                var escrita = new BinaryMaster();
                escrita.writer.Write(resposta);
                SendReturn(escrita.Get());
                Sleep(35);
            }
            void Recusar()
            {
                returnAction = null;
                if (pergunta != dona)
                    return;
                AudioManager.PlaySE("SE_DUEL_CANCEL");
                OnResend();
                Sleep(20);
            }
            Anuncios.Perguntar(titulo, texto, opcoes, Escolher, obrigatorio ? null : (Action)Recusar);
            returnAction = Anuncios.Passar; // Esc, botao direito e voltar do controle
            Tools.ChangeLayer(Anuncios.gameObject, popup.gameObject.layer);
        }

        (string titulo, string texto) TituloDaVez(bool obrigatorio)
        {
            var oQue = InterString.Get("Clique em uma carta que brilha ou passe.");
            if (cardsInChain.Count > 0)
            {
                var ultimo = cardsInChain.Count - 1;
                var texto = ContextoDoJogo.Frase("[?] ativou [?].", controllerInChain[ultimo] == 0 ? InterString.Get("Você") : player1Name.text, cardsInChain[ultimo].GetData().Name);
                return obrigatorio ? (InterString.Get("Escolha qual efeito ativar"), texto) : (InterString.Get("Sua vez de responder"), texto + " " + oQue);
            }
            if (obrigatorio)
                return (InterString.Get("Escolha qual efeito ativar"), InterString.Get("Este efeito é obrigatório."));
            return (oponenteInvocou ? InterString.Get("O oponente invocou. Quer responder?") : InterString.Get("Quer ativar uma carta?"), string.IsNullOrWhiteSpace(ES_hint) ? oQue : ES_hint + ". " + oQue);
        }

        // Sem carta para responder, a corrente so segue. O aviso existe para quando havia carta e o modo passou sozinho
        // depois de algo do oponente.
        void AvisarQuePassou(int possiveis)
        {
            oponenteInvocou = false;
            var elos = cardsInChain.Count;
            if (possiveis > 0 && (elos == 0 || controllerInChain[elos - 1] != 0))
                NaCorrente(a => a.Avisar(InterString.Get("Você passou ([?])", a.NomeDoModo(chainCondition.ToString()))));
        }

        void FecharAVez()
        {
            if (Anuncios == null || !Anuncios.Perguntando)
                return;
            returnAction = null;
            ComAnuncios(a => a.FecharPergunta());
        }

        void MostrarModo(bool visivel)
        {
            ComAnuncios(a =>
            {
                a.Modo(visivel ? chainCondition.ToString() : null);
                Tools.ChangeLayer(a.gameObject, popup.gameObject.layer);
            });
            // Sem a peca nova, o botao antigo continua servindo.
            buttonTiming.gameObject.SetActive(visivel && Anuncios == null);
        }

        // Fala do robo: perto do retrato dele, fora do caminho da etiqueta.
        bool FalouORobo(int jogador, string texto)
        {
            if (!showing || !Room.fromSolo || jogador > 3 || jogador == Room.selfType)
                return false;
            NaCorrente(a => a.Falar(texto));
            return true;
        }

        sealed class ContextoAnuncios : IContextoAnuncios
        {
            readonly OcgCore duelo;
            readonly HashSet<GameCard> opcoes = new HashSet<GameCard>();
            bool abriTexto;

            public ContextoAnuncios(OcgCore dono) => duelo = dono;

            public bool Livre => Program.instance.currentSubServant == null;
            public bool Teclas => !Program.instance.ui_.chatPanel.showing && !inputMode && !Program.instance.ui_.cardDetail.showing;
            public bool Botoes => duelo.buttons.activeInHierarchy;
            public int? Segundos => duelo.timerHandler != null && duelo.timerHandler.timeLimit > 0 && duelo.timerHandler.player == 0 ? duelo.timerHandler.Restante : (int?)null;
            public string Traduzir(string frase, params string[] valores) => ContextoDoJogo.Frase(frase, valores);

            public bool Lugar(object quem, out Rect lugar)
            {
                lugar = Rect.zero;
                var carta = (GameCard)quem;
                if (carta == null || carta.p == null)
                    return false;
                var camera = Program.instance.camera_.cameraMain;
                if (carta.model == null)
                {
                    var meio = camera.WorldToViewportPoint(GameCard.GetCardPosition(carta.p, carta));
                    if (meio.z <= 0f || meio.x < 0f || meio.x > 1f || meio.y < 0f || meio.y > 1f)
                        return false;
                    var (w, h) = (0.13f * Screen.height / Screen.width * 0.7f, 0.13f);
                    lugar = new Rect(meio.x - w / 2f, 1f - meio.y - h / 2f, w, h);
                    return true;
                }
                var caixa = carta.manager.GetElement<Transform>("CardModel").GetChild(1).GetComponent<Renderer>().bounds;
                Vector2 menor = Vector2.one * 10f, maior = Vector2.one * -10f;
                for (var i = 0; i < 8; i++)
                {
                    Vector2 v = camera.WorldToViewportPoint(caixa.center + Vector3.Scale(caixa.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2) * 2 - 1)));
                    (menor, maior) = (Vector2.Min(menor, v), Vector2.Max(maior, v));
                }
                lugar = Rect.MinMaxRect(menor.x, 1f - maior.y, maior.x, 1f - menor.y);
                return lugar.center.x > -0.1f && lugar.center.x < 1.1f && lugar.center.y > -0.2f && lugar.center.y < 1.2f;
            }

            public void Arte(RawImage destino, int codigo)
            {
                destino.texture = TextureManager.container.unknownCard.texture;
                duelo.StartCoroutine(Program.instance.texture_.LoadCardToRawImageWithoutMaterialAsync(destino, codigo));
            }

            public bool Brilhar(object quem, bool ligado, bool minha, bool opcao)
            {
                var carta = (GameCard)quem;
                if (carta == null)
                    return false;
                if (opcao && ligado)
                    opcoes.Add(carta);
                else if (opcao)
                    opcoes.Remove(carta);
                else if (opcoes.Contains(carta))
                    return true; // continua acesa como resposta possivel
                return carta.Destacar(ligado, opcao || !minha);
            }

            public void Texto(object quem, int codigo, bool aberto)
            {
                if (!aberto)
                {
                    if (abriTexto)
                        duelo.description.Hide();
                    abriTexto = false;
                    return;
                }
                abriTexto = true;
                var carta = (GameCard)quem;
                if (carta != null && carta.GetData().Id == codigo)
                    duelo.description.Show(carta, null);
                else
                    duelo.description.Show(null, null, codigo, carta != null ? carta.p : new GPS());
            }
        }
    }
}
