using System;
using System.Collections.Generic;
using System.Linq;
using MDPro3;
using MDPro3.UI;
using MDPro3.YGOSharp;
using UnityEngine;
using UnityEngine.UI;

namespace OmniDeck.Economia
{
    /// <summary>Quantas copias de cada card o jogador tem. Qualquer card pode ir para um deck; duelar exige ter todos.</summary>
    public static class Colecao
    {
        const string NomeDoVeu = "CardFaltando";
        static Dictionary<int, int> copias;

        /// <summary>Precisa rodar sempre que Conta.Atual.cartas mudar.</summary>
        public static void Esquecer() => copias = null;

        /// <summary>Sobe a cada carta recebida. Serve para uma tela saber se chegou alguma enquanto ela estava fechada.</summary>
        public static int Recebidas { get; private set; }

        public static void Chegou(int id)
        {
            var raiz = Raiz(id);
            Conta.Atual.chegadas.Remove(raiz);
            Conta.Atual.chegadas.Add(raiz);
            Recebidas++;
        }

        /// <summary>Artes alternativas do mesmo card contam juntas.</summary>
        public static int Raiz(int id)
        {
            var carta = CardsManager.GetCardRaw(id);
            return carta != null && carta.Alias != 0 && Math.Abs(carta.Alias - id) < 20 ? carta.Alias : id;
        }

        /// <summary>Copias desta arte. As outras artes do mesmo card sao pegas a parte, cada uma no booster dela.</summary>
        public static int TenhoArte(int id) => Conta.Atual.cartas.TryGetValue(id, out var n) ? n : 0;

        /// <summary>Copias do card, em qualquer arte: e o que vale para duelar.</summary>
        public static int Tenho(int id)
        {
            if (copias == null)
            {
                copias = new Dictionary<int, int>();
                foreach (var par in Conta.Atual.cartas)
                {
                    var raiz = Raiz(par.Key);
                    copias[raiz] = (copias.TryGetValue(raiz, out var n) ? n : 0) + par.Value;
                }
            }
            return copias.TryGetValue(Raiz(id), out var quantas) ? quantas : 0;
        }

        /// <summary>Card e quantas copias faltam para o deck poder duelar.</summary>
        public static Dictionary<int, int> Faltam(Deck deck) =>
            deck.Main.Concat(deck.Extra).Concat(deck.Side).GroupBy(Raiz)
                .Select(g => (id: g.Key, falta: g.Count() - Tenho(g.Key))).Where(x => x.falta > 0).ToDictionary(x => x.id, x => x.falta);

        /// <summary>Por que este deck ainda nao pode duelar, em poucas palavras. Nulo quando pode.</summary>
        public static string Pendencia(Deck deck)
        {
            if (deck.Main.Count < 40)
                return InterString.Get("[?] cartas. O mínimo é 40", deck.Main.Count.ToString());
            if (deck.Main.Count > 60)
                return InterString.Get("[?] cartas. O máximo é 60", deck.Main.Count.ToString());
            if (deck.Extra.Count > 15 || deck.Side.Count > 15)
                return InterString.Get("Extra e side vão até 15 cartas");
            var faltam = Faltam(deck).Values.Sum();
            if (faltam > 0)
                return faltam == 1 ? InterString.Get("Falta 1 carta") : InterString.Get("Faltam [?] cartas", faltam.ToString());
            var fora = DeckNaLista.ForaDaLista(deck.Main.Concat(deck.Extra).Concat(deck.Side)).Count;
            return fora == 0 ? null : fora == 1 ? InterString.Get("1 carta fora da lista") : InterString.Get("[?] cartas fora da lista", fora.ToString());
        }

        static Material apagado;

        /// <summary>Tira a cor da caixa e do nome de um deck que nao pode duelar, como as cartas que faltam.</summary>
        public static void Apagar(Image caixa, Graphic nome, bool apagar)
        {
            if (apagado == null)
                apagado = Resources.Load<Material>("DeckApagado");
            if (apagar)
                caixa.material = apagado;
            else if (caixa.material == apagado)
                caixa.material = null;
            var grupo = nome.GetComponent<CanvasGroup>();
            if (grupo == null)
                grupo = nome.gameObject.AddComponent<CanvasGroup>();
            grupo.alpha = apagar ? 0.6f : 1f;
        }

        /// <summary>Avisa e devolve falso se houver card proibido ou copias acima do limite.</summary>
        public static bool SegueLista(Deck deck)
        {
            var fora = DeckNaLista.ForaDaLista(deck.Main.Concat(deck.Extra).Concat(deck.Side));
            if (fora.Count == 0)
                return true;
            var nomes = string.Join("\r\n", fora.Take(6).Select(f => CardsManager.Get(f.id).Name + ": "
                + (f.limite == 0 ? InterString.Get("proibido") : InterString.Get("máximo [?]", f.limite.ToString())))) + (fora.Count > 6 ? "\r\n..." : string.Empty);
            UIManager.ShowPopupConfirm(new List<string>
            {
                InterString.Get("Deck fora da lista"),
                InterString.Get("Este deck não segue a lista de proibidos [?]. Troque estes cards no editor:", DeckNaLista.Atual.Name) + "\r\n" + nomes
            });
            return false;
        }

