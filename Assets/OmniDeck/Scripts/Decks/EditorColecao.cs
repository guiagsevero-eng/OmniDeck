using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;

namespace OmniDeck.Decks
{
    /// <summary>Painel da colecao: busca fora da thread principal e grade em que so existem as cartas que aparecem.</summary>
    public sealed partial class EditorTela
    {
        const float EsperaDaBusca = 0.12f, VaoGrade = 9f;

        RectTransform areaControles;
        TMP_InputField busca;
        RolagemEditor grade;
        float yGrade, buscarEm = -1f;
        bool subir, temDivino;
        Subtipo subtiposDoBanco;
        int tenhoDasAchadas;
        List<Carta> achadas = new List<Carta>();
        readonly Dictionary<int, CartaNaTela> naGrade = new Dictionary<int, CartaNaTela>();
        readonly Stack<CartaNaTela> guardadas = new Stack<CartaNaTela>();
        RectTransform areaTitulos;
        CancellationTokenSource cancelarBusca;
        Task<List<Carta>> buscando;

        public IReadOnlyList<Carta> Achadas => achadas;
        public bool Buscando => buscando != null || buscarEm >= 0f;
        public RolagemEditor Grade => grade;
        public TMP_InputField CampoBusca => busca;
        internal IEnumerable<CartaNaTela> NaGrade => naGrade.Values;

        void MontarColecao()
        {
            float w = areaColecao.sizeDelta.x, h = areaColecao.sizeDelta.y;
            busca = CampoEditor.Criar(p, areaColecao, "busca", 0f, 52f, w, 50f, 50f, 60f, 0f, string.Empty, T("Nome, descrição ou código"), 20f);
            busca.characterLimit = 80;
            busca.onValueChanged.AddListener(texto =>
            {
                if (texto == Filtro.Busca)
                    return;
                Filtro.Busca = texto;
                buscarEm = Time.unscaledTime + EsperaDaBusca;
            });
            p.Imagem(busca.transform, "icones/buscar", 14f, 12f, 26f, 26f);
            areaControles = p.Caixa(areaColecao, "controles", 0f, 0f, w, h);
            Legenda(h - 20f, w);
            naGrade.Clear();
            guardadas.Clear();
            achadas = new List<Carta>();
            grade = RolagemEditor.Criar(p, areaColecao, "grade", -8f, 250f, w + 12f, 100f, w + 4f);
            grade.Passo = 120f;
            areaTitulos = p.Caixa(grade.Conteudo, "titulos", 0f, 0f, w, 10f);
            grade.Mudou += () => PintarCelulas(false);
            subtiposDoBanco = banco.Todas.Aggregate(Subtipo.Nenhum, (todos, c) => todos | c.Subtipos);
            temDivino = banco.Todas.Any(c => c.Atributo == Atributo.Divino);
        }

        // ---------------------------------------------------------------- busca

        /// <summary>O filtro mudou: refaz os botoes, procura e volta ao topo.</summary>
        void Procurar()
        {
            subir = true;
            PintarControles();
            Buscar();
        }

        /// <summary>Chegaram cartas: todas, sem filtro nenhum, com as novas na frente.</summary>
        public void MostrarNovas()
        {
            Filtro.Limpar();
            Filtro.Aba = AbaColecao.Colecao;
            Filtro.Ordem = OrdemColecao.MaisNovas;
            PintarBarra();
            Procurar();
        }

        void Buscar()
        {
            PararBusca();
            var dados = contexto.Dados;
            var lista = Editor.Lista;
            var maximo = L.regras.maximoCopias;
            var economia = pecas.Economia;
            if (Filtro.Decks != FiltroDecks.Nao)
                dados.NosDecks = contexto.NosDecks;
            dados.Limite = raiz => lista.Limite(raiz, maximo);
            dados.OrdemRaridade = id => economia.De(id).Ordem;
            if (!Application.isPlaying)
            {
                Achou(consulta.Buscar(Filtro, dados));
                return;
            }
            var copia = Filtro.Copiar();
            var sinal = (cancelarBusca = new CancellationTokenSource()).Token;
            buscando = Task.Run(() => consulta.Buscar(copia, dados, sinal), sinal);
        }

        void PararBusca()
        {
            buscarEm = -1f;
            cancelarBusca?.Cancel();
            cancelarBusca = null;
            buscando = null;
        }

