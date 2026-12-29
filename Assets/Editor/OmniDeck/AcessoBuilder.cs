using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using OmniDeck.Acesso;
using OmniDeck.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static OmniDeck.EditorTools.HomeBuilder;

namespace OmniDeck.EditorTools
{
    /// <summary>Gera Login.prefab e Carregamento.prefab a partir do layout.json, com as pecas do montador da home.</summary>
    public static class AcessoBuilder
    {
        const string Pasta = "Assets/OmniDeck/UI/Acesso/";
        public const string LoginPath = Pasta + "Login.prefab";
        public const string CarregamentoPath = Pasta + "Carregamento.prefab";
        public const string LayoutPath = Pasta + "layout.json";
        const string Sprites = HomeImporter.AcessoPath;

        static readonly string[] SemTema = { "logo", "marca", "btn_claro", "btn_escuro", "simbolo" };
        // Pecas com outras cores alem do azul, ou que trocam para verde e vermelho: so o azul acompanha o tema.
        static readonly string[] SoAzul = { "estandarte", "carta_central", "campo", "etapa", "ic_", "caixa", "linha" };

        /// <summary>Material de cor de cada imagem.</summary>
        public static string ThemeOf(string name) =>
            SemTema.Any(name.StartsWith) ? null : SoAzul.Any(name.StartsWith) ? "TemaInterface" : "TemaTudo";

        [MenuItem("OmniDeck/Montar Acesso")]
        public static void Build()
        {
            BuildFonts();
            BuildAtlas(Pasta + "Icones.spriteatlas", Sprites, "ic_*.png", "etapa_*.png", "caixa_*.png", "marca_*.png");
            var layout = JObject.Parse(File.ReadAllText(LayoutPath));
            Mount(LoginPath, Sprites, root => Login(root, layout));
            Mount(CarregamentoPath, Sprites, root => Carregamento(root, layout));
            LigarNaEntrada();
        }

        // A cena de entrada guarda a referencia das duas telas; so e salva quando muda.
        static void LigarNaEntrada()
        {
            var cena = EditorSceneManager.OpenScene("Assets/Boot.unity", OpenSceneMode.Single);
            var entrada = Object.FindFirstObjectByType<MDPro3.Boot>();
            GameObject carregamento = Load<GameObject>(CarregamentoPath), login = Load<GameObject>(LoginPath);
            if (entrada.telaCarregamento == carregamento && entrada.telaLogin == login)
                return;
            entrada.telaCarregamento = carregamento;
            entrada.telaLogin = login;
            EditorUtility.SetDirty(entrada);
            EditorSceneManager.SaveScene(cena);
        }

        // Elemento clicavel com as mesmas regras da home.
        static ElementoHome Elemento(RectTransform rect, ElementoHome.Tipo tipo, string acao)
        {
            var elemento = Need<ElementoHome>(rect.gameObject);
            elemento.tipo = tipo;
            elemento.acao = acao;
            elemento.transition = Selectable.Transition.None;
            elemento.navigation = new Navigation { mode = Navigation.Mode.None };
            if (rect.GetComponent<Graphic>() == null)
                Need<AreaClique>(rect.gameObject);
            rect.GetComponent<Graphic>().raycastTarget = true;
            return elemento;
        }

        // Grupo do tamanho da area clicavel; o que vai dentro continua em coordenadas da tela.
        static RectTransform Clicavel(RectTransform parent, string nome, JToken area)
        {
            var rect = Child(parent, nome);
            Place(rect, (float)area["x"], (float)area["y"], (float)area["w"], (float)area["h"], true);
            return rect;
        }

