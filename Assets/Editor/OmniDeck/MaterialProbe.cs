using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace OmniDeck.EditorTools
{
    /// <summary>
    /// Desenha uma textura cinza-clara com cada material de carta e mede o brilho medio,
    /// para descobrir qual variante e quais parametros reproduzem a carta sem escurecer.
    /// </summary>
    public static class MaterialProbe
    {
        const int Size = 128;

        public static void Run()
        {
            var root = Path.Combine(Environment.GetEnvironmentVariable("OMNIDECK_BUNDLE_ROOT"), "MasterDuel/Built-in");
            AssetBundle.LoadFromFile(Path.Combine(root, "shaders"));
            var materials = AssetBundle.LoadFromFile(Path.Combine(root, "materials"));
            var duel = AssetBundle.LoadFromFile(Path.Combine(root, "duel"));

            var texture = new Texture2D(4, 4);
            texture.SetPixels(Enumerable.Repeat(new Color(0.8f, 0.8f, 0.8f, 1f), 16).ToArray());
            texture.Apply();

            var camera = new GameObject("probe").AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 0.5f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.magenta;
            camera.transform.position = new Vector3(0, 500, -5);
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad).GetComponent<Renderer>();
            quad.transform.position = new Vector3(0, 500, 0);
            quad.transform.localScale = Vector3.one * 2;

            var names = materials.GetAllAssetNames();
            foreach (var style in new[] { "normalstyle", "royalstyle", "shinestyle" })
                foreach (var variant in new[] { "", "3d", "ui" })
                {
                    var path = names.FirstOrDefault(n => n.EndsWith("/" + style + variant + ".mat"));
                    if (path != null)
                        Measure(style + variant, materials.LoadAsset<Material>(path), texture, camera, quad);
                }

            var synchro = duel.LoadAsset<GameObject>(duel.GetAllAssetNames().First(n => n.EndsWith("/summonsynchro01.prefab")));
            var dummy = synchro.GetComponentsInChildren<Renderer>(true).Where(r => r.name == "DummyCardModel_front").ToArray();
            Debug.Log("[Mat] DummyCardModel_front: " + string.Join(", ", dummy.Select(d => d.sharedMaterial ? d.sharedMaterial.name : "nulo").Distinct()));
            var first = dummy.FirstOrDefault(d => d.sharedMaterial);
            if (first != null)
                Measure("dummy", first.sharedMaterial, texture, camera, quad);
        }

        static void Measure(string label, Material source, Texture2D texture, Camera camera, Renderer quad)
        {
            var s = source.shader;
            var numbers = Enumerable.Range(0, s.GetPropertyCount())
                .Where(i => s.GetPropertyType(i) != ShaderPropertyType.Texture)
                .Select(i => (n: s.GetPropertyName(i), t: s.GetPropertyType(i)))
                .Where(p => p.n.Contains("Fake") || p.n.Contains("Ambient") || p.n.Contains("Light") || p.n.Contains("Blend") || p.n.Contains("Tint") || p.n.Contains("Mono"))
                .Select(p => p.n + "=" + (p.t == ShaderPropertyType.Color || p.t == ShaderPropertyType.Vector ? source.GetVector(p.n).ToString("F2") : source.GetFloat(p.n).ToString("F2")));
            Debug.Log($"[Mat] {label} <{s.name}> {string.Join(" ", numbers)}");

            foreach (var blend in new[] { 0f, 1f })
                foreach (var ambient in new float?[] { null, 0.0588f, 1f })
                {
                    var m = new Material(source) { mainTexture = texture };
                    m.SetTexture("_MainTex", texture);
                    m.SetFloat("_FakeBlend", blend);
                    if (ambient.HasValue)
                        m.SetColor("_AmbientColor", new Color(ambient.Value, ambient.Value, ambient.Value, 1));
                    quad.sharedMaterial = m;
                    var c = Render(camera);
                    Debug.Log($"[Lum] {label} fakeBlend={blend} ambient={(ambient.HasValue ? ambient.Value.ToString("F2") : "original")} => {c.r:F2} {c.g:F2} {c.b:F2}");
                }
        }

        static Color Render(Camera camera)
        {
            var target = new RenderTexture(Size, Size, 24);
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            var read = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            read.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
            var pixels = read.GetPixels();
            RenderTexture.active = null;
            camera.targetTexture = null;
            return new Color(pixels.Average(p => p.r), pixels.Average(p => p.g), pixels.Average(p => p.b));
        }
    }
}
