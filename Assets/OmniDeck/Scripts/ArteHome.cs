using System.Collections;
using MDPro3;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using YgomSystem.UI;

namespace OmniDeck.UI
{
    /// <summary>Arte da home: o papel de parede sorteado, que flutua e acompanha o mouse, e os raios. Sem papel, fica so o fundo.</summary>
    public class ArteHome : MonoBehaviour
    {
        public RectTransform movel, papel;
        public Image[] raios;
        [Tooltip("Pecas que aparecem so enquanto nao ha papel de parede.")]
        public GameObject[] semPapel = new GameObject[0];

        static readonly float[] Ciclos = { 4.7f, 6.1f };
        // Instante do ciclo (0 a 1) e brilho a partir dele, como no prototipo.
        static readonly Vector2[] Piscadas =
            { new Vector2(0f, 1f), new Vector2(0.42f, 0.35f), new Vector2(0.44f, 1f), new Vector2(0.47f, 0.2f), new Vector2(0.5f, 0.9f), new Vector2(0.78f, 0.5f), new Vector2(0.8f, 1f) };

        Vector2 mouse;
        bool parado;
        int pedido;
        GameObject instancia;

        public bool Pronta { get; private set; }

        void Awake() => PixelInteiro(false);

        /// <summary>O canvas do jogo arredonda tudo para o pixel; em um movimento lento isso vira degrau, entao aqui fica desligado.</summary>
        public void PixelInteiro(bool ligado)
        {
            var canvas = GetComponent<Canvas>();
            canvas.overridePixelPerfect = true;
            canvas.pixelPerfect = ligado;
        }

        public void Carregar()
        {
            parado = JanelaWindows.MovimentoReduzido;
            movel.anchoredPosition = Vector2.zero;
            foreach (var raio in raios)
                raio.color = Color.white;
            // Na entrada do jogo ainda nao existe Program.
            var dono = Program.instance != null ? (MonoBehaviour)Program.instance : this;
            dono.StartCoroutine(CarregarAsync(++pedido, Tema.Atual.nome));
        }

        /// <summary>Usa a arte que outra tela ja carregou, sem ler o pacote de novo.</summary>
        public void Copiar(ArteHome outra)
        {
            parado = JanelaWindows.MovimentoReduzido;
            SemPapel(outra.instancia == null);
            if (outra.instancia != null)
                instancia = Instantiate(outra.instancia, papel, false);
            Pronta = true;
        }

        IEnumerator CarregarAsync(int numero, string nome)
        {
            Pronta = false;
            var carga = ABLoader.LoadFromFolderAsync("MasterDuel/Wallpaper/" + nome);
            while (carga.MoveNext())
                yield return null;
            var pacote = carga.Current;
            if (numero != pedido || this == null)
            {
                if (pacote != null) Destroy(pacote);
                yield break;
            }

            Limpar();
            var arte = pacote != null && pacote.transform.childCount > 0 ? pacote.transform.GetChild(0) as RectTransform : null;
            SemPapel(arte == null);
            if (arte != null)
            {
                Preparar(arte, papel);
                instancia = arte.gameObject;
            }
            else
                Debug.LogWarning("[Home] papel de parede sem arte: " + nome);
            if (pacote != null)
                Destroy(pacote);
            Pronta = true;
        }

        public void SemPapel(bool falta)
        {
            foreach (var peca in semPapel)
                peca.SetActive(falta);
        }

        /// <summary>Encaixa o papel no quadro da home com a transparencia final de cada camada.</summary>
        public static void Preparar(RectTransform arte, RectTransform destino)
        {
            arte.SetParent(destino, false);
            foreach (var parte in arte.GetComponentsInChildren<Transform>(true))
                parte.gameObject.layer = destino.gameObject.layer;
            foreach (var imagem in arte.GetComponentsInChildren<Graphic>(true))
            {
                imagem.raycastTarget = false;
                if (imagem is Image semArte && (semArte.sprite == null || semArte.sprite.texture == null && semArte.material == semArte.defaultMaterial))
                    semArte.enabled = false; // sem sprite, o Unity desenharia um quadro branco
                foreach (var alfa in imagem.GetComponents<TweenAlpha>())
                    if (alfa.label == "Show")
                        imagem.color = new Color(1f, 1f, 1f, alfa.to);
            }
            // As particulas desses pacotes foram feitas para tela cheia e nao respeitam o recorte.
            foreach (var particulas in arte.GetComponentsInChildren<ParticleSystem>(true))
                particulas.gameObject.SetActive(false);
        }

        public void Descarregar()
        {
            pedido++;
            Limpar();
            Program.instance.UnloadUnusedAssets();
        }

        void Limpar()
        {
            if (instancia != null)
                Destroy(instancia);
            instancia = null;
        }

        void Update()
        {
            if (parado)
                return;
            var agora = Time.unscaledTime;
            if (Mouse.current != null && Screen.width > 0)
            {
                var p = Mouse.current.position.ReadValue();
                var alvo = new Vector2(Mathf.Clamp(p.x / Screen.width - 0.5f, -0.5f, 0.5f) * -16f, Mathf.Clamp(p.y / Screen.height - 0.5f, -0.5f, 0.5f) * -9f);
                mouse = Vector2.Lerp(mouse, alvo, 1f - Mathf.Exp(-6f * Time.unscaledDeltaTime));
            }
            movel.anchoredPosition = mouse + new Vector2(0f, (1f - Mathf.Cos(agora / 7f * 2f * Mathf.PI)) * 4.5f);

            for (var i = 0; i < raios.Length; i++)
            {
                var instante = Mathf.Repeat(agora + i * 2f, Ciclos[i]) / Ciclos[i];
                var brilho = 1f;
                foreach (var piscada in Piscadas)
                    if (instante >= piscada.x)
                        brilho = piscada.y;
                if (raios[i].color.a != brilho)
                    raios[i].color = new Color(1f, 1f, 1f, brilho);
            }
        }
    }
}
