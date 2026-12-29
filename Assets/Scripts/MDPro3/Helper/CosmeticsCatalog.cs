using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;

namespace MDPro3
{
    /// <summary>Itens definidos por arquivo (Cosmetics/cosmetics.json), fora da lista gerada em Items.</summary>
    public static class CosmeticsCatalog
    {
        const string CatalogPath = "Cosmetics/cosmetics.json";

        class Catalog { public List<Entry> items = new List<Entry>(); }
        class Entry { public int id; public string preview; }

        static Dictionary<string, string> previews;

        public static bool TryLoadPreview(string id, out Sprite sprite)
        {
            sprite = null;
            EnsureLoaded();
            if (!previews.TryGetValue(id, out var path) || !File.Exists(path))
                return false;
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "Cosmetic" + id };
            if (!texture.LoadImage(File.ReadAllBytes(path)))
            {
                Object.Destroy(texture);
                return false;
            }
            texture.wrapMode = TextureWrapMode.Clamp;
            sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f));
            return true;
        }

        static void EnsureLoaded()
        {
            if (previews != null)
                return;
            previews = new Dictionary<string, string>();
            if (!File.Exists(CatalogPath))
                return;
            try
            {
                foreach (var entry in JsonConvert.DeserializeObject<Catalog>(File.ReadAllText(CatalogPath)).items)
                    if (!string.IsNullOrEmpty(entry.preview))
                        previews[entry.id.ToString()] = entry.preview;
            }
            catch (JsonException exception)
            {
                Debug.LogError("[CosmeticsCatalog] Catalogo invalido: " + exception.Message);
            }
        }
    }
}
