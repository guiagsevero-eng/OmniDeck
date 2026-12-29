using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

namespace OmniDeck.Decks
{
    /// <summary>Tela de relatorios do deck aberto. Ocupa o lugar dos tres paineis; a barra do topo continua.</summary>
    public sealed partial class EditorTela
    {
        RectTransform areaRelatorio;

        public bool NoRelatorio { get; private set; }

        public void MostrarRelatorio(bool mostrar = true)
        {
            Fechar();
            NoRelatorio = mostrar;
            foreach (var area in new[] { areaCarta, areaDeck, areaColecao })
                area.parent.gameObject.SetActive(!mostrar);
            areaRelatorio.parent.gameObject.SetActive(mostrar);
            Pintar();
        }

        void PintarRelatorio()
        {
            p.Limpar(areaRelatorio);
            if (!NoRelatorio)
                return;
            const float vao = 12f;
            float w = areaRelatorio.sizeDelta.x, h = areaRelatorio.sizeDelta.y;
            var duelos = contexto.Duelos(Editor.Deck.Nome);
            var r = RelatorioDeck.Calcular(duelos, id => banco.De(id)?.Raiz ?? id, new HashSet<int>(Editor.Deck.Principal.Concat(Editor.Deck.Adicional).Select(id => banco.De(id)?.Raiz ?? id)));

            var voltar = p.Botao(areaRelatorio, "voltar", "botao", 0f, 0f, 44f, "voltar", T("Voltar ao deck"), () => MostrarRelatorio(false));
            var x = ((RectTransform)voltar.transform).sizeDelta.x + 20f;
            p.Texto(areaRelatorio, "titulo", x, 0f, w - x - 620f, 44f, T("Relatórios: [?]", Editor.Deck.Nome), 25f, p.Do("texto"), true).overflowMode = TextOverflowModes.Ellipsis;
            var quantos = duelos.Count == 1 ? T("1 duelo gravado") : T("[?] duelos gravados", duelos.Count);
            if (duelos.Count > 0 && duelos.Count < RelatorioDeck.Poucos)
                quantos += ". " + T("Ainda são poucos: os números vão mudar.");
            p.Texto(areaRelatorio, "quantos", w - 620f, 0f, 616f, 44f, quantos, 17f, duelos.Count < RelatorioDeck.Poucos ? p.Do("aviso") : p.Do("textoApoio"), false, HorizontalAlignmentOptions.Right);

            var fim = h - L.medidas.alturaAnalise;
            if (duelos.Count == 0)
                SemDuelos(60f, w, fim - vao - 60f);
            else
            {
                Numeros(r, 60f, w, 92f);
                float y = 164f, altura = fim - vao - y, coluna = (w - 2f * vao) / 3f;
                Iniciadoras(r, Quadro("iniciadoras", 0f, y, coluna, altura, T("Cartas que abrem o jogo")), coluna, altura);
                Combos(r, Quadro("combos", coluna + vao, y, coluna, altura, T("Combos mais usados")), coluna, altura);
                var meia = (altura - vao) / 2f;
                MelhorMao(r, Quadro("melhor_mao", 2f * (coluna + vao), y, coluna, meia, T("Melhor mão inicial")), coluna, meia);
                MelhorCampo(r, Quadro("melhor_campo", 2f * (coluna + vao), y + meia + vao, coluna, meia, T("Campo mais forte")), coluna, meia);
            }

            var problemas = Editor.Validar(Editor.Lista, contexto);
            Analise(areaRelatorio, problemas, problemas.Count(q => q.Erro), fim, w, L.medidas.alturaAnalise);
        }

        RectTransform Quadro(string nome, float x, float y, float w, float h, string titulo)
        {
            var caixa = p.Forma(areaRelatorio, nome, x, y, w, h, Cor("#0c1930"), 6f, Cor("#2a4264")).rectTransform;
            p.Texto(caixa, "titulo", 14f, 10f, w - 28f, 24f, titulo, 18f, Cor("#8fb4dd"), true);
            return caixa;
        }

        void SemDuelos(float y, float w, float h)
        {
            var caixa = p.Forma(areaRelatorio, "sem_duelos", 0f, y, w, h, Cor("#0c1930"), 6f, Cor("#2a4264")).transform;
            p.Imagem(caixa, "icones/grafico", w / 2f - 32f, h / 2f - 100f, 64f, 64f, 0.6f);
            p.Texto(caixa, "vazio", 0f, h / 2f - 20f, w, 34f, T("Nenhum duelo com este deck ainda"), 24f, p.Do("texto"), true, HorizontalAlignmentOptions.Center);
            p.Paragrafo(caixa, "explica", w / 2f - 380f, h / 2f + 22f, 760f, 56f, T("Jogue contra a IA ou online. Depois de cada duelo, esta tela mostra as cartas que abrem o jogo, os combos, a melhor mão e o campo mais forte."),
                19f, 27f, Cor("#cfe0f5"), false, HorizontalAlignmentOptions.Center);
        }