        void Update()
        {
            if (Editor == null)
                return;
            if (buscarEm >= 0f && Time.unscaledTime >= buscarEm)
                Procurar();
            if (buscando == null || !buscando.IsCompleted)
                return;
            var pronta = buscando;
            buscando = null;
            if (pronta.Status == TaskStatus.RanToCompletion)
                Achou(pronta.Result);
            else if (pronta.IsFaulted)
                Debug.LogException(pronta.Exception);
        }

        void Achou(List<Carta> cartas)
        {
            Separar(cartas);
            tenhoDasAchadas = achadas.Count(c => contexto.Artes(c.Id) > 0);
            PintarControles();
            PintarGrade();
            if (areaJanela.Find("filtros") != null)
                Filtros(); // o botao da janela diz quantas cartas foram achadas
        }

        /// <summary>Um quadro para cada raridade que o jogador tem da carta. Os filtros de deck comparam a carta inteira e ficam com um so.</summary>
        void Separar(List<Carta> cartas)
        {
            var quadros = new List<(Carta carta, string raridade)>(cartas.Count + 64);
            foreach (var c in cartas)
            {
                var antes = quadros.Count;
                if (Filtro.Decks == FiltroDecks.Nao && contexto.Artes(c.Id) > 0)
                {
                    var minhas = NaColecao(c);
                    var pedidas = Filtro.Raridades.Count == 0 ? minhas : minhas.Where(r => Filtro.Raridades.Contains(r.id)).ToList();
                    if (pedidas.Count == 0 && Filtro.SoTenho && !int.TryParse(Filtro.Busca, out _))
                        continue; // tem a carta, mas nenhuma copia na raridade pedida
                    foreach (var r in (pedidas.Count == 0 ? minhas : pedidas).AsEnumerable().Reverse())
                        quadros.Add((c, r.id));
                }
                if (quadros.Count == antes)
                    quadros.Add((c, null));
            }
            // A busca ordenou as cartas; aqui valem as copias de cada quadro.
            if (string.IsNullOrWhiteSpace(Filtro.Busca) && Filtro.Aba != AbaColecao.Recentes)
            {
                if (Filtro.Ordem == OrdemColecao.Quantidade)
                    quadros = quadros.OrderByDescending(q => q.raridade == null ? 0 : contexto.Copias(q.carta.Id, q.raridade)).ToList();
                else if (Filtro.Ordem == OrdemColecao.Raridade)
                    quadros = quadros.OrderByDescending(q => pecas.Economia.De(q.raridade ?? q.carta.Raridade).Ordem).ToList();
            }
            achadas = quadros.Select(q => q.carta).ToList();
            raridades = quadros.Select(q => q.raridade).ToList();
        }

        /// <summary>Raridade de cada quadro da grade, na mesma ordem de Achadas.</summary>
        List<string> raridades = new List<string>();
        public IReadOnlyList<string> RaridadesAchadas => raridades;

        // ---------------------------------------------------------------- grade

        float LarguraGrade => (areaColecao.sizeDelta.x - 14f - VaoGrade * (Colunas - 1)) / Colunas;
        float PassoGrade => LarguraGrade / L.medidas.proporcaoCarta + VaoGrade;
        static int Linhas(int cartas, int colunas) => (cartas + colunas - 1) / colunas;
        const float TopoDasAchadas = 8f;

        void PintarGrade()
        {
            float w = areaColecao.sizeDelta.x, h = areaColecao.sizeDelta.y - 30f - yGrade;
            var rect = (RectTransform)grade.transform;
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, -yGrade);
            var largura = LarguraGrade;
            if (naGrade.Count > 0 && !Mathf.Approximately(naGrade.Values.First().W, largura) || guardadas.Count > 0 && !Mathf.Approximately(guardadas.Peek().W, largura))
            {
                foreach (var carta in naGrade.Values.Concat(guardadas))
                    p.Tirar(carta.Rect);
                naGrade.Clear();
                guardadas.Clear();
            }
            p.Limpar(areaTitulos);
            if (subir)
                grade.Ir(0f);
            grade.Medir(h, achadas.Count == 0 ? h : TopoDasAchadas + Linhas(achadas.Count, Colunas) * PassoGrade);
            if (subir)
                grade.Ir(0f, true);
            subir = false;
            if (achadas.Count == 0 && !Buscando)
                SemResultado(areaTitulos, w + 12f, h);
            PintarCelulas(true);
        }

