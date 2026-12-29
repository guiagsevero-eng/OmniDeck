using UnityEngine;
using UnityEngine.UI;

namespace OmniDeck.UI
{
    /// <summary>Recebe o mouse sem desenhar nada.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class AreaClique : Graphic
    {
        public override void SetMaterialDirty() { }
        public override void SetVerticesDirty() { }
        protected override void OnPopulateMesh(VertexHelper vh) => vh.Clear();
    }
}
