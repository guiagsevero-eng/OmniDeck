using System.Collections.Generic;
using System.Linq;
using MDPro3.YGOSharp;
using MDPro3.YGOSharp.OCGWrapper.Enums;
using UnityEngine;
using UnityEngine.UI;

namespace OmniDeck.Cartas
{
    /// <summary>
    /// Texto impresso na carta, como nas cartas oficiais ocidentais: linhas juntas, alinhadas dos dois lados,
    /// e letra que primeiro estreita e so depois diminui quando o texto e longo.
    /// As medidas sao em pontos da carta de 704 x 1024.
    /// </summary>
    public sealed class TextoDeCarta : Text
    {
        /// <summary>Altura da letra no texto curto, medida nas cartas oficiais.</summary>
        public float Corpo = 23.6f;
        /// <summary>Distancia entre linhas, em alturas de letra.</summary>
        public float Entrelinha = 0.924f;
        /// <summary>Espaco a mais entre as letras, em alturas de letra.</summary>
        public float EntreLetras;
        /// <summary>O maximo que a letra estreita antes de diminuir.</summary>
        public float Estreita = 0.74f;

        /// <summary>Quanto o traco engrossa para cada lado. Sem isso, a letra pequena tem traco de menos de um ponto e sai cinza.</summary>
        public static float Traco = 0.3f;
        /// <summary>Falso nas letras que ja sao grossas.</summary>
        public bool Reforca = true;

        const float Menor = 8f, PassoCorpo = 0.5f, PassoLargura = 0.04f;
        // A letra e desenhada com o dobro do tamanho e reduzida, para nao engrossar nem andar aos pulos.
        const int Dobro = 2;

        struct Pedaco
        {
            public string Texto;
            public float Largura;
            public bool Espaco; // vem um espaco depois
        }

        struct Linha
        {
            public int De, Ate;
            public float Largura;
            public int Espacos;
            public bool Fim;
        }

        readonly Dictionary<char, float> larguras = new Dictionary<char, float>();
        Font medida;
        static readonly UIVertex[] quadra = new UIVertex[4];

        /// <summary>Onde fica a base da primeira linha, contando do alto da caixa.</summary>
        float Primeira(float corpo) => corpo * Entrelinha * 0.845f;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (font == null || string.IsNullOrEmpty(text))
                return;
            m_DisableFontTextureRebuiltCallback = true;
            Medir();
            var caixa = rectTransform.rect;
            var paragrafos = text.Split('\n').Select(Partir).ToList();
            var (corpo, menorLargura) = Caber(paragrafos, caixa.width, caixa.height);

            var pontos = Mathf.Max(1, Mathf.RoundToInt(corpo * Dobro * (canvas != null ? Mathf.Max(1f, canvas.scaleFactor) : 1f)));
            font.RequestCharactersInTexture(text, pontos, FontStyle.Normal);
            // Se a textura da letra encheu, a Unity redesenhou os outros textos agora, neste mesmo vh: sem limpar, o deles sai junto com este.
            vh.Clear();
            var escala = corpo / pontos;
            for (var i = 0; i < 4; i++)
                quadra[i] = UIVertex.simpleVert;
            var y = caixa.yMax - Primeira(corpo);
            foreach (var pedacos in paragrafos)
            {
                var estreito = Alargar(pedacos, caixa.width / corpo, menorLargura);
                foreach (var linha in Quebrar(pedacos, caixa.width / (corpo * estreito)))
                {
                    var x = caixa.xMin;
                    var sobra = caixa.width - linha.Largura * corpo * estreito;
                    var folga = linha.Fim || linha.Espacos == 0 ? 0f : sobra / linha.Espacos;
                    for (var k = linha.De; k < linha.Ate; k++)
                    {
                        foreach (var letra in pedacos[k].Texto)
                        {
                            if (font.GetCharacterInfo(letra, out var info, pontos, FontStyle.Normal))
                                Reforcar(vh, info, x, y, escala * estreito, escala);
                            x += Largura(letra) * corpo * estreito;
                        }
                        if (pedacos[k].Espaco && k < linha.Ate - 1)
                            x += Largura(' ') * corpo * estreito + folga;
                    }
                    y -= corpo * Entrelinha;
                }
            }
            m_DisableFontTextureRebuiltCallback = false;
        }

        void Reforcar(VertexHelper vh, CharacterInfo info, float x, float y, float largo, float alto)
        {
            if (!Reforca || Traco <= 0f)
            {
                Desenhar(vh, info, x, y, largo, alto, color);
                return;
            }
            Desenhar(vh, info, x - Traco, y, largo, alto, color);
            Desenhar(vh, info, x + Traco, y, largo, alto, color);
            Desenhar(vh, info, x, y - Traco / 2f, largo, alto, color);
            Desenhar(vh, info, x, y + Traco / 2f, largo, alto, color);
        }

        void Desenhar(VertexHelper vh, CharacterInfo info, float x, float y, float largo, float alto, Color32 cor)
        {
            if (info.maxX <= info.minX)
                return;
            Por(0, info.minX, info.minY, info.uvBottomLeft);
            Por(1, info.minX, info.maxY, info.uvTopLeft);
            Por(2, info.maxX, info.maxY, info.uvTopRight);
            Por(3, info.maxX, info.minY, info.uvBottomRight);
            vh.AddUIVertexQuad(quadra);

            void Por(int canto, float px, float py, Vector2 uv)
            {
                quadra[canto].position = new Vector3(x + px * largo, y + py * alto);
                quadra[canto].uv0 = uv;
                quadra[canto].color = cor;
            }
        }