        float YDoLugar(int lugar) => TopoDasAchadas + lugar / Colunas * PassoGrade;

        /// <param name="refazer">Atualiza tambem as que ja estavam na tela. Na rolagem, so entram e saem as da borda.</param>
        void PintarCelulas(bool refazer)
        {
            float de = grade.Valor, ate = de + ((RectTransform)grade.transform).sizeDelta.y, passo = PassoGrade, topo = TopoDasAchadas;
            var lugares = new HashSet<int>();
            var primeira = Mathf.Max(0, Mathf.FloorToInt((de - topo) / passo)) * Colunas;
            for (var i = primeira; i < achadas.Count && topo + i / Colunas * passo < ate + 8f; i++)
                lugares.Add(i);

            foreach (var lugar in naGrade.Keys.Where(l => !lugares.Contains(l)).ToList())
            {
                naGrade[lugar].Guardar();
                guardadas.Push(naGrade[lugar]);
                naGrade.Remove(lugar);
            }
            foreach (var lugar in lugares)
            {
                var nova = !naGrade.TryGetValue(lugar, out var carta);
                if (nova)
                    naGrade[lugar] = carta = guardadas.Count > 0 ? guardadas.Pop() : new CartaNaTela(this, grade.Conteudo, LarguraGrade);
                carta.Lugar = lugar;
                if (nova || refazer)
                    carta.Por(achadas[lugar].Id, 8f + lugar % Colunas * (LarguraGrade + VaoGrade), YDoLugar(lugar), null, raridade: raridades[lugar]);
            }
        }

        /// <summary>Foco uma linha acima ou abaixo na lista, rolando se for preciso. Falso no comeco e no fim dela.</summary>
        bool AndarNaGrade(int lugar, bool paraBaixo)
        {
            var ultimo = achadas.Count - 1;
            var novo = lugar + (paraBaixo ? Colunas : -Colunas);
            if (novo > ultimo && ultimo / Colunas > lugar / Colunas)
                novo = ultimo;
            if (novo < 0 || novo > ultimo)
                return false;
            grade.Mostrar(YDoLugar(novo) - 8f, YDoLugar(novo) + PassoGrade);
            foco = naGrade[novo].Botao;
            return true;
        }

        // ---------------------------------------------------------------- controles

        static readonly (FiltroTipo tipo, string nome)[] Tipos =
            { (FiltroTipo.Todas, "Todas"), (FiltroTipo.Monstro, "Monstros"), (FiltroTipo.Magia, "Magias"), (FiltroTipo.Armadilha, "Armadilhas"), (FiltroTipo.Adicional, "Adicional") };
        static readonly Dictionary<OrdemColecao, string> Ordens = new Dictionary<OrdemColecao, string>
            { [OrdemColecao.MaisNovas] = "Mais recentes", [OrdemColecao.Nome] = "Nome", [OrdemColecao.Nivel] = "Nível", [OrdemColecao.Atk] = "ATK", [OrdemColecao.Def] = "DEF", [OrdemColecao.Quantidade] = "Quantidade", [OrdemColecao.Raridade] = "Raridade" };

