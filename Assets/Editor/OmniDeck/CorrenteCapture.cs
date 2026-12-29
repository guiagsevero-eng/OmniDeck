using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OmniDeck.Duelo;
using UnityEngine;
using UnityEngine.UI;

namespace OmniDeck.EditorTools
{
    /// <summary>
    /// Desenha a etiqueta, a corrente e a vez de responder com as cartas inventadas do prototipo e compara com as referencias.
    /// Pacote em OMNIDECK_CONFRONTO_PACOTE, saida em OMNIDECK_CONFRONTO_OUT. O campo nao aparece: ele e o do jogo.
    /// </summary>
    public static class CorrenteCapture
    {
        static readonly string[] Cartas =
            { "saque-submerso", "emboscada-ao-alvorecer", "redemoinho-traicoeiro", "vigia-das-correntes", "automato-de-latao-foguista", "lobo-de-brasa", "estandarte-dourado", "arauto-do-amanhecer", "fusao-solar" };
        static readonly string[] Nomes =
            { "Saque Submerso", "Emboscada ao Alvorecer", "Redemoinho Traiçoeiro", "Vigia das Correntes", "Autômato de Latão: Foguista", "Lobo de Brasa", "Estandarte Dourado", "Arauto do Amanhecer", "Fusão Solar" };

        sealed class Exemplo : IContextoAnuncios
        {
            public string pacote;
            public int? Segundos { get; set; }
            public bool Livre => true;
            public bool Teclas => false;
            public bool Botoes => true;
            // As cartas do exemplo sao retangulos em 1920x1080.
            public bool Lugar(object carta, out Rect lugar)
            {
                var r = (Rect)carta;
                lugar = new Rect(r.x / 1920f, r.y / 1080f, r.width / 1920f, r.height / 1080f);
                return r.width > 0f;
            }
            public void Arte(RawImage destino, int codigo)
            {
                var textura = new Texture2D(2, 2);
                textura.LoadImage(File.ReadAllBytes(Path.Combine(pacote, "imagens", "cartas_exemplo", Cartas[codigo] + ".jpg")));
                destino.texture = textura;
            }
            public bool Brilhar(object carta, bool ligado, bool minha, bool opcao) => true;
            public void Texto(object carta, int codigo, bool aberto) { }
            public string Traduzir(string frase, params string[] valores)
            {
                foreach (var valor in valores)
                {
                    var i = frase.IndexOf("[?]", StringComparison.Ordinal);
                    if (i >= 0)
                        frase = frase.Remove(i, 3).Insert(i, valor);
                }
                return frase;
            }
        }

        static object Em(float x, float y, float escala = 1f) => new Rect(x - 48f * escala, y - 70f * escala, 96f * escala, 140f * escala);