        static RectTransform Palco(GameObject root, JObject layout, JToken cena, out Vector2 size)
        {
            // Recomeca do zero: uma peca que mudou de grupo nao pode sobrar no lugar antigo.
            while (root.transform.childCount > 0)
                Object.DestroyImmediate(root.transform.GetChild(0).gameObject);
            size = SetupCanvas(root, layout);
            var ajuste = Need<CenaAcesso>(root);
            var cenario = Child(root.transform, "Cenario");
            Center(cenario, size);
            foreach (var item in cena)
                if ((string)item["id"] == "quadro_arte")
                    Arte(cenario, item, cena, size);
                else
                    Camada(cenario, item, size);
            var arte = cenario.GetComponentInChildren<ArteHome>(true);
            arte.semPapel = new[] { "carta_central" }.Select(n => cenario.Find(n)).Where(t => t != null).Select(t => t.gameObject).ToArray();
            var palco = Child(root.transform, "Palco");
            Center(palco, size);
            origins[palco] = Vector2.zero;
            ajuste.palco = palco;
            ajuste.grupoCenario = Need<CanvasGroup>(cenario.gameObject);
            ajuste.grupoCenario.blocksRaycasts = false;
            ajuste.camadas = cena.Where(i => (string)i["ancora"] != "cobrir" && (string)i["id"] != "quadro_arte").Select((item, i) => new CenaAcesso.Camada
            {
                alvo = (RectTransform)cenario.Find((string)item["id"]),
                movimento = (string)item["animacao"] switch
                {
                    "girar" => CenaAcesso.Movimento.Girar, "balancar" => CenaAcesso.Movimento.Balancar,
                    "cintilar" => CenaAcesso.Movimento.Cintilar, "pulsar" => CenaAcesso.Movimento.Pulsar, _ => CenaAcesso.Movimento.Nenhum
                },
                mouse = Mathf.Min(10f, 2f + i * 2f) // as da frente andam mais
            }).ToArray();
            ajuste.cenario = cenario;
            return palco;
        }

        // A arte sorteada, em um quadro que se apaga nas bordas. Enquanto ela nao carrega, fica so o fundo.
        static void Arte(RectTransform cenario, JToken item, JToken cena, Vector2 size)
        {
            var login = (string)item["ancora"] == "direita";
            var borda = login ? 1f : 0.5f;
            var quadro = login ? new Rect(1060f, 0f, 900f, 1080f) : new Rect(260f, 0f, 1400f, 760f);
            var escala = login ? 1f : 0.8f;
            var desvio = login ? new Vector2(130f, 0f) : new Vector2(-330f, 70f);

            var grupo = Child(cenario, "arte");
            Need<Canvas>(grupo.gameObject).additionalShaderChannels = cenario.GetComponentInParent<Canvas>().additionalShaderChannels;
            Ancorar(grupo, 0f, 0f, size.x, size.y, borda, new Vector2(0.5f, 0.5f), size);
            var arte = Need<ArteHome>(grupo.gameObject);
            arte.movel = Child(grupo, "movel");
            Center(arte.movel, size);
            arte.raios = new Image[0];
            var recorte = Child(arte.movel, "quadro");
            Ancorar(recorte, quadro.x, quadro.y, quadro.width, quadro.height, 0.5f, new Vector2(0.5f, 0.5f), size);
            Need<RectMask2D>(recorte.gameObject).softness = login ? new Vector2Int(240, 0) : new Vector2Int(220, 90);
            arte.papel = Child(recorte, "papel");
            Center(arte.papel, size);
            arte.papel.anchoredPosition = new Vector2(size.x / 2f - quadro.center.x, quadro.center.y - size.y / 2f) + desvio;
            arte.papel.localScale = Vector3.one * escala;
        }

        static void Ancorar(RectTransform rect, float x, float y, float w, float h, float borda, Vector2 pivo, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(borda, 1f);
            rect.pivot = pivo;
            rect.sizeDelta = new Vector2(w, h);
            rect.anchoredPosition = new Vector2(x + w * pivo.x - size.x * borda, -(y + h * (1f - pivo.y)));
        }

        static void Camada(RectTransform cenario, JToken item, Vector2 size)
        {
            var rect = Picture(cenario, (string)item["id"], (string)item["arquivo"]).rectTransform;
            float x = (float)item["x"], y = (float)item["y"], w = (float)item["w"], h = (float)item["h"];
            var ancora = (string)item["ancora"];
            if (ancora == "cobrir")
            {
                Center(rect, size);
                var fitter = Need<AspectRatioFitter>(rect.gameObject);
                fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                fitter.aspectRatio = w / h;
                return;
            }
            var borda = ancora == "esquerda" ? 0f : ancora == "direita" ? 1f : 0.5f;
            // Quem gira ou balanca muda de pivo, nunca de lugar.
            var pivo = (string)item["animacao"] == "balancar" ? new Vector2(0.5f, 0.92f) : new Vector2(0.5f, 0.5f);
            Ancorar(rect, x, y, w, h, borda, pivo, size);
        }

