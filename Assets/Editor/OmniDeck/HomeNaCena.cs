using System;
using System.IO;
using System.Linq;
using System.Text;
using MDPro3;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace OmniDeck.EditorTools
{
    /// <summary>
    /// Desenha a home dentro do canvas do jogo, como em execucao, e falha se algum botao nao aparecer.
    /// Saida em OMNIDECK_HOME_OUT; OMNIDECK_FUNDOS lista os materiais dos fundos das outras telas.
    /// </summary>
    public static class HomeNaCena
    {
        public static void Run()
        {
            var output = Environment.GetEnvironmentVariable("OMNIDECK_HOME_OUT");
            Directory.CreateDirectory(output);
            var log = new StringBuilder();
            if (Environment.GetEnvironmentVariable("OMNIDECK_SEM_MONTAR") == null)
                HomeBuilder.Build();

            EditorSceneManager.OpenScene("Assets/Main.unity");
            var ui = GameObject.Find("UI").GetComponent<Canvas>();
            var camera = ui.worldCamera;
            log.AppendLine($"camera {camera?.name} mascara {camera?.cullingMask:X} camada UI {ui.gameObject.layer}");
            var target = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            var solo = new GameObject("Teste").AddComponent<Camera>();
            solo.orthographic = true;
            solo.clearFlags = CameraClearFlags.SolidColor;
            solo.backgroundColor = Color.magenta;
            solo.cullingMask = camera.cullingMask;
            solo.targetTexture = target;
            ui.worldCamera = solo;
            foreach (Transform child in ui.transform)
                child.gameObject.SetActive(child.name == "Menu");
            var window = ui.transform.Find("Menu/Window");
            window.gameObject.SetActive(true);
            foreach (Transform old in window)
                old.gameObject.SetActive(false);
            var home = OmniDeck.UI.HomeTela.Criar(AssetDatabase.LoadAssetAtPath<GameObject>(HomeBuilder.PrefabPath), window);
            foreach (var group in window.GetComponentsInParent<CanvasGroup>(true))
            {
                log.AppendLine($"grupo {group.name} alfa {group.alpha}");
                group.alpha = 1f;
            }
            var shot = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            int Draw(string label)
            {
                Canvas.ForceUpdateCanvases();
                solo.Render();
                solo.Render();
                RenderTexture.active = target;
                shot.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                RenderTexture.active = null;
                var empty = shot.GetPixels32().Count(p => p.r > 250 && p.g < 5 && p.b > 250);
                log.AppendLine($"{label}: {empty} pixels sem nada; home {((RectTransform)home.transform).rect.size} palco {home.Palco.lossyScale} pos {home.transform.position} camera {solo.transform.position}");
                return empty;
            }
            Draw("normal");
            if (Environment.GetEnvironmentVariable("OMNIDECK_VARIANTES") != null)
            {
                var own = home.GetComponent<Canvas>();
                own.enabled = false; own.enabled = true;
                Draw("canvas religado");
                MDPro3.Tools.ChangeLayer(home.gameObject, "Default");
                Draw("camada 0, como estava na versao 21");
                MDPro3.Tools.ChangeLayer(home.gameObject, "UI");
                UnityEngine.Object.DestroyImmediate(home.GetComponent<CanvasScaler>());
                UnityEngine.Object.DestroyImmediate(home.GetComponent<GraphicRaycaster>());
                UnityEngine.Object.DestroyImmediate(own);
                Draw("sem canvas proprio");
            }
            File.WriteAllBytes(Path.Combine(output, "home_na_cena.jpg"), shot.EncodeToJPG(88));
            var missing = shot.GetPixels32().Count(p => p.r > 250 && p.g < 5 && p.b > 250);
            log.AppendLine($"canvas da home: raiz={home.TryGetComponent<Canvas>(out var kept) && kept.isRootCanvas} camada={home.gameObject.layer}; pixels sem nada: {missing}");

            foreach (var image in ui.GetComponentsInChildren<Image>(true).Where(i => i.sprite != null))
            {
                if (!image.transform.IsChildOf(home.transform) && image.material != image.defaultMaterial)
                    log.AppendLine($"material proprio {image.sprite.name} | {image.material.shader.name} | {AnimationUtility.CalculateTransformPath(image.transform, ui.transform)}");
            }
            foreach (var text in ui.transform.Find("Solo").GetComponentsInChildren<TMPro.TMP_Text>(true).Where(t => t.text.ToUpper().Contains("PLAY") || t.text.Contains("开始")))
                foreach (var g in text.transform.parent.GetComponentsInChildren<Graphic>(true))
                    log.AppendLine($"play {AnimationUtility.CalculateTransformPath(g.transform, ui.transform)} | {g.GetType().Name} | {(g is Image i && i.sprite != null ? i.sprite.name : "-")} | {g.material.shader.name} | {ColorUtility.ToHtmlStringRGBA(g.color)}");
            var backgrounds = Environment.GetEnvironmentVariable("OMNIDECK_FUNDOS");
            if (backgrounds != null)
                foreach (var folder in Directory.GetDirectories(backgrounds))
                {
                    var bundles = Directory.GetFiles(folder).Select(f => AssetBundle.LoadFromFile(f)).Where(b => b != null).ToList();
                    foreach (var prefab in bundles.SelectMany(b => b.LoadAllAssets<GameObject>()))
                        foreach (var r in prefab.GetComponentsInChildren<Renderer>(true))
                            log.AppendLine($"fundo {Path.GetFileName(folder)} {r.GetType().Name} {r.name} | {string.Join(",", r.sharedMaterials.Where(m => m != null).Select(m => m.shader.name + " fila " + m.renderQueue + " tex " + (m.HasProperty("_MainTex") ? m.mainTexture?.name : "-")))}");
                    foreach (var bundle in bundles) bundle.Unload(true);
                }
            File.WriteAllText(Path.Combine(output, "home_na_cena.txt"), log.ToString());
            Debug.Log("[Home] na cena: pixels sem nada " + missing);
            if (missing > 0)
                throw new InvalidOperationException("A home nao cobre a tela dentro do jogo");
        }
    }
}
