using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

namespace OmniDeck.Decks
{
    /// <summary>Curva de tempo cubica, com os mesmos quatro numeros do CSS.</summary>
    public readonly struct Curva
    {
        public static readonly Curva Carta = new Curva(0.2f, 0.85f, 0.3f, 1f), Virada = new Curva(0.35f, 0.1f, 0.25f, 1f), Brilho = new Curva(0.2f, 0.9f, 0.3f, 1f), Sair = new Curva(0.6f, 0f, 0.9f, 0.5f),
            Suave = new Curva(0.25f, 0.1f, 0.25f, 1f), IrEVoltar = new Curva(0.42f, 0f, 0.58f, 1f), Frear = new Curva(0.215f, 0.61f, 0.355f, 1f), Acelerar = new Curva(0.55f, 0.055f, 0.675f, 0.19f);

        readonly float x1, y1, x2, y2;
        public Curva(float x1, float y1, float x2, float y2) => (this.x1, this.y1, this.x2, this.y2) = (x1, y1, x2, y2);

        public float Em(float x)
        {
            if (x <= 0f || x >= 1f)
                return Mathf.Clamp01(x);
            float a = 0f, b = 1f, t = x;
            for (var i = 0; i < 14; i++)
            {
                if (Bezier(t, x1, x2) < x) a = t; else b = t;
                t = (a + b) / 2f;
            }
            return Bezier(t, y1, y2);
        }

        static float Bezier(float t, float a, float b) => 3f * (1f - t) * (1f - t) * t * a + 3f * (1f - t) * t * t * b + t * t * t;
    }

    /// <summary>"Efeitos de animacao" desligados no Windows (Acessibilidade): as telas trocam movimento por corte seco.</summary>
    public static class MovimentoReduzido
    {
        public static bool Ligado { get; } = Ler();

        static bool Ler()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            const uint AnimacaoNaJanela = 0x1042; // SPI_GETCLIENTAREAANIMATION
            var ligada = 1;
            return SystemParametersInfo(AnimacaoNaJanela, 0, ref ligada, 0) && ligada == 0;
#else
            return false;
#endif
        }

        [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
        static extern bool SystemParametersInfo(uint acao, uint parametro, ref int valor, uint aviso);
    }

    /// <summary>Um numero que caminha ate o destino.</summary>
    public struct Valor
    {
        float de, ate, ms, t, atraso;
        Curva curva;

        public float Atual { get; private set; }

        public void Ja(float v) => (Atual, de, ate, t, ms, atraso) = (v, v, v, 0f, 0f, 0f);

        public void Ir(float destino, float duracao, Curva comCurva, float espera = 0f)
        {
            if (duracao <= 0f)
            {
                Ja(destino);
                return;
            }
            (de, ate, ms, t, atraso, curva) = (Atual, destino, duracao, 0f, espera, comCurva);
        }

        public void Assentar() => Ja(ate);

        public void Avancar(float dt)
        {
            if (t >= ms)
                return;
            var livre = dt - atraso;
            atraso = Mathf.Max(0f, atraso - dt);
            if (livre <= 0f)
                return;
            t = Mathf.Min(ms, t + livre);
            Atual = Mathf.LerpUnclamped(de, ate, curva.Em(t / ms));
        }
    }

    /// <summary>Lugar, tamanho e inclinacao de uma peca no palco de 1920 x 1080, com y para baixo.</summary>
    public struct Movimento
    {
        Valor x, y, escala, giro;

        public Vector2 Pos => new Vector2(x.Atual, y.Atual);

        public void Ja(Vector2 pos, float tamanho, float inclinacao = 0f)
        {
            x.Ja(pos.x);
            y.Ja(pos.y);
            escala.Ja(tamanho);
            giro.Ja(inclinacao);
        }

        public void Ir(Vector2 pos, float tamanho, float ms, Curva curva, float atraso = 0f, float inclinacao = 0f)
        {
            x.Ir(pos.x, ms, curva, atraso);
            y.Ir(pos.y, ms, curva, atraso);
            escala.Ir(tamanho, ms, curva, atraso);
            giro.Ir(inclinacao, ms, curva, atraso);
        }

        public void Assentar()
        {
            x.Assentar();
            y.Assentar();
            escala.Assentar();
            giro.Assentar();
        }

        public void Avancar(float dt)
        {
            x.Avancar(dt);
            y.Avancar(dt);
            escala.Avancar(dt);
            giro.Avancar(dt);
        }

        public void Aplicar(RectTransform peca)
        {
            peca.anchoredPosition = NoPalco(Pos);
            peca.localScale = new Vector3(escala.Atual, escala.Atual, 1f);
            peca.localEulerAngles = new Vector3(0f, 0f, -giro.Atual);
        }

        public static Vector2 NoPalco(Vector2 pos) => new Vector2(pos.x - 960f, 540f - pos.y);
    }

    /// <summary>
    /// Tempo da cena. As esperas do roteiro terminam pelo relogio, por Adiantar (so a espera atual) ou pelo sinal de cancelamento (pular ou fechar).
    /// A cena avanca por Avancar, entao o roteiro inteiro pode ser testado sem tempo real.
    /// </summary>
    public sealed class Relogio
    {
        public sealed class Espera
        {
            internal readonly AwaitableCompletionSource fonte = new AwaitableCompletionSource();
            internal CancellationToken sinal;
            internal float falta;
            internal bool adiavel, feita;

            public Awaitable Fim => fonte.Awaitable;

            public void Terminar()
            {
                if (feita)
                    return;
                feita = true;
                fonte.SetResult();
            }

            internal void Cancelar()
            {
                if (feita)
                    return;
                feita = true;
                fonte.SetCanceled();
            }
        }

        readonly List<Espera> esperas = new List<Espera>();

        public int Pendentes => esperas.Count;

        /// <summary>Espera sem prazo: termina por Terminar, ou pelo sinal.</summary>
        public Espera Ate(CancellationToken sinal) => Nova(float.PositiveInfinity, false, sinal);

        public Awaitable Esperar(float ms, CancellationToken sinal) => Nova(ms, true, sinal).Fim;

        Espera Nova(float ms, bool adiavel, CancellationToken sinal)
        {
            sinal.ThrowIfCancellationRequested();
            var espera = new Espera { falta = ms, adiavel = adiavel, sinal = sinal };
            esperas.Add(espera);
            return espera;
        }

        public void Avancar(float dt)
        {
            for (var i = 0; i < esperas.Count; i++)
                esperas[i].falta -= dt;
            Soltar(e => e.falta <= 0f);
        }

        /// <summary>Termina a espera atual. Nao mexe nas que dependem de um botao ou do rasgo.</summary>
        public void Adiantar() => Soltar(e => e.adiavel);

        /// <summary>Solta as esperas cujo sinal foi cancelado.</summary>
        public void Conferir() => Soltar(e => e.sinal.IsCancellationRequested);

        // Terminar uma espera continua o roteiro na hora, e ele pode criar outras: por isso as prontas saem da lista antes.
        // As condicoes nao guardam nada, entao nao ha alocacao por quadro.
        void Soltar(Predicate<Espera> pronta)
        {
            List<Espera> vez = null;
            for (var i = 0; i < esperas.Count; i++)
                if (esperas[i].feita || pronta(esperas[i]))
                {
                    (vez ??= new List<Espera>()).Add(esperas[i]);
                    esperas.RemoveAt(i--);
                }
            if (vez == null)
                return;
            foreach (var e in vez)
                if (e.sinal.IsCancellationRequested)
                    e.Cancelar();
                else
                    e.Terminar();
        }
    }
}
