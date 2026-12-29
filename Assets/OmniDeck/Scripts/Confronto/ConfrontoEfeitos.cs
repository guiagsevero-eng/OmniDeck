using System.Collections.Generic;
using System.Threading;
using OmniDeck.Decks;
using UnityEngine;
using UnityEngine.UI;

namespace OmniDeck.Confronto
{
    // As quatro animacoes, com os quadros de prototipo/fluxo.js. d = 1 quando quem vence esta a esquerda.
    public sealed partial class ConfrontoTela
    {
        static readonly Vector2 Parafuso = new Vector2(230f / 560f, 0.5f);

        Awaitable Efeito(string quem, float d, CancellationToken sinal) =>
            quem == "tesoura" ? CortarPapel(d, sinal) : quem == "pedra" ? QuebrarTesoura(d, sinal) : EmbrulharPedra(d, sinal);

        RectTransform Objeto(string nome, float w, int camada = 2, Vector2? pivo = null)
        {
            var sprite = p.Pecas["confronto/" + nome];
            var rect = Pincel.SemTema(p.Imagem(camadas[camada], "confronto/" + nome, 0f, 0f, w, w * sprite.rect.height / sprite.rect.width)).rectTransform;
            Centrar(rect);
            rect.pivot = pivo ?? Vector2.one / 2f;
            Grupo(rect);
            return rect;
        }

        void Mover(RectTransform peca, float ms, params Quadro[] quadros) => animacoes.Tocar(peca, Calmo ? 1f : ms, quadros);

        void Tirar(RectTransform peca) => p.Tirar(peca);

        /// <summary>Duas laminas presas no parafuso.</summary>
        sealed class Tesoura
        {
            public readonly RectTransform Raiz;
            readonly RectTransform a, b;
            readonly ConfrontoTela tela;

            public Tesoura(ConfrontoTela tela, int camada = 4)
            {
                this.tela = tela;
                Raiz = tela.p.Caixa(tela.camadas[camada], "tesoura", 0f, 0f, 560f, 340f);
                Centrar(Raiz);
                Raiz.pivot = Parafuso;
                tela.Grupo(Raiz);
                (b, a) = (Lamina("b"), Lamina("a"));
                (a.localEulerAngles, b.localEulerAngles) = (new Vector3(0f, 0f, 22f), new Vector3(0f, 0f, -22f));
            }

            RectTransform Lamina(string qual)
            {
                var rect = Pincel.SemTema(tela.p.Imagem(Raiz, "confronto/tesoura_" + qual, 0f, 0f, 560f, 340f)).rectTransform;
                (rect.anchorMin, rect.anchorMax, rect.pivot, rect.anchoredPosition) = (Parafuso, Parafuso, Parafuso, Vector2.zero);
                return rect;
            }

            public void Abrir(float de, float ate, float ms, float atraso = 0f)
            {
                foreach (var (lamina, lado) in new[] { (a, -1f), (b, 1f) })
                    tela.animacoes.Tocar(lamina, tela.Calmo ? 1f : ms, new[] { new Quadro(0f, 0f, r: lado * de, e: Quadro.Entrar), new Quadro(0f, 0f, r: lado * ate) }, tela.Calmo ? 0f : atraso, true, false);
            }
        }

        void Onda(float x, float y)
        {
            var onda = Objeto("onda_choque", 420f, 5);
            animacoes.Tocar(onda, Calmo ? 1f : 420f, new[] { new Quadro(x, y, 0.1f, e: Quadro.Reta), new Quadro(x, y, 1.7f, o: 0f) }, fim: () => { if (onda != null) Tirar(onda); });
        }

