using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MDPro3;
using MDPro3.UI;
using UnityEngine;
using UnityEngine.UI;

namespace OmniDeck.Decks
{
    /// <summary>
    /// Imagens de carta do editor. Uma por quadro, a pedida por ultimo primeiro; pedido de carta que saiu da tela e descartado.
    /// Guarda as usadas ha menos tempo e nunca descarta uma que esta aparecendo.
    /// </summary>
    public sealed class ArteDasCartas : MonoBehaviour
    {
        const int MaximoPequenas = 260, MaximoGrandes = 24, LeiturasJuntas = 3;
        const float LadoGrande = 150f;

        sealed class Guardada { public Texture2D textura; public long uso; }

        public Texture Verso { get; set; }
        /// <summary>Le tambem a imagem de quem ainda esta escondido. Para a abertura de pacotes, que prepara as cartas antes de mostrar.</summary>
        public bool Antecipar { get; set; }

        readonly Dictionary<RawImage, (int id, bool grande)> destinos = new Dictionary<RawImage, (int, bool)>();
        readonly Dictionary<(int id, bool grande), Guardada> prontas = new Dictionary<(int, bool), Guardada>();
        readonly List<(int id, bool grande)> pedidos = new List<(int, bool)>();
        readonly List<((int id, bool grande) chave, Task<Texture2D> leitura)> lendo = new List<((int, bool), Task<Texture2D>)>();
        long relogio;
        /// <summary>Quanto levou cada desenho, em ms. Para o teste.</summary>
        internal readonly List<float> Tempos = new List<float>();

        // Rolagem rapida: as cartas passam e somem. Desenhar cada uma so trava a lista; espera ela acalmar.
        const float Folga = 0.18f;
        const int PedidosDeCorrida = 14;
        readonly Queue<float> chegadas = new Queue<float>();

        bool Correndo()
        {
            while (chegadas.Count > 0 && chegadas.Peek() < Time.unscaledTime - Folga)
                chegadas.Dequeue();
            return !Antecipar && chegadas.Count > PedidosDeCorrida;
        }

        /// <summary>A imagem desta carta ja esta no destino.</summary>
        public bool Chegou(RawImage destino) => destinos.TryGetValue(destino, out var chave) && prontas.ContainsKey(chave);

        public int Pendentes => pedidos.Count + lendo.Count;
        public int Prontas => prontas.Count;

        public void Por(RawImage destino, int id)
        {
            var chave = (id, destino.rectTransform.sizeDelta.x > LadoGrande);
            destinos[destino] = chave;
            if (prontas.TryGetValue(chave, out var pronta))
            {
                pronta.uso = ++relogio;
                destino.texture = pronta.textura;
                return;
            }
            // Enquanto a grande nao chega, a pequena da mesma carta serve melhor que o verso.
            destino.texture = prontas.TryGetValue((id, !chave.Item2), out var outra) ? outra.textura : Verso;
            pedidos.Remove(chave);
            pedidos.Add(chave);
            chegadas.Enqueue(Time.unscaledTime);
        }

        void Update()
        {
            for (var i = 0; i < lendo.Count; i++)
                if (lendo[i].leitura.IsCompleted)
                {
                    var (chave, leitura) = lendo[i];
                    lendo.RemoveAt(i);
                    if (leitura.Status == TaskStatus.RanToCompletion)
                        Guardar(chave, leitura.Result);
                    else
                        Debug.LogWarning($"[Editor] imagem da carta {chave.id}: {leitura.Exception?.GetBaseException().Message}");
                    break;
                }
            if (Correndo() || pedidos.Count == 0 || lendo.Count >= LeiturasJuntas)
                return;
            var querem = new HashSet<(int, bool)>(destinos.Where(d => d.Key != null && (Antecipar || d.Key.isActiveAndEnabled)).Select(d => d.Value));
            while (pedidos.Count > 0 && lendo.Count < LeiturasJuntas)
            {
                var chave = pedidos[pedidos.Count - 1];
                pedidos.RemoveAt(pedidos.Count - 1);
                if (querem.Contains(chave) && !prontas.ContainsKey(chave) && lendo.All(l => l.chave != chave))
                    lendo.Add((chave, TextureManager.LoadArtAsync(chave.id)));
            }
        }

        void Guardar((int id, bool grande) chave, Texture2D arte)
        {
            if (arte == null)
                return;
            var relogioDoDesenho = System.Diagnostics.Stopwatch.StartNew();
            var desenhou = TextureManager.Desenhar(chave.id, arte);
            Texture2D textura = null;
            if (desenhou)
                textura = Reduzir(Program.instance.cardRenderer.renderTexture, chave.grande ? 512 : 256);
            RenderTexture.active = null;
            if (!TextureManager.EhCompartilhada(arte))
                Destroy(arte);
            if (textura == null)
                return;
            Tempos.Add((float)relogioDoDesenho.Elapsed.TotalMilliseconds);
            textura.name = "Editor_" + chave.id;
            prontas[chave] = new Guardada { textura = textura, uso = ++relogio };
            foreach (var destino in destinos.Where(d => d.Key != null && d.Value == chave).Select(d => d.Key).ToList())
                destino.texture = textura;
            Descartar(chave.grande);
        }

        // Tudo na placa de video: ler a imagem de volta para o processador travaria o quadro.
        static Texture2D Reduzir(RenderTexture origem, int largura)
        {
            int altura = Mathf.RoundToInt(largura * origem.height / (float)origem.width);
            RenderTexture meio = null;
            Texture fonte = origem;
            if (origem.width > largura * 2)
            {
                meio = RenderTexture.GetTemporary(origem.width / 2, origem.height / 2, 0, RenderTextureFormat.ARGB32);
                Graphics.Blit(origem, meio);
                fonte = meio;
            }
            var alvo = new RenderTexture(largura, altura, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default) { useMipMap = true, autoGenerateMips = false };
            Graphics.Blit(fonte, alvo);
            alvo.GenerateMips();
            var textura = new Texture2D(largura, altura, alvo.graphicsFormat, UnityEngine.Experimental.Rendering.TextureCreationFlags.MipChain)
                { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, mipMapBias = -0.5f };
            textura.Apply(false, true);
            Graphics.CopyTexture(alvo, textura);
            if (meio != null)
                RenderTexture.ReleaseTemporary(meio);
            RenderTexture.active = null;
            alvo.Release();
            Destroy(alvo);
            return textura;
        }

        void Descartar(bool grandes)
        {
            foreach (var morto in destinos.Keys.Where(d => d == null).ToList())
                destinos.Remove(morto);
            var maximo = grandes ? MaximoGrandes : MaximoPequenas;
            var sobra = prontas.Count(p => p.Key.grande == grandes) - maximo;
            if (sobra <= 0)
                return;
            var usadas = new HashSet<Texture>(destinos.Keys.Select(d => d.texture));
            foreach (var par in prontas.Where(p => p.Key.grande == grandes && !usadas.Contains(p.Value.textura)).OrderBy(p => p.Value.uso).Take(sobra).ToList())
            {
                Destroy(par.Value.textura);
                prontas.Remove(par.Key);
            }
        }

        /// <summary>Solta tudo ao sair do editor.</summary>
        public void Limpar()
        {
            pedidos.Clear();
            destinos.Clear();
            foreach (var pronta in prontas.Values)
                Destroy(pronta.textura);
            prontas.Clear();
        }

        void OnDestroy() => Limpar();
    }
}
