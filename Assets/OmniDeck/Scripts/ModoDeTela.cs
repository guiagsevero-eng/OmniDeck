using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MDPro3;
using UnityEngine;

namespace OmniDeck
{
    /// <summary>Os dois modos do jogo: tela cheia, sempre do tamanho do monitor em que ele esta, e janela, no ultimo tamanho escolhido.</summary>
    public static class ModoDeTela
    {
        const string Modo = "ScreenMode", Tamanho = "TamanhoDaJanela";
        static readonly Vector2Int Padrao = new Vector2Int(1600, 900);

        public static bool Cheia => Screen.fullScreenMode != FullScreenMode.Windowed;

        static Vector2Int Monitor
        {
            get
            {
                var d = Screen.mainWindowDisplayInfo;
                return d.width > 0 ? new Vector2Int(d.width, d.height) : new Vector2Int(Screen.currentResolution.width, Screen.currentResolution.height);
            }
        }

        /// <summary>O tamanho guardado, ou 1600 x 900. Em um monitor menor, encolhe sem mudar a proporcao.</summary>
        public static Vector2Int DaJanela
        {
            get
            {
                var lido = Config.Get(Tamanho, string.Empty).Split('x');
                var t = lido.Length == 2 && int.TryParse(lido[0], out var w) && int.TryParse(lido[1], out var h) && w >= 640 && h >= 360 ? new Vector2Int(w, h) : Padrao;
                var m = Monitor;
                var escala = Mathf.Min(1f, (float)m.x / t.x, (float)m.y / t.y);
                return new Vector2Int(Mathf.RoundToInt(t.x * escala), Mathf.RoundToInt(t.y * escala));
            }
        }

        public static void PorTelaCheia()
        {
            ultima++;
            Screen.SetResolution(Monitor.x, Monitor.y, FullScreenMode.FullScreenWindow);
            Guardar("1");
        }

        public static void PorJanela()
        {
            var t = DaJanela;
            Screen.SetResolution(t.x, t.y, FullScreenMode.Windowed);
            Guardar("2");
            Program.instance.StartCoroutine(Acertar(t));
        }

        // A Unity soma a moldura do Windows, que o jogo nao usa, e a janela sairia maior que o pedido.
        static IEnumerator Acertar(Vector2Int t)
        {
            var vez = ++ultima;
            for (var i = 0; i < 60 && Screen.fullScreenMode != FullScreenMode.Windowed; i++)
                yield return null;
            // O tamanho pedido chega alguns quadros depois: confere ate ficar certo por um tempo.
            for (int i = 0, certos = 0; i < 90 && certos < 20; i++)
            {
                yield return null;
                if (vez != ultima || Screen.fullScreenMode != FullScreenMode.Windowed)
                    yield break;
                if (Screen.width == t.x && Screen.height == t.y && !UI.JanelaWindows.TemBorda)
                    certos++;
                else
                {
                    certos = 0;
                    UI.JanelaWindows.AjustarBorda(t.x, t.y);
                }
            }
            var d = Screen.mainWindowDisplayInfo;
            Screen.MoveMainWindowTo(d, new Vector2Int(d.workArea.x + Mathf.Max(0, (d.workArea.width - t.x) / 2), d.workArea.y + Mathf.Max(0, (d.workArea.height - t.y) / 2)));
        }

        static int ultima;

        public static void PorJanela(Vector2Int tamanho)
        {
            Config.Set(Tamanho, tamanho.x + "x" + tamanho.y);
            PorJanela();
        }

        public static void Alternar()
        {
            if (Cheia)
                PorJanela();
            else
                PorTelaCheia();
        }

        /// <summary>Tamanhos de janela que cabem no monitor.</summary>
        public static List<Vector2Int> Tamanhos()
        {
            var m = Monitor;
            return Screen.resolutions.Select(r => new Vector2Int(r.width, r.height)).Append(Padrao).Append(DaJanela)
                .Where(t => t.x >= 1024 && t.x <= m.x && t.y <= m.y).Distinct().OrderBy(t => t.x).ThenBy(t => t.y).ToList();
        }

        static void Guardar(string modo)
        {
            Config.Set(Modo, modo);
            Config.Save();
        }
    }
}
