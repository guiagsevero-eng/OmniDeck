using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using MDPro3.Utility;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.Networking;

namespace MDPro3.Net
{
    [Serializable]
    public class NewsItem
    {
        public string title;
        public string url;
        public string image;
        /// <summary>Ponto da imagem que o site mantem visivel ao recortar (0..1, origem no canto superior esquerdo).</summary>
        public float focusX = 0.5f;
        public float focusY = 0.5f;
    }

    /// <summary>
    /// Ultimas noticias do YGOPRODeck. O site nao oferece API nem RSS de noticias, entao a lista vem do HTML
    /// da categoria News (a pagina inicial mostra so quatro). O ultimo resultado fica em cache para uso offline.
    /// </summary>
    public static class YgoprodeckNews
    {
        const string SiteUrl = "https://ygoprodeck.com";
        const string NewsUrl = SiteUrl + "/category/format-article/news";
        const string ImageHost = "https://images.ygoprodeck.com/";
        const string CacheFolder = "Cache/News/";
        const string CacheFile = CacheFolder + "news.json";
        const int TimeoutSeconds = 15;

        // Cada trecho e limitado ao proprio cartao: para antes do inicio do seguinte.
        static readonly Regex Card = new Regex(
            "deck_article-card lazy\"\\s+data-src=\"(?<image>[^\"]+)\"(?<body>(?:(?!deck_article-card lazy)[\\s\\S])*)",
            RegexOptions.Compiled);
        static readonly Regex Link = new Regex(
            "<a href=\"(?<path>/article/[^\"]+)\"[^>]*>(?<title>[^<]+)</a>", RegexOptions.Compiled);
        static readonly Regex Focus = new Regex(
            "background-position:\\s*(?<x>[\\d.]+)%\\s+(?<y>[\\d.]+)%", RegexOptions.Compiled);

        public static async Task<List<NewsItem>> GetLatestAsync(int count)
        {
            using var request = UnityWebRequest.Get(NewsUrl);
            request.timeout = TimeoutSeconds;
            request.SetRequestHeader("User-Agent", "OmniDeck/" + Application.version);
            var send = request.SendWebRequest();
            await TaskUtility.WaitUntil(() => send.isDone);
            if (!Application.isPlaying)
                return new List<NewsItem>();

            if (request.result == UnityWebRequest.Result.Success)
            {
                var items = Parse(request.downloadHandler.text, count);
                if (items.Count > 0)
                {
                    SaveCache(items);
                    return items;
                }
                Debug.LogWarning("[News] A pagina do YGOPRODeck mudou de formato; usando o cache.");
            }
            else
                Debug.LogWarning("[News] Sem acesso ao YGOPRODeck (" + request.error + "); usando o cache.");
            return LoadCache();
        }

        public static List<NewsItem> Parse(string html, int count)
        {
            var items = new List<NewsItem>();
            foreach (Match card in Card.Matches(html))
            {
                if (items.Count >= count)
                    break;
                var body = card.Groups["body"].Value;
                var link = Link.Match(body);
                var image = WebUtility.HtmlDecode(card.Groups["image"].Value);
                if (!link.Success || !image.StartsWith(ImageHost, StringComparison.Ordinal))
                    continue;

                var item = new NewsItem
                {
                    title = WebUtility.HtmlDecode(link.Groups["title"].Value).Trim(),
                    url = SiteUrl + link.Groups["path"].Value,
                    image = image
                };
                var focus = Focus.Match(body);
                if (focus.Success)
                {
                    item.focusX = Percent(focus.Groups["x"].Value);
                    item.focusY = Percent(focus.Groups["y"].Value);
                }
                items.Add(item);
            }
            return items;
        }

        /// <summary>Imagem da noticia, lida do disco quando ja foi baixada.</summary>
        public static async Task<Texture2D> GetImageAsync(NewsItem item)
        {
            var file = CacheFolder + CacheName(item.image);
            try
            {
                if (File.Exists(file))
                {
                    var cached = new Texture2D(2, 2);
                    if (cached.LoadImage(File.ReadAllBytes(file)))
                        return cached;
                    UnityEngine.Object.Destroy(cached);
                }
            }
            catch (IOException exception)
            {
                Debug.LogWarning("[News] Cache de imagem ilegivel: " + exception.Message);
            }

            using var request = UnityWebRequest.Get(item.image);
            request.timeout = TimeoutSeconds;
            request.SetRequestHeader("User-Agent", "OmniDeck/" + Application.version);
            var send = request.SendWebRequest();
            await TaskUtility.WaitUntil(() => send.isDone);
            if (!Application.isPlaying || request.result != UnityWebRequest.Result.Success)
                return null;

            var bytes = request.downloadHandler.data;
            var texture = new Texture2D(2, 2);
            if (!texture.LoadImage(bytes))
            {
                UnityEngine.Object.Destroy(texture);
                return null;
            }
            TryWrite(() => File.WriteAllBytes(file, bytes));
            return texture;
        }

        static float Percent(string value) =>
            Mathf.Clamp01(float.Parse(value, CultureInfo.InvariantCulture) / 100f);

        static string CacheName(string url)
        {
            var name = Path.GetFileName(new Uri(url).AbsolutePath);
            foreach (var invalid in Path.GetInvalidFileNameChars())
                name = name.Replace(invalid, '_');
            return name;
        }

        static void SaveCache(List<NewsItem> items)
        {
            TryWrite(() =>
            {
                File.WriteAllText(CacheFile, JsonConvert.SerializeObject(items));
                var keep = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Path.GetFileName(CacheFile) };
                foreach (var item in items)
                    keep.Add(CacheName(item.image));
                foreach (var file in Directory.GetFiles(CacheFolder))
                    if (!keep.Contains(Path.GetFileName(file)))
                        File.Delete(file);
            });
        }

        static List<NewsItem> LoadCache()
        {
            try
            {
                if (File.Exists(CacheFile))
                    return JsonConvert.DeserializeObject<List<NewsItem>>(File.ReadAllText(CacheFile)) ?? new List<NewsItem>();
            }
            catch (Exception exception) when (exception is IOException || exception is JsonException)
            {
                Debug.LogWarning("[News] Cache ilegivel: " + exception.Message);
            }
            return new List<NewsItem>();
        }

        static void TryWrite(Action write)
        {
            try
            {
                Directory.CreateDirectory(CacheFolder);
                write();
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                Debug.LogWarning("[News] Nao foi possivel gravar o cache: " + exception.Message);
            }
        }
    }
}
