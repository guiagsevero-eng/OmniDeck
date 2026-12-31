using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MDPro3;
using MDPro3.YGOSharp;
using MDPro3.YGOSharp.OCGWrapper.Enums;
using OmniDeck.Decks;
using UnityEngine;

namespace OmniDeck.Economia
{
    public partial class EconomiaAutoTeste
    {
        IEnumerator ImpressaoIgualATela()
        {
            // Lista oficial dos Tipos em portugues, passada pelo responsavel. Deus Criador e o de Holactie.
            var oficiais = "Aqua|Besta|Besta Alada|Besta Divina|Besta-Guerreira|Ciberso|Demônio|Dinossauro|Dragão|Fada|Guerreiro|Ilusão|Inseto|Mago|Máquina|Peixe|Piro|Planta|Psíquico|Réptil|Rocha|Serpente Marinha|Trovão|Wyrm|Zumbi|Deus Criador".Split('|');
            var monstros = CardsManager._cards.Values.Where(c => c.HasType(CardType.Monster) && !CardRenderer.NeedRushDuelStyle(c.Id)).ToList();
            var fora = monstros.Where(c => StringHelper.GetType(c).Trim('【', '】').Split(new[] { " / " }, StringSplitOptions.None) is var partes
                && (partes.Length < 2 || !(c.Race == 0 ? partes[0] == StringHelper.GetUnsafe(1064) : oficiais.Contains(partes[0])) || c.HasType(CardType.Normal) != partes.Contains("Normal"))).ToList();
            Verificar("linha do tipo: Tipo oficial primeiro", monstros.Count > 5000 && fora.Count == 0, $"{monstros.Count} monstros, fora da regra: {fora.Count} {string.Join(" ", fora.Take(6).Select(c => c.Id + StringHelper.GetType(c)))}");
            var marcadas = CardsManager._cards.Values.Where(c => c.HasType(CardType.SpSummon)).ToList();
            var marca = StringHelper.GetUnsafe(1075);
            var comMarca = marcadas.Where(c => StringHelper.GetType(c).Contains(marca) || StringHelper.GetType(c, true).Contains(marca)).Select(c => c.Id).ToList();
            var dogma = StringHelper.GetType(CardsManager.Get(17132130), true);
            Verificar("Invocacao Especial nao aparece como tipo", marcadas.Count > 300 && comMarca.Count == 0 && dogma == "[Guerreiro/Efeito]" && StringHelper.GetType(CardsManager.Get(17132130)) == "【Guerreiro / Efeito】", $"{marcadas.Count} cartas, com a marca: {comMarca.Count}; Dogma {dogma}");
            var tipos = new[] { CardType.Pendulum, CardType.Link, CardType.Xyz, CardType.Ritual, CardType.Normal, CardType.Token, CardType.Spell, CardType.Trap, CardType.Fusion };
            var cartas = tipos.SelectMany(t => CardsManager._cards.Values.Where(c => c.HasType(t) && c.Id < 100000000 && !CardRenderer.NeedRushDuelStyle(c.Id)).OrderByDescending(c => c.Desc.Length).Where((c, i) => i % 40 == 0).Take(t == CardType.Pendulum ? 14 : 7)).Select(c => c.Id).Distinct().ToList();
            Texture2D papel = null;
            var diferentes = new List<string>();
            var (pior, qual, comparadas) = (0f, 0, 0);
            foreach (var id in cartas)
            {
                var arte = TextureManager.LoadArtAsync(id);
                while (!arte.IsCompleted)
                    yield return null;
                if (arte.Result == null)
                    continue;
                var certo = TelaEditorDeck.DesenharParaImpressao(id, arte.Result, ref papel);
                var tela = TextureManager.LoadCardAsync(id);
                while (!tela.IsCompleted)
                    yield return null;
                if (!certo || tela.Result.width * 2 != papel.width)
                {
                    (pior, qual) = (255f, id);
                    break;
                }
                var diferenca = MaiorDiferenca(tela.Result.GetPixels32(), papel.GetPixels32(), tela.Result.width, tela.Result.height);
                comparadas++;
                if (diferenca >= 20f)
                {
                    diferentes.Add($"{id} ({diferenca:0})");
                    Directory.CreateDirectory(Path.Combine(pasta, "diferentes"));
                    File.WriteAllBytes(Path.Combine(pasta, "diferentes", id + "_tela.png"), tela.Result.EncodeToPNG());
                    File.WriteAllBytes(Path.Combine(pasta, "diferentes", id + "_papel.png"), papel.EncodeToPNG());
                }
                if (diferenca > pior)
                    (pior, qual) = (diferenca, id);
            }
            Verificar("carta impressa igual a da tela", comparadas > 40 && pior < 20f, $"{comparadas} cartas, pior trecho {pior:0.0} de 255 na {qual}; diferentes: {string.Join(" ", diferentes)}");
        }