        void Numeros(RelatorioDeck r, float y, float w, float h)
        {
            string Vitorias(RelatorioDeck.Contagem c) => c.Vezes == 0 ? T("nenhum duelo assim") : c.Vezes == 1 ? T("[?] de 1 duelo", c.Vitorias) : T("[?] de [?] duelos", c.Vitorias, c.Vezes);
            string Porcento(RelatorioDeck.Contagem c) => c.Vezes == 0 ? "-" : c.Porcento + "%";
            var partes = new[]
            {
                (T("Vitórias"), Porcento(r.Total), Vitorias(r.Total)),
                (T("Vitórias quando começa"), Porcento(r.Comecando), Vitorias(r.Comecando)),
                (T("Vitórias quando joga em segundo"), Porcento(r.Segundo), Vitorias(r.Segundo)),
                (T("Turnos por duelo"), r.Turnos.ToString("0.0", new System.Globalization.CultureInfo("pt-BR")), T("em média, dos dois lados"))
            };
            var largura = (w - 36f) / 4f;
            for (var i = 0; i < partes.Length; i++)
            {
                var (titulo, valor, apoio) = partes[i];
                var caixa = p.Forma(areaRelatorio, "numero" + i, i * (largura + 12f), y, largura, h, Cor("#0c1930"), 6f, Cor("#2a4264")).transform;
                p.Texto(caixa, "titulo", 14f, 9f, largura - 28f, 22f, titulo, 16f, Cor("#8fb4dd"), true);
                p.Texto(caixa, "valor", 14f, 34f, 140f, 48f, valor, 36f, p.Do("destaque"), true);
                p.Texto(caixa, "apoio", 28f + p.Largura(valor, 36f, true), 42f, largura - 160f, 36f, apoio, 16f, Cor("#d5e3f5"));
            }
        }

        // Carta do relatorio: clicar volta ao deck com ela selecionada.
        void Mini(Transform pai, int id, float x, float y, float w)
        {
            var c = banco.De(id);
            if (c == null)
                return;
            var h = w / L.medidas.proporcaoCarta;
            var botao = p.Vazio(pai, c.Nome, null, x, y, w, h, () =>
            {
                Selecionada = c.Id;
                ZonaSelecionada = Editor.Contar(c.Id, c.ZonaPropria) > 0 ? c.ZonaPropria : (Zona?)null;
                MostrarRelatorio(false);
            });
            contexto.Arte(Arte(botao.transform, w, h, pecas.carta), id);
        }

        void Vazio(Transform caixa, float w, float h, string texto) =>
            p.Paragrafo(caixa, "vazio", 40f, h / 2f - 27f, w - 80f, 54f, texto, 18f, 25f, p.Do("textoApoio"), false, HorizontalAlignmentOptions.Center);

        void Iniciadoras(RelatorioDeck r, RectTransform caixa, float w, float h)
        {
            if (r.Iniciadoras.Count == 0)
            {
                Vazio(caixa, w, h, T("Nenhuma carta da mão inicial abriu o primeiro turno até agora."));
                return;
            }
            var passo = (h - 48f) / 5f;
            var altura = Mathf.Min(passo - 14f, 112f);
            var carta = altura * L.medidas.proporcaoCarta;
            for (var i = 0; i < r.Iniciadoras.Count; i++)
            {
                var a = r.Iniciadoras[i];
                float y = 46f + i * passo, x = 14f + carta + 16f, meio = y + altura / 2f, barra = w - x - 14f;
                Mini(caixa, a.Carta, 14f, y, carta);
                p.Texto(caixa, "nome", x, meio - 43f, barra, 30f, banco.De(a.Carta).Nome, 18f, p.Do("texto"), true).overflowMode = TextOverflowModes.Ellipsis;
                p.Forma(caixa, "trilho", x, meio - 10f, barra, 8f, Cor("#1a2c4a"), 4f);
                p.Forma(caixa, "barra", x, meio - 10f, Mathf.Max(8f, barra * a.Abriu / a.Maos.Vezes), 8f, Cor("#3fa8ff"), 4f);
                p.Texto(caixa, "abriu", x, meio + 6f, barra, 20f, a.Maos.Vezes == 1 ? T("Abriu o turno na única mão em que veio") : T("Abriu o turno em [?] das [?] mãos em que veio", a.Abriu, a.Maos.Vezes), 15f, Cor("#d5e3f5"));
                p.Texto(caixa, "vitorias", x, meio + 26f, barra, 20f, T("[?]% de vitórias com ela na mão", a.Maos.Porcento), 15f, p.Do("textoApoio"));
            }
        }

