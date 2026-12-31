using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using TMPro;
using UnityEngine;

namespace OmniDeck.Decks
{
    /// <summary>layout.json do editor: medidas, cores, fatias, regras, listas e atalhos.</summary>
    public sealed class LayoutEditor
    {
        public sealed class Painel { public float x, y, w, h; }
        public sealed class Medidas
        {
            public float respiroPainel, espacoEntreCartas, proporcaoCarta, larguraMaximaCartaDeck, deslocamentoPilha, alturaFaixa, alturaCabecalhoDeck,
                alturaAnalise;
            /// <summary>O tamanho das cartas do deck sai daqui e e o mesmo nas tres partes.</summary>
            public int linhasPrincipal, cartasPorLinha;
            public int[] colunasColecao;
            public int colunasColecaoPadrao;
        }
        public sealed class Peca { public string arquivo; public float largura, altura, fatia; }
        public sealed class Lista { public string id, nome; }
        public sealed class Atalho { public string tecla, acao; }

        public Dictionary<string, Painel> paineis;
        public Medidas medidas;
        public Dictionary<string, string> cores;
        public Dictionary<string, Peca> pecas;
        public RegrasDeck regras;
        public List<Lista> listas;
        public List<Atalho> atalhos;
    }

    /// <summary>Imagens, fontes e dados das telas de editor e pacotes. Montado por EditorDeckBuilder.</summary>
    public sealed class PecasEditor : ScriptableObject
    {
        [Serializable] public struct Peca { public string nome; public Sprite sprite; }

        public TextAsset layoutJson, economiaJson, aberturaJson;
        public TMP_FontAsset regular, semibold;
        [Tooltip("Pecas azuis acompanham a cor do papel de parede.")] public Material tema;
        public Material carta, cartaApagada;
        [Tooltip("Brilhos: somam luz ao que esta atras.")] public Material soma, somaPelicula;
        [Tooltip("Quatro quadros de 500 x 720: dentro, corpo, inteiro e tira.")] public Texture2D folhaPacote;
        public Peca[] itens;

        Dictionary<string, Sprite> porNome;
        LayoutEditor layout;
        EconomiaCartas economia;
        AberturaConfig abertura;

        public LayoutEditor Layout => layout ??= JsonConvert.DeserializeObject<LayoutEditor>(layoutJson.text);
        public EconomiaCartas Economia => economia ??= EconomiaCartas.Ler(economiaJson.text);

        public AberturaConfig Abertura => abertura ??= AberturaConfig.Ler(aberturaJson.text);

        public bool Tem(string nome)
        {
            porNome ??= itens.ToDictionary(i => i.nome, i => i.sprite);
            return porNome.TryGetValue(nome, out var sprite) && sprite != null;
        }

        public Sprite this[string nome]
        {
            get
            {
                porNome ??= itens.ToDictionary(i => i.nome, i => i.sprite);
                return porNome.TryGetValue(nome, out var sprite) ? sprite : throw new ArgumentException("Peca sem imagem: " + nome);
            }
        }
    }
}
