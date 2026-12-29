using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using OmniDeck.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace OmniDeck.EditorTools
{
    /// <summary>
    /// Calcula a cor predominante de cada papel de parede, grava Resources/temas.json e gera folhas com a home em cada tema.
    /// Pastas em OMNIDECK_WALLPAPER_ROOT e OMNIDECK_WALLPAPER_OUT.
    /// </summary>
    public static class WallpaperProbe
    {
        const string ThemesPath = "Assets/OmniDeck/Resources/temas.json";
        const int W = 384, H = 216, Columns = 6, Rows = 8;

        // Correcoes manuais, onde a cor calculada nao e a que identifica a carta.
        static readonly Dictionary<string, (float hue, float saturation)> Overrides = new Dictionary<string, (float, float)>
        {
            { "Front0037", (0.30f, 1f) },  // personagem verde
            { "Front0038", (0.99f, 1f) },  // dragao vermelho
            { "Front0046", (0.33f, 1f) },  // personagem verde
            { "Front0060", (0.135f, 1f) }, // Exodia, amarelo
            { "Front0123", (0.76f, 1f) },  // Mago Negro, roxo
            { "Front0137", (0.99f, 1f) },  // dragao vermelho
            { "Front0151", (0.74f, 1f) },  // Mago Negro, roxo
        };

        // Pacotes que ja vem sem a imagem principal na instalacao de origem.
        static readonly HashSet<string> Quebrados = new HashSet<string> { "Front0015" };

        public static void Run()
        {
            HomeBuilder.Build();
            var root = Environment.GetEnvironmentVariable("OMNIDECK_WALLPAPER_ROOT");
            var output = Environment.GetEnvironmentVariable("OMNIDECK_WALLPAPER_OUT");
            var themes = new List<Tema.Papel>();
            var log = new StringBuilder();
            Texture2D sheet = null;
            var cell = 0;

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            var target = new RenderTexture(W * 2, H * 2, 24, RenderTextureFormat.ARGB32);
            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.targetTexture = target;
            var home = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(HomeBuilder.PrefabPath));
            var canvas = home.GetComponent<Canvas>();
            canvas.worldCamera = camera;
            canvas.planeDistance = 10f;
            home.GetComponent<CanvasScaler>().enabled = false;
            home.GetComponent<CanvasScaler>().enabled = true;
            var art = home.GetComponent<HomeTela>().Arte;

            foreach (var directory in Directory.GetDirectories(root, "Front*").OrderBy(d => d).Where(d => !Quebrados.Contains(Path.GetFileName(d))))
            {
                var name = Path.GetFileName(directory);
                var bundles = Directory.GetFiles(directory).Select(f => AssetBundle.LoadFromFile(f)).Where(b => b != null).ToList();
                var prefab = bundles.SelectMany(b => b.LoadAllAssets<GameObject>()).FirstOrDefault();
                if (prefab == null || prefab.GetComponentInChildren<Image>(true) == null)
                    log.AppendLine($"{name} SEM IMAGEM, fora do sorteio");
                else
                {
                    var instance = UnityEngine.Object.Instantiate(prefab);
                    ArteHome.Preparar((RectTransform)instance.transform, art.papel);
                    var theme = Measure(name, instance, log);
                    themes.Add(theme);
                    Shader.SetGlobalVector("_OmniTema", new Vector4(theme.matiz, theme.saturacao, 1f, theme.matiz < 0.07f || theme.matiz > 0.90f ? 0.58f : 0.975f));
                    Canvas.ForceUpdateCanvases();
                    camera.Render();
                    if (sheet == null)
                        sheet = new Texture2D(W * Columns, H * Rows, TextureFormat.RGB24, false);
                    var small = RenderTexture.GetTemporary(W, H, 0, RenderTextureFormat.ARGB32);
                    Graphics.Blit(target, small);
                    RenderTexture.active = small;
                    sheet.ReadPixels(new Rect(0, 0, W, H), cell % Columns * W, (Rows - 1 - cell / Columns) * H);
                    RenderTexture.active = null;
                    RenderTexture.ReleaseTemporary(small);
                    log.AppendLine($"   folha {themes.Count - 1} -> pagina {(themes.Count - 1) / (Columns * Rows) + 1}, linha {cell / Columns + 1}, coluna {cell % Columns + 1}");
                    UnityEngine.Object.DestroyImmediate(instance);
                    if (++cell == Columns * Rows)
                        Flush(ref sheet, ref cell, themes.Count, output);
                }
                foreach (var bundle in bundles) bundle.Unload(true);
            }
            if (cell > 0)
                Flush(ref sheet, ref cell, themes.Count, output);
            Shader.SetGlobalVector("_OmniTema", Vector4.zero);
            File.WriteAllText(ThemesPath, JsonConvert.SerializeObject(themes, Formatting.Indented));
            File.WriteAllText(Path.Combine(output, "temas.txt"), log.ToString());
            AssetDatabase.ImportAsset(ThemesPath);
            Debug.Log($"[Tema] {themes.Count} papeis com cor");
        }

        static void Flush(ref Texture2D sheet, ref int cell, int count, string output)
        {
            File.WriteAllBytes(Path.Combine(output, $"temas_{(count + Columns * Rows - 1) / (Columns * Rows)}.png"), sheet.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(sheet);
            sheet = null;
            cell = 0;
        }

        // Matiz com mais peso (area x saturacao x brilho). Artes quase cinzas ganham um tema pouco saturado.
        static Tema.Papel Measure(string name, GameObject instance, StringBuilder log)
        {
            var bins = new float[36];
            float area = 0f, chroma = 0f;
            foreach (var image in instance.GetComponentsInChildren<Image>(true).Where(i => i.sprite != null))
            {
                var weight = image.rectTransform.rect.width * image.rectTransform.rect.height * image.color.a / 1e6f;
                foreach (var pixel in Small(image.sprite.texture))
                {
                    if (pixel.a < 0.1f) continue;
                    Color.RGBToHSV(pixel, out var h, out var s, out var v);
                    area += pixel.a * weight;
                    var w = pixel.a * s * v * weight;
                    chroma += w;
                    if (s > 0.12f && v > 0.12f)
                        bins[Mathf.Min(35, (int)(h * 36f))] += w;
                }
            }
            var peak = Enumerable.Range(0, 36).OrderByDescending(i => bins[(i + 35) % 36] * 0.6f + bins[i] + bins[(i + 1) % 36] * 0.6f).First();
            float x = 0f, y = 0f;
            for (var d = -1; d <= 1; d++)
            {
                var angle = (peak + d + 0.5f) / 36f * 2f * Mathf.PI;
                var w = bins[(peak + d + 36) % 36];
                x += Mathf.Cos(angle) * w;
                y += Mathf.Sin(angle) * w;
            }
            var average = area > 0f ? chroma / area : 0f;
            var theme = new Tema.Papel
            {
                nome = name,
                matiz = (float)Math.Round(Mathf.Repeat(Mathf.Atan2(y, x) / (2f * Mathf.PI), 1f), 3),
                saturacao = (float)Math.Round(Mathf.Lerp(0.3f, 1f, Mathf.InverseLerp(0.03f, 0.1f, average)), 2)
            };
            if (Overrides.TryGetValue(name, out var fix))
                (theme.matiz, theme.saturacao) = fix;
            log.AppendLine($"{name} matiz={theme.matiz:0.000} saturacao={theme.saturacao:0.00} croma={average:0.000}");
            return theme;
        }

        static Color[] Small(Texture texture)
        {
            var small = RenderTexture.GetTemporary(96, 96, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(texture, small);
            RenderTexture.active = small;
            var copy = new Texture2D(96, 96, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, 96, 96), 0, 0);
            RenderTexture.active = null;
            RenderTexture.ReleaseTemporary(small);
            var pixels = copy.GetPixels();
            UnityEngine.Object.DestroyImmediate(copy);
            return pixels;
        }
    }
}
