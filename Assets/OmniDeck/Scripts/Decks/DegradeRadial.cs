using UnityEngine;
using UnityEngine.UI;

namespace OmniDeck.Decks
{
    /// <summary>Preenche a area com um degrade circular, do centro para a borda.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class DegradeRadial : MaskableGraphic
    {
        const int Lados = 48;
        [Tooltip("Centro em fracao da area, a partir do canto de cima.")] public Vector2 centro = new Vector2(0.5f, 0.5f);
        public float raio = 100f;
        public Color dentro = Color.white, fora = Color.black;

        protected override void OnPopulateMesh(VertexHelper malha)
        {
            malha.Clear();
            var r = GetPixelAdjustedRect();
            var meio = new Vector2(r.xMin + r.width * centro.x, r.yMax - r.height * centro.y);
            Color32 Tom(Color c) => c * color;
            malha.AddVert(meio, Tom(dentro), Vector2.zero);
            for (var i = 0; i < Lados; i++)
            {
                var a = i * Mathf.PI * 2f / Lados;
                var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                malha.AddVert(meio + d * raio, Tom(fora), Vector2.zero);
                malha.AddVert(meio + d * (r.width + r.height), Tom(fora), Vector2.zero);
            }
            for (var i = 0; i < Lados; i++)
            {
                int a = 1 + i * 2, b = 1 + (i + 1) % Lados * 2;
                malha.AddTriangle(0, a, b);
                malha.AddTriangle(a, a + 1, b + 1);
                malha.AddTriangle(a, b + 1, b);
            }
        }
    }
}