        static TextMeshProUGUI Texto(RectTransform parent, JToken data, string conteudo = null, float largura = 0f, bool traduzir = true)
        {
            var label = Label(parent, data, conteudo, largura, false);
            if (traduzir)
                Translated(label);
            return label;
        }

        // Copia de um bloco de texto do layout com o que so existe em outro lugar do JSON.
        static JObject Com(JToken data, params (string, JToken)[] campos)
        {
            var copia = (JObject)data.DeepClone();
            foreach (var (nome, valor) in campos)
                copia[nome] = valor;
            return copia;
        }

        static JObject Caixa(string arquivo, float x, float y, float w, float h) =>
            new JObject { ["arquivo"] = arquivo, ["x"] = x, ["y"] = y, ["w"] = w, ["h"] = h };

        static JObject Caixa(JToken arquivo, JToken area) =>
            Caixa((string)arquivo, (float)area["x"], (float)area["y"], (float)area["w"], (float)area["h"]);

        static Sprite Desenho(JToken arquivo) => Load<Sprite>(Sprites + (string)arquivo);

        static void Login(GameObject root, JObject layout)
        {
            var dados = layout["telas"]["login"];
            var palco = Palco(root, layout, dados["cena"], out var size);
            var tela = Need<LoginTela>(root);
            tela.palco = palco;
            var arrastar = Clicavel(palco, "arrastar", new JObject { ["x"] = 0, ["y"] = 0, ["w"] = size.x, ["h"] = 80 });
            Need<AreaClique>(arrastar.gameObject).raycastTarget = true;
            Need<ArrastarJanela>(arrastar.gameObject);
            Placed(palco, "logo", dados["logo"]);
            var ordem = new System.Collections.Generic.Dictionary<string, Selectable>();

            // Tudo que treme junto no erro fica neste grupo.
            var cartao = Group(palco, "Cartao", size);
            tela.cartao = cartao;
            Placed(cartao, "cartao", dados["cartao"]);
            var numero = 0;
            foreach (var divisor in dados["divisores"])
                Placed(cartao, "divisor_" + ++numero, divisor);
            foreach (var texto in dados["textos"].Where(t => (string)t["id"] != "versao"))
                Texto(cartao, texto);
            tela.aviso = Texto(cartao, dados["erro"], traduzir: false);
            tela.titulo = cartao.Find("titulo").GetComponent<TextMeshProUGUI>();
            tela.perguntaConta = cartao.Find("sem_conta").GetComponent<TextMeshProUGUI>();

            foreach (var campo in dados["campos"])
            {
                var grupo = Group(cartao, "campo_" + campo["id"], size);
                Estados(grupo, campo["estados"], campo["sprite"], "foco");
                Placed(grupo, "icone", campo["icone"]);
                var dica = Com(campo["texto"], ("id", "dica"), ("alinhamento", "esquerda"), ("espacamento", 0), ("cor", campo["texto"]["corDica"]));
                var rotuloDica = Texto(grupo, dica, (string)campo["dica"], (float)campo["texto"]["larguraMaxima"]);
                var campoTela = Entrada(grupo, campo, rotuloDica);
                ordem[(string)campo["id"]] = campoTela.entrada;
                if ((string)campo["id"] == "usuario")
                    tela.usuario = campoTela;
                else
                    tela.senha = campoTela;
                if (campo["mostrar"] != null)
                {
                    tela.olho = Placed(grupo, "mostrar", Caixa(campo["mostrar"]["oculto"], campo["mostrar"]), true);
                    tela.olhoOculto = Desenho(campo["mostrar"]["oculto"]);
                    tela.olhoVisivel = Desenho(campo["mostrar"]["visivel"]);
                    var mostrar = Elemento(tela.olho.rectTransform, ElementoHome.Tipo.Link, (string)campo["mostrar"]["acao"]);
                    mostrar.icone = tela.olho.rectTransform;
                    ordem["mostrar_senha"] = mostrar;
                }
            }

            var lembrar = Clicavel(cartao, "lembrar", dados["lembrar"]["area"]);
            tela.caixaMarcada = Desenho(dados["lembrar"]["marcada"]);
            tela.caixaVazia = Desenho(dados["lembrar"]["vazia"]);
            tela.caixa = Placed(lembrar, "caixa", Caixa(dados["lembrar"][(bool)dados["lembrar"]["inicial"] ? "marcada" : "vazia"], dados["lembrar"]), true);
            var elementoLembrar = Elemento(lembrar, ElementoHome.Tipo.Link, (string)dados["lembrar"]["acao"]);
            elementoLembrar.icone = tela.caixa.rectTransform;
            elementoLembrar.rotulo = Texto(lembrar, dados["lembrar"]["texto"]);
            ordem["lembrar"] = elementoLembrar;
            foreach (var link in dados["links"])
                ordem[(string)link["id"]] = Link(cartao, "link_" + link["id"], link["area"], link["texto"], (string)link["acao"]);
            tela.linkConta = ((ElementoHome)ordem["criar"]).rotulo;
            // Fora do layout original: aparece so sem servico de contas ou sem conexao, para ninguem ficar preso no login.
            var semConta = Com(dados["links"].First(l => (string)l["id"] == "criar")["texto"], ("id", "offline"), ("texto", "Jogar offline"), ("x", 753.5f), ("linhaBase", 1048f), ("alinhamento", "centro"));
            tela.offline = Link(palco, "link_offline", new JObject { ["x"] = 640, ["y"] = 1020, ["w"] = 227, ["h"] = 44 }, semConta, "jogar_offline");
            tela.offline.gameObject.SetActive(false);

            foreach (var item in dados["botoes"])
            {
                var botao = Clicavel(cartao, "botao_" + item["id"], item["area"]);
                var elemento = Elemento(botao, ElementoHome.Tipo.Botao, (string)item["acao"]);
                ordem[(string)item["id"]] = elemento;
                elemento.normal = Desenho(item["estados"]["normal"]);
                elemento.hover = Desenho(item["estados"]["hover"]);
                elemento.pressionado = Desenho(item["estados"]["pressionado"]);
                elemento.desativado = Desenho(item["estados"]["desativado"] ?? item["estados"]["normal"]);
                Estados(botao, item["estados"], item["sprite"], "hover");
                elemento.estado = botao.Find("estado").GetComponent<Image>();
                elemento.estadoDestino = botao.Find("estado_destino").GetComponent<Image>();
                if (item["marca"] != null)
                    Placed(botao, "marca", item["marca"]);
                if (item["seta"] != null)
                    elemento.seta = Placed(botao, "seta", item["seta"]).rectTransform;
                if (item["girando"] != null)
                {
                    tela.girando = Placed(botao, "girando", item["girando"], true);
                    tela.girando.gameObject.SetActive(false);
                    tela.entrar = elemento;
                    tela.seta = elemento.seta.gameObject;
                }
                var rotulo = Texto(botao, item["texto"]);
                if (tela.entrar == elemento)
                    tela.textoEntrar = rotulo;
            }

            var direita = root.GetComponent<CenaAcesso>().direita = Group(palco, "Direita", size);
            Texto(direita, dados["textos"].First(t => (string)t["id"] == "versao"), "v" + PlayerSettings.bundleVersion, traduzir: false);
            foreach (var item in dados["janela"])
            {
                var icone = Placed(direita, (string)item["id"], item, true);
                Elemento(icone.rectTransform, ElementoHome.Tipo.Link, (string)item["acao"]).icone = icone.rectTransform;
            }
            tela.minimizar = direita.Find("minimizar").gameObject;
            tela.maximizar = direita.Find("maximizar").gameObject;

            tela.ordem = dados["ordemTeclado"].Select(id => ordem[(string)id]).Append(tela.offline).ToArray();
        }

