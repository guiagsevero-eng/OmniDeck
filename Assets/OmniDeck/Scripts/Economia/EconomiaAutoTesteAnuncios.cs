using System.Collections;
using System.Linq;
using MDPro3;
using MDPro3.YGOSharp.OCGWrapper.Enums;
using UnityEngine;

namespace OmniDeck.Economia
{
    // Parte "corrente", passo "anuncios": etiqueta, aviso sem resposta, modos de pergunta, escolha obrigatoria e falha provocada.
    public partial class EconomiaAutoTeste
    {
        IEnumerator AnunciosNoDuelo()
        {
            var duelo = Program.instance.ocgcore;
            var condicao = duelo.chainCondition;

            // Invocar e ativar: a etiqueta aparece ao lado, sem abrir o painel da esquerda.
            yield return Montar("etiqueta", Lua(0, Mao, Elfa) + Lua(0, Mao, Raio, 1) + Lua(1, Campo, Leao));
            yield return AteAsJogadas();
            duelo.chainCondition = OcgCore.ChainCondition.All;
            var painel = false;
            var cobriu = false;
            var maximo = 0;
            void Olhar()
            {
                painel |= duelo.description.showing;
                if (Anuncios == null)
                    return;
                maximo = Mathf.Max(maximo, Anuncios.Etiquetas);
                var lugares = Anuncios.Lugares.ToList();
                cobriu |= lugares.Any(l => l.etiqueta.Overlaps(l.carta)) || lugares.Where((l, i) => lugares.Skip(i + 1).Any(o => o.etiqueta.Overlaps(l.etiqueta))).Any();
            }
            Enviar(Inteiro(0));
            yield return Ate(() =>
            {
                Zona();
                Olhar();
                return Anuncios != null && Anuncios.Etiquetas > 0;
            }, 12f);
            Verificar("a invocacao mostra a etiqueta", Anuncios != null && Anuncios.Etiquetas > 0, null);
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Foto("anuncio_etiqueta");
            yield return AteAsJogadas();
            var avisoAntes = Anuncios.UltimoAviso;
            string avisoNoMeuElo = null;
            var viMeuElo = false;
            Enviar(Ativar(Raio));
            var passadas = 0;
            yield return Ate(() =>
            {
                Zona();
                Olhar();
                if (Perguntando && Todas.Count != passadas)
                {
                    passadas = Todas.Count;
                    Anuncios.Passar();
                }
                if (Encadeou(Leao))
                    return true;
                viMeuElo |= Encadeou(Raio);
                if (Anuncios.UltimoAviso != avisoAntes)
                    avisoNoMeuElo = Anuncios.UltimoAviso;
                return false;
            }, 25f);
            Verificar("depois do efeito do proprio jogador nao ha aviso", viMeuElo && avisoAntes == null && avisoNoMeuElo == null, $"meu elo visto {viMeuElo}, antes \"{avisoAntes}\", depois \"{avisoNoMeuElo}\"");
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Foto("anuncio_corrente");
            var aviso = Anuncios.UltimoAviso;
            yield return Ate(() => { Olhar(); return Fichas(1).Count == 1 && Fila.Count == 0; }, 25f);
            Verificar("o painel da esquerda nao abre sozinho", !painel, null);
            Verificar("a etiqueta nao cobre a carta nem outra etiqueta", !cobriu && maximo > 0 && maximo <= 3, maximo + " ao mesmo tempo");
            Verificar("sem carta para responder: a corrente segue sem aviso", (aviso ?? Anuncios.UltimoAviso) == null && Fichas(1).Count == 1, Anuncios.UltimoAviso ?? "nenhum aviso");
            yield return Sair();
            yield return new WaitForSecondsRealtime(0.5f);
            Verificar("sair do duelo limpa etiquetas, elos e pergunta", Anuncios.Etiquetas == 0 && Anuncios.Elos == 0 && !Anuncios.Perguntando, null);

            // Os tres modos. O jogador tem uma armadilha que poderia responder.
            foreach (var modo in new[] { OcgCore.ChainCondition.All, OcgCore.ChainCondition.Smart, OcgCore.ChainCondition.No })
            {
                yield return Montar("modo" + modo, Lua(0, MagiaCampo, Jarro, 0, 8) + Lua(0, Mao, Raio) + Lua(1, Campo, Leao));
                yield return AteAsJogadas();
                for (var i = 0; i < 3 && duelo.chainCondition != modo; i++)
                {
                    Tocar(Anuncios.transform.Find("palco/modo/modo").gameObject);
                    yield return null;
                }
                var nome = InterString.Get(Anuncios.Config.modos.First(m => m.chainCondition == modo.ToString()).nome);
                var escrito = Anuncios.transform.Find("palco/modo/modo/nome").GetComponent<TMPro.TMP_Text>().text;
                Verificar("o botao troca o modo e mostra o nome", duelo.chainCondition == modo && escrito == nome && !duelo.buttonTiming.gameObject.activeSelf, escrito);
                Enviar(Ativar(Raio));
                var perguntas = 0;
                var vista = 0;
                yield return Ate(() =>
                {
                    Zona();
                    if (Perguntando && Todas.Count != vista)
                    {
                        vista = Todas.Count;
                        perguntas++;
                        Anuncios.Passar(); // o mesmo caminho do Esc
                    }
                    return Fichas(1).Count == 1 && Fila.Count == 0;
                }, 30f);
                var certo = modo == OcgCore.ChainCondition.No ? perguntas == 0 : modo != OcgCore.ChainCondition.All || perguntas > 0;
                Verificar("modo " + nome + ": o duelo segue", certo && Fichas(1).Count == 1, $"{perguntas} perguntas, aviso \"{Anuncios.UltimoAviso}\"");
                yield return Sair();
            }

            const int Sangan = 26202165, Bruxa = 78010363;
            // Dois efeitos obrigatorios do jogador ao mesmo tempo: ele escolhe a ordem e nao pode passar.
            duelo.chainCondition = OcgCore.ChainCondition.No;
            yield return Montar("obrigatorio", Lua(0, Campo, Sangan, 0) + Lua(0, Campo, Bruxa, 1) + Lua(0, Mao, Buraco));
            yield return AteAsJogadas();
            Enviar(Ativar(Buraco));
            yield return Ate(() => { Zona(); return Perguntando || Encadeou(Sangan) || Encadeou(Bruxa); }, 20f);
            if (Perguntando)
            {
                yield return new WaitForSecondsRealtime(0.5f);
                yield return Foto("anuncio_obrigatorio");
                Anuncios.Passar();
                Verificar("escolha obrigatoria aparece no modo Nao perguntar e nao aceita passar", Perguntando && Anuncios.transform.Find("palco/vez/sua_vez/passar") == null, null);
                Anuncios.EscolherPorNumero(0);
            }
            else
                Linha("escolha obrigatoria: esta montagem nao pediu a ordem; sem prova no jogo");
            yield return Sair();

            // Falha provocada em todo anuncio.
            duelo.chainCondition = OcgCore.ChainCondition.All;
            ensaiando = true;
            OcgCore.anunciosQuebrados = 50;
            var antes = OcgCore.anunciosComFalha;
            yield return Quebra("anuncio_quebrado", Lua(0, Mao, Raio) + Lua(1, Campo, Leao), 5);
            OcgCore.anunciosQuebrados = 0;
            Verificar("falha na etiqueta nao para o duelo", OcgCore.anunciosComFalha > antes && Fichas(1).Count == 1 && Fila.Count == 0, $"{OcgCore.anunciosComFalha - antes} falhas provocadas");
            yield return Sair();
            ensaiando = false;
            duelo.chainCondition = condicao;
        }
    }
}
