using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MDPro3.UI;
using MDPro3.YGOSharp;
using MDPro3.YGOSharp.OCGWrapper.Enums;
using OmniDeck.Economia;
using TMPro;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.UI;

namespace MDPro3
{
    // A fila de mensagens do duelo so anda com messagePass ligado. Tudo aqui existe para que nenhuma falha a deixe parada.
    public partial class OcgCore
    {
        /// <summary>So os testes usam: corre antes de cada mensagem e pode lancar um erro.</summary>
        public static Action<GameMessage> ensaio;
        /// <summary>So os testes usam: quantas das proximas janelas devem falhar ao abrir.</summary>
        public static int janelasQuebradas;

        #region Mensagens

        // Pergunta do motor que ainda espera a resposta do jogador.
        Package pergunta;
        string dicaDaPergunta;
        int falhasDaPergunta;
        // A ultima pergunta respondida, para o caso de o motor recusar a resposta.
        Package respondida;
        int recusas;

        static bool EsperaResposta(GameMessage mensagem) => mensagem is
            GameMessage.SelectBattleCmd or GameMessage.SelectIdleCmd or GameMessage.SelectEffectYn or GameMessage.SelectYesNo
            or GameMessage.SelectOption or GameMessage.SelectCard or GameMessage.SelectChain or GameMessage.SelectPlace
            or GameMessage.SelectPosition or GameMessage.SelectTribute or GameMessage.SortChain or GameMessage.SelectCounter
            or GameMessage.SelectSum or GameMessage.SelectDisfield or GameMessage.SortCard or GameMessage.SelectUnselect
            or GameMessage.RockPaperScissors or GameMessage.AnnounceRace or GameMessage.AnnounceAttrib
            or GameMessage.AnnounceCard or GameMessage.AnnounceNumber;

        void Executar(Package p)
        {
            Interpretar(p);
            try
            {
                log.LogMessage(p);
            }
            catch (Exception e)
            {
                Debug.LogError($"[Duelo] O historico nao registrou {(GameMessage)p.Function}: {e}");
            }
        }

        void Interpretar(Package p)
        {
            var mensagem = (GameMessage)p.Function;
            var paraGrave = movingToGrave;
            var paraExclude = movingToExclude;
            if (EsperaResposta(mensagem) && !InIgnoranceReplay() && pergunta != p)
            {
                pergunta = p;
                dicaDaPergunta = ES_selectHint;
                falhasDaPergunta = 0;
                recusas = 0;
            }
            try
            {
                ensaio?.Invoke(mensagem);
                PracticalizeMessage(p);
            }
            catch (Exception e)
            {
                messagePass = true;
                speaking = false;
                speakBreaking = false;
                Debug.LogError($"[Duelo] Erro na mensagem {mensagem}, carta {CartaDa(p)}: {e}");
                try
                {
                    if (mensagem == GameMessage.Move)
                    {
                        movingToGrave = paraGrave;
                        movingToExclude = paraExclude;
                        Pousar(p);
                    }
                    else if (mensagem == GameMessage.Start)
                    {
                        cg.alpha = 1;
                        cg.blocksRaycasts = true;
                        buttons.SetActive(true);
                    }
                    else if (mensagem == GameMessage.Win)
                        endingAction?.Invoke(); // sem a vitoria especial, o resultado aparece do mesmo jeito
                    else if (EsperaResposta(mensagem))
                        FalhouAoPerguntar(p);
                }
                catch (Exception outro)
                {
                    Debug.LogError("[Duelo] A recuperacao tambem falhou: " + outro);
                }
            }
        }

        // O nome da carta das mensagens que comecam pelo codigo dela.
        static string CartaDa(Package p)
        {
            if ((GameMessage)p.Function is not (GameMessage.Move or GameMessage.PosChange or GameMessage.Set or GameMessage.Summoning
                or GameMessage.SpSummoning or GameMessage.FlipSummoning or GameMessage.Chaining))
                return "nenhuma";
            try
            {
                p.Data.reader.BaseStream.Seek(0, 0);
                var codigo = p.Data.reader.ReadInt32();
                return $"{CardsManager.Get(codigo).Name} ({codigo})";
            }
            catch (Exception e)
            {
                return "ilegivel: " + e.Message;
            }
        }

        // O efeito falhou no meio: a carta vai para o lugar final, visivel e sem animacao.
        void Pousar(Package p)
        {
            try
            {
                var r = p.Data.reader;
                r.BaseStream.Seek(0, 0);
                var codigo = r.ReadInt32();
                var de = r.ReadGPS();
                var para = r.ReadGPS();
                para.reason = r.ReadUInt32();
                var carta = lastMoveCard;
                var jaMudou = carta != null && carta.p != null && carta.p.controller == para.controller && carta.p.location == para.location
                    && carta.p.sequence == para.sequence && carta.p.position == para.position && carta.p.reason == para.reason;
                if (!jaMudou)
                {
                    carta = GCS_Get(de) ?? GCS_Create(de);
                    carta.CacheData();
                    carta.SetCode(codigo);
                    carta.Move(para, true);
                }
                carta.Assentar();
                needRefreshHand0 = true;
                needRefreshHand1 = true;
                RefreshHandCardPosition();
                RefreshBgState();
            }
            catch (Exception e)
            {
                Debug.LogError("[Duelo] Nao foi possivel recolocar a carta: " + e);
            }
            messagePass = true;
        }