        static ElementoHome Link(RectTransform parent, string nome, JToken area, JToken texto, string acao)
        {
            var grupo = Clicavel(parent, nome, area);
            var elemento = Elemento(grupo, ElementoHome.Tipo.Link, acao);
            elemento.rotulo = Texto(grupo, texto);
            elemento.rotulo.GetComponent<TextoHome>().corDoTema = true;
            return elemento;
        }

        // TMP_InputField transparente por cima do desenho. A linha de base do texto digitado e a mesma da dica.
        static CampoAcesso Entrada(RectTransform grupo, JToken campo, TextMeshProUGUI dica)
        {
            var area = Clicavel(grupo, "entrada", campo["area"]);
            Need<AreaClique>(area.gameObject).raycastTarget = true;
            var texto = campo["texto"];
            var visor = Child(area, "visor");
            Place(visor, (float)texto["x"], (float)texto["linhaBase"] - 30f, (float)texto["larguraMaxima"], 60f);
            Need<RectMask2D>(visor.gameObject);
            var digitado = Label(visor, Com(texto, ("id", "texto"), ("alinhamento", "esquerda"), ("espacamento", 0)), string.Empty, (float)texto["larguraMaxima"], false);
            digitado.rectTransform.anchorMin = Vector2.zero;
            digitado.rectTransform.anchorMax = Vector2.one;
            digitado.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            digitado.rectTransform.offsetMin = digitado.rectTransform.offsetMax = Vector2.zero;
            digitado.richText = false;

            var entrada = Need<TMP_InputField>(area.gameObject);
            entrada.transition = Selectable.Transition.None;
            entrada.navigation = new Navigation { mode = Navigation.Mode.None }; // as setas sao tratadas em TelaAcesso
            entrada.targetGraphic = area.GetComponent<Graphic>();
            entrada.textViewport = visor;
            entrada.textComponent = digitado;
            entrada.placeholder = dica;
            entrada.fontAsset = digitado.font;
            entrada.pointSize = digitado.fontSize;
            entrada.richText = entrada.isRichTextEditingAllowed = false;
            entrada.lineType = TMP_InputField.LineType.SingleLine;
            entrada.contentType = (string)campo["tipo"] == "senha" ? TMP_InputField.ContentType.Password : TMP_InputField.ContentType.Standard;
            entrada.characterLimit = 128;
            entrada.restoreOriginalTextOnEscape = false;
            entrada.customCaretColor = true;
            entrada.caretColor = Color.white;
            entrada.caretWidth = 2;
            entrada.selectionColor = new Color(1f, 1f, 1f, 0.3f);

            var tela = Need<CampoAcesso>(area.gameObject);
            tela.entrada = entrada;
            tela.estado = grupo.Find("estado").GetComponent<Image>();
            tela.estadoDestino = grupo.Find("estado_destino").GetComponent<Image>();
            tela.normal = Desenho(campo["estados"]["normal"]);
            tela.hover = Desenho(campo["estados"]["hover"]);
            tela.foco = Desenho(campo["estados"]["foco"]);
            tela.erro = Desenho(campo["estados"]["erro"]);
            return tela;
        }

