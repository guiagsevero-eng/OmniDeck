using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ionic.Zip;
using MDPro3;
using MDPro3.YGOSharp;
using MDPro3.YGOSharp.OCGWrapper.Enums;
using OmniDeck.Cartas;
using OmniDeck.Decks;
using UnityEngine;

namespace OmniDeck.Economia
{
    public partial class EconomiaAutoTeste
    {
        /// <summary>Cartas OverFrame que o responsavel pediu para olhar: fusao, caixa escura, link, xyz, pendulo e link com fogo.</summary>
        static readonly int[] ParaOlhar = { 63928794, 53038956, 47910941, 53334642, 1186448, 59128242 };

        /// <summary>Cartas OverFrame: a carta normal nao muda, imagem ausente ou quebrada, caixa sem dobro, pacote de cartas e mesa de duelo.</summary>
        IEnumerator Estendidas()
        {
            var codigos = CartasEstendidas.Codigos();
            Verificar("103 imagens", codigos.Count == 103, codigos.Count.ToString());
            var artes = new Dictionary<int, Texture2D>();
            IEnumerator Ler(int id)
            {
                if (artes.ContainsKey(id))
                    yield break;
                var leitura = TextureManager.LoadArtAsync(id);
                while (!leitura.IsCompleted)
                    yield return null;
                artes[id] = leitura.Result;
            }
            var desenhista = Program.instance.cardRenderer;
            Color32[] Copiar()
            {
                var alvo = desenhista.renderTexture;
                RenderTexture.active = alvo;
                var copia = new Texture2D(alvo.width, alvo.height, TextureFormat.RGB24, false);
                copia.ReadPixels(new Rect(0, 0, alvo.width, alvo.height), 0, 0);
                RenderTexture.active = null;
                var pontos = copia.GetPixels32();
                Destroy(copia);
                return pontos;
            }
            Color32[] Pintar(int id) => TextureManager.Desenhar(id, artes[id]) ? Copiar() : null;
            Color32[] PintarNome(int id)
            {
                desenhista.RenderName(id);
                return Copiar();
            }
            int Diferentes(Color32[] a, Color32[] b) => a == null || b == null ? -1 : a.Where((p, i) => p.r != b[i].r || p.g != b[i].g || p.b != b[i].b).Count();
            var (largura, altura) = (desenhista.renderTexture.width, desenhista.renderTexture.height);
            // Claridade media de um pedaco, em pontos da carta de 704 x 1024 contados do alto.
            float Claro(Color32[] p, int x0, int y0, int x1, int y1)
            {
                var (soma, quantos) = (0f, 0);
                for (var y = y0; y < y1; y++)
                    for (var x = x0; x < x1; x++)
                    {
                        var c = p[(altura - 1 - y * altura / 1024) * largura + x * largura / 704];
                        soma += (c.r + c.g + c.b) / 3f;
                        quantos++;
                    }
                return soma / quantos;
            }

            // Normal, estendida, a mesma normal. Monstro, efeito, magia, armadilha, xyz, link e pendulo.
            Card Uma(Func<Card, bool> quer) => CardsManager._cards.Values.First(c => c.Id > 10000 && c.Id < 100000000 && c.Alias == 0 && !codigos.Contains(c.Id) && !CardRenderer.NeedRushDuelStyle(c.Id) && quer(c));
            var normais = new[] { 89631139, 17132130, Uma(c => c.HasType(CardType.Spell)).Id, Uma(c => c.HasType(CardType.Trap)).Id, Uma(c => c.HasType(CardType.Xyz)).Id, Uma(c => c.HasType(CardType.Link)).Id, Uma(c => c.HasType(CardType.Pendulum)).Id };
            foreach (var id in normais.Concat(ParaOlhar))
                yield return Ler(id);
            foreach (var id in normais.Concat(ParaOlhar)) // as letras entram na textura da fonte antes de comparar
                Pintar(id);
            yield return null;
            // O duelo so usa os 203 pontos do alto da imagem do nome (GetNameMask). Embaixo sobra a senha ou o numero do Link da carta anterior, qualquer que ela seja.
            Color32[] Alto(Color32[] p) => p.Skip((altura - 203) * largura).ToArray();
            foreach (var id in normais)
            {
                var (antes, nomeAntes) = (Pintar(id), PintarNome(id));
                var mudou = new List<string>();
                foreach (var outra in ParaOlhar)
                {
                    Pintar(outra);
                    var depois = Diferentes(antes, Pintar(id));
                    Pintar(outra);
                    var nome = Diferentes(Alto(nomeAntes), Alto(PintarNome(id)));
                    if (depois != 0 || nome != 0)
                        mudou.Add($"depois de {outra}: carta {depois}, nome {nome}");
                }
                Verificar("carta normal igual depois da estendida: " + id, mudou.Count == 0, string.Join("; ", mudou));
                yield return null;
            }
            // Controle, so com cartas normais: a sobra de baixo ja existia sem nenhuma estendida.
            Pintar(normais[0]);
            var semSobra = PintarNome(normais[0]);
            foreach (var outra in new[] { normais[4], normais[5] })
            {
                Pintar(outra);
                var agora = PintarNome(normais[0]);
                Linha($"     controle, nome depois da normal {outra}: imagem inteira {Diferentes(semSobra, agora)}, alto {Diferentes(Alto(semSobra), Alto(agora))}");
            }
            var nomeSozinho = PintarNome(ParaOlhar[0]);
            Verificar("o nome sozinho nunca mostra a estendida", Claro(nomeSozinho, 50, 300, 650, 900) < 1f, Claro(nomeSozinho, 50, 300, 650, 900).ToString("0.0"));

            // A caixa e o filete ja vem na imagem: se o jogo desenhasse os dele, a cor mudaria.
            foreach (var (id, lugar, x, y) in new[] { (63928794, "canto do filete", 49, 764), (63928794, "miolo sem texto", 600, 950), (1186448, "canto do filete", 49, 641), (1186448, "joia azul", 75, 685) })
            {
                var pronta = CartasEstendidas.Abrir(id);
                var noArquivo = pronta.GetPixels32();
                var (doArquivo, daCarta) = (Media(noArquivo, pronta.width, pronta.height, x, y), Media(Pintar(id), largura, altura, x, y));
                Destroy(pronta);
                var pior = Mathf.Max(Mathf.Abs(doArquivo.x - daCarta.x), Mathf.Abs(doArquivo.y - daCarta.y), Mathf.Abs(doArquivo.z - daCarta.z));
                Verificar($"caixa sem dobro na {id}, {lugar}", pior < 12f, $"arquivo {doArquivo:0}, carta {daCarta:0}, diferenca {pior:0.0}");
            }

            // Cor media em volta de um ponto da carta de 704 x 1024, contado do alto.
            static Vector3 Media(Color32[] p, int w, int h, int x, int y)
            {
                var soma = Vector3.zero;
                for (var dy = -1; dy <= 1; dy++)
                    for (var dx = -1; dx <= 1; dx++)
                    {
                        var c = p[(h - 1 - Mathf.RoundToInt((y + dy + 0.5f) * h / 1024f - 0.5f)) * w + Mathf.RoundToInt((x + dx + 0.5f) * w / 704f - 0.5f)];
                        soma += new Vector3(c.r, c.g, c.b);
                    }
                return soma / 9f;
            }

            // Um pacote de cartas novas feito agora, so para este teste. A pasta do jogo nao e tocada.
            var pacote = Path.Combine(pasta, "teste-overframe.zip");
            byte[] Lisa(Color cor)
            {
                var t = new Texture2D(813, 1185, TextureFormat.RGB24, false);
                t.SetPixels(Enumerable.Repeat(cor, 813 * 1185).ToArray());
                var bytes = t.EncodeToPNG();
                Destroy(t);
                return bytes;
            }
            ZipFile aberto = null;
            void Abrir(params (int id, byte[] bytes)[] imagens)
            {
                Fechar();
                using (var novo = new ZipFile(pacote))
                {
                    foreach (var (id, bytes) in imagens)
                        novo.AddEntry("overframe/" + id + ".png", bytes);
                    novo.Save();
                }
                ZipHelper.zips.Insert(0, aberto = new ZipFile(pacote));
            }
            void Fechar()
            {
                if (aberto != null)
                {
                    ZipHelper.zips.Remove(aberto);
                    aberto.Dispose();
                    aberto = null;
                }
                File.Delete(pacote);
            }
            int novata = normais[1], conhecida = ParaOlhar[0];
            var inteiraDaPasta = File.ReadAllBytes("Picture/OverFrame/" + conhecida + ".png");
            try
            {
                var normal = Pintar(novata);
                Verificar("sem imagem sai a carta normal", normal != null && CartasEstendidas.Abrir(novata) == null, null);
                foreach (var (nome, bytes) in new[] { ("png cortado", inteiraDaPasta.Take(5000).ToArray()), ("so lixo", new byte[] { 1, 2, 3, 4 }), ("vazia", new byte[0]) })
                {
                    Abrir((novata, bytes));
                    var diferenca = -1;
                    string falha = null;
                    try { diferenca = Diferentes(normal, Pintar(novata)); }
                    catch (Exception erro) { falha = erro.GetType().Name; }
                    Verificar("imagem quebrada sai a carta normal: " + nome, falha == null && diferenca == 0, $"{diferenca} pontos {falha}");
                }

                Abrir((novata, inteiraDaPasta));
                Verificar("carta nova so no pacote", CartasEstendidas.Codigos().Contains(novata) && Diferentes(normal, Pintar(novata)) > 100000, null);

                var daPasta = Pintar(conhecida);
                Abrir((conhecida, Lisa(Color.green)));
                var doPacote = CartasEstendidas.Abrir(conhecida);
                Verificar("o pacote vence a pasta", doPacote.GetPixel(400, 600) == Color.green && Diferentes(daPasta, Pintar(conhecida)) > 100000, null);
                Destroy(doPacote);
                Fechar();
                Verificar("sem o pacote volta a da pasta", Diferentes(daPasta, Pintar(conhecida)) == 0, Diferentes(daPasta, Pintar(conhecida)).ToString());
            }
            finally
            {
                Fechar();
            }

            // No papel a imagem acompanha a escala.
            Texture2D papel = null;
            foreach (var id in ParaOlhar)
            {
                var certo = TelaEditorDeck.DesenharParaImpressao(id, artes[id], ref papel);
                var pior = certo && papel.width == largura * 2 ? MaiorDiferenca(Pintar(id), papel.GetPixels32(), largura, altura) : 255f;
                Verificar("impressa igual a da tela: " + id, pior < 20f, pior.ToString("0.0"));
                File.WriteAllBytes(Path.Combine(pasta, "papel_" + id + ".png"), papel.EncodeToPNG());
                yield return null;
            }
            Destroy(papel);

            // As 103, para olhar todas de uma vez, e o tempo de cada desenho.
            Directory.CreateDirectory(Path.Combine(pasta, "todas"));
            var (tempos, comuns, ruins) = (new List<double>(), new List<double>(), new List<int>());
            foreach (var id in codigos.OrderBy(c => c))
            {
                yield return Ler(id);
                var relogio = System.Diagnostics.Stopwatch.StartNew();
                var certo = TextureManager.Desenhar(id, artes[id]);
                tempos.Add(relogio.Elapsed.TotalMilliseconds);
                if (!certo)
                    ruins.Add(id);
                var leitura = TextureManager.LoadCardAsync(id);
                while (!leitura.IsCompleted)
                    yield return null;
                File.WriteAllBytes(Path.Combine(pasta, "todas", id + ".jpg"), leitura.Result.EncodeToJPG(88));
                if (!TextureManager.EhCompartilhada(leitura.Result))
                    Destroy(leitura.Result);
                relogio.Restart();
                Pintar(normais[0]);
                comuns.Add(relogio.Elapsed.TotalMilliseconds);
            }
            Verificar("as 103 sao desenhadas", ruins.Count == 0 && tempos.Count == 103, string.Join(" ", ruins));
            Linha($"     desenho da estendida: media {tempos.Average():0.0} ms, pior {tempos.Max():0.0} ms");
            yield return null;
            yield return null;
            var restaram = Resources.FindObjectsOfTypeAll<Texture2D>().Count(t => t.width == 813 && t.height == 1185);
            Verificar("a imagem sai da memoria depois do desenho", restaram == 0, $"{restaram} restaram");
            foreach (var arte in artes.Values)
                if (arte != null && !TextureManager.EhCompartilhada(arte))
                    Destroy(arte);

            // Na mao, no campo e no Deck Adicional, em uma mesa montada.
            var naMao = codigos.Where(c => CardsManager.Get(c, true) is { Id: not 0 } carta && carta.HasType(CardType.Monster) && !carta.HasType(CardType.Fusion) && !carta.HasType(CardType.Synchro) && !carta.HasType(CardType.Xyz) && !carta.HasType(CardType.Link)).OrderBy(c => c == 1186448 ? 0 : c).Take(4).Append(normais[0]).ToList();
            var mesa = string.Concat(naMao.Select((c, i) => Lua(0, Mao, c, i))) + string.Concat(ParaOlhar.Take(5).Select((c, i) => Lua(0, Campo, c, i))) + Lua(1, Campo, ParaOlhar[5]);
            yield return Montar("estendidas", mesa);
            yield return new WaitForSecondsRealtime(4f);
            // Em mesa montada a mao nasce de verso, com qualquer carta: o modelo vem antes do codigo. No duelo comum a compra desvira.
            var minhas = Program.instance.ocgcore.cards.Where(c => c.p.controller == 0 && (c.p.location & (uint)CardLocation.Hand) > 0).ToList();
            foreach (var carta in minhas)
                carta.AnimationHandDefault(0.1f);
            yield return new WaitForSecondsRealtime(1f);
            Verificar("a mao tem as cartas pedidas", minhas.Select(c => c.GetData().Id).OrderBy(c => c).SequenceEqual(naMao.OrderBy(c => c)), string.Join(" ", minhas.Select(c => c.GetData().Id)));
            yield return Foto("estendidas_mesa");
            yield return Sair();
        }
    }
}