        #endregion

        #region Janelas

        /// <summary>Abre uma janela do duelo. A Addressables nao lanca erro quando falha: e preciso olhar o Status.</summary>
        void AbrirJanela<T>(string nome, Action<T> mostrar, Action semPergunta = null) where T : PopupDuel
        {
            var dona = pergunta;
            var chave = nome;
            if (janelasQuebradas > 0)
            {
                janelasQuebradas--;
                chave += "_ensaio";
            }
            Addressables.InstantiateAsync(chave).Completed += resultado =>
            {
                Exception erro;
                if (resultado.Status == AsyncOperationStatus.Succeeded && resultado.Result != null)
                    try
                    {
                        resultado.Result.transform.SetParent(popup, false);
                        mostrar(resultado.Result.GetComponent<T>());
                        return;
                    }
                    catch (Exception e)
                    {
                        erro = e;
                        Destroy(resultado.Result);
                    }
                else
                {
                    erro = resultado.OperationException;
                    Addressables.Release(resultado);
                }
                Debug.LogError($"[Duelo] A janela {nome} nao abriu na mensagem {currentMessage}: {erro}");
                if (dona != null)
                    FalhouAoPerguntar(dona);
                else
                {
                    SoltarJanela();
                    messagePass = true;
                    semPergunta?.Invoke();
                }
            };
        }

        void SoltarJanela()
        {
            if (currentPopup != null)
            {
                currentPopup.whenQuitDo = null;
                Destroy(currentPopup.gameObject);
                currentPopup = null;
            }
            ComAnuncios(a => a.FecharPergunta());
            returnAction = null;
        }

        // Primeiro tenta de novo. Depois, so a corrente sem carta obrigatoria tem uma resposta neutra: nunca se escolhe uma carta pelo jogador.
        void FalhouAoPerguntar(Package p)
        {
            if (pergunta != p) // ja respondida
                return;
            SoltarJanela();
            falhasDaPergunta++;
            if (falhasDaPergunta == 1)
                StartCoroutine(PerguntarDeNovo(p));
            else if ((GameMessage)p.Function == GameMessage.SelectChain && !TemObrigatoria(p))
            {
                Debug.LogError("[Duelo] A escolha da corrente falhou duas vezes: respondido que nao.");
                OnResend();
            }
            else
                AvisarFalha(p);
        }

        // O motor nao repete a pergunta quando recusa a resposta: sem abrir de novo, o duelo ficaria esperando para sempre.
        void RespostaRecusada()
        {
            if (condition != Condition.Duel || respondida == null || pergunta != null)
                return;
            var p = respondida;
            Debug.LogError($"[Duelo] O motor recusou a resposta de {(GameMessage)p.Function}");
            MessageManager.Cast(InterString.Get("Essa escolha não vale. Escolha de novo."));
            pergunta = p;
            falhasDaPergunta = 0;
            if (++recusas <= 3)
                StartCoroutine(PerguntarDeNovo(p));
            else
                AvisarFalha(p); // recusada de novo e de novo: quem decide se tenta outra vez e o jogador
        }

        IEnumerator PerguntarDeNovo(Package p)
        {
            yield return null;
            if (pergunta != p || !showing)
                yield break;
            Debug.LogWarning($"[Duelo] Perguntando de novo: {(GameMessage)p.Function}");
            ClearResponse(); // a primeira tentativa pode ter deixado efeitos e botoes nas cartas
            ES_selectHint = dicaDaPergunta;
            currentMessage = (GameMessage)p.Function;
            Interpretar(p);
        }

        // Mesma leitura da mensagem SelectChain: o "obrigatorio" vem em cada carta.
        static bool TemObrigatoria(Package p)
        {
            var r = p.Data.reader;
            r.BaseStream.Seek(1, 0);
            var quantas = r.ReadByte();
            r.BaseStream.Seek(9, System.IO.SeekOrigin.Current);
            for (var i = 0; i < quantas; i++)
            {
                r.ReadByte();
                if (r.ReadByte() != 0)
                    return true;
                r.BaseStream.Seek(12, System.IO.SeekOrigin.Current);
            }
            return false;
        }

        GameObject avisoDeFalha;