        void PintarControles()
        {
            p.Limpar(areaControles);
            var w = areaColecao.sizeDelta.x;
            if (busca.text != Filtro.Busca)
                busca.SetTextWithoutNotify(Filtro.Busca);

            var aba = (w - 16f) / 3f;
            var abas = new[] { (AbaColecao.Colecao, "Coleção", "colecao"), (AbaColecao.Favoritas, "Favoritas", "favorito"), (AbaColecao.Recentes, "Recentes", "recentes") };
            for (var i = 0; i < abas.Length; i++)
            {
                var (qual, nome, icone) = abas[i];
                p.Botao(areaControles, "aba_" + qual, "aba", i * (aba + 8f), -4f, 46f, icone, T(nome), () => { Filtro.Aba = qual; Procurar(); }, aba, ladoIcone: 24f, ligado: Filtro.Aba == qual);
            }

            if (!string.IsNullOrEmpty(Filtro.Busca))
            {
                var limpar = p.Vazio(areaControles, "limpar", null, w - 44f, 59f, 36f, 36f, () => Filtrar(f => f.Busca = string.Empty));
                p.Imagem(limpar.transform, "icones/fechar", 8f, 8f, 20f, 20f);
            }

            var larguras = Tipos.Select(t => p.Largura(T(t.nome), 16f, true) + 22f).ToArray();
            float x = 0f, vao = (w - larguras.Sum()) / (Tipos.Length - 1);
            for (var i = 0; i < Tipos.Length; i++)
            {
                var tipo = Tipos[i].tipo;
                p.Botao(areaControles, "tipo_" + tipo, "chip", x, 112f, 36f, null, T(Tipos[i].nome), () => { Filtro.Tipo = tipo; Procurar(); }, tamanho: 16f, margem: 11f, ligado: Filtro.Tipo == tipo);
                x += larguras[i] + vao;
            }

            botaoFiltros = p.Botao(areaControles, "filtros", "botao", 0f, 158f, 44f, "filtro", Filtro.Ativos > 0 ? T("Filtros ([?])", Filtro.Ativos) : T("Filtros"), () => Filtros(), ligado: Filtro.Ativos > 0);
            var ordem = T(Ordens[Filtro.Ordem]);
            var largura = Mathf.Max(170f, 26f + 9f + p.Largura(ordem, 18f, true) + 7f + 16f + 32f);
            botaoOrdem = p.Botao(areaControles, "ordenar", "botao", ((RectTransform)botaoFiltros.transform).sizeDelta.x + 12f, 158f, 44f, "ordenar", ordem, EscolherOrdem, largura, final: "seta_baixo", vao: 8f);

            // Os que escolhem quais cartas aparecem, juntos.
            var xSo = 0f;
            void So(string nome, string rotulo, bool ligado, Action mudar)
            {
                var botao = p.Botao(areaControles, nome, "chip", xSo, 210f, 36f, null, T(rotulo), () => { mudar(); Procurar(); }, tamanho: 17f, margem: 13f, ligado: ligado);
                xSo += ((RectTransform)botao.transform).sizeDelta.x + 10f;
            }
            void Alternar(FiltroDecks qual)
            {
                Filtro.Decks = Filtro.Decks == qual ? FiltroDecks.Nao : qual;
                Filtro.Aba = AbaColecao.Colecao;
            }
            So("so_tenho", "Tenho", Filtro.SoTenho, () => Filtro.SoTenho = !Filtro.SoTenho);
            So("decks_faltam", "Faltam nos decks", Filtro.Decks == FiltroDecks.Faltam, () => Alternar(FiltroDecks.Faltam));
            So("decks_usadas", "Em decks", Filtro.Decks == FiltroDecks.Usadas, () => Alternar(FiltroDecks.Usadas));
            So("overframe", "OverFrame", Filtro.OverFrame, () => (Filtro.OverFrame, Filtro.Aba) = (!Filtro.OverFrame, AbaColecao.Colecao));

            var y = 254f + FiltrosAtivos(254f, w);
            var total = achadas.Count.ToString();
            p.Texto(areaControles, "total", 0f, y, 80f, 28f, total, 16f, Color.white, true);
            p.Texto(areaControles, "contagem", p.Largura(total, 16f, true) + 8f, y, 260f, 28f, achadas.Count == 1 ? T("carta, [?] na coleção", tenhoDasAchadas) : T("cartas, [?] na coleção", tenhoDasAchadas), 16f, p.Do("textoApoio"));
            for (var i = 0; i < 3; i++)
            {
                var colunas = L.medidas.colunasColecao[i];
                var ligado = Colunas == colunas;
                var tamanho = p.Vazio(areaControles, "colunas_" + colunas, null, w - 34f - (2 - i) * 42f, y, 34f, 28f, () => { Colunas = colunas; subir = true; PintarControles(); PintarGrade(); });
                if (ligado)
                    p.Forma(tamanho.transform, "ligado", 0f, 0f, 34f, 28f, Cor("#1f5cb0"), 5f);
                p.Texto(tamanho.transform, "texto", 0f, 0f, 34f, 28f, new[] { "G", "M", "P" }[i], 15f, ligado ? Color.white : Cor("#a9bfde"), true, HorizontalAlignmentOptions.Center);
            }
            p.Texto(areaControles, "tamanho", w - 126f - 200f, y, 200f, 28f, T("Tamanho"), 16f, p.Do("textoApoio"), false, HorizontalAlignmentOptions.Right);

            yGrade = y + 38f;
        }

