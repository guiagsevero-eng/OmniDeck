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
        [Serializable]
        public class Etapa
        {
            public string id, mensagem;
            public float inicio, fim;
        }

        public const float RecuoDoReflexo = 3f;

        public Etapa[] etapas;

        public RectTransform preenchimento, janela, reflexo;
        public float larguraMinima, larguraMaxima, margemBrilho;

        public TextMeshProUGUI mensagem, porcentagem, tentar, offline;
        public TextMeshProUGUI[] pontos;
        public Color corMensagem, corErro;
        public float distanciaTentar;

        const float CicloReflexo = 1.8f, CicloPontos = 1.2f, Salto = 11f, EspacoDosPontos = 13f;
        // Porcentos por segundo: o limite de quem esta atrasada. Assim nenhuma etapa rapida vira um pulo.
        const float MaisRapida = 60f, Reacao = 0.25f;

        ServicoCarregamento servico;
        Func<string> detalhe;
        float mostrado, ritmo = 12f, velocidade;
        string erro;
        bool parado;

        /// <summary>A barra ja mostra 100%.</summary>
        public bool Cheia => mostrado >= 100f;
        public float Mostrado => mostrado;

        /// <param name="segundos">Quanto a abertura deve demorar: da o ritmo da barra.</param>
        public void Acompanhar(ServicoCarregamento origem, Func<string> detalheDaEtapa, float segundos)
        {
            servico = origem;
            detalhe = detalheDaEtapa;
            ritmo = 100f / Mathf.Max(1f, segundos);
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
            Avancar(Mathf.Min(Time.unscaledDeltaTime, 0.05f)); // um quadro longo nao vira um salto
            Desenhar();

            var x = parado ? -1f : Mathf.Repeat(Time.unscaledTime, CicloReflexo) / CicloReflexo;
            reflexo.anchoredPosition = new Vector2(Mathf.Lerp(-reflexo.rect.width, janela.rect.width, x), reflexo.anchoredPosition.y);
        }

        // Anda no ritmo da abertura, acelera quando o trabalho esta na frente e freia antes do fim da etapa que ainda nao acabou.
        void Avancar(float dt)
        {
            if (erro != null)
            {
                velocidade = 0f;
                return;
            }
            var pronto = servico.Etapa == null;
            var teto = pronto ? 100f : servico.Fim;
            var desejada = Mathf.Max(ritmo, (servico.Progresso - mostrado) / 0.4f);
            if (pronto)
                desejada = MaisRapida;
            else
                desejada = Mathf.Min(desejada, (teto - mostrado) / 1.5f);
            velocidade = Mathf.Lerp(velocidade, Mathf.Clamp(desejada, 0f, MaisRapida), 1f - Mathf.Exp(-dt / Reacao));
            mostrado = Mathf.Min(teto, mostrado + velocidade * dt);
        }

        void Desenhar()
        {
            var indice = Array.FindIndex(etapas, e => e.id == servico.Etapa?.Id);
            if (indice < 0 || erro == null)
                indice = EtapaEm(mostrado);
            var texto = erro ?? (indice >= etapas.Length ? InterString.Get("Tudo pronto")
                : (etapas[indice].id == "sincronizar" ? detalhe() : null) ?? InterString.Get(etapas[indice].mensagem));
            Mostrar(mostrado, texto, erro != null);
        }

        public int EtapaEm(float progresso)
        {
            var indice = Array.FindIndex(etapas, e => progresso < e.fim);
            return indice < 0 ? etapas.Length : indice;
        }

        public void Mostrar(float progresso, string texto, bool falhou = false)
        {
            var largura = larguraMinima + (larguraMaxima - larguraMinima) * Mathf.Clamp01(progresso / 100f);
            preenchimento.sizeDelta = new Vector2(largura + margemBrilho * 2f, preenchimento.sizeDelta.y);
            janela.sizeDelta = preenchimento.sizeDelta - Vector2.one * RecuoDoReflexo * 2f;
            porcentagem.text = Mathf.FloorToInt(progresso) + "%";

            mensagem.text = falhou ? texto : texto.TrimEnd('.', '…');
            mensagem.color = falhou ? corErro : corMensagem;
            Pontos(!falhou && texto.Length > 0 && progresso < 100f);
            if (tentar.gameObject.activeSelf != falhou)
                tentar.gameObject.SetActive(falhou);
            TextoHome.Pintar(tentar);
            if (falhou)
                tentar.rectTransform.anchoredPosition = mensagem.rectTransform.anchoredPosition + new Vector2(mensagem.preferredWidth + distanciaTentar, 0f);
        }

        // Tres pontos que pulam em sequencia depois do texto.
        void Pontos(bool visiveis)
        {
            var inicio = mensagem.rectTransform.anchoredPosition + new Vector2(visiveis ? mensagem.preferredWidth + 5f : 0f, 0f);
            for (var i = 0; i < pontos.Length; i++)
            {
                if (pontos[i].gameObject.activeSelf != visiveis)
                    pontos[i].gameObject.SetActive(visiveis);
                var vez = Mathf.Repeat(Time.unscaledTime / CicloPontos - i * 0.14f, 1f) / 0.45f;
                var altura = parado || !Application.isPlaying || vez > 1f ? 0f : Mathf.Sin(vez * Mathf.PI) * Salto;
                pontos[i].rectTransform.anchoredPosition = inicio + new Vector2(i * EspacoDosPontos, altura);
            }
        }
    }
}