        /// <summary>
        /// A maior diferenca de claridade entre os quadrados de 32 pontos das duas imagens; a segunda tem o dobro do tamanho.
        /// Medido em 31/12/2026: cartas iguais, ate 9; um texto por cima do outro, 42 ou mais.
        /// </summary>
        static float MaiorDiferenca(Color32[] a, Color32[] b, int w, int h)
        {
            const int lado = 32;
            var pior = 0f;
            for (var y0 = 0; y0 + lado <= h; y0 += lado)
                for (var x0 = 0; x0 + lado <= w; x0 += lado)
                {
                    var soma = 0f;
                    for (var y = y0; y < y0 + lado; y++)
                        for (var x = x0; x < x0 + lado; x++)
                        {
                            int i = y * 2 * w * 2 + x * 2, j = i + w * 2;
                            soma += a[y * w + x].g - (b[i].g + b[i + 1].g + b[j].g + b[j + 1].g) / 4f;
                        }
                    pior = Mathf.Max(pior, Mathf.Abs(soma) / (lado * lado));
                }
            return pior;
        }

        /// <summary>Amostras do texto da carta com varios tracos, na tela e na impressao, para comparar.</summary>
        IEnumerator Letra()
        {
            var saida = Path.Combine(pasta, "letra");
            Directory.CreateDirectory(saida);
            var normal = Cartas.TextoDeCarta.Traco;
            Texture2D leitura = null;
            foreach (var traco in new[] { 0f, 0.2f, 0.3f, 0.45f, 0.6f })
                foreach (var id in new[] { 27204311, 101308016, 76263644, 17132130, 89631139, 16178681 })
                {
                    Cartas.TextoDeCarta.Traco = traco;
                    var carta = TextureManager.LoadCardAsync(id);
                    while (!carta.IsCompleted)
                        yield return null;
                    File.WriteAllBytes(Path.Combine(saida, $"{id}_tela_{traco * 100:00}.png"), carta.Result.EncodeToPNG());
                    var arte = TextureManager.LoadArtAsync(id);
                    while (!arte.IsCompleted)
                        yield return null;
                    var certo = TelaEditorDeck.DesenharParaImpressao(id, arte.Result, ref leitura);
                    Verificar($"amostra {id} {traco}", certo && leitura.width == carta.Result.width * 2, null);
                    File.WriteAllBytes(Path.Combine(saida, $"{id}_papel_{traco * 100:00}.png"), leitura.EncodeToPNG());
                }
            Cartas.TextoDeCarta.Traco = normal;
            yield return ImpressaoIgualATela();
        }

