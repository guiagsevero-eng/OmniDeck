using System;
using System.Threading.Tasks;
using UnityEngine;

namespace OmniDeck.Decks
{
    /// <summary>
    /// Monta, a partir da imagem de qualquer pacote, a folha de quatro quadros que a cena rasga: dentro, corpo, inteiro e tira.
    /// O corte serrilhado e o interior sao desenhados aqui.
    /// </summary>
    public static class FolhaDePacote
    {
        const int Fator = 3, Divisor = 2, W = 500 * Fator / Divisor, H = 720 * Fator / Divisor;
        const float K = Fator / (float)Divisor, Topo = 34f, Alto = 670f, LarguraMaxima = 420f, Linha = 118f, Dente = 14f, PassoDente = 28f;

        /// <summary>A conta pesada roda fora da linha principal. Quem chama destroi a textura.</summary>
        public static async Task<Texture2D> MontarAsync(Texture2D capa)
        {
            var origem = capa.GetPixels32();
            int ow = capa.width, oh = capa.height;
            var pontos = await Task.Run(() => Desenhar(origem, ow, oh));
            var folha = new Texture2D(W * 4, H, TextureFormat.RGBA32, true) { name = "folha_pacote", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            folha.SetPixels32(pontos);
            folha.Apply(true, true);
            return folha;
        }

        /// <summary>Quanto o corte desce abaixo da linha neste x, de 0 a Dente.</summary>
        static float Corte(float x)
        {
            var t = x / PassoDente - (float)Math.Floor(x / PassoDente);
            return Linha + (t < 0.5f ? t * 2f : 2f - t * 2f) * Dente;
        }

        static Color32[] Desenhar(Color32[] origem, int ow, int oh)
        {
            var saida = new Color32[W * 4 * H];
            // Estica no maximo 6% para a tampa ficar perto das pontas do rasgo.
            var largo = Math.Min(LarguraMaxima, Alto * ow / oh * 1.06f);
            var esquerda = (500f - largo) / 2f;
            for (var py = 0; py < H; py++)
            {
                var y = (py + 0.5f) / K;
                var linha = (H - 1 - py) * W * 4;
                var v = (y - Topo) / Alto;
                for (var px = 0; px < W; px++)
                {
                    var x = (px + 0.5f) / K;
                    var u = (x - esquerda) / largo;
                    if (u < 0f || u >= 1f || v < 0f || v >= 1f)
                        continue;
                    var cor = Amostra(origem, ow, oh, u, 1f - v);
                    if (cor.a == 0)
                        continue;
                    var corte = Corte(x);
                    saida[linha + W * 2 + px] = cor;
                    // Fio claro do papel rasgado, dos dois lados do corte.
                    var abaixo = Math.Min(1f, Math.Max(0f, (y - corte) * K + 0.5f));
                    var fio = Math.Max(0f, 1f - Math.Abs(y - corte) / 3f);
                    if (abaixo > 0f)
                        saida[linha + W + px] = Tinta(cor, fio, abaixo);
                    if (abaixo < 1f)
                        saida[linha + W * 3 + px] = Tinta(cor, fio, 1f - abaixo);
                    // O fundo do pacote sobe um pouco mais que a frente, e escurece para baixo.
                    var borda = corte - 13f + Dente / 2f;
                    if (y > borda)
                    {
                        var fundo = Math.Min(1f, (y - borda) / 90f);
                        var lado = Math.Min(1f, Math.Min(u, 1f - u) / 0.06f);
                        var luz = (1f - fundo) * (0.55f + 0.45f * lado);
                        var prega = ((int)(x / 7f) & 1) == 0 ? 1f : 0.9f;
                        saida[linha + px] = new Color32((byte)(8 + 190 * luz * prega), (byte)(12 + 200 * luz * prega), (byte)(24 + 210 * luz * prega), cor.a);
                    }
                }
            }
            return saida;
        }

        static Color32 Tinta(Color32 cor, float fio, float alfa) =>
            new Color32((byte)(cor.r + (255 - cor.r) * fio), (byte)(cor.g + (255 - cor.g) * fio), (byte)(cor.b + (255 - cor.b) * fio), (byte)(cor.a * alfa));

        // Media dos quatro pontos vizinhos; transparente nao escurece a borda.
        static Color32 Amostra(Color32[] origem, int ow, int oh, float u, float v)
        {
            float fx = u * ow - 0.5f, fy = v * oh - 0.5f;
            int x = (int)Math.Floor(fx), y = (int)Math.Floor(fy);
            float ax = fx - x, ay = fy - y, r = 0f, g = 0f, b = 0f, a = 0f;
            for (var i = 0; i < 4; i++)
            {
                int dx = i & 1, dy = i >> 1;
                var p = (dx == 0 ? 1f - ax : ax) * (dy == 0 ? 1f - ay : ay);
                var c = origem[Math.Min(oh - 1, Math.Max(0, y + dy)) * ow + Math.Min(ow - 1, Math.Max(0, x + dx))];
                p *= c.a / 255f;
                r += c.r * p; g += c.g * p; b += c.b * p; a += p;
            }
            return a <= 0.004f ? default : new Color32((byte)(r / a), (byte)(g / a), (byte)(b / a), (byte)(Math.Min(1f, a) * 255f));
        }
    }
}
