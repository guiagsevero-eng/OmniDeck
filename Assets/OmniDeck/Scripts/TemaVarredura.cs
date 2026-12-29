using System.Collections.Generic;
using MDPro3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OmniDeck.UI
{
    /// <summary>
    /// Aplica o tema as telas que ja existiam: troca o material das imagens da interface e a cor dos textos de destaque.
    /// Roda antes do desenho, entao janelas recem-abertas ja aparecem na cor certa. Artes e o duelo ficam de fora.
    /// </summary>
    public class TemaVarredura : MonoBehaviour
    {
        const int PorQuadro = 48;

        readonly List<Canvas> telas = new List<Canvas>();
        readonly List<int> contagens = new List<int>();
        readonly Dictionary<int, bool> sprites = new Dictionary<int, bool>();
        readonly Dictionary<Graphic, Color> originais = new Dictionary<Graphic, Color>();
        MDPro3.UI.Servant servantAnterior;
        int cursor;

        public static void Iniciar(GameObject dono)
        {
            if (dono.GetComponent<TemaVarredura>() == null)
                dono.AddComponent<TemaVarredura>();
        }

        void OnEnable()
        {
            Canvas.preWillRenderCanvases += Varrer;
            Tema.Mudou += Repintar;
        }

        void OnDisable()
        {
            Canvas.preWillRenderCanvases -= Varrer;
            Tema.Mudou -= Repintar;
        }

        void Repintar()
        {
            foreach (var par in originais)
                if (par.Key != null)
                    par.Key.color = par.Value;
            originais.Clear();
            for (var i = 0; i < contagens.Count; i++)
                contagens[i] = -1;
        }

        void Varrer()
        {
            if (Tema.Atual == null || Program.instance == null || Program.instance.ui_ == null)
                return;
            if (telas.Count == 0 || servantAnterior != Program.instance.currentServant)
            {
                servantAnterior = Program.instance.currentServant;
                telas.Clear();
                contagens.Clear();
                Program.instance.ui_.GetComponentsInChildren(true, telas);
                foreach (var _ in telas)
                    contagens.Add(-1);
            }

            var total = 0;
            for (var i = 0; i < telas.Count; i++)
            {
                if (telas[i] == null)
                    continue;
                var graficos = GraphicRegistry.GetGraphicsForCanvas(telas[i]);
                if (graficos.Count != contagens[i])
                {
                    contagens[i] = graficos.Count;
                    for (var k = 0; k < graficos.Count; k++)
                        Pintar(graficos[k]);
                }
                else if (graficos.Count > 0)
                    for (var k = 0; k < PorQuadro && k < graficos.Count; k++)
                        Pintar(graficos[(cursor + k) % graficos.Count]);
                total += graficos.Count;
            }
            cursor = total == 0 ? 0 : (cursor + PorQuadro) % 1000000;
        }

        void Pintar(Graphic grafico)
        {
            if (grafico is Image imagem)
            {
                if (imagem.material == imagem.defaultMaterial && EhInterface(imagem.overrideSprite) && !NoDuelo(imagem))
                    imagem.material = Tema.InterfaceAntiga;
            }
            else if ((grafico is TMP_Text || grafico is Text) && Tema.EhIdentidade(grafico.color) && !NoDuelo(grafico) && grafico.GetComponentInParent<Economia.TelaBase>(true) == null)
            {
                var cor = Tema.Texto(grafico.color);
                if (cor == grafico.color)
                    return;
                originais[grafico] = grafico.color;
                grafico.color = cor;
            }
        }

        // Nome de objeto aloca memoria; por isso cada sprite so e consultado uma vez.
        bool EhInterface(Sprite sprite)
        {
            if (sprite == null)
                return true;
            var id = sprite.GetInstanceID();
            if (!sprites.TryGetValue(id, out var resultado))
                sprites[id] = resultado = sprite.name.StartsWith("GUI_") || sprite.texture != null && sprite.texture.name.StartsWith("GUI_");
            return resultado;
        }

        // No duelo, azul e vermelho identificam os jogadores.
        static bool NoDuelo(Graphic grafico) =>
            Program.instance.ocgcore != null && grafico.transform.IsChildOf(Program.instance.ocgcore.transform);
    }
}
