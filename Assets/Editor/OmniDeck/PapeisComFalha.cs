using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace OmniDeck.EditorTools
{
    /// <summary>Lista papeis de parede com imagem visivel sem desenho, que aparecem como blocos brancos. So le os pacotes.</summary>
    public static class PapeisComFalha
    {
        public static void Run()
        {
            var raiz = Environment.GetEnvironmentVariable("OMNIDECK_WALLPAPER_ROOT");
            var log = new StringBuilder();
            var total = 0;
            foreach (var pasta in Directory.GetDirectories(raiz, "Front*").OrderBy(p => p))
            {
                total++;
                var pacotes = Directory.GetFiles(pasta).Select(f => AssetBundle.LoadFromFile(f)).Where(b => b != null).ToList();
                foreach (var prefab in pacotes.SelectMany(b => b.LoadAllAssets<GameObject>()))
                    foreach (var imagem in prefab.GetComponentsInChildren<Graphic>(true))
                    {
                        var vazia = imagem is Image i && (i.sprite == null || i.sprite.texture == null) || imagem is RawImage r && r.texture == null;
                        if (vazia)
                            log.AppendLine($"{Path.GetFileName(pasta)} | {AnimationUtility.CalculateTransformPath(imagem.transform, prefab.transform)} | ativa {imagem.gameObject.activeSelf && imagem.enabled} | cor {imagem.color} | {imagem.rectTransform.rect.size} | sprite nulo {(imagem is Image x && ReferenceEquals(x.sprite, null))} | {(imagem.material != null ? imagem.material.shader.name : "sem material")}");
                    }
                foreach (var pacote in pacotes) pacote.Unload(true);
            }
            File.WriteAllText(Path.Combine(Environment.GetEnvironmentVariable("OMNIDECK_ACESSO_OUT"), "papeis_com_falha.txt"), $"{total} papeis lidos\n{log}");
            Debug.Log($"[Tema] {total} papeis lidos");
        }
    }
}
