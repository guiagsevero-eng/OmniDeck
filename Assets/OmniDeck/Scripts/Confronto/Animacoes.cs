using System;
using System.Collections.Generic;
using OmniDeck.Decks;
using UnityEngine;

namespace OmniDeck.Confronto
{
    /// <summary>Quadro de uma animacao, com os mesmos campos do prototipo: lugar, giro, escala, opacidade e momento (0 a 1).</summary>
    public struct Quadro
    {
        public static readonly Curva Entrar = new Curva(0.42f, 0f, 1f, 1f), Chegar = new Curva(0f, 0f, 0.58f, 1f), Reta = new Curva(0f, 0f, 1f, 1f);

        public float x, y, giro, sx, sy, opaco, em;
        public Curva curva;

        /// <param name="em">Negativo: dividido por igual entre os vizinhos.</param>
        public Quadro(float x, float y, float s = 1f, float r = 0f, float o = 1f, float em = -1f, float sx = 1f, float sy = 1f, Curva? e = null) =>
            (this.x, this.y, giro, this.sx, this.sy, opaco, this.em, curva) = (x, y, r, s * sx, s * sy, o, em, e ?? Curva.IrEVoltar);
    }

    /// <summary>Toca animacoes por quadros. A mais nova manda na peca, e o ultimo quadro fica.</summary>
    public sealed class Animacoes
    {
        sealed class Uma
        {
            public RectTransform peca;
            public CanvasGroup grupo;
            public Quadro[] quadros;
            public float ms, t;
            public bool local, antes;
            public Action fim;
        }

        readonly List<Uma> vivas = new List<Uma>();

        /// <param name="local">A peca anda em volta do pai, nao pelo palco.</param>
        /// <param name="antes">Mostra o primeiro quadro enquanto espera o atraso.</param>
        public void Tocar(RectTransform peca, float ms, Quadro[] quadros, float atraso = 0f, bool local = false, bool antes = true, Action fim = null)
        {
            for (var i = 0; i < quadros.Length; i++)
                if (quadros[i].em < 0f)
                {
                    int a = i - 1, b = i;
                    while (b < quadros.Length - 1 && quadros[b].em < 0f)
                        b++;
                    if (i == 0)
                        quadros[i].em = 0f;
                    else if (i == quadros.Length - 1)
                        quadros[i].em = 1f;
                    else
                        quadros[i].em = Mathf.Lerp(quadros[a].em, quadros[b].em < 0f ? 1f : quadros[b].em, 1f / (b - a));
                }
            var uma = new Uma { peca = peca, grupo = peca.GetComponent<CanvasGroup>(), quadros = quadros, ms = Mathf.Max(1f, ms), t = -atraso, local = local, antes = antes, fim = fim };
            vivas.Add(uma);
            Aplicar(uma);
        }

        public void Avancar(float ms)
        {
            List<Action> fins = null;
            for (var i = 0; i < vivas.Count; i++)
            {
                var uma = vivas[i];
                uma.t += ms;
                if (uma.peca != null)
                    Aplicar(uma);
                if (uma.peca != null && uma.t < uma.ms)
                    continue;
                if (uma.fim != null)
                    (fins ??= new List<Action>()).Add(uma.fim);
                vivas.RemoveAt(i--);
            }
            fins?.ForEach(f => f());
        }

        public void Limpar() => vivas.Clear();

        static void Aplicar(Uma uma)
        {
            if (uma.t < 0f && !uma.antes)
                return;
            var parte = Mathf.Clamp01(uma.t / uma.ms);
            var q = uma.quadros;
            var i = 0;
            while (i < q.Length - 2 && parte >= q[i + 1].em)
                i++;
            Quadro a = q[i], b = q[i + 1];
            var k = a.curva.Em(Mathf.InverseLerp(a.em, b.em, parte));
            var pos = new Vector2(Mathf.LerpUnclamped(a.x, b.x, k), Mathf.LerpUnclamped(a.y, b.y, k));
            uma.peca.anchoredPosition = uma.local ? new Vector2(pos.x, -pos.y) : Movimento.NoPalco(pos);
            uma.peca.localEulerAngles = new Vector3(0f, 0f, -Mathf.LerpUnclamped(a.giro, b.giro, k));
            uma.peca.localScale = new Vector3(Mathf.LerpUnclamped(a.sx, b.sx, k), Mathf.LerpUnclamped(a.sy, b.sy, k), 1f);
            if (uma.grupo != null)
                uma.grupo.alpha = Mathf.Lerp(a.opaco, b.opaco, k);
        }
    }
}