        /// <summary>Avisa e devolve falso se faltar algum card.</summary>
        public static bool PodeDuelar(Deck deck)
        {
            var faltam = Faltam(deck);
            if (faltam.Count == 0)
                return true;
            var nomes = string.Join("\r\n", faltam.Take(6).Select(f => $"{f.Value}x {CardsManager.Get(f.Key).Name}")) + (faltam.Count > 6 ? "\r\n..." : string.Empty);
            UIManager.ShowPopupConfirm(new List<string>
            {
                InterString.Get("Deck incompleto"),
                InterString.Get("Você ainda não tem [?] cards deste deck. Os que faltam aparecem apagados no editor.", faltam.Values.Sum().ToString()) + "\r\n" + nomes
            });
            return false;
        }

        /// <summary>Entrega copias. O que passar do limite vira Omnis.</summary>
        public static void Entregar(int id, int quantas)
        {
            Conta.Atual.cartas.TryGetValue(id, out var tinha);
            var cabem = Mathf.Clamp(Boosters.MaximoDeCopias - tinha, 0, quantas);
            if (cabem > 0)
                Conta.Atual.cartas[id] = tinha + cabem;
            Chegou(id);
            Conta.Creditar((quantas - cabem) * Boosters.MoedasPorRepetida, InterString.Get("Cópias repetidas: [?]", MDPro3.YGOSharp.CardsManager.Get(id).Name));
            Esquecer();
        }

        public static List<Booster> Onde(int id)
        {
            return Boosters.Com(id).ToList();
        }

        /// <summary>Escurece a imagem do card que falta.</summary>
        public static void Marcar(Graphic imagem, bool falta)
        {
            var veu = imagem.transform.Find(NomeDoVeu);
            if (veu == null)
            {
                if (!falta)
                    return;
                var novo = new GameObject(NomeDoVeu, typeof(RectTransform), typeof(Image)) { layer = imagem.gameObject.layer };
                var rect = (RectTransform)novo.transform;
                rect.SetParent(imagem.transform, false);
                rect.SetAsFirstSibling();
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                var cor = novo.GetComponent<Image>();
                cor.color = new Color(0.02f, 0.03f, 0.06f, 0.68f);
                cor.raycastTarget = false;
                veu = rect;
            }
            veu.gameObject.SetActive(falta);
        }

        /// <summary>Linha discreta embaixo do nome do deck com pendencia. O nome sobe para dar lugar.</summary>
        public static void Selo(RectTransform nomeDoDeck, string pendencia)
        {
            const string nome = "TextoFaltam";
            const float altura = 20f, comAviso = 34f;
            nomeDoDeck.anchoredPosition = new Vector2(nomeDoDeck.anchoredPosition.x, pendencia != null ? comAviso : altura);
            var linha = nomeDoDeck.parent.Find(nome);
            if (linha == null)
            {
                if (pendencia == null)
                    return;
                var texto = Kit.Texto(nomeDoDeck.parent, nome, 0f, 0f, 10f, 24f, string.Empty, 18f, TMPro.HorizontalAlignmentOptions.Center, false, new Color(1f, 0.78f, 0.42f));
                texto.raycastTarget = false;
                (texto.enableAutoSizing, texto.fontSizeMin, texto.fontSizeMax) = (true, 13f, 18f);
                var rect = texto.rectTransform;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = new Vector2(1f, 0f);
                rect.pivot = new Vector2(0.5f, 0f);
                rect.sizeDelta = new Vector2(-20f, 24f);
                rect.anchoredPosition = new Vector2(0f, 11f);
                linha = rect;
            }
            linha.gameObject.SetActive(pendencia != null);
            if (pendencia != null)
                linha.GetComponent<TMPro.TextMeshProUGUI>().text = pendencia;
        }

        /// <summary>No deck, as primeiras copias que o jogador tem ficam normais e as outras apagadas.</summary>
        public static void Marcar(IEnumerable<SelectionButton_CardInDeck> cartas)
        {
            var usadas = new Dictionary<int, int>();
            foreach (var carta in cartas)
            {
                if (carta.Data == null)
                    continue;
                var raiz = Raiz(carta.Data.Id);
                usadas.TryGetValue(raiz, out var n);
                usadas[raiz] = n + 1;
                carta.MarcarFaltando(n >= Tenho(raiz));
            }
        }
    }
}