        // Duas imagens sobrepostas, como nos botoes da home: a de destino aparece por cima na troca de estado.
        static void Estados(RectTransform grupo, JToken estados, JToken area, string destino)
        {
            Placed(grupo, "estado", Caixa(estados["normal"], area));
            Placed(grupo, "estado_destino", Caixa(estados[destino], area)).color = new Color(1f, 1f, 1f, 0f);
        }

        static void Carregamento(GameObject root, JObject layout)
        {
            var dados = layout["telas"]["carregamento"];
            var palco = Palco(root, layout, dados["cena"], out var size);
            var tela = Need<CarregamentoTela>(root);
            tela.palco = palco;
            Placed(palco, "logo", dados["logo"]);
            tela.mensagem = Texto(palco, dados["mensagem"], traduzir: false);
            tela.porcentagem = Texto(palco, dados["porcentagem"], traduzir: false);
            tela.corMensagem = Parse(dados["mensagem"]["cor"]);

            Barra(palco, dados["barra"], tela);
            Etapas(palco, dados, tela, size);

            JToken tentar = dados["tentarDeNovo"];
            tela.tentar = Acao(palco, tentar, (string)tentar["acao"]);
            // Fora do layout original: pedido no texto da tarefa, ao lado de "Tentar de novo".
            tela.offline = Acao(palco, Com(tentar, ("id", "offline"), ("texto", "Jogar offline")), "jogar_offline");
            tela.offline.gameObject.SetActive(false);
            tela.ordem = new Selectable[] { tela.tentar.GetComponent<ElementoHome>(), tela.offline.GetComponent<ElementoHome>() };
            tela.distanciaTentar = (float)dados["tentarDeNovo"]["distanciaDaMensagem"];
            var exemplo = dados["exemplo"];
            var etapa = dados["etapas"].First(e => (string)e["id"] == (string)exemplo["etapa"]);
            tela.Mostrar((float)exemplo["progresso"], (string)etapa["mensagem"]);
        }

        // Texto clicavel que muda de lugar conforme a mensagem.
        static TextMeshProUGUI Acao(RectTransform palco, JToken dados, string acao)
        {
            var texto = Texto(palco, dados);
            texto.rectTransform.sizeDelta = new Vector2(texto.preferredWidth, texto.rectTransform.sizeDelta.y);
            Elemento(texto.rectTransform, ElementoHome.Tipo.Link, acao).rotulo = texto;
            return texto;
        }