        async Awaitable CortarPapel(float d, CancellationToken sinal)
        {
            var total = config.jokenpo.efeitoMs["tesoura"];
            float px = 960f + d * 70f, y = 490f, a = d > 0f ? config.jokenpo.mesa.eu[0] : config.jokenpo.mesa.ele[0], b = d > 0f ? config.jokenpo.mesa.ele[0] : config.jokenpo.mesa.eu[0];
            float X(float k) => 960f + d * k;
            var papel = Objeto("papel", 306f);
            var t = new Tesoura(this);
            Mover(papel, total * 0.16f, new Quadro(b, 480f, 0.5f, o: 0f), new Quadro(px, y, 1.08f));
            Mover(t.Raiz, total * 0.16f, new Quadro(a, 480f, 0.4f, sx: d, o: 0f), new Quadro(X(-520f), y, sx: d));
            await Esperar(total * 0.18f, sinal);
            var corte = Objeto("corte_luz", 330f, 3, new Vector2(d > 0f ? 0f : 1f, 0.5f));
            float[] xs = { -405f, -300f, -150f }, tempos = { 0.16f, 0.17f, 0.20f }, partes = { 0.18f, 0.52f, 1f };
            for (var i = 0; i < 3; i++)
            {
                var ms = total * tempos[i];
                t.Abrir(24f, 1f, ms * 0.6f, ms * 0.4f);
                Mover(t.Raiz, ms, new Quadro(X(i > 0 ? xs[i - 1] : -520f), y, sx: d), new Quadro(X(xs[i]), y, sx: d));
                Mover(corte, ms, new Quadro(px - d * 165f, y, sx: i > 0 ? partes[i - 1] : 0f, e: Quadro.Entrar), new Quadro(px - d * 165f, y, sx: partes[i]));
                await Esperar(ms, sinal);
                Soar("corte");
                Soltar("particula_papel", new[] { "#fff6dc", "#f0d9a4" }, 10, px - d * 165f + d * 330f * partes[i], y, 420f);
                if (i < 2)
                    t.Abrir(1f, 24f, 60f);
            }
            Tirar(papel);
            Tirar(corte);
            Clarear(0.2f);
            Tremer(9f);
            RectTransform cima = Objeto("papel_cima", 306f), baixo = Objeto("papel_baixo", 306f);
            Mover(cima, total * 0.62f, new Quadro(px, y, 1.08f), new Quadro(px + d * 46f, y - 86f, 1.08f, d * 13f, e: Quadro.Chegar), new Quadro(px + d * 60f, y + 60f, 1.05f, d * 26f, 0f));
            Mover(baixo, total * 0.5f, new Quadro(px, y, 1.08f), new Quadro(px + d * 20f, y + 30f, 1.08f, -d * 8f, em: 0.2f, e: Quadro.Entrar), new Quadro(px + d * 70f, y + 430f, 1.05f, -d * 34f, 0f));
            Soltar("particula_papel", new[] { "#fff6dc", "#f0d9a4", "#ffffff" }, 34, px, y, 640f, vida: 1.1f, dx: 150f);
            t.Abrir(1f, 20f, 120f);
            Mover(t.Raiz, total * 0.3f, new Quadro(X(xs[2]), y, sx: d), new Quadro(X(-120f), y - 40f, 1.12f, -d * 10f, sx: d, e: Quadro.Chegar), new Quadro(X(-120f), y - 40f, 1.1f, -d * 8f, sx: d));
            await Esperar(total * 0.31f, sinal);
        }

        async Awaitable QuebrarTesoura(float d, CancellationToken sinal)
        {
            var total = config.jokenpo.efeitoMs["pedra"];
            var m = config.jokenpo.mesa;
            float a = d > 0f ? m.eu[0] : m.ele[0], b = d > 0f ? m.ele[0] : m.eu[0], tx = 960f + d * 50f;
            const float y = 520f;
            var t = new Tesoura(this, 2);
            var pedra = Objeto("pedra", 390f, 5);
            Mover(t.Raiz, total * 0.18f, new Quadro(b, 480f, 0.4f, sx: -d, o: 0f), new Quadro(tx, y, sx: -d));
            t.Abrir(22f, 8f, total * 0.3f);
            Mover(pedra, total * 0.5f, new Quadro(a, 480f, 0.4f, o: 0f), new Quadro(960f - d * 250f, 330f, 0.95f, -d * 30f, em: 0.42f, e: Quadro.Chegar),
                new Quadro(960f - d * 90f, 170f, 1.05f, d * 60f, em: 0.68f, e: Quadro.Entrar), new Quadro(960f, y - 50f, 1f, d * 200f));
            await Esperar(total * 0.5f, sinal);
            Soar("quebra");
            Tirar(t.Raiz);
            Onda(960f, y);
            Clarear(0.3f);
            Tremer(18f);
            Soltar("particula_cristal", new[] { "#dce8f8", "#94abd0", "#ff8aa4" }, 40, 960f, y, 900f, vida: 0.9f);
            var k = -d;
            var voos = new[] { (300f, -420f, 220f), (210f, -300f, -260f), (-330f, -260f, -200f), (-240f, -460f, 240f) };
            for (var i = 0; i < voos.Length; i++)
            {
                var (vx, vy, r) = voos[i];
                Mover(Objeto("tesoura_parte_" + (i + 1), 560f, 3, Parafuso), total * 0.62f, new Quadro(tx, y, sx: k, e: Quadro.Chegar),
                    new Quadro(tx + k * vx * 0.55f, y + vy * 0.45f, 1f, k * r * 0.5f, em: 0.38f, sx: k, e: Quadro.Entrar), new Quadro(tx + k * vx * 1.2f, y + 520f, 1f, k * r * 1.4f, 0f, sx: k));
            }
            for (var i = 0; i < 4; i++)
            {
                var lado = i < 2 ? -1f : 1f;
                Mover(Objeto("poeira", 240f, 4), total * 0.45f, new Quadro(960f + lado * 60f, y + 90f, 0.5f, o: 0.7f), new Quadro(960f + lado * (180f + i % 2 * 70f), y + 60f - i % 2 * 50f, 1.5f, o: 0f));
            }
            Mover(pedra, total * 0.42f, new Quadro(960f, y - 50f, r: d * 200f, sy: 0.86f, sx: 1.1f), new Quadro(960f, y - 128f, r: d * 206f, em: 0.35f, e: Quadro.Entrar),
                new Quadro(960f, y - 50f, r: d * 212f, sy: 0.94f, sx: 1.05f, em: 0.7f), new Quadro(960f, y - 56f, r: d * 212f));
            await Esperar(total * 0.5f, sinal);
        }