        void Combos(RelatorioDeck r, RectTransform caixa, float w, float h)
        {
            if (r.Combos.Count == 0)
            {
                Vazio(caixa, w, h, T("Um combo aparece aqui quando a mesma sequência de cartas se repete em 2 duelos."));
                return;
            }
            const float seta = 30f;
            var passo = (h - 46f) / 3f;
            var carta = Mathf.Min((w - 28f - 4f * seta) / 5f, (passo - 40f) * L.medidas.proporcaoCarta);
            for (var i = 0; i < r.Combos.Count; i++)
            {
                var combo = r.Combos[i];
                float y = 46f + i * passo, x = 14f, altura = carta / L.medidas.proporcaoCarta;
                for (var k = 0; k < combo.Cartas.Length; k++)
                {
                    if (k > 0)
                    {
                        // O icone de voltar aponta para a esquerda; espelhado, vira "depois".
                        var icone = p.Imagem(caixa, "icones/voltar", x + seta - 5f, y + altura / 2f - 10f, 20f, 20f, 0.8f);
                        icone.transform.localScale = new Vector3(-1f, 1f, 1f);
                        x += seta;
                    }
                    Mini(caixa, combo.Cartas[k], x, y, carta);
                    x += carta;
                }
                p.Texto(caixa, "duelos", 14f, y + altura + 4f, w - 28f, 24f, T("Em [?] duelos, [?]% de vitórias", combo.Duelos.Vezes, combo.Duelos.Porcento), 16f, Cor("#d5e3f5"));
            }
        }

        void MelhorMao(RelatorioDeck r, RectTransform caixa, float w, float h)
        {
            var duelo = r.MelhorMao;
            if (duelo == null)
            {
                Vazio(caixa, w, h, T("Aparece depois da primeira vitória."));
                return;
            }
            Fileira(caixa, duelo.mao, w, h - 46f - 62f);
            p.Texto(caixa, "campo", 14f, h - 54f, w - 28f, 22f, T("Venceu com [?] de ATK em campo no primeiro turno", RelatorioDeck.AtaqueNoPrimeiroTurno(duelo)), 16f, p.Do("texto"), true);
            p.Texto(caixa, "quando", 14f, h - 31f, w - 28f, 20f, Quando(duelo), 15f, p.Do("textoApoio"));
        }

        void MelhorCampo(RelatorioDeck r, RectTransform caixa, float w, float h)
        {
            if (r.MelhorCampo == null)
            {
                Vazio(caixa, w, h, T("Nenhum turno terminou com monstros em campo até agora."));
                return;
            }
            Fileira(caixa, r.MelhorCampo.cartas, w, h - 46f - 62f);
            p.Texto(caixa, "ataque", 14f, h - 54f, w - 28f, 22f, T("[?] de ATK no fim do turno [?]", r.MelhorCampo.ataque, r.MelhorCampo.turno), 16f, p.Do("texto"), true);
            p.Texto(caixa, "quando", 14f, h - 31f, w - 28f, 20f, Quando(r.DueloDoCampo), 15f, p.Do("textoApoio"));
        }

        string Quando(DueloJogado duelo) => T("[?], [?] em [?] turnos", duelo.quando.ToString("dd/MM/yyyy"), duelo.venceu ? T("vitória") : duelo.empatou ? T("empate") : T("derrota"), duelo.turnos);

        void Fileira(Transform caixa, IReadOnlyList<int> ids, float w, float h)
        {
            var conhecidas = ids.Where(id => banco.De(id) != null).ToList();
            if (conhecidas.Count == 0)
                return;
            const float vao = 8f;
            var (largura, colunas) = Encaixe(conhecidas.Count, w - 28f, h, vao, 0f, L.medidas);
            for (var i = 0; i < conhecidas.Count; i++)
                Mini(caixa, conhecidas[i], 14f + i % colunas * (largura + vao), 46f + i / colunas * (largura / L.medidas.proporcaoCarta + vao), largura);
        }
    }
}
