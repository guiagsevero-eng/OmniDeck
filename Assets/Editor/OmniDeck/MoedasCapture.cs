using System;
using System.IO;
using System.Linq;
using System.Text;
using OmniDeck.Economia;
using OmniDeck.UI;
using UnityEditor;
using UnityEngine;

namespace OmniDeck.EditorTools
{
    /// <summary>Captura a home com saldos de exemplo e mede os contadores. Saida em OMNIDECK_HOME_OUT.</summary>
    public static class MoedasCapture
    {
        static readonly StringBuilder log = new StringBuilder();

        public static void Run()
        {
            HomeBuilder.Build();
            HomeBuilder.Build();
            var saida = Environment.GetEnvironmentVariable("OMNIDECK_HOME_OUT");
            Directory.CreateDirectory(saida);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HomeBuilder.PrefabPath);
            var total = prefab.GetComponentsInChildren<ContadorMoeda>(true).Length;
            Verificar("dois contadores apos montar duas vezes", total == 2, total.ToString());

            foreach (var (w, h) in new[] { (1920, 1080), (1366, 768), (3840, 2160), (3440, 1440) })
                Salvar(saida, $"home_{w}x{h}", Foto(prefab, w, h, 12450, 320));

            // Nada fora dos contadores pode mudar.
            // As particulas da arte sao sorteadas a cada captura; ficam de fora das duas fotos.
            var com = HomeCapture.Shoot(prefab, 1920, 1080, SemParticulas).GetPixels32();
            var sem = HomeCapture.Shoot(prefab, 1920, 1080, home =>
            {
                SemParticulas(home);
                foreach (var c in home.GetComponentsInChildren<ContadorMoeda>(true)) c.gameObject.SetActive(false);
            }).GetPixels32();
            int fora = 0, x0 = 9999, x1 = 0, y0 = 9999, y1 = 0;
            for (var i = 0; i < com.Length; i++)
            {
                if (com[i].r == sem[i].r && com[i].g == sem[i].g && com[i].b == sem[i].b) continue;
                int x = i % 1920, y = 1079 - i / 1920;
                if (x < 628 || x >= 984 || y < 8 || y >= 74) fora++;
                x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y);
            }
            Verificar("nenhum pixel mudou fora dos contadores", fora == 0, $"{fora}; area alterada x {x0}-{x1}, y {y0}-{y1}");

            foreach (var (padrao, premium) in new (long, long)[] { (0, 0), (999, 320), (12450, 99999), (999999, 100000), (1250000, 1250000) })
                Salvar(saida, $"saldo_{padrao}_{premium}", Foto(prefab, 1920, 1080, padrao, premium));
            Salvar(saida, "exato", Foto(prefab, 1920, 1080, 1250000, 100000, true));

            foreach (var (moeda, valor, certo) in new[] {
                (Moeda.Padrao, 0L, "0"), (Moeda.Padrao, 999L, "999"), (Moeda.Padrao, 12450L, "12.450"), (Moeda.Padrao, 999999L, "999.999"),
                (Moeda.Padrao, 1000000L, "1 mi"), (Moeda.Padrao, 1250000L, "1,2 mi"), (Moeda.Padrao, 1999999L, "1,9 mi"),
                (Moeda.Premium, 320L, "320"), (Moeda.Premium, 99999L, "99.999"), (Moeda.Premium, 100000L, "100 mil"), (Moeda.Premium, 199999L, "199 mil"), (Moeda.Premium, 1250000L, "1,2 mi") })
                Verificar($"{moeda} {valor}", Moedas.Curto(moeda, valor) == certo, Moedas.Curto(moeda, valor));
            File.WriteAllText(Path.Combine(saida, "relatorio.txt"), log.ToString());
        }

        static Texture2D Foto(GameObject prefab, int w, int h, long padrao, long premium, bool destaque = false) => HomeCapture.Shoot(prefab, w, h, home =>
        {
            foreach (var c in home.GetComponentsInChildren<ContadorMoeda>(true))
            {
                c.Escrever(c.moeda == Moeda.Padrao ? padrao : premium);
                c.Destacar(destaque);
                c.texto.ForceMeshUpdate();
                if (w != 1920) continue;
                // Folga entre o texto e o icone, e entre o texto e o "+", em pixels da referencia.
                var raiz = (RectTransform)c.transform;
                float Borda(RectTransform r, float x) => raiz.InverseTransformPoint(r.TransformPoint(new Vector3(x, 0f))).x;
                var t = c.texto;
                var esquerda = Borda(t.rectTransform, t.textBounds.min.x) - Borda(c.icone, c.icone.rect.xMax);
                var mais = (RectTransform)raiz.Find("mais");
                var direita = Borda(mais, mais.rect.xMin) - Borda(t.rectTransform, t.textBounds.max.x);
                var fim = raiz.anchoredPosition.x + Borda(t.rectTransform, t.textBounds.max.x);
                Verificar($"folga {c.name} \"{t.text}\"", esquerda >= 0f && (!mais.gameObject.activeSelf || direita >= -0.5f),
                    $"icone {esquerda:0.0}; fim do texto x={fim:0.0}" + (mais.gameObject.activeSelf ? $"; + {direita:0.0}" : string.Empty));
            }
        });

        static void SemParticulas(GameObject home) => home.GetComponentInChildren<ParticulasHome>(true).gameObject.SetActive(false);

        static void Verificar(string nome, bool ok, string detalhe) => log.AppendLine($"{(ok ? "OK   " : "FALHA")} {nome}: {detalhe}");
        static void Salvar(string pasta, string nome, Texture2D foto) => File.WriteAllBytes(Path.Combine(pasta, nome + ".png"), foto.EncodeToPNG());
    }
}