        async Awaitable EmbrulharPedra(float d, CancellationToken sinal)
        {
            var total = config.jokenpo.efeitoMs["papel"];
            var m = config.jokenpo.mesa;
            float a = d > 0f ? m.eu[0] : m.ele[0], b = d > 0f ? m.ele[0] : m.eu[0];
            const float y = 520f;
            RectTransform pedra = Objeto("pedra", 390f), folha = Objeto("papel", 306f, 4);
            Mover(pedra, total * 0.18f, new Quadro(b, 480f, 0.4f, o: 0f), new Quadro(960f, y));
            Mover(folha, total * 0.42f, new Quadro(a, 480f, 0.5f, o: 0f), new Quadro(960f - d * 300f, 300f, 1.05f, -d * 26f, em: 0.36f, e: Quadro.Chegar),
                new Quadro(960f - d * 60f, 210f, 1.2f, d * 14f, em: 0.72f, e: Quadro.Entrar), new Quadro(960f, y - 90f, 1.34f, sy: 0.62f));
            await Esperar(total * 0.42f, sinal);
            Soar("embrulho");
            Tirar(pedra);
            Tirar(folha);
            var dobra = Objeto("papel_dobrando", 430f, 3);
            Mover(dobra, total * 0.13f, new Quadro(959f, y - 21f, sy: 0.86f, sx: 1.08f), new Quadro(959f, y - 21f, sy: 1.04f, sx: 0.98f, em: 0.6f), new Quadro(959f, y - 21f));
            Soltar("particula_papel", new[] { "#fff6dc", "#f0d9a4" }, 12, 960f, y, 360f, vida: 0.7f);
            await Esperar(total * 0.13f, sinal);
            Tirar(dobra);
            Mover(Objeto("papel_embrulho", 430f, 3), total * 0.38f, new Quadro(960f, y - 5f, sx: 1.16f, sy: 0.82f), new Quadro(960f, y - 16f, sx: 0.88f, sy: 1.1f, em: 0.22f), new Quadro(960f, y - 5f, sx: 1.05f, sy: 0.95f, em: 0.42f),
                new Quadro(960f, y - 5f, em: 0.6f), new Quadro(960f, y - 5f, 0.93f, em: 0.72f), new Quadro(960f, y - 5f));
            Onda(960f, y);
            Tremer(7f);
            await Esperar(total * 0.2f, sinal);
            Soltar("particula_estrela", new[] { "#ffe28a", "#ffffff" }, 26, 960f, y, 560f, 200f);
            Clarear(0.15f);
            await Esperar(total * 0.22f, sinal);
        }

        async Awaitable EfeitoEmpate(string qual, CancellationToken sinal)
        {
            var total = config.jokenpo.efeitoMs["empate"];
            var tesoura = qual == "tesoura";
            for (var i = 0; i < 2; i++)
            {
                var lado = i == 0 ? -1f : 1f;
                var sx = tesoura ? -lado : 1f;
                var s = tesoura ? 0.62f : 1f;
                var peca = tesoura ? new Tesoura(this).Raiz : Objeto(qual, qual == "pedra" ? 300f : 236f);
                Mover(peca, total, new Quadro(960f + lado * 215f, 480f, 0.4f * s, sx: sx, o: 0f), new Quadro(960f + lado * 300f, 480f, s, lado * 8f, em: 0.25f, sx: sx, e: Quadro.Entrar),
                    new Quadro(960f + lado * (tesoura ? 230f : 104f), 480f, s, -lado * 6f, em: 0.48f, sx: sx, e: Quadro.Chegar), new Quadro(960f + lado * 330f, 480f, s, lado * 14f, em: 0.8f, sx: sx), new Quadro(960f + lado * 320f, 480f, s, lado * 10f, sx: sx));
            }
            await Esperar(total * 0.48f, sinal);
            Onda(960f, 480f);
            Tremer(10f);
            Soltar("particula_estrela", new[] { "#ffe28a", "#ffffff" }, 22, 960f, 480f, 600f, 300f);
            await Esperar(total * 0.5f, sinal);
        }
    }
}