        public static void Run()
        {
            CorrenteBuilder.Build();
            var pacote = Environment.GetEnvironmentVariable("OMNIDECK_CONFRONTO_PACOTE");
            var saida = Environment.GetEnvironmentVariable("OMNIDECK_CONFRONTO_OUT");
            Directory.CreateDirectory(saida);
            var prefab = HomeBuilder.Load<GameObject>(CorrenteBuilder.Prefab);

            void Fotografar(string nome, string referencia, Action<AnunciosTela, Exemplo> preparar, (string, RectInt)[] elementos = null, int w = 1920, int h = 1080)
            {
                var foto = HomeCapture.Shoot(prefab, w, h, raiz =>
                {
                    raiz.GetComponent<Canvas>().worldCamera.backgroundColor = new Color32(12, 26, 56, 255);
                    var tela = raiz.GetComponent<AnunciosTela>();
                    var exemplo = new Exemplo { pacote = pacote };
                    tela.Montar(exemplo);
                    tela.Modo("All");
                    preparar(tela, exemplo);
                });
                File.WriteAllBytes(Path.Combine(saida, nome + ".png"), foto.EncodeToPNG());
                if (referencia != null)
                    HomeCapture.Compare(foto, saida, nome, Path.Combine(pacote, "referencias", referencia + ".png"), elementos);
                UnityEngine.Object.DestroyImmediate(foto);
            }

            void Passar(AnunciosTela t, float ms) { for (var i = 0f; i < ms; i += 10f) t.Avancar(10f); }
            void Elo(AnunciosTela t, int n, int carta, string efeito, bool meu) { t.NovoElo(n, Em(560f, 112f), carta, Nomes[carta], efeito, meu); Passar(t, 460f); }
            List<Candidata> Opcoes(int quantas) => Enumerable.Range(0, quantas).Select(i =>
            {
                var c = new Candidata { carta = Em(560f + i * 150f, 968f, 1.36f), codigo = (i + 1) % Cartas.Length, nome = Nomes[(i + 1) % Cartas.Length] };
                c.efeitos.Add(("Nega a Magia e a destrói", i));
                return c;
            }).ToList();
            void Perguntar(AnunciosTela t, List<Candidata> opcoes, bool podePassar = true) =>
                t.Perguntar(podePassar ? "Sua vez de responder" : "Escolha qual efeito ativar", "Nível 8 ativou Saque Submerso. Clique em uma carta que brilha ou passe.", opcoes, _ => { }, podePassar ? () => { } : (Action)null);

            var elo1 = ("elo1", new RectInt(1500, 145, 400, 104));
            var elo2 = ("elo2", new RectInt(1500, 250, 400, 100));
            Fotografar("etiqueta", "15_duelo_etiqueta", (t, e) => { t.Anunciar(TipoAnuncio.Normal, Em(860f, 262f), Nomes[4], false); Passar(t, 400f); }, new[] { ("etiqueta", new RectInt(910, 215, 350, 92)) });
            Fotografar("voce_passou", "16_duelo_sem_resposta", (t, e) => { Elo(t, 1, 4, "Envia 1 Máquina do Deck para o Cemitério", false); t.Avisar("Você passou (automático)"); Passar(t, 200f); }, new[] { elo1, ("aviso", new RectInt(1500, 250, 400, 66)) });
            void Vez(AnunciosTela t)
            {
                Elo(t, 1, 0, "Compra 2 cartas", false);
                var duas = Opcoes(3);
                duas.RemoveAt(1);
                Perguntar(t, duas);
                Passar(t, 400f);
            }
            void Tres(AnunciosTela t)
            {
                Elo(t, 1, 0, "Compra 2 cartas", false);
                Elo(t, 2, 1, "Nega a Magia e a destrói", true);
                Elo(t, 3, 2, "Nega a Armadilha e a destrói", false);
                t.Resolver(3);
                Passar(t, 300f);
            }
            void Oito(AnunciosTela t, bool perguntar)
            {
                for (var i = 1; i <= 8; i++)
                    Elo(t, i, i % Cartas.Length, "Efeito da carta de exemplo", i % 2 == 0);
                if (perguntar)
                    Perguntar(t, Opcoes(7));
                Passar(t, 500f);
            }
            Fotografar("sua_vez", "17_duelo_sua_vez", (t, e) => Vez(t), new[] { elo1, ("titulo", new RectInt(1500, 250, 400, 92)), ("cartas", new RectInt(1560, 342, 140, 92)), ("passar", new RectInt(1556, 436, 330, 58)) });
            Fotografar("corrente_de_3", "18_duelo_corrente_de_3", (t, e) => Tres(t), new[] { elo1, elo2, ("elo3", new RectInt(1500, 353, 400, 106)) });
            Fotografar("negado", null, (t, e) => { Tres(t); t.Resolvido(3); Passar(t, 900f); t.Negar(2); t.Resolver(2); Passar(t, 200f); });
            Fotografar("corrente_de_8", null, (t, e) => Oito(t, false));
            Fotografar("corrente_de_8_sua_vez", null, (t, e) => Oito(t, true));
            Fotografar("obrigatorio_com_tempo", null, (t, e) => { e.Segundos = 83; Elo(t, 1, 0, "Compra 2 cartas", false); Perguntar(t, Opcoes(2), false); Passar(t, 400f); });
            Fotografar("dois_efeitos", null, (t, e) =>
            {
                Elo(t, 1, 0, "Compra 2 cartas", false);
                var uma = Opcoes(1);
                uma[0].efeitos.Add(("Descarta esta carta e devolve ao Deck uma carta que o oponente controla", 1));
                Perguntar(t, uma);
                t.Escolher(uma[0].carta);
                Passar(t, 400f);
            });
            Fotografar("tres_etiquetas", null, (t, e) =>
            {
                foreach (var x in new[] { 710f, 860f, 1010f, 1160f })
                    t.Anunciar(TipoAnuncio.Ficha, Em(x, 262f), "Ficha de Besta Fantasma Mecha", x < 900f);
                t.Falar("Sua carta não me assusta. Vou continuar o meu turno!");
                Passar(t, 400f);
            });
            foreach (var (w, h) in new[] { (1280, 720), (3440, 1440), (1920, 1200) })
            {
                Fotografar($"sua_vez_{w}x{h}", null, (t, e) => Vez(t), null, w, h);
                Fotografar($"corrente_de_3_{w}x{h}", null, (t, e) => Tres(t), null, w, h);
            }
        }
    }
}
