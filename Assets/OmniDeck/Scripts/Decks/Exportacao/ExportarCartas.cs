using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using MDPro3;
using MDPro3.Utility;
using MDPro3.YGOSharp;
using MDPro3.YGOSharp.OCGWrapper.Enums;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace OmniDeck.Decks
{
    /// <summary>Grava a selecao de Exportar Cartas em .ydk ou em PDF. O deck aberto so e lido.</summary>
    public sealed partial class TelaEditorDeck
    {
        Texture2D versoDoDeck;

        public string NomeParaExportar(string final) => "OmniDeck_" + ArquivoDeck.NomeLivre(Tela.Exportacao.Nome, _ => false, "Deck") + final;

        // ---------------------------------------------------------------- fichas

        readonly Dictionary<int, IReadOnlyList<FichasDoDeck.Fonte>> fontesDeFichas = new Dictionary<int, IReadOnlyList<FichasDoDeck.Fonte>>();

        /// <summary>As fichas que estas cartas criam, lidas do script de cada uma.</summary>
        public IReadOnlyList<int> FichasDe(IEnumerable<int> cartas) => FichasDoDeck.Do(cartas, id =>
        {
            if (fontesDeFichas.TryGetValue(id, out var fontes))
                return fontes;
            // Arte alternativa usa o script da carta principal.
            var carta = CardsManager.Get(id, true);
            var script = LerScript(id);
            var dona = id;
            if (script == null && carta.Alias != 0)
                script = LerScript(dona = carta.Alias);
            return fontesDeFichas[id] = FichasDoDeck.Ler(dona, script, EhFichaDoJogo);
        }, id => CardsManager.Get(id, true).Alias is var principal && principal != 0 ? principal : id);

        // Codigo exato: CardsManager.Get devolve uma carta vizinha quando o codigo nao existe.
        static bool EhFichaDoJogo(int id) => CardsManager.GetCardRaw(id)?.HasType(CardType.Token) == true;

        /// <summary>O mesmo script que o duelo le: o primeiro pacote que o tiver vale.</summary>
        static string LerScript(int id)
        {
            var nome = $"script/c{id}.lua";
            foreach (var pacote in ZipHelper.zips)
                if (pacote.ContainsEntry(nome))
                    using (var memoria = new MemoryStream())
                    {
                        pacote[nome].Extract(memoria);
                        return System.Text.Encoding.UTF8.GetString(memoria.ToArray());
                    }
            return null;
        }

        // ---------------------------------------------------------------- ydk

        /// <returns>Falso quando o arquivo nao pode ser gravado; o jogador recebe a opcao de tentar de novo.</returns>
        public bool ExportarSelecao(string caminho)
        {
            var s = Tela.Exportacao;
            try
            {
                ArquivoDeck.Gravar(caminho, ArquivoDeck.Ydk(s.Escolhidas(Zona.Principal), s.Escolhidas(Zona.Adicional), s.Escolhidas(Zona.Side)), false);
            }
            catch (Exception erro) when (erro is IOException || erro is UnauthorizedAccessException)
            {
                Falhou(T("Não foi possível salvar o YDK"), erro, () => ExportarSelecao(caminho), Tela.EscolherFormato);
                return false;
            }
            Tela.Recado(T("[?] cartas exportadas em YDK.", s.CartasMarcadas));
            return true;
        }

        void Falhou(string titulo, Exception erro, Action denovo, Action voltar)
        {
            Debug.LogWarning("[Exportar] " + erro.Message);
            Tela.Perguntar(titulo, T("Confira se o arquivo não está aberto em outro programa e se há espaço no disco. Nenhum arquivo foi alterado.") + "\n\n" + erro.Message,
                (T("Tentar de novo"), denovo), (T("Voltar"), voltar));
        }

        // ---------------------------------------------------------------- pdf

        /// <summary>No papel a carta sai com mais pontos que na tela: a letra pequena precisa deles.</summary>
        const int Ampliacao = 2;

        /// <summary>O mesmo desenho que o jogo mostra na carta ampliada, com a resolucao da impressao.</summary>
        internal static bool DesenharParaImpressao(int id, Texture2D arte, ref Texture2D leitura)
        {
            var desenhista = Program.instance.cardRenderer;
            var formato = desenhista.renderTexture.descriptor;
            (formato.width, formato.height, formato.useMipMap, formato.autoGenerateMips) = (formato.width * Ampliacao, formato.height * Ampliacao, false, false);
            var grande = RenderTexture.GetTemporary(formato);
            try
            {
                if (!desenhista.DesenharEm(grande, () => TextureManager.Desenhar(id, arte)))
                    return false;
                leitura = Ler(grande, leitura);
                return true;
            }
            finally
            {
                RenderTexture.ReleaseTemporary(grande);
            }
        }

        /// <returns>Verdadeiro so depois de o arquivo gravado ser lido de volta e estar completo.</returns>
        public async Task<bool> ExportarPdf(string caminho)
        {
            var ids = Tela.Exportacao.Escolhidas();
            var opcoes = Tela.Pdf;
            var (versos, longa, marcas, protetor) = (opcoes.Versos, opcoes.BordaLonga, opcoes.Marcas, opcoes.ProtetorNoVerso && versoDoDeck != null);
            var unicas = ids.Distinct().ToList();
            var andamento = Tela.MostrarAndamento(unicas.Count);
            var parcial = caminho + ".parcial";
            var semArte = new List<string>();
            var folhas = FolhasDeImpressao.Folhas(ids.Count);
            Texture2D leitura = null;
            void Conferir()
            {
                if (andamento.Cancelado || !Pronta)
                    throw new OperationCanceledException();
            }
            try
            {
                using (var pdf = new PdfCartas(new FileStream(parcial, FileMode.Create, FileAccess.Write)))
                {
                    var imagens = new Dictionary<int, int>();
                    var fila = new Queue<(int id, Task<byte[]> png)>();
                    async Task Guardar()
                    {
                        var (id, png) = fila.Dequeue();
                        imagens[id] = pdf.Imagem(await png);
                        andamento.Por(imagens.Count, unicas.Count);
                    }
                    foreach (var id in unicas)
                    {
                        var arte = await TextureManager.LoadArtAsync(id);
                        try
                        {
                            Conferir();
                            if (arte == null || arte == TextureManager.container.unknownArt.texture)
                                semArte.Add(Tela.NomeNaExportacao(id));
                            if (arte == null || !DesenharParaImpressao(id, arte, ref leitura))
                                throw new InvalidDataException(T("O jogo não conseguiu desenhar [?].", Tela.NomeNaExportacao(id)));
                        }
                        finally
                        {
                            if (arte != null && !TextureManager.EhCompartilhada(arte))
                                Destroy(arte);
                        }
                        fila.Enqueue((id, Png(leitura)));
                        while (fila.Count > 4)
                            await Guardar();
                        await Task.Yield();
                        Conferir();
                    }
                    while (fila.Count > 0)
                        await Guardar();
                    Conferir();

                    var verso = 0;
                    if (versos)
                        verso = pdf.Imagem(await Png(protetor ? versoDoDeck : leitura = Copiar(TextureManager.Verso, leitura)));
                    for (var f = 0; f < folhas; f++)
                    {
                        var daFolha = ids.Skip(f * FolhasDeImpressao.PorFolha).Take(FolhasDeImpressao.PorFolha).ToList();
                        pdf.Pagina(daFolha.Select((id, i) => (imagens[id], i, false)).ToList(), marcas);
                        // Pela borda curta a folha vira de cima para baixo: o verso da meia volta para sair em pe na carta cortada.
                        if (versos)
                            pdf.Pagina(daFolha.Select((_, i) => (verso, FolhasDeImpressao.LugarDoVerso(i, longa), !longa)).ToList(), marcas);
                    }
                    pdf.Terminar(versos ? longa : (bool?)null);
                }
                if (!PdfCartas.Conferir(parcial, versos ? folhas * 2 : folhas))
                    throw new InvalidDataException(T("O arquivo gravado ficou incompleto."));
                Conferir();
                if (File.Exists(caminho))
                    File.Replace(parcial, caminho, null);
                else
                    File.Move(parcial, caminho);
            }
            catch (OperationCanceledException)
            {
                if (Pronta)
                    Tela.Recado(T("Exportação cancelada. Nenhum arquivo foi gravado."));
                return false;
            }
            catch (Exception erro)
            {
                if (!(erro is IOException || erro is UnauthorizedAccessException || erro is InvalidDataException))
                    Debug.LogException(erro);
                if (Pronta)
                    Falhou(T("Não foi possível gerar o PDF"), erro, () => _ = ExportarPdf(caminho), Tela.VerFolhas);
                return false;
            }
            finally
            {
                if (leitura != null)
                    Destroy(leitura);
                try
                {
                    File.Delete(parcial);
                }
                catch (Exception erro) when (erro is IOException || erro is UnauthorizedAccessException)
                {
                    Debug.LogWarning("[Exportar] sobrou " + parcial + ": " + erro.Message);
                }
            }
            var texto = T("[?] cartas em [?] páginas.", ids.Count, versos ? folhas * 2 : folhas) + "\n" + caminho;
            if (semArte.Count > 0)
                texto += "\n\n" + T("O jogo não tem a ilustração destas cartas, e elas saíram sem ela: [?].", string.Join(", ", semArte));
            Tela.Perguntar(T("PDF pronto"), texto, (T("Concluir"), null), (T("Abrir a pasta"), () => Application.OpenURL(new Uri(Path.GetDirectoryName(Path.GetFullPath(caminho))).AbsoluteUri)), (T("Exportar mais"), Tela.VerFolhas));
            return true;
        }

        /// <summary>Copia a textura da placa de video, ponto por ponto.</summary>
        static Texture2D Ler(RenderTexture origem, Texture2D destino)
        {
            if (destino == null || destino.width != origem.width || destino.height != origem.height)
            {
                if (destino != null)
                    Destroy(destino);
                destino = new Texture2D(origem.width, origem.height, TextureFormat.RGB24, false) { name = "Exportar" };
            }
            var antes = RenderTexture.active;
            RenderTexture.active = origem;
            destino.ReadPixels(new Rect(0f, 0f, origem.width, origem.height), 0, 0);
            RenderTexture.active = antes;
            return destino;
        }

        static Texture2D Copiar(Texture origem, Texture2D destino)
        {
            var meio = RenderTexture.GetTemporary(origem.width, origem.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
            Graphics.Blit(origem, meio);
            destino = Ler(meio, destino);
            RenderTexture.ReleaseTemporary(meio);
            return destino;
        }

        // Comprimir leva quase todo o tempo e nao precisa da Unity: vai para outra thread.
        static Task<byte[]> Png(Texture2D textura)
        {
            var (pontos, w, h) = (textura.GetRawTextureData(), (uint)textura.width, (uint)textura.height);
            return Task.Run(() => ImageConversion.EncodeArrayToPNG(pontos, GraphicsFormat.R8G8B8_UNorm, w, h));
        }

        // ---------------------------------------------------------------- verso do deck

        IEnumerator LerVersoDoDeck()
        {
            var tela = Program.instance.cardRenderer.renderTexture;
            (Tela.VersoComum, Tela.VersoDoDeck, Tela.TamanhoDaImagem) = (TextureManager.Verso, null, new Vector2Int(tela.width, tela.height) * Ampliacao);
            var leitura = ABLoader.LoadProtectorMaterial(Tela.Editor.Deck.Aparencia[(int)Acessorio.Protetor].ToString());
            Program.instance.StartCoroutine(leitura); // sair da tela nao pode interromper a leitura e prender a trava
            while (leitura.MoveNext())
                yield return null;
            if (!Pronta || leitura.Current == null)
                yield break;
            Program.instance.cardRenderer.RenderBack(leitura.Current);
            versoDoDeck = Ler(tela, versoDoDeck);
            versoDoDeck.Apply(false);
            Tela.VersoDoDeck = versoDoDeck;
            Tela.AtualizarFolhas();
        }
    }
}
