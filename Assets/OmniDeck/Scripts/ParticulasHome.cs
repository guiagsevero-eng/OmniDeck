using UnityEngine;
using UnityEngine.UI;

namespace OmniDeck.UI
{
    /// <summary>Ate 40 particulas subindo devagar, desenhadas em uma unica malha e sem alocar memoria por quadro.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class ParticulasHome : MaskableGraphic
    {
        [Range(0, 40)] public int quantidade = 40;
        public Texture2D textura;

        struct Ponto { public Vector2 posicao; public float velocidade, tamanho, fase; }
        Ponto[] pontos;

        public override Texture mainTexture => textura != null ? textura : s_WhiteTexture;

        protected override void OnEnable()
        {
            base.OnEnable();
            var r = rectTransform.rect;
            pontos = new Ponto[quantidade];
            for (var i = 0; i < pontos.Length; i++)
                pontos[i] = new Ponto
                {
                    posicao = new Vector2(Random.Range(r.xMin, r.xMax), Random.Range(r.yMin, r.yMax)),
                    velocidade = Random.Range(8f, 26f),
                    tamanho = Random.Range(5f, 17f),
                    fase = Random.Range(0f, 6.28f)
                };
        }

        void Update()
        {
            if (!Application.isPlaying || pontos == null)
                return;
            var r = rectTransform.rect;
            for (var i = 0; i < pontos.Length; i++)
            {
                pontos[i].posicao.y += pontos[i].velocidade * Time.unscaledDeltaTime;
                if (pontos[i].posicao.y > r.yMax)
                    pontos[i].posicao = new Vector2(Random.Range(r.xMin, r.xMax), r.yMin);
            }
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (pontos == null)
                return;
            var r = rectTransform.rect;
            for (var i = 0; i < pontos.Length; i++)
            {
                var p = pontos[i];
                var altura = Mathf.InverseLerp(r.yMin, r.yMax, p.posicao.y);
                var cor = color;
                cor.a *= Mathf.Sin(altura * Mathf.PI) * (0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 1.3f + p.fase));
                var c = new Vector2(p.posicao.x + Mathf.Sin(Time.unscaledTime * 0.5f + p.fase) * 10f, p.posicao.y);
                var m = p.tamanho / 2f;
                vh.AddVert(new Vector3(c.x - m, c.y - m), cor, new Vector2(0f, 0f));
                vh.AddVert(new Vector3(c.x - m, c.y + m), cor, new Vector2(0f, 1f));
                vh.AddVert(new Vector3(c.x + m, c.y + m), cor, new Vector2(1f, 1f));
                vh.AddVert(new Vector3(c.x + m, c.y - m), cor, new Vector2(1f, 0f));
                vh.AddTriangle(i * 4, i * 4 + 1, i * 4 + 2);
                vh.AddTriangle(i * 4, i * 4 + 2, i * 4 + 3);
            }
        }
    }
}
