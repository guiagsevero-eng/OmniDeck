using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace OmniDeck.EditorTools
{
    /// <summary>Captura a home montada, compara com a referencia e mede o desvio de cada elemento. Pastas em OMNIDECK_HOME_REF e OMNIDECK_HOME_OUT.</summary>
    public static class HomeCapture
    {
        const int Search = 6;

        public static void Run()
        {
            HomeBuilder.Build();
            HomeBuilder.Build(); // a segunda montagem prova que nada e duplicado
            var output = Environment.GetEnvironmentVariable("OMNIDECK_HOME_OUT");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HomeBuilder.PrefabPath);
            Debug.Log($"[Home] objetos no prefab: {prefab.GetComponentsInChildren<Transform>(true).Length}");

            foreach (var (w, h) in new[] { (1920, 1080), (1366, 768), (2560, 1440), (3840, 2160), (3440, 1440), (1920, 1200) })
            {
                var shot = Shoot(prefab, w, h);
                File.WriteAllBytes(Path.Combine(output, $"home_{w}x{h}.png"), shot.EncodeToPNG());
                if (w == 1920 && h == 1080)
                    Compare(shot, output, "home", Environment.GetEnvironmentVariable("OMNIDECK_HOME_REF"), Elements(JObject.Parse(File.ReadAllText(HomeBuilder.LayoutPath))));
                UnityEngine.Object.DestroyImmediate(shot);
            }
        }

        internal static Texture2D Shoot(GameObject prefab, int width, int height, Action<GameObject> prepare = null)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.magenta; // sobra sem fundo aparece na captura
            camera.targetTexture = target;
            var home = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            var canvas = home.GetComponent<Canvas>();
            canvas.worldCamera = camera;
            canvas.planeDistance = 10f;
            var scaler = home.GetComponent<CanvasScaler>();
            scaler.enabled = false;
            scaler.enabled = true;
            Canvas.ForceUpdateCanvases();
            prepare?.Invoke(home);
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)home.transform);
            Canvas.ForceUpdateCanvases();
            camera.Render();
            camera.Render();
            RenderTexture.active = target;
            var shot = new Texture2D(width, height, TextureFormat.RGB24, false);
            shot.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            shot.Apply();
            RenderTexture.active = null;
            camera.targetTexture = null;
            target.Release();
            Debug.Log($"[Home] {width}x{height}: escala {canvas.scaleFactor:0.###}, magenta {shot.GetPixels32().Count(p => p.r > 250 && p.g < 5 && p.b > 250)} px");
            return shot;
        }

        internal static void Compare(Texture2D shot, string output, string prefix, string referencePath, IEnumerable<(string, RectInt)> elements)
        {
            if (string.IsNullOrEmpty(referencePath) || !File.Exists(referencePath))
                return; // referencia fora do lugar: fica so a captura
            var reference = new Texture2D(2, 2, TextureFormat.RGB24, false);
            reference.LoadImage(File.ReadAllBytes(referencePath));
            int w = shot.width, h = shot.height;
            var a = shot.GetPixels();
            var b = reference.GetPixels();
            Save(output, prefix + "_sobreposta.png", w, h, a.Select((c, i) => Color.Lerp(c, b[i], 0.5f)).ToArray());
            Save(output, prefix + "_diferenca.png", w, h, a.Select((c, i) => new Color(
                Mathf.Abs(c.r - b[i].r) * 3f, Mathf.Abs(c.g - b[i].g) * 3f, Mathf.Abs(c.b - b[i].b) * 3f)).ToArray());
            var side = new Texture2D(w * 2 + 20, h, TextureFormat.RGB24, false);
            side.SetPixels(Enumerable.Repeat(Color.white, side.width * h).ToArray());
            side.SetPixels(0, 0, w, h, b);
            side.SetPixels(w + 20, 0, w, h, a);
            File.WriteAllBytes(Path.Combine(output, prefix + "_lado_a_lado.png"), side.EncodeToPNG());

            var ga = Edges(a, w, h);
            var gb = Edges(b, w, h);
            var log = new StringBuilder();
            var worst = 0;
            foreach (var (name, r) in elements)
            {
                int x0 = Mathf.Max(Search, r.xMin), x1 = Mathf.Min(w - Search, r.xMax), y0 = Mathf.Max(Search, r.yMin), y1 = Mathf.Min(h - Search, r.yMax);
                var best = float.MaxValue; var zero = 0f; int bx = 0, by = 0; var energy = 0f;
                var step = Mathf.Max(1, Mathf.FloorToInt(Mathf.Sqrt((x1 - x0) * (float)(y1 - y0) / 20000f)));
                for (var dy = -Search; dy <= Search; dy++)
                    for (var dx = -Search; dx <= Search; dx++)
                    {
                        var sum = 0f; var n = 0;
                        for (var y = y0; y < y1; y += step)
                            for (var x = x0; x < x1; x += step)
                            {
                                sum += Mathf.Abs(ga[(h - 1 - y - dy) * w + x + dx] - gb[(h - 1 - y) * w + x]);
                                n++;
                            }
                        sum /= Mathf.Max(1, n);
                        if (dx == 0 && dy == 0) zero = sum;
                        if (sum < best) { best = sum; bx = dx; by = dy; }
                    }
                worst = Mathf.Max(worst, Mathf.Max(Mathf.Abs(bx), Mathf.Abs(by)));
                log.AppendLine($"{name,-22} desvio x={bx,2} y={by,2}  erro={best:0.0000} (sem deslocar {zero:0.0000})");
            }
            log.AppendLine($"maior desvio: {worst} px; diferenca media por canal: {a.Select((c, i) => (Mathf.Abs(c.r - b[i].r) + Mathf.Abs(c.g - b[i].g) + Mathf.Abs(c.b - b[i].b)) / 3f).Average() * 255f:0.00}/255");
            File.WriteAllText(Path.Combine(output, prefix + "_desvios.txt"), log.ToString());
            Debug.Log($"[Home] {prefix} comparada: maior desvio {worst} px");
        }

        static IEnumerable<(string, RectInt)> Elements(JToken node)
        {
            foreach (var item in node.SelectTokens("$..*").OfType<JObject>().Prepend(node as JObject))
            {
                var name = (string)item["id"] ?? (string)item["arquivo"];
                if (name == null || name == "fundo" || name == "topo_barra") continue;
                if (item["arquivo"] != null && item["w"] != null)
                {
                    if (((string)item["arquivo"]).Contains("brilho") || ((string)item["arquivo"]).Contains("mascara")) continue;
                    yield return (item["id"] != null ? name : Path.GetFileNameWithoutExtension(name) + "@" + item["x"],
                        new RectInt(Round(item["x"]), Round(item["y"]), Round(item["w"]), Round(item["h"])));
                }
                else if (item["linhaBase"] != null)
                {
                    var size = (float)item["tamanho"];
                    var width = Mathf.RoundToInt(size * 0.62f * Mathf.Max(3, name.StartsWith("noticia_linha") ? 22 : ((string)item["texto"]).Length));
                    var align = (string)item["alinhamento"];
                    var x = (float)item["x"] - (align == "centro" ? width / 2f : align == "direita" ? width : 0f);
                    yield return (name, new RectInt(Mathf.RoundToInt(x) - 2, Mathf.RoundToInt((float)item["linhaBase"] - size * 0.85f), width, Mathf.RoundToInt(size * 1.15f)));
                }
            }
        }

        static int Round(JToken value) => Mathf.RoundToInt((float)value);

        static float[] Edges(Color[] p, int w, int h)
        {
            var g = new float[p.Length];
            for (var y = 0; y < h - 1; y++)
                for (var x = 0; x < w - 1; x++)
                {
                    var i = y * w + x;
                    g[i] = Mathf.Abs(p[i].grayscale - p[i + 1].grayscale) + Mathf.Abs(p[i].grayscale - p[i + w].grayscale);
                }
            return g;
        }

        static void Save(string output, string name, int w, int h, Color[] pixels)
        {
            var texture = new Texture2D(w, h, TextureFormat.RGB24, false);
            texture.SetPixels(pixels);
            File.WriteAllBytes(Path.Combine(output, name), texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
        }
    }
}