        void Medir()
        {
            if (medida != font)
            {
                larguras.Clear();
                medida = font;
            }
            const int pontos = 48;
            var faltam = new string(text.Append(' ').Where(c => c != '\n' && !larguras.ContainsKey(c)).Distinct().ToArray());
            if (faltam.Length == 0)
                return;
            font.RequestCharactersInTexture(faltam, pontos, FontStyle.Normal);
            foreach (var c in faltam)
                larguras[c] = font.GetCharacterInfo(c, out var info, pontos, FontStyle.Normal) ? info.advance / (float)pontos : 0f;
        }

        float Largura(char c) => larguras[c] + EntreLetras;

        /// <summary>Palavras; tambem se pode quebrar depois de barra e de hifen, como nas cartas.</summary>
        List<Pedaco> Partir(string paragrafo)
        {
            var pedacos = new List<Pedaco>();
            foreach (var palavra in paragrafo.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries))
            {
                var inicio = 0;
                for (var i = 0; i < palavra.Length; i++)
                    if (i == palavra.Length - 1 || (palavra[i] == '/' || palavra[i] == '-') && i > inicio && char.IsLetter(palavra[i - 1]) && char.IsLetter(palavra[i + 1]))
                    {
                        var parte = palavra.Substring(inicio, i + 1 - inicio);
                        pedacos.Add(new Pedaco { Texto = parte, Largura = parte.Sum(Largura), Espaco = i == palavra.Length - 1 });
                        inicio = i + 1;
                    }
            }
            return pedacos;
        }

        /// <summary>Divide em linhas. A largura e em alturas de letra.</summary>
        IEnumerable<Linha> Quebrar(List<Pedaco> pedacos, float largura)
        {
            var espaco = Largura(' ');
            var linha = new Linha();
            for (var i = 0; i < pedacos.Count; i++)
            {
                var antes = i > linha.De && pedacos[i - 1].Espaco;
                var nova = linha.Largura + (antes ? espaco : 0f) + pedacos[i].Largura;
                if (i > linha.De && nova > largura + 0.001f)
                {
                    linha.Ate = i;
                    yield return linha;
                    linha = new Linha { De = i, Largura = pedacos[i].Largura };
                    continue;
                }
                linha.Largura = nova;
                if (antes)
                    linha.Espacos++;
            }
            linha.Ate = pedacos.Count;
            linha.Fim = true;
            yield return linha;
        }

        /// <summary>A maior largura de letra que nao da mais linhas ao paragrafo: a linha dos materiais nao estreita junto com um efeito longo.</summary>
        float Alargar(List<Pedaco> pedacos, float largura, float menor)
        {
            var linhas = Quebrar(pedacos, largura / menor).Count();
            for (var estreito = 1f; estreito > menor; estreito -= PassoLargura)
                if (Quebrar(pedacos, largura / estreito).Count() <= linhas && Quebrar(pedacos, largura / estreito).All(l => l.Largura <= largura / estreito + 0.001f))
                    return estreito;
            return menor;
        }

        /// <summary>Tamanho e largura da letra com que o texto atual vai sair, e se ele coube.</summary>
        public (float corpo, float estreito, bool coube) Medida()
        {
            Medir();
            var caixa = rectTransform.rect;
            var (corpo, estreito) = Caber(text.Split('\n').Select(Partir).ToList(), caixa.width, caixa.height);
            return (corpo, estreito, corpo > Menor);
        }

        (float corpo, float estreito) Caber(List<List<Pedaco>> paragrafos, float largura, float altura)
        {
            bool Cabe(float corpo, float estreito)
            {
                var emLetras = largura / (corpo * estreito);
                var linhas = 0;
                foreach (var pedacos in paragrafos)
                    foreach (var linha in Quebrar(pedacos, emLetras))
                    {
                        if (linha.Largura > emLetras + 0.001f)
                            return false;
                        linhas++;
                    }
                return linhas * corpo * Entrelinha <= altura + 0.01f;
            }

            for (var corpo = Corpo; corpo > Menor; corpo -= PassoCorpo)
            {
                if (!Cabe(corpo, Estreita))
                    continue;
                for (var estreito = 1f; estreito > Estreita; estreito -= PassoLargura)
                    if (Cabe(corpo, estreito))
                        return (corpo, estreito);
                return (corpo, Estreita);
            }
            return (Menor, Estreita);
        }

        /// <summary>
        /// Paragrafos como na carta: os efeitos seguem um atras do outro. Ficam em linha propria os materiais dos monstros
        /// do Deck Adicional, a Magia de Ritual dos monstros de Ritual e cada item com ●.
        /// </summary>
        public static string Corrido(string texto, Card carta)
        {
            if (string.IsNullOrEmpty(texto))
                return string.Empty;
            var primeiraSozinha = carta != null && carta.HasType(CardType.Monster)
                && (carta.HasType(CardType.Fusion) || carta.HasType(CardType.Synchro) || carta.HasType(CardType.Xyz) || carta.HasType(CardType.Link) || carta.HasType(CardType.Ritual));
            var saida = new List<string>();
            var antesItem = false;
            foreach (var linha in texto.Replace("\r", string.Empty).Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0))
            {
                var item = linha[0] == '●';
                if (saida.Count == 0 || item || antesItem || primeiraSozinha && saida.Count == 1)
                    saida.Add(linha);
                else
                    saida[saida.Count - 1] += " " + linha;
                antesItem = item;
            }
            return string.Join("\n", saida);
        }
    }
}