        float FiltrosAtivos(float y, float w)
        {
            var ativos = new List<(string nome, Action tirar)>();
            void Somar<V>(HashSet<V> filtro, Func<V, string> nome)
            {
                foreach (var valor in filtro)
                    ativos.Add((nome(valor), () => filtro.Remove(valor)));
            }
            Somar(Filtro.Atributos, a => T(NomeAtributo[a]));
            Somar(Filtro.Niveis, n => T("Nível [?]", n));
            Somar(Filtro.Subtipos, s => T(NomeSubtipo[s]));
            Somar(Filtro.Arquetipos, a => a);
            Somar(Filtro.Limites, n => n == 0 ? T("Proibidas") : T("Limite [?]", n));
            Somar(Filtro.Raridades, r => pecas.Economia.De(r).nome);
            if (Filtro.ParecidasCom != 0)
                ativos.Add((T("Parecidas com [?]", banco.De(Filtro.ParecidasCom).Nome), () => Filtro.ParecidasCom = 0));
            if (ativos.Count == 0)
                return 0f;
            float x = 0f, linha = y;
            foreach (var (nome, tirar) in ativos)
            {
                var largura = 13f + p.Largura(nome, 15f, true) + 4f + 15f + 10f;
                if (x > 0f && x + largura > w)
                {
                    x = 0f;
                    linha += 38f;
                }
                var chip = p.Vazio(areaControles, "ativo", "chip", x, linha, largura, 30f, () => Filtrar(_ => tirar()), true, true);
                p.Texto(chip.transform, "texto", 13f, 0f, largura, 30f, nome, 15f, Color.white, true);
                p.Imagem(chip.transform, "icones/fechar", largura - 25f, 7.5f, 15f, 15f);
                x += largura + 8f;
            }
            return linha - y + 40f;
        }

        /// <summary>Copias que os decks salvos pedem, enquanto o filtro deles esta ligado.</summary>
        int PrecisaNosDecks(int raiz) => Filtro.Decks != FiltroDecks.Nao && contexto.NosDecks.TryGetValue(raiz, out var n) ? n : 0;

        void SemResultado(Transform janela, float w, float h)
        {
            var icone = Filtro.Aba == AbaColecao.Colecao ? "buscar" : Filtro.Aba == AbaColecao.Favoritas ? "favorito" : "recentes";
            var y = h / 2f - 90f;
            p.Imagem(janela, "icones/" + icone, w / 2f - 27f, y, 54f, 54f, 0.6f);
            p.Paragrafo(janela, "texto", 30f, y + 70f, w - 60f, 54f, Filtro.Decks == FiltroDecks.Faltam ? T("Você tem todas as cartas dos seus decks salvos.") : !Filtro.Vazio ? T("Nenhuma carta com essa busca e esses filtros.")
                : Filtro.Aba == AbaColecao.Favoritas ? T("Nenhuma favorita aqui. Marque cartas com “Favoritar”.") : T("As cartas que você abrir aparecem aqui."),
                19f, 26f, Cor("#cfe0f5"), false, HorizontalAlignmentOptions.Center);
            if (Filtro.Vazio)
                return;
            var limpar = p.Botao(janela, "limpar_tudo", "botao", 0f, y + 140f, 44f, null, T("Limpar busca e filtros"), () => { Filtro.Limpar(); PintarBarra(); Procurar(); });
            ((RectTransform)limpar.transform).anchoredPosition = new Vector2((w - ((RectTransform)limpar.transform).sizeDelta.x) / 2f, -(y + 140f));
        }

        void Legenda(float y, float w)
        {
            const float espaco = 3.9f;
            string naColecao = T("na coleção"), dica = T("Dois cliques adicionam ao deck");
            float b = p.Largura(naColecao, 15f, false), c = p.Largura(dica, 15f, false), dois = p.Largura("2", 15f, true);
            var x = (w - (12f + dois + b + 4f * espaco + c)) / 2f;
            var cor = Cor("#8fa8cc");
            var caixa = p.Forma(areaColecao, "dois", x, y, 12f + dois, 20f, Cor("#050914"), 4f).transform;
            p.Texto(caixa, "n", 6f, 0f, dois, 20f, "2", 15f, Color.white, true);
            x += 12f + dois + espaco;
            p.Texto(areaColecao, "na_colecao", x, y, b, 20f, naColecao, 15f, cor);
            x += b + 3f * espaco;
            p.Texto(areaColecao, "dica", x, y, c, 20f, dica, 15f, cor);
        }
    }
}