        // Montado por codigo: depender de outro pacote aqui repetiria o defeito.
        void AvisarFalha(Package p)
        {
            FecharAvisoDeFalha();
            var tela = Kit.Caixa(popup, "AvisoDeFalha", 0f, 0f, 1920f, 1080f);
            tela.anchorMin = tela.anchorMax = tela.pivot = Vector2.one / 2f;
            avisoDeFalha = tela.gameObject;
            Kit.Imagem(tela, "Sombra", -1920f, -1080f, 5760f, 3240f, null, new Color(0f, 0f, 0f, 0.6f)).raycastTarget = true;
            var painel = Kit.Painel(tela, "Painel", 530f, 370f, 860f, 340f);
            Kit.Texto(painel, "Titulo", 40f, 30f, 780f, 60f, "A escolha não abriu", 40f, HorizontalAlignmentOptions.Center, true);
            var texto = Kit.Texto(painel, "Texto", 60f, 100f, 740f, 100f, "O duelo espera a sua resposta. Nenhuma carta foi escolhida por você.", 28f, HorizontalAlignmentOptions.Center);
            texto.textWrappingMode = TextWrappingModes.Normal;
            Kit.BotaoTexto(painel, "TentarDeNovo", 60f, 230f, 350f, 74f, "Tentar de novo", () =>
            {
                FecharAvisoDeFalha();
                StartCoroutine(PerguntarDeNovo(p));
            }, true);
            Kit.BotaoTexto(painel, "EncerrarDuelo", 450f, 230f, 350f, 74f, "Encerrar duelo", () =>
            {
                FecharAvisoDeFalha();
                Desistir();
            });
        }

        void FecharAvisoDeFalha()
        {
            if (avisoDeFalha != null)
                Destroy(avisoDeFalha);
            avisoDeFalha = null;
        }

        void EsquecerPergunta()
        {
            pergunta = null;
            FecharAVez();
            FecharAvisoDeFalha();
        }

        #endregion

        #region Vigia

        /// <summary>Maior tempo que a fila esperou uma animacao, em segundos.</summary>
        public static float maiorEspera;
        public static string maiorEsperaEm = "";
        // A carta sai do efeito e vai para o lugar dela. Chamado pelo aviso da animacao ou, se ele se perder, pelo fim dela.
        public void ConcluirMovimentoEspecial()
        {
            if (nextMoveAction == null)
                return;
            nextMoveAction = null;
            var carta = lastMoveCard;
            if (carta == null || carta.model == null)
            {
                messagePass = true;
                return;
            }
            carta.model.SetActive(true);
            carta.ResetModelRotation();
            var alvo = nextMoveManager == null ? null : nextMoveManager.GetElement<Transform>("DummyCard01");
            if (alvo != null)
            {
                carta.model.transform.position = alvo.position;
                carta.model.transform.eulerAngles = new Vector3(-alvo.eulerAngles.x, 0f, 0f);
            }
            carta.Move(carta.p, false, 0f, nextMoveTime);
            DG.Tweening.DOTween.To(v => { }, 0, 0, nextMoveTime).onComplete = () => messagePass = true;
        }

        public static int filasSoltas;

        const float LimiteDaFila = 15f;
        float filaParada;

        void Vigiar()
        {
            if (packages.Count == 0 || !campoPronto || messagePass || speaking || waitForNoWaitingVoice || currentPopup != null || Anuncios != null && Anuncios.Perguntando || avisoDeFalha != null || PausedBySettings)
            {
                filaParada = 0f;
                return;
            }
            filaParada += Mathf.Min(Time.unscaledDeltaTime, 0.1f); // um engasgo do disco nao conta como animacao longa
            if (filaParada > maiorEspera)
            {
                maiorEspera = filaParada;
                maiorEsperaEm = lastMessage.ToString();
            }
            if (filaParada < LimiteDaFila)
                return;

            filaParada = 0f;
            filasSoltas++;
            var carta = lastMoveCard;
            Debug.LogError($"[Duelo] Fila parada ha {LimiteDaFila} s; solta pelo vigia. Ultima mensagem {lastMessage}, proximas {string.Join(", ", packages.Take(5).Select(x => (GameMessage)x.Function))} ({packages.Count}), "
                + $"turno {turns}, fase {phase}, condicao {condition}, ultima carta {(carta == null ? "nenhuma" : $"{carta.GetData().Name} ({carta.GetData().Id}) em {carta.p.location:X}/{carta.p.sequence}, animando {carta.Animando}")}, "
                + $"cemiterio {movingToGrave}, banidas {movingToExclude}, materiais {materialCards.Count}, invocando {TimelineManager.inSummonMaterial}, pouso pendente {startCard != null}, movimento especial {nextMoveAction != null}, "
                + $"espera ate {MessageBeginTime} de {Program.TimePassed()}, janela {(currentPopup == null ? "nenhuma" : currentPopup.name)}, pergunta {(pergunta == null ? "nenhuma" : ((GameMessage)pergunta.Function).ToString())}");
            nextMoveAction = null;
            if (startCard != null)
                Program.instance.timeline_.SemAnimacao();
            foreach (var c in cards)
                if (c.Animando)
                    c.Assentar();
            messagePass = true;
        }

        #endregion
    }
}
