using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace MDPro3.UI
{
    /// <summary>Indicador de pagina: bolinhas fixas e uma bola que pula ate a posicao atual, inclusive entre as pontas.</summary>
    public class PageDots : MonoBehaviour
    {
        const float DotSize = 11f;
        const float BallSize = 15f;
        const float Spacing = 28f;
        const float NearJumpHeight = 16f;
        const float FarJumpHeight = 30f;
        const float NearDuration = 0.35f;
        const float FarDuration = 0.6f;
        const int SpriteSize = 64;

        static readonly Color DotColor = new Color(1f, 1f, 1f, 0.35f);
        static readonly Color BallColor = new Color(0.71f, 1f, 0f, 1f);

        static Sprite circle;
        readonly List<RectTransform> dots = new List<RectTransform>();
        RectTransform ball;
        Sequence jump;
        int current;

        public static PageDots Create(Transform parent, Vector2 anchoredPosition)
        {
            var root = new GameObject("PageDots", typeof(RectTransform));
            var rect = (RectTransform)root.transform;
            rect.SetParent(parent, false);
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = Vector2.zero;
            return root.AddComponent<PageDots>();
        }

        public void Setup(int count, int index)
        {
            jump?.Kill();
            foreach (var dot in dots)
                Destroy(dot.gameObject);
            dots.Clear();
            if (ball != null)
                Destroy(ball.gameObject);

            for (var i = 0; i < count; i++)
            {
                var dot = CreateCircle("Dot" + i, DotSize, DotColor);
                dot.anchoredPosition = new Vector2(PositionX(i, count), 0f);
                dots.Add(dot);
            }
            ball = CreateCircle("Ball", BallSize, BallColor);
            current = Mathf.Clamp(index, 0, Mathf.Max(0, count - 1));
            ball.anchoredPosition = new Vector2(PositionX(current, count), 0f);
            gameObject.SetActive(count > 1);
        }

        public void JumpTo(int index)
        {
            if (ball == null || index == current || index < 0 || index >= dots.Count)
                return;

            var far = Mathf.Abs(index - current) > 1;
            var duration = far ? FarDuration : NearDuration;
            current = index;

            // Um pulo interrompido continua de onde a bola estiver.
            jump?.Kill();
            ball.localScale = Vector3.one;
            var squash = duration * 0.18f;
            jump = DOTween.Sequence()
                .Append(ball.DOJumpAnchorPos(new Vector2(PositionX(index, dots.Count), 0f), far ? FarJumpHeight : NearJumpHeight, 1, duration)
                    .SetEase(Ease.InOutSine))
                .Join(ball.DOScale(new Vector3(0.85f, 1.2f, 1f), duration * 0.5f).SetLoops(2, LoopType.Yoyo))
                .Append(ball.DOScale(new Vector3(1.3f, 0.7f, 1f), squash))
                .Append(ball.DOScale(Vector3.one, squash))
                .SetLink(gameObject);
        }

        static float PositionX(int index, int count) => (index - (count - 1) * 0.5f) * Spacing;

        RectTransform CreateCircle(string objectName, float size, Color color)
        {
            var image = new GameObject(objectName, typeof(RectTransform)).AddComponent<Image>();
            image.sprite = GetCircle();
            image.color = color;
            image.raycastTarget = false;
            var rect = image.rectTransform;
            rect.SetParent(transform, false);
            rect.sizeDelta = new Vector2(size, size);
            return rect;
        }

        static Sprite GetCircle()
        {
            if (circle != null)
                return circle;
            var texture = new Texture2D(SpriteSize, SpriteSize, TextureFormat.RGBA32, true) { name = "PageDot" };
            var center = (SpriteSize - 1) * 0.5f;
            var pixels = new Color[SpriteSize * SpriteSize];
            for (var y = 0; y < SpriteSize; y++)
                for (var x = 0; x < SpriteSize; x++)
                    pixels[y * SpriteSize + x] = new Color(1f, 1f, 1f,
                        Mathf.Clamp01(center - Vector2.Distance(new Vector2(x, y), new Vector2(center, center))));
            texture.SetPixels(pixels);
            texture.Apply(true);
            return circle = Sprite.Create(texture, new Rect(0, 0, SpriteSize, SpriteSize), new Vector2(0.5f, 0.5f));
        }
    }
}