        /// <summary>Exportar Cartas: selecao, YDK, folhas e PDF. Os arquivos ficam na pasta do teste.</summary>
        IEnumerator Exportar()
        {
            var deck = Recompensas.Criar(Recompensas.Lista[0].deck);
            deck.Side.AddRange(new[] { deck.Main[0], deck.Main[1], 55144522 });
            deck.Save("Exportar", DateTime.Now, false);
            var gravado = File.ReadAllBytes(Program.deckPath + "Exportar" + Program.ydkExpansion);
            Program.instance.menu.OnEditDeck();
            yield return new WaitForSecondsRealtime(2f);
            yield return AbrirEditor("Exportar");
            var editor = Program.instance.editorOmni;
            var tela = editor.Tela;
            var antes = tela.Editor.Deck.Todas.ToList();
            var total = antes.Count;
            if (Argumento("-passo") == "letra")
            {
                yield return Letra();
                yield break;
            }

            tela.Abrir("menu");
            yield return Foto("exportar_menu");
            yield return Apertar("Exportar Cartas");
            yield return Assentar();
            var s = tela.Exportacao;
            Verificar("todas comecam selecionadas", s != null && s.Quantas == total && s.Total == total, $"{s?.Quantas} de {total}");
            yield return Foto("exportar_selecao");
            string Contagem() => tela.GetComponentsInChildren<TMPro.TextMeshProUGUI>(false).Last(t => t.name == "contagem").text;
            yield return Apertar("exportar_1");
            yield return Apertar("exportar_4");
            Verificar("desmarcar tira so essa copia", s.Quantas == total - 2 && !s.Marcada(1) && !s.Marcada(4) && Contagem().StartsWith((total - 2) + " "), Contagem());
            yield return Foto("exportar_desmarcadas");
            yield return Apertar("exportar_4");
            Verificar("marcar de novo", s.Quantas == total - 1 && s.Marcada(4), Contagem());
            yield return Apertar("desmarcar_todas");
            Verificar("desmarcar todas", s.Quantas == 0 && Contagem().StartsWith("0 "), Contagem());
            Verificar("sem carta nao avanca", !tela.GetComponentsInChildren<BotaoEditor>(false).Last(b => b.name == "confirmar").Ativo, null);
            yield return Foto("exportar_nenhuma");
            yield return Apertar("selecionar_todas");
            Verificar("selecionar todas", s.Quantas == total, Contagem());
            yield return Apertar("exportar_1");
            var ids = s.Escolhidas();
            yield return Apertar("confirmar");
            yield return Foto("exportar_formato");

            // YDK
            var ydk = Path.Combine(pasta, editor.NomeParaExportar(".ydk"));
            var certo = editor.ExportarSelecao(ydk);
            var texto = File.ReadAllText(ydk);
            var lido = new Deck(ydk);
            var principal = antes.Take(tela.Editor.Deck.Principal.Count).ToList();
            principal.RemoveAt(1);
            Verificar("ydk com as escolhidas, na ordem", certo && lido.Main.SequenceEqual(principal) && lido.Extra.SequenceEqual(tela.Editor.Deck.Adicional) && lido.Side.SequenceEqual(tela.Editor.Deck.Side), $"{lido.Main.Count}/{lido.Extra.Count}/{lido.Side.Count}");
            Verificar("ydk comeca sem bytes estranhos", File.ReadAllBytes(ydk)[0] == '#' && texto.StartsWith("#created by OmniDeck\r\n#main\r\n") && texto.Contains("\r\n!side\r\n"), null);

            // Folhas
            yield return Apertar("exportar_pdf");
            yield return Assentar();
            Verificar("folhas abertas", tela.VendoFolhas, null);
            yield return Foto("exportar_frente");
            var limite = Time.realtimeSinceStartup + 15f;
            while (tela.VersoDoDeck == null && Time.realtimeSinceStartup < limite)
                yield return null;
            Verificar("protetor do deck desenhado", tela.VersoDoDeck != null, null);
            yield return Apertar("folha_depois");
            yield return Apertar("ver_versos");
            yield return Assentar();
            yield return Foto("exportar_verso_longa");
            while (tela.GetComponentsInChildren<BotaoEditor>(false).Last(b => b.name == "folha_depois").Ativo)
                yield return Apertar("folha_depois");
            yield return Foto("exportar_verso_ultima");
            yield return Apertar("borda_curta");
            yield return Foto("exportar_verso_curta");
            yield return Apertar("verso_protetor");
            yield return Foto("exportar_verso_protetor");
            yield return Apertar("verso_padrao");
            yield return Apertar("borda_longa");

            var folhas = FolhasDeImpressao.Folhas(ids.Count);
            IEnumerator Gerar(string nome, int paginas)
            {
                var caminho = Path.Combine(pasta, nome + ".pdf");
                File.Delete(caminho);
                var relogio = Time.realtimeSinceStartup;
                var pior = 0f;
                var fotografou = false;
                var tarefa = editor.ExportarPdf(caminho);
                while (!tarefa.IsCompleted)
                {
                    yield return null;
                    pior = Mathf.Max(pior, Time.unscaledDeltaTime);
                    if (!fotografou && nome == "longa" && Time.realtimeSinceStartup - relogio > 1f)
                    {
                        fotografou = true;
                        yield return Foto("exportar_andamento");
                    }
                }
                Verificar("pdf " + nome, tarefa.Result && PdfCartas.Conferir(caminho, paginas) && !File.Exists(caminho + ".parcial"),
                    $"{paginas} paginas, {(File.Exists(caminho) ? new FileInfo(caminho).Length / 1048576f : 0f):0.0} MB, {Time.realtimeSinceStartup - relogio:0.0} s, pior quadro {pior * 1000f:0} ms");
                var bruto = File.Exists(caminho) ? System.Text.Encoding.GetEncoding(28591).GetString(File.ReadAllBytes(caminho)) : string.Empty;
                var a4 = System.Text.RegularExpressions.Regex.Matches(bruto, @"/MediaBox \[0 0 595\.27559 841\.88976\]").Count;
                Verificar("folhas em A4 e pedido de papel A4: " + nome, a4 == paginas && bruto.Contains("/PickTrayByPDFSize true"), $"{a4} de {paginas}");
            }
            yield return Gerar("longa", folhas * 2);
            yield return Foto("exportar_pronto");
            yield return Apertar("botao2");
            Verificar("exportar de novo sem reabrir", tela.VendoFolhas && s.Quantas == ids.Count, null);
            yield return Apertar("borda_curta");
            yield return Gerar("curta", folhas * 2);
            yield return Apertar("botao2");
            yield return Apertar("verso_protetor");
            yield return Gerar("protetor", folhas * 2);
            yield return Apertar("botao2");
            yield return Apertar("so_frentes");
            yield return Apertar("marcas_nao");
            yield return Foto("exportar_so_frentes");
            yield return Gerar("frentes", folhas);
            yield return Apertar("botao2");

            // Original de cada carta escolhida, para comparar com o que esta dentro do PDF.
            var pastaOriginais = Path.Combine(pasta, "originais");
            if (Directory.Exists(pastaOriginais))
                Directory.Delete(pastaOriginais, true);
            Directory.CreateDirectory(pastaOriginais);
            var n = 0;
            foreach (var id in ids.Distinct())
            {
                var leitura = TextureManager.LoadCardAsync(id);
                while (!leitura.IsCompleted)
                    yield return null;
                File.WriteAllBytes(Path.Combine(pastaOriginais, $"{n++:D3}_{id}.png"), leitura.Result.EncodeToPNG());
            }

            // A carta da impressao tem de ser a mesma da tela, so que com mais pontos.
            yield return ImpressaoIgualATela();

            // Cancelar no meio e arquivo preso por outro programa.
            var cancelado = Path.Combine(pasta, "cancelado.pdf");
            var cancelada = editor.ExportarPdf(cancelado);
            yield return null;
            yield return null;
            tela.Cancelar();
            while (!cancelada.IsCompleted)
                yield return null;
            Verificar("cancelar nao deixa arquivo", !cancelada.Result && !File.Exists(cancelado) && !File.Exists(cancelado + ".parcial"), null);
            var preso = Path.Combine(pasta, "preso.pdf");
            File.WriteAllText(preso, "antigo");
            using (File.Open(preso, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                var falha = editor.ExportarPdf(preso);
                while (!falha.IsCompleted)
                    yield return null;
                Verificar("arquivo preso avisa e oferece tentar de novo", !falha.Result && tela.JanelaAberta, null);
                yield return Foto("exportar_falhou");
            }
            Verificar("arquivo antigo intacto depois da falha", File.ReadAllText(preso) == "antigo" && !File.Exists(preso + ".parcial"), null);
            var denovo = preso;
            yield return Apertar("botao0");
            limite = Time.realtimeSinceStartup + 60f;
            while (!PdfPronto() && Time.realtimeSinceStartup < limite)
                yield return null;
            Verificar("tentar de novo gera", PdfPronto(), null);
            bool PdfPronto()
            {
                try { return new FileInfo(denovo).Length > 1000 && PdfCartas.Conferir(denovo, folhas); }
                catch (IOException) { return false; }
            }
            yield return Assentar();
            tela.Cancelar();

            // Fichas: Nibiru, Trio Ojama, Bode Expiatorio e as Pinya, no maximo que cabe em campo.
            Verificar("deck sem carta que cria ficha nao mostra ficha", s.Fichas == 0, s.Fichas.ToString());
            string Resumo(IEnumerable<int> fichas) => string.Join(" ", fichas.GroupBy(f => f).Select(g => g.Count() + "x" + g.Key));
            foreach (var (nome, cartas, esperado) in new[]
            {
                ("nibiru", new[] { 27204311 }, "1x27204312"),
                ("ojama", new[] { 29843091, 29843091, 14470845 }, "1x14470846 1x14470847 1x29843092 1x29843093 1x29843094"),
                ("bode expiatorio", new[] { 73915051 }, "1x73915052 1x73915053 1x73915054 1x73915055"),
                ("pinya", new[] { 101308015, 101308016, 101308017, 101308057 }, "3x101308115 3x101308116 3x101308117 1x101308157"),
                ("super hipo carnaval", new[] { 11050415 }, "1x11050416 1x11050417 1x11050418 1x11050419"),
                ("sem ficha", new[] { ids[0], 999999999 }, string.Empty)
            })
            {
                var fichas = Resumo(editor.FichasDe(cartas));
                Verificar("fichas de " + nome, fichas == esperado, fichas);
            }
            var todasAsCartas = CardsManager._cards.Values.Where(c => !c.HasType(MDPro3.YGOSharp.OCGWrapper.Enums.CardType.Token)).Select(c => c.Id).ToList();
            var (criam, semArte, semDesenho) = (0, new List<int>(), new List<int>());
            var asFichas = new HashSet<int>();
            for (var i = 0; i < todasAsCartas.Count; i++)
            {
                var dela = editor.FichasDe(new[] { todasAsCartas[i] });
                criam += dela.Count > 0 ? 1 : 0;
                asFichas.UnionWith(dela);
                if (i % 500 == 0)
                    yield return null;
            }
            foreach (var ficha in asFichas)
            {
                var arte = TextureManager.LoadArtAsync(ficha);
                while (!arte.IsCompleted)
                    yield return null;
                if (arte.Result == null || arte.Result == TextureManager.container.unknownArt.texture)
                    semArte.Add(ficha);
                else if (!TextureManager.Desenhar(ficha, arte.Result))
                    semDesenho.Add(ficha);
                if (arte.Result != null && !TextureManager.EhCompartilhada(arte.Result))
                    UnityEngine.Object.Destroy(arte.Result);
            }
            Verificar("toda ficha tem arte e desenho", criam > 240 && semArte.Count == 0 && semDesenho.Count == 0, $"{criam} cartas criam {asFichas.Count} fichas; sem arte: {string.Join(" ", semArte)}; sem desenho: {string.Join(" ", semDesenho)}");

            tela.Editor.Trocar(new[] { 27204311, 101308015, 101308015, 101308016, 101308017, 101308057, 29843091, 14470845 }, Array.Empty<int>(), Array.Empty<int>());
            tela.ExportarCartas();
            yield return Assentar();
            s = tela.Exportacao;
            Verificar("fichas na selecao, ja marcadas", s.CartasMarcadas == 8 && s.Fichas == 16 && s.FichasMarcadas == 16, Contagem());
            yield return Foto("fichas_selecao");
            tela.GetComponentsInChildren<BotaoEditor>(false).Last(b => b.name == "exportar_23").Passou?.Invoke(true);
            foreach (var rolagem in tela.GetComponentsInChildren<RolagemEditor>(false))
                rolagem.Mostrar(300f, 860f);
            yield return Assentar();
            yield return Foto("fichas_selecao_fim");
            yield return Apertar("exportar_8");
            Verificar("tirar uma ficha", s.FichasMarcadas == 15 && s.CartasMarcadas == 8, Contagem());
            yield return Apertar("tirar_fichas");
            Verificar("tirar todas as fichas", s.FichasMarcadas == 0 && s.CartasMarcadas == 8, Contagem());
            yield return Apertar("por_fichas");
            Verificar("por todas as fichas", s.FichasMarcadas == 16, Contagem());
            yield return Apertar("confirmar");
            yield return Foto("fichas_formato");
            var ydkFichas = Path.Combine(pasta, "fichas.ydk");
            editor.ExportarSelecao(ydkFichas);
            Verificar("ydk sem as fichas", new Deck(ydkFichas).Main.SequenceEqual(tela.Editor.Deck.Principal) && !File.ReadAllText(ydkFichas).Contains("27204312"), null);
            yield return Apertar("exportar_pdf");
            yield return Apertar("folha_depois");
            yield return Assentar();
            yield return Foto("fichas_folha");
            yield return Gerar("fichas", FolhasDeImpressao.Folhas(24));
            tela.Cancelar();
            tela.ExportarCartas();
            yield return Apertar("desmarcar_todas");
            yield return Apertar("por_fichas");
            yield return Apertar("confirmar");
            Verificar("so fichas: ydk desligado, pdf ligado", !tela.GetComponentsInChildren<BotaoEditor>(false).Last(b => b.name == "exportar_ydk").Ativo && tela.GetComponentsInChildren<BotaoEditor>(false).Last(b => b.name == "exportar_pdf").Ativo, null);
            yield return Foto("fichas_so_elas");
            tela.Cancelar();
            tela.Editor.Desfazer();

            tela.Editor.Trocar(ParaOlhar, Array.Empty<int>(), Array.Empty<int>());
            tela.ExportarCartas();
            yield return Apertar("confirmar");
            yield return Apertar("exportar_pdf");
            yield return Gerar("estendidas", FolhasDeImpressao.Folhas(tela.Exportacao.Quantas));
            tela.Cancelar();
            tela.Editor.Desfazer();

            // Uma carta so, e uma que o jogo nao conhece.
            tela.Editor.Trocar(new[] { ids[0], 999999999 }, Array.Empty<int>(), Array.Empty<int>());
            tela.ExportarCartas();
            yield return Apertar("confirmar");
            Verificar("ydk avisa o codigo desconhecido", tela.AvisosDoYdk().Any(a => a.Contains("999999999")), null);
            yield return Apertar("exportar_ydk");
            yield return Foto("exportar_aviso_ydk");
            yield return Apertar("botao1");
            yield return Apertar("exportar_pdf");
            yield return Foto("exportar_desconhecida");
            Verificar("pdf nao ignora a carta desconhecida em silencio", !tela.VendoFolhas && tela.JanelaAberta, null);
            yield return Apertar("botao0");
            Verificar("sem ela, segue com uma", tela.VendoFolhas && tela.Exportacao.Quantas == 1, null);
            yield return Gerar("uma", 1);
            tela.Cancelar();
            tela.Editor.Desfazer();

            Verificar("deck igual depois de exportar", tela.Editor.Deck.Todas.SequenceEqual(antes) && !tela.Editor.TemAlteracoes, null);
            Verificar("arquivo do deck igual", File.ReadAllBytes(Program.deckPath + "Exportar" + Program.ydkExpansion).SequenceEqual(gravado), null);
        }
    }
}
