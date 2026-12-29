using System.Collections.Generic;
using System.Linq;
using MDPro3;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace OmniDeck.UI
{
    /// <summary>Controla a home: escala, foco, acoes e carga da arte e das noticias.</summary>
    public class HomeTela : MonoBehaviour, ITelaOmni
    {
        public RectTransform Palco;
        public ArteHome Arte;
        public CarrosselNoticias Carrossel;
        public PainelJogador Jogador;
        public TextMeshProUGUI versao;
        public GameObject avisoNotificacoes, minimizar, maximizar;

        public bool Sincronizar { get; set; } = true;

        readonly Dictionary<string, GameObject> avisos = new Dictionary<string, GameObject>();
        RoteadorHome roteador;
        ElementoHome[] elementos;
        ContadorMoeda[] contadores;
        Vector2 tamanho;
        FullScreenMode? modo;

        public ElementoHome Ultimo { get; set; }
        public IReadOnlyList<ElementoHome> Elementos => elementos;

        /// <summary>Monta a home dentro de uma tela existente, ocupando o espaco inteiro.</summary>
        public static HomeTela Criar(GameObject prefab, Transform destino)
        {
            var rect = (RectTransform)Instantiate(prefab, destino, false).transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            rect.localScale = Vector3.one;
            rect.localPosition = Vector3.zero;
            // A camera da interface so desenha a camada da tela que nos recebe.
            Tools.ChangeLayer(rect.gameObject, LayerMask.LayerToName(destino.gameObject.layer));
            return rect.GetComponent<HomeTela>();
        }

        void Awake()
        {
            roteador = new RoteadorHome(this);
            elementos = GetComponentsInChildren<ElementoHome>(true);
            contadores = GetComponentsInChildren<ContadorMoeda>(true);
            avisoNotificacoes.SetActive(false); // ainda nao ha servico de notificacoes
        }

        public void Mostrar()
        {
            versao.text = "v" + Application.version;
            foreach (var texto in GetComponentsInChildren<TextoHome>(true))
                texto.Atualizar();
            Jogador.Atualizar();
            Saldos();
            Economia.Missoes.Renovar();
            Avisar("abrir_missoes", Economia.Missoes.Prontas() > 0);
            Avisar("abrir_presentes", Economia.Passe.Prontas() > 0 || Economia.Recompensas.Pronta);
            Arte.Carregar();
            Carrossel.Carregar();
        }

        // Sem servidor so existe a moeda padrao; a premium aparece quando o apoio for ligado em moedas.json.
        // -saldoexemplo mostra as duas com os valores de exemplo, para conferir o visual.
        void Saldos()
        {
            var exemplo = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-saldoexemplo") >= 0;
            foreach (var contador in contadores)
            {
                var padrao = contador.moeda == Economia.Moeda.Padrao;
                contador.gameObject.SetActive(padrao || exemplo || Economia.Moedas.ApoioAtivo);
                contador.Definir(exemplo ? Economia.Moedas.De(contador.moeda).saldoExemplo : padrao ? Economia.Conta.Atual.moedas : (long?)null);
            }
        }

        // Ponto vermelho so quando ha recompensa de verdade para resgatar. Copia a posicao do ponto do sino.
        void Avisar(string acao, bool ha)
        {
            if (!avisos.TryGetValue(acao, out var ponto))
            {
                if (!ha)
                    return;
                var sino = (RectTransform)elementos.First(e => e.acao == "abrir_notificacoes").transform;
                var icone = (RectTransform)elementos.First(e => e.acao == acao).transform;
                avisos[acao] = ponto = Instantiate(avisoNotificacoes, avisoNotificacoes.transform.parent);
                ponto.transform.position = avisoNotificacoes.transform.position + icone.TransformPoint(icone.rect.center) - sino.TransformPoint(sino.rect.center);
            }
            ponto.SetActive(ha);
        }

        /// <summary>Libera a arte e as imagens das noticias enquanto outra tela esta aberta.</summary>
        public void Ocultar()
        {
            Carrossel.Descarregar();
            Arte.Descarregar();
            QualitySettings.vSyncCount = 0; // fora da home vale o limite de FPS das configuracoes
        }

        void Update()
        {
            // Acompanha o monitor: 60 quadros soltos em uma tela de 144 ou 165 Hz fazem a arte tremer.
            if (Sincronizar && QualitySettings.vSyncCount != 1)
                QualitySettings.vSyncCount = 1;
            var espaco = ((RectTransform)transform).rect.size;
            if (espaco != tamanho && espaco.x > 0f)
            {
                tamanho = espaco;
                Palco.localScale = Vector3.one * Mathf.Min(espaco.x / Palco.rect.width, espaco.y / Palco.rect.height);
                foreach (var elemento in elementos)
                    elemento.MedirCentro(Palco);
            }
            if (modo != Screen.fullScreenMode)
            {
                modo = Screen.fullScreenMode;
                minimizar.SetActive(!JanelaWindows.Exclusiva);
                maximizar.SetActive(!JanelaWindows.Exclusiva);
                JanelaWindows.AjustarBorda();
            }
        }

        public void Acionar(ElementoHome elemento)
        {
            if (elemento.tipo != ElementoHome.Tipo.Ponto && !elemento.acao.StartsWith("noticia_"))
                AudioManager.PlaySE("SE_MENU_DECIDE");
            if (elemento.tipo == ElementoHome.Tipo.Banner)
                roteador.Encaminhar(Carrossel.AcaoAtual);
            else if (elemento.tipo == ElementoHome.Tipo.Ponto)
                Carrossel.Ir(int.Parse(elemento.acao));
            else
                roteador.Encaminhar(elemento.acao);
        }

        RectTransform ITelaOmni.Area => Palco;
        UnityEngine.UI.Selectable ITelaOmni.Vizinho(ElementoHome origem, Vector2 direcao) => Vizinho(origem, direcao);

        /// <summary>Elemento mais proximo na direcao pedida; desvio lateral pesa o dobro.</summary>
        public ElementoHome Vizinho(ElementoHome origem, Vector2 direcao)
        {
            ElementoHome melhor = null;
            var menor = float.MaxValue;
            foreach (var candidato in elementos)
            {
                if (candidato == origem || !candidato.focavel || !candidato.IsActive() || !candidato.IsInteractable())
                    continue;
                var d = candidato.Centro - origem.Centro;
                var avanco = Vector2.Dot(d, direcao);
                var lateral = Mathf.Abs(d.x * direcao.y) + Mathf.Abs(d.y * direcao.x);
                if (avanco > 8f && avanco + lateral * 2f < menor)
                {
                    menor = avanco + lateral * 2f;
                    melhor = candidato;
                }
            }
            return melhor;
        }

        public void Focar()
        {
            ElementoHome.PorTeclado = true;
            var alvo = Ultimo != null ? Ultimo : elementos.First(e => e.acao == "abrir_modo_ia");
            EventSystem.current.SetSelectedGameObject(null);
            EventSystem.current.SetSelectedGameObject(alvo.gameObject);
        }
    }
}