        static void Barra(RectTransform palco, JToken barra, CarregamentoTela tela)
        {
            Placed(palco, "trilho", barra["trilho"]);
            var dados = barra["preenchimento"];
            float x = (float)dados["x"], y = (float)dados["y"], h = (float)dados["h"], margem = (float)dados["margemBrilho"];
            tela.larguraMinima = (float)dados["wMinimo"];
            tela.larguraMaxima = (float)dados["wMaximo"];
            tela.margemBrilho = margem;
            var cheio = Placed(palco, "preenchimento", Caixa((string)dados["arquivo"], x - margem, y - margem, tela.larguraMinima + margem * 2f, h + margem * 2f));
            cheio.type = Image.Type.Sliced;
            tela.preenchimento = cheio.rectTransform;

            // O reflexo e recortado pelo desenho da parte cheia. O alfa 1/255 e o recuo deixam o brilho em volta fora do recorte.
            margem -= CarregamentoTela.RecuoDoReflexo;
            var mascara = Placed(palco, "janela", Caixa((string)dados["arquivo"], x - margem, y - margem, tela.larguraMinima + margem * 2f, h + margem * 2f));
            mascara.type = Image.Type.Sliced;
            mascara.color = new Color32(255, 255, 255, 1);
            mascara.canvasRenderer.cullTransparentMesh = false;
            mascara.material = null; // o recorte usa o shader padrao
            Need<Mask>(mascara.gameObject).showMaskGraphic = false;
            tela.janela = mascara.rectTransform;
            tela.reflexo = Placed(tela.janela, "reflexo", Caixa((string)barra["reflexo"]["arquivo"], x, y, (float)barra["reflexo"]["w"], (float)barra["reflexo"]["h"])).rectTransform;
        }

        static void Etapas(RectTransform palco, JToken dados, CarregamentoTela tela, Vector2 size)
        {
            JToken circulo = dados["circulo"], icone = dados["icone"], conector = dados["conector"], rotulo = dados["rotulo"];
            var estados = new[] { "pendente", "ativa", "concluida", "erro" };
            tela.circulos = estados.Select(e => Desenho(circulo["estados"][e])).ToArray();
            tela.cores = estados.Select(e => Parse(rotulo["cores"][e])).ToArray();
            tela.iconeConcluida = Desenho(icone["concluida"]);
            tela.iconeErro = Desenho(icone["erro"]);
            tela.opacidadePendente = (float)icone["opacidadePendente"];
            tela.conectorConcluido = Desenho(conector["concluida"]);
            tela.conectorPendente = Desenho(conector["pendente"]);

            float lado = (float)circulo["tamanhoArquivo"], ladoIcone = (float)icone["tamanhoArquivo"], centroY = (float)circulo["centroY"];
            var anterior = 0f;
            tela.etapas = dados["etapas"].Select((item, i) =>
            {
                var x = (float)item["centroX"];
                var grupo = Group(palco, "etapa_" + item["id"], size);
                var etapa = new CarregamentoTela.Etapa
                {
                    id = (string)item["id"], mensagem = (string)item["mensagem"], inicio = (float)item["inicio"], fim = (float)item["fim"],
                    desenho = Desenho(item["icone"])
                };
                if (i > 0)
                {
                    float folga = (float)conector["folga"], altura = (float)conector["h"];
                    etapa.conector = Placed(grupo, "conector", Caixa((string)conector["pendente"], anterior + folga, (float)conector["y"] - altura / 2f, x - anterior - folga * 2f, altura));
                }
                etapa.circulo = Placed(grupo, "circulo", Caixa((string)circulo["estados"]["pendente"], x - lado / 2f, centroY - lado / 2f, lado, lado), true);
                etapa.icone = Placed(grupo, "icone", Caixa((string)item["icone"], x - ladoIcone / 2f, centroY - ladoIcone / 2f, ladoIcone, ladoIcone), true);
                etapa.rotulo = Texto(grupo, Com(rotulo, ("id", "rotulo"), ("x", x), ("espacamento", 0), ("cor", rotulo["cores"]["pendente"])), (string)item["rotulo"]);
                anterior = x;
                return etapa;
            }).ToArray();
        }
    }
}
