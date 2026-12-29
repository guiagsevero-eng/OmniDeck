using System;
using System.Threading;
using System.Threading.Tasks;
using MDPro3;
using OmniDeck.Acesso;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OmniDeck.UI
{
    /// <summary>Desenha a tela de carregamento a partir do progresso (0 a 100) informado pelo servico.</summary>
    public class CarregamentoTela : TelaAcesso
    {
        public enum Estado { Pendente, Ativa, Concluida, Erro }

        [Serializable]
        public class Etapa
        {
            public string id, mensagem;
            public float inicio, fim;
            public Sprite desenho;
            public Image circulo, icone, conector; // conector vem da etapa anterior; a primeira nao tem
            public TextMeshProUGUI rotulo;
        }

        public const float RecuoDoReflexo = 3f;

        public Etapa[] etapas;
        [Tooltip("Na ordem de Estado.")] public Sprite[] circulos;
        [Tooltip("Na ordem de Estado.")] public Color[] cores;
        public Sprite iconeConcluida, iconeErro, conectorConcluido, conectorPendente;
        public float opacidadePendente;

        public RectTransform preenchimento, janela, reflexo;
        public float larguraMinima, larguraMaxima, margemBrilho;

        public TextMeshProUGUI mensagem, porcentagem, tentar, offline;
        public Color corMensagem;
        public float distanciaTentar;

        // Constante de tempo: a barra alcanca o valor real em menos de 250 ms.
        const float Suavidade = 0.06f, VoltaSincronizar = 1.6f, CicloReflexo = 1.8f;

        ServicoCarregamento servico;
        Func<string> detalhe;
        float mostrado;
        string erro;
        bool parado;

        /// <summary>A barra ja mostra 100%.</summary>
        public bool Cheia => mostrado >= 100f;

        public void Acompanhar(ServicoCarregamento origem, Func<string> detalheDaEtapa)
        {
            servico = origem;
            detalhe = detalheDaEtapa;
            parado = JanelaWindows.MovimentoReduzido;
        }

        /// <summary>Para a barra, mostra o erro e devolve a escolha: tentar_de_novo ou jogar_offline.</summary>
        public async Task<string> FalharAsync(string texto, bool podeOffline, CancellationToken ct)
        {
            var escolha = new TaskCompletionSource<string>();
            void Escolher(string acao) => escolha.TrySetResult(acao);
            using var registro = ct.Register(() => escolha.TrySetCanceled());
            erro = InterString.Get(texto);
            Desenhar();
            offline.gameObject.SetActive(podeOffline);
            offline.rectTransform.anchoredPosition = tentar.rectTransform.anchoredPosition + new Vector2(tentar.preferredWidth + distanciaTentar * 1.5f, 0f);
            TextoHome.Pintar(offline);
            Acao += Escolher;
            ElementoHome.PorTeclado = true;
            Focar(tentar.GetComponent<ElementoHome>());
            try { return await escolha.Task; }
            finally
            {
                Acao -= Escolher;
                erro = null;
                offline.gameObject.SetActive(false);
            }
        }

        protected override void Update()
        {
            base.Update();
            if (servico == null)
                return;
            var alvo = servico.Progresso;
            mostrado = Mathf.Max(mostrado, Mathf.Lerp(mostrado, alvo, 1f - Mathf.Exp(-Time.unscaledDeltaTime / Suavidade)));
            if (alvo - mostrado < 0.1f)
                mostrado = Mathf.Max(mostrado, alvo);
            Desenhar();

            var x = parado ? -1f : Mathf.Repeat(Time.unscaledTime, CicloReflexo) / CicloReflexo;
            reflexo.anchoredPosition = new Vector2(Mathf.Lerp(-reflexo.rect.width, janela.rect.width, x), reflexo.anchoredPosition.y);
            foreach (var etapa in etapas)
                if (etapa.id == "sincronizar")
                    etapa.icone.rectTransform.localEulerAngles = parado || etapa.icone.sprite != etapa.desenho || servico.Etapa?.Id != etapa.id || erro != null
                        ? Vector3.zero : new Vector3(0f, 0f, -360f * Mathf.Repeat(Time.unscaledTime / VoltaSincronizar, 1f));
        }

        void Desenhar()
        {
            var indice = Array.FindIndex(etapas, e => e.id == servico.Etapa?.Id);
            if (indice < 0 || erro == null)
                indice = EtapaEm(mostrado);
            var texto = erro ?? (indice >= etapas.Length ? InterString.Get("Tudo pronto.")
                : etapas[indice].id == "sincronizar" ? detalhe() ?? InterString.Get("Atualizando as cartas...") : InterString.Get(etapas[indice].mensagem));
            Mostrar(mostrado, texto, erro != null, indice);
        }

        public int EtapaEm(float progresso)
        {
            var indice = Array.FindIndex(etapas, e => progresso < e.fim);
            return indice < 0 ? etapas.Length : indice;
        }

        public void Mostrar(float progresso, string texto, bool falhou = false, int? etapaAtual = null)
        {
            var largura = larguraMinima + (larguraMaxima - larguraMinima) * Mathf.Clamp01(progresso / 100f);
            preenchimento.sizeDelta = new Vector2(largura + margemBrilho * 2f, preenchimento.sizeDelta.y);
            janela.sizeDelta = preenchimento.sizeDelta - Vector2.one * RecuoDoReflexo * 2f;
            porcentagem.text = Mathf.FloorToInt(progresso) + "%";

            var atual = etapaAtual ?? EtapaEm(progresso);
            for (var i = 0; i < etapas.Length; i++)
                Pintar(etapas[i], i < atual ? Estado.Concluida : i > atual ? Estado.Pendente : falhou ? Estado.Erro : Estado.Ativa);

            mensagem.text = texto;
            mensagem.color = falhou ? cores[(int)Estado.Erro] : corMensagem;
            if (tentar.gameObject.activeSelf != falhou)
                tentar.gameObject.SetActive(falhou);
            TextoHome.Pintar(tentar);
            if (falhou)
                tentar.rectTransform.anchoredPosition = mensagem.rectTransform.anchoredPosition + new Vector2(mensagem.preferredWidth + distanciaTentar, 0f);
        }

        void Pintar(Etapa etapa, Estado estado)
        {
            etapa.circulo.sprite = circulos[(int)estado];
            etapa.icone.sprite = estado == Estado.Concluida ? iconeConcluida : estado == Estado.Erro ? iconeErro : etapa.desenho;
            etapa.icone.color = new Color(1f, 1f, 1f, estado == Estado.Pendente ? opacidadePendente : 1f);
            etapa.rotulo.color = Tema.Texto(cores[(int)estado]);
            if (etapa.conector != null)
                etapa.conector.sprite = estado == Estado.Pendente ? conectorPendente : conectorConcluido;
        }
    }
}
