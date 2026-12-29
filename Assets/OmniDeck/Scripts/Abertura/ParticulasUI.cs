using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace OmniDeck.Decks
{
    /// <summary>Particulas de um mesmo desenho, em uma malha so. O limite vale para a soma de todos os desenhos.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ParticulasUI : MaskableGraphic
    {
        public const int Maximo = 160;

        struct Particula { public Vector2 pos, vel; public float gravidade, t, vida, lado, giro, giroVel; public Color cor; public bool livre; }

        /// <summary>Todos os desenhos da cena.</summary>
        public sealed class Grupo
        {
            readonly Dictionary<string, ParticulasUI> porNome = new Dictionary<string, ParticulasUI>();
            readonly System.Random acaso = new System.Random();
            readonly PecasEditor pecas;
            readonly Transform pai;

            public Grupo(PecasEditor pecas, Transform pai, IEnumerable<string> desenhos)
            {
                (this.pecas, this.pai) = (pecas, pai);
                foreach (var nome in desenhos)
                    Criar(nome);
            }

            void Criar(string nome)
            {
                var objeto = new GameObject(nome, typeof(RectTransform)) { layer = pai.gameObject.layer };
                objeto.transform.SetParent(pai, false);
                var particulas = objeto.AddComponent<ParticulasUI>();
                particulas.desenho = pecas["abertura/" + nome];
                particulas.papel = nome == "particula_papel";
                particulas.material = particulas.papel ? null : pecas.soma;
                particulas.raycastTarget = false;
                porNome[nome] = particulas;
            }

            public int Total { get; private set; }
            float Entre(float a, float b) => a + (float)acaso.NextDouble() * (b - a);

            void Soltar(string nome, Particula p)
            {
                if (Total >= Maximo)
                    return;
                Total++;
                porNome[nome].vivas[porNome[nome].quantas++] = p;
            }

            public void Avancar(float ms)
            {
                Total = 0;
                foreach (var p in porNome.Values)
                    Total += p.Passar(ms / 1000f);
            }

            public void Limpar()
            {
                foreach (var p in porNome.Values)
                {
                    p.quantas = 0;
                    p.SetVerticesDirty();
                }
                Total = 0;
            }

            /// <summary>Papel e luz que saem da ponta do rasgo.</summary>
            public void Rasgo(Vector2 ponto, int quantos, float escala, Color cor, int direcao)
            {
                for (var i = 0; i < quantos; i++)
                {
                    Soltar("particula_papel", new Particula { pos = ponto, vel = new Vector2(Entre(-160f, 160f) - direcao * 60f, Entre(-330f, -60f)), gravidade = 900f, vida = 0.75f,
                        lado = Entre(9f, 24f) * Mathf.Max(0.55f, escala), giro = Entre(0f, 6f), giroVel = Entre(-9f, 9f), cor = Color.white });
                    Soltar("particula_luz", new Particula { pos = ponto, vel = new Vector2(Entre(-120f, 120f), Entre(-300f, -40f)), gravidade = 200f, vida = 0.5f, lado = Entre(8f, 22f), cor = PacoteNaCena.Tingir(cor) });
                }
            }

            /// <summary>Punhado de pecas para todos os lados, so com o peso puxando.</summary>
            public void Soltar(string desenho, Color[] cores, int quantas, Vector2 ponto, float velocidade, float gravidade, float vida, Vector2 espalha)
            {
                for (var i = 0; i < quantas; i++)
                {
                    var angulo = Entre(0f, Mathf.PI * 2f);
                    Soltar(desenho, new Particula { pos = ponto + new Vector2(Entre(-1f, 1f) * espalha.x, Entre(-1f, 1f) * espalha.y), vel = new Vector2(Mathf.Cos(angulo), Mathf.Sin(angulo)) * (velocidade * Entre(0.3f, 1f)),
                        gravidade = gravidade, vida = vida * Entre(0.6f, 1f), lado = Entre(12f, 30f), giro = Entre(0f, 6f), giroVel = Entre(-7f, 7f), cor = cores[i % cores.Length], livre = true });
                }
            }

            /// <summary>Estouro em volta de uma carta que acabou de virar.</summary>
            public void Estourar(AberturaConfig.DadosParticulas dados, Vector2 centro, float escala)
            {
                if (dados == null)
                    return;
                var quantas = Mathf.RoundToInt(dados.quantidade * (escala < 1f ? 0.45f : 1f));
                for (var i = 0; i < quantas; i++)
                {
                    var angulo = Entre(0f, Mathf.PI * 2f);
                    var lado = new Vector2(Mathf.Cos(angulo), Mathf.Sin(angulo));
                    Soltar(dados.sprite, new Particula { pos = centro + lado * new Vector2(110f, 160f) * escala, vel = lado * (dados.velocidade * Entre(0.35f, 1f) * escala), gravidade = 120f * escala,
                        vida = dados.vidaMs / 1000f * Entre(0.6f, 1f), lado = Entre(12f, 34f) * Mathf.Max(0.55f, escala), giro = Entre(0f, 6f), giroVel = Entre(-4f, 4f),
                        cor = PacoteNaCena.Tingir(Pincel.Cor(dados.cores[i % dados.cores.Length])) });
                }
            }
        }

        readonly Particula[] vivas = new Particula[Maximo];
        int quantas;
        bool papel;
        Sprite desenho;

        public override Texture mainTexture => desenho == null ? s_WhiteTexture : desenho.texture;

        int Passar(float dt)
        {
            if (quantas == 0)
                return 0;
            var restam = 0;
            for (var i = 0; i < quantas; i++)
            {
                var p = vivas[i];
                p.t += dt;
                if (p.t >= p.vida)
                    continue;
                p.vel.y += p.gravidade * dt;
                if (!p.livre)
                    p.vel.x *= 1f - 1.6f * dt;
                if (!papel && !p.livre)
                    p.vel.y *= 1f - 1.6f * dt;
                p.pos += p.vel * dt;
                p.giro += p.giroVel * dt;
                vivas[restam++] = p;
            }
            quantas = restam;
            SetVerticesDirty();
            return quantas;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (desenho == null)
                return;
            var uv = UnityEngine.Sprites.DataUtility.GetOuterUV(desenho);
            for (var i = 0; i < quantas; i++)
            {
                ref var p = ref vivas[i];
                var parte = p.t / p.vida;
                var meio = p.lado * (papel ? 1f : 1f - 0.5f * parte) / 2f;
                var cor = p.cor;
                cor.a = Mathf.Min(1f, 3f * (1f - parte));
                float c = Mathf.Cos(-p.giro) * meio, s = Mathf.Sin(-p.giro) * meio;
                Vector3 centro = Movimento.NoPalco(p.pos);
                var n = vh.currentVertCount;
                vh.AddVert(centro + new Vector3(-c + s, -s - c), cor, new Vector2(uv.x, uv.y));
                vh.AddVert(centro + new Vector3(-c - s, -s + c), cor, new Vector2(uv.x, uv.w));
                vh.AddVert(centro + new Vector3(c - s, s + c), cor, new Vector2(uv.z, uv.w));
                vh.AddVert(centro + new Vector3(c + s, s - c), cor, new Vector2(uv.z, uv.y));
                vh.AddTriangle(n, n + 1, n + 2);
                vh.AddTriangle(n, n + 2, n + 3);
            }
        }
    }
}
