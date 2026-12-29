using System.Collections.Generic;
using System.Threading.Tasks;
using DG.Tweening;
using MDPro3;
using MDPro3.Net;
using MDPro3.UI;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Carrossel da Home com as ultimas noticias do YGOPRODeck.</summary>
public class NewsManager : Manager
{
    const int MaxNews = 5;
    const float AutoAdvanceSeconds = 5f;
    const float AutoMoveSeconds = 0.2f;
    const float RefreshSeconds = 30f * 60f;

    public RawImage newsPic;
    public RawImage newsPic2;
    public Text newsText;
    public Text newsText2;
    public Text textCount;
    public bool showing;

    private readonly List<(NewsItem item, Texture2D texture)> pages = new List<(NewsItem, Texture2D)>();
    private PageDots dots;
    private float width = 455f;
    private float idleTime;
    private float loadedAt;
    private int currentIndex;
    private bool loading;

    private void Start()
    {
        Hide();
        width = GetComponent<RectTransform>().rect.width;
        textCount.gameObject.SetActive(false);
        dots = PageDots.Create(textCount.transform.parent, textCount.rectTransform.anchoredPosition);
        dots.Setup(pages.Count, 0);
    }

    private void Update()
    {
        if (!showing || !Program.instance.menu.showing)
            return;
        if (Time.unscaledTime - loadedAt > RefreshSeconds)
            LoadNews();
        idleTime += Time.deltaTime;
        if (idleTime > AutoAdvanceSeconds)
            OnRight(AutoMoveSeconds);
    }

    public void LoadNews()
    {
        if (!loading)
            _ = LoadNewsAsync();
    }

    private async Task LoadNewsAsync()
    {
        loading = true;
        loadedAt = Time.unscaledTime;
        try
        {
            var loaded = new List<(NewsItem, Texture2D)>();
            foreach (var item in await YgoprodeckNews.GetLatestAsync(MaxNews))
            {
                var texture = await YgoprodeckNews.GetImageAsync(item);
                if (!Application.isPlaying)
                    return;
                loaded.Add((item, texture));
            }
            if (loaded.Count == 0)
                return;

            foreach (var page in pages)
                if (page.texture != null)
                    Destroy(page.texture);
            pages.Clear();
            pages.AddRange(loaded);
            Show();
        }
        finally
        {
            loading = false;
        }
    }

    public void Show()
    {
        if (pages.Count == 0)
            return;
        SetVisible(true);
        idleTime = 0f;
        currentIndex = 0;
        StopSlide();
        SetPage(newsPic, newsText, 0);
        newsPic.rectTransform.anchoredPosition = Vector2.zero;
        newsPic2.rectTransform.anchoredPosition = new Vector2(-width, 0);
        if (dots != null)
            dots.Setup(pages.Count, 0);
    }

    public void Hide() => SetVisible(false);

    private void SetVisible(bool visible)
    {
        var group = GetComponent<CanvasGroup>();
        group.alpha = visible ? 1f : 0f;
        group.blocksRaycasts = visible;
        showing = visible;
    }

    public void OnRight(float moveTime = 0.1f) => Slide(1, moveTime);

    public void OnLeft(float moveTime = 0.1f) => Slide(-1, moveTime);

    private void Slide(int direction, float moveTime)
    {
        idleTime = 0f;
        if (pages.Count < 2)
            return;

        var next = (currentIndex + direction + pages.Count) % pages.Count;
        StopSlide();
        SetPage(newsPic, newsText, currentIndex);
        SetPage(newsPic2, newsText2, next);
        currentIndex = next;
        dots.JumpTo(next);

        newsPic.transform.localPosition = Vector3.zero;
        newsPic2.transform.localPosition = new Vector3(width * direction, 0f);
        newsPic.transform.DOLocalMoveX(-width * direction, moveTime);
        newsPic2.transform.DOLocalMoveX(0f, moveTime);
    }

    private void StopSlide()
    {
        newsPic.transform.DOKill();
        newsPic2.transform.DOKill();
    }

    private void SetPage(RawImage picture, Text title, int index)
    {
        var (item, texture) = pages[index];
        title.text = item.title;
        picture.texture = texture;
        picture.color = texture == null ? Color.black : Color.white;
        picture.uvRect = texture == null ? new Rect(0f, 0f, 1f, 1f) : Crop(texture, picture.rectTransform.rect, item);
    }

    /// <summary>Preenche o quadro sem distorcer, mantendo visivel o ponto de foco definido pelo site.</summary>
    private static Rect Crop(Texture2D texture, Rect frame, NewsItem item)
    {
        var textureAspect = (float)texture.width / texture.height;
        var frameAspect = frame.width / frame.height;
        if (textureAspect > frameAspect)
        {
            var visible = frameAspect / textureAspect;
            return new Rect((1f - visible) * item.focusX, 0f, visible, 1f);
        }
        else
        {
            var visible = textureAspect / frameAspect;
            return new Rect(0f, (1f - visible) * (1f - item.focusY), 1f, visible);
        }
    }

    public void OnNewsClick()
    {
        if (pages.Count > 0)
            Application.OpenURL(pages[currentIndex].item.url);
    }
}
