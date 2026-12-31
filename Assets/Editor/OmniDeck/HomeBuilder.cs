using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using OmniDeck.UI;
using TMPro;
using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.U2D;
using UnityEngine.UI;

namespace OmniDeck.EditorTools
{
    /// <summary>
    /// Gera Home.prefab a partir do layout.json, unica fonte de posicoes, tamanhos, textos e cores.
    /// Rodar de novo atualiza os objetos pelo nome: nao duplica nem remove componentes ligados no Inspector.
    /// </summary>
    public static class HomeBuilder
    {
        const string HomePath = "Assets/OmniDeck/UI/Home/";
        const string FontPath = "Assets/OmniDeck/UI/Fontes/";
        public const string PrefabPath = HomePath + "Home.prefab";
        public const string LayoutPath = HomePath + "layout.json";
        const string AtlasPath = HomePath + "Icones.spriteatlas";
        const string MaterialPath = "Assets/OmniDeck/Resources/";
        const float SideWidth = 4000f;
        const float PaperScale = 0.8f;
        static readonly Vector2 PaperOffset = new Vector2(100f, 60f);
        const AdditionalCanvasShaderChannels Channels = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2
            | AdditionalCanvasShaderChannels.TexCoord3 | AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent;

        static readonly HashSet<string> Themed = new HashSet<string>
        {
            "fundo_home", "topo_barra", "painel_moldura", "separador", "divisor", "linha_azul", "brilho_azul", "brilho_hover",
            "xp_fundo", "xp_preenchimento", "ponto_ativo", "ic_elmo", "ic_sino", "ic_correio", "ic_calendario", "ic_config",
            "ic_minimizar", "ic_maximizar", "ic_fechar", "ic_decks", "ic_colecao", "ic_desafios", "ic_replays", "ic_colegas"
        };

        static readonly Dictionary<Transform, int> order = new Dictionary<Transform, int>();
        internal static readonly Dictionary<Transform, Vector2> origins = new Dictionary<Transform, Vector2>();
        // Pasta das imagens da tela que esta sendo montada.
        static string sprites = HomeImporter.SpritesPath;

        [MenuItem("OmniDeck/Montar Home")]
        public static void Build()
        {
            BuildMaterials();
            BuildFonts();
            BuildAtlas(AtlasPath, HomeImporter.SpritesPath, "ic_*.png");
            MoedasBuilder.Preparar(AtlasPath);
            var layout = JObject.Parse(File.ReadAllText(LayoutPath));
            Mount(PrefabPath, HomeImporter.SpritesPath, root => Assemble(root, layout));
        }

        /// <summary>Abre ou cria o prefab, monta e salva. Objetos sao achados pelo nome, entao repetir so atualiza.</summary>
        internal static void Mount(string prefabPath, string spritesPath, Action<GameObject> assemble)
        {
            order.Clear();
            origins.Clear();
            sprites = spritesPath;
            var exists = File.Exists(prefabPath);
            var root = exists ? PrefabUtility.LoadPrefabContents(prefabPath) : new GameObject(Path.GetFileNameWithoutExtension(prefabPath), typeof(RectTransform));
            try
            {
                assemble(root);
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                if (exists) PrefabUtility.UnloadPrefabContents(root);
                else UnityEngine.Object.DestroyImmediate(root);
            }
            Debug.Log("[Home] prefab atualizado: " + prefabPath);
        }

        /// <summary>Canvas e escala iguais em todas as telas. Devolve o tamanho de referencia.</summary>
        internal static Vector2 SetupCanvas(GameObject root, JToken layout)
        {
            var size = new Vector2((float)layout["tela"]["largura"], (float)layout["tela"]["altura"]);
            var canvas = Need<Canvas>(root);
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            var scaler = Need<CanvasScaler>(root);
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = size;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            scaler.referencePixelsPerUnit = 100f;
            Need<GraphicRaycaster>(root);
            canvas.additionalShaderChannels = Channels;
            return size;
        }

        static void Assemble(GameObject root, JObject layout)
        {
            var size = SetupCanvas(root, layout);
            var screen = Need<HomeTela>(root);

            var images = layout["imagens"].Cast<JObject>().ToList();

            var background = images.First(i => (string)i["id"] == "fundo");
            var fundo = Picture(root.transform, "Fundo", (string)background["arquivo"]);
            Center(fundo.rectTransform, size);
            var fitter = Need<AspectRatioFitter>(fundo.gameObject);
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = (float)background["w"] / (float)background["h"];

            var stage = Child(root.transform, "Palco");
            Center(stage, size);
            origins[stage] = Vector2.zero;
            screen.Palco = stage;

            var art = Group(stage, "Arte", size);
            var top = Group(stage, "Topo", size);
            var news = Group(stage, "Noticias", size);
            var buttons = Group(stage, "Botoes", size);
            var navigation = Group(stage, "Navegacao", size);
            Group(stage, "Sobreposicao", size);

            var groups = new Dictionary<string, RectTransform>
                { { "arte", art }, { "topo", top }, { "noticias", news }, { "navegacao", navigation } };
            // O que se move fica em um Canvas proprio.
            foreach (var moving in new[] { art, news })
                Need<Canvas>(moving.gameObject).additionalShaderChannels = Channels;
            Need<GraphicRaycaster>(news.gameObject);
            var artGroup = Art(art, images, size);
            screen.Arte = artGroup;
            groups["arte"] = artGroup.movel;

            foreach (var item in images.Where(i => i["arquivo"] != null && groups.ContainsKey((string)i["camada"])))
            {
                var parent = groups[(string)item["camada"]];
                var id = (string)item["id"];
                if (id == "topo_barra")
                    ExtendBar(parent, item, size.x);
                var image = Placed(parent, id, item);
                if (id == "topo_barra")
                {
                    var drag = Child(parent, "arrastar");
                    Place(drag, 0f, 0f, size.x, 80f);
                    Need<AreaClique>(drag.gameObject).raycastTarget = true;
                    Need<ArrastarJanela>(drag.gameObject);
                }
                if (id == "avatar")
                    Need<Mask>(image.gameObject).showMaskGraphic = true;
                if (item["preenchimento"] != null)
                {
                    image.type = Image.Type.Filled;
                    image.fillMethod = Image.FillMethod.Horizontal;
                    image.fillOrigin = (int)Image.OriginHorizontal.Left;
                    image.fillAmount = (float)item["valorExemplo"];
                }
            }

            artGroup.raios = new[] { "raio_esquerdo", "raio_direito" }.Select(n => artGroup.movel.Find(n).GetComponent<Image>()).ToArray();

            var avatar = top.Find("avatar");
            var photo = Need<Image>(Child(avatar, "foto").gameObject);
            photo.rectTransform.anchorMin = Vector2.zero;
            photo.rectTransform.anchorMax = Vector2.one;
            photo.rectTransform.offsetMin = photo.rectTransform.offsetMax = Vector2.zero;
            photo.raycastTarget = false;
            photo.enabled = false;
            // O avatar abre o perfil.
            avatar.GetComponent<Image>().raycastTarget = true;
            var brilho = Placed(avatar, "realce", layout["imagens"].First(i => (string)i["id"] == "avatar"));
            brilho.rectTransform.SetAsLastSibling();
            (brilho.rectTransform.anchorMin, brilho.rectTransform.anchorMax) = (Vector2.zero, Vector2.one);
            brilho.rectTransform.offsetMin = brilho.rectTransform.offsetMax = Vector2.zero;
            brilho.material = Load<Material>(MaterialPath + "TemaAditivo.mat");
            brilho.color = new Color(1f, 1f, 1f, 0f);
            var perfil = Element((RectTransform)avatar, ElementoHome.Tipo.Icone, "abrir_perfil");
            perfil.brilhoHover = brilho;
            perfil.focavel = true;

            foreach (var item in layout["topo"])
                Icon(top, (string)item["id"], item, true);
            screen.minimizar = top.Find("minimizar").gameObject;
            screen.maximizar = top.Find("maximizar").gameObject;
            screen.avisoNotificacoes = Placed(top, "aviso_notificacoes", layout["avisoNotificacoes"]).gameObject;
            foreach (var text in layout["textos"])
                Label(top, text);
            MoedasBuilder.Colocar(top);
            screen.versao = top.Find("versao").GetComponent<TextMeshProUGUI>();

            var player = Need<PainelJogador>(top.gameObject);
            player.nome = top.Find("jogador_nome").GetComponent<TextMeshProUGUI>();
            player.nivel = top.Find("jogador_nivel").GetComponent<TextMeshProUGUI>();
            player.xpFundo = top.Find("xp_fundo").GetComponent<Image>();
            player.xp = top.Find("xp_preenchimento").GetComponent<Image>();
            player.foto = photo;
            screen.Jogador = player;

            screen.Carrossel = News(news, layout["noticias"]);
            foreach (var item in layout["botoes"])
                MainButton(buttons, item);
            foreach (var item in layout["navegacao"])
                NavigationItem(navigation, item);
        }

        // O papel de parede sorteado entra em "papel", dentro de um quadro que se apaga nas bordas.
        static ArteHome Art(RectTransform parent, List<JObject> images, Vector2 size)
        {
            var quadro = images.First(i => (string)i["id"] == "quadro_arte");
            var group = Need<ArteHome>(parent.gameObject);
            group.movel = Group(parent, "movel", size);
            var antiga = group.movel.Find("arte_principal"); // montagens anteriores tinham um desenho fixo aqui
            if (antiga != null)
                UnityEngine.Object.DestroyImmediate(antiga.gameObject);
            var frame = Child(group.movel, "quadro");
            var x = (float)quadro["x"] - 60f;
            Place(frame, x, -110f, (float)quadro["w"] + 60f, (float)quadro["y"] + (float)quadro["h"] + 110f);
            Need<RectMask2D>(frame.gameObject).softness = new Vector2Int(90, 110);
            group.papel = Child(frame, "papel");
            Place(group.papel, 0f, 0f, size.x, size.y, true);
            group.papel.anchoredPosition += PaperOffset;
            group.papel.localScale = Vector3.one * PaperScale;

            var area = Child(parent, "particulas");
            Place(area, x, 80f, size.x - x, 700f);
            var particles = Need<ParticulasHome>(area.gameObject);
            particles.textura = Load<Texture2D>(HomeImporter.SpritesPath + "06_arte/particula.png");
            particles.material = Load<Material>(MaterialPath + "TemaAditivo.mat");
            particles.raycastTarget = false;
            return group;
        }

        // Em telas mais largas que 16:9, repete a primeira e a ultima coluna da barra ate as bordas.
        static void ExtendBar(RectTransform parent, JToken item, float width)
        {
            var texture = Load<Texture2D>(HomeImporter.SpritesPath + (string)item["arquivo"]);
            foreach (var (name, x, column) in new[] { ("barra_esquerda", -SideWidth, 0.5f), ("barra_direita", width, texture.width - 0.5f) })
            {
                var rect = Child(parent, name);
                Place(rect, x, (float)item["y"], SideWidth, (float)item["h"]);
                var raw = Need<RawImage>(rect.gameObject);
                raw.texture = texture;
                raw.uvRect = new Rect(column / texture.width, 0f, 0f, 1f);
                raw.raycastTarget = false;
                raw.material = Load<Material>(MaterialPath + "TemaTudo.mat");
            }
        }

        static CarrosselNoticias News(RectTransform parent, JToken news)
        {
            var mask = Placed(parent, "banner", news["mascara"]);
            Need<Mask>(mask.gameObject).showMaskGraphic = false;
            var initial = (int)news["inicial"];
            var items = (JArray)news["itens"];
            var carousel = Need<CarrosselNoticias>(parent.gameObject);
            var pictures = new[] { "imagem", "imagem_destino" }.Select(name =>
            {
                var picture = Need<RawImage>(Child(mask.transform, name).gameObject);
                picture.texture = Load<Texture2D>(HomeImporter.SpritesPath + (string)items[initial]["imagem"]);
                picture.raycastTarget = false;
                Place(picture.rectTransform, (float)news["mascara"]["x"], (float)news["mascara"]["y"],
                    (float)news["mascara"]["w"], (float)news["mascara"]["h"]);
                return picture;
            }).ToArray();
            pictures[1].enabled = false;
            carousel.imagem = pictures[0];
            carousel.destino = pictures[1];
            carousel.reserva = Load<Texture2D>(HomeImporter.SpritesPath + (string)items[0]["imagem"]);
            carousel.intervalo = (float)news["intervaloSegundos"];
            carousel.transicao = (float)news["transicaoSegundos"];
            Placed(parent, "sombra", news["sombra"]);

            var titles = (JArray)news["titulo"];
            for (var i = 0; i < titles.Count; i++)
            {
                var label = Label(parent, titles[i], (string)items[initial]["titulo"][i], 690f);
                label.overflowMode = TextOverflowModes.Ellipsis;
                if (i == 0) carousel.linha1 = label;
                else carousel.linha2 = label;
            }
            carousel.contador = Label(parent, news["contador"], $"{initial + 1}/{items.Count}");

            var left = news["setaEsquerda"];
            var right = news["setaDireita"];
            var open = Child(parent, "abrir");
            var openX = (float)left["x"] + (float)left["w"];
            Place(open, openX, (float)news["mascara"]["y"], (float)right["x"] - openX, (float)news["mascara"]["h"]);
            Need<AreaClique>(open.gameObject).raycastTarget = true;
            Element(open, ElementoHome.Tipo.Banner, "abrir_noticia");
            Icon(parent, "seta_esquerda", left, false);
            Icon(parent, "seta_direita", right, false);

            var dots = news["pontos"];
            for (var i = 0; i < items.Count; i++)
            {
                var dot = Dot(parent, "ponto_" + (i + 1), dots, "nativo", i, items.Count);
                dot.raycastTarget = true;
                Element(dot.rectTransform, ElementoHome.Tipo.Ponto, i.ToString()).focavel = false;
            }
            carousel.pontos = Enumerable.Range(1, items.Count).Select(i => (RectTransform)parent.Find("ponto_" + i)).ToArray();
            carousel.bola = Dot(parent, "bola", dots, "tivo", initial, items.Count).rectTransform;
            return carousel;
        }

        static Image Dot(RectTransform parent, string name, JToken dots, string kind, int index, int count)
        {
            var active = kind == "tivo";
            var side = (float)dots[active ? "tamanhoAtivo" : "tamanhoInativo"];
            var x = (float)dots["centroX"] + (index - (count - 1) / 2f) * (float)dots["passo"];
            var dot = Picture(parent, name, (string)dots[active ? "ativo" : "inativo"]);
            Place(dot.rectTransform, x - side / 2f, (float)dots["centroY"] - side / 2f, side, side, true);
            return dot;
        }

        // Icone do topo ou seta das noticias, com uma copia aditiva que clareia no hover.
        static void Icon(RectTransform parent, string name, JToken item, bool focusable)
        {
            var image = Placed(parent, name, item, true);
            image.raycastTarget = true;
            var glow = Placed(image.transform, "realce", item);
            glow.material = Load<Material>(MaterialPath + "TemaAditivo.mat");
            glow.color = new Color(1f, 1f, 1f, 0f);
            var element = Element(image.rectTransform, ElementoHome.Tipo.Icone, (string)item["acao"]);
            element.brilhoHover = glow;
            element.focavel = focusable;
        }

        internal static ElementoHome Element(RectTransform rect, ElementoHome.Tipo type, string action)
        {
            var element = Need<ElementoHome>(rect.gameObject);
            element.tipo = type;
            element.acao = action;
            element.transition = Selectable.Transition.None;
            element.navigation = new Navigation { mode = Navigation.Mode.None };
            return element;
        }

        static void MainButton(RectTransform parent, JToken item)
        {
            var button = Child(parent, (string)item["id"]);
            Place(button, (float)item["x"], (float)item["y"], (float)item["w"], (float)item["h"], true);
            var normal = Picture(button, "estado", (string)item["estados"]["normal"]);
            var next = Picture(button, "estado_destino", (string)item["estados"]["hover"]);
            foreach (var image in new[] { normal, next })
                Place(image.rectTransform, (float)item["x"], (float)item["y"], (float)item["w"], (float)item["h"]);
            next.color = new Color(1f, 1f, 1f, 0f);
            Placed(button, "icone", item["icone"]);
            var arrow = Placed(button, "seta", item["seta"]);
            foreach (var text in item["textos"])
                Translated(Label(button, text)).corDoTema = (string)text["id"] == "ia_titulo_3";

            Need<AreaClique>(button.gameObject).raycastTarget = true;
            var element = Element(button, ElementoHome.Tipo.Botao, (string)item["acao"]);
            element.area = item["area"].Select(p => new Vector2((float)p[0], (float)p[1])).ToArray();
            element.normal = State(item, "normal");
            element.hover = State(item, "hover");
            element.pressionado = State(item, "pressionado");
            element.desativado = State(item, "desativado");
            element.estado = normal;
            element.estadoDestino = next;
            element.seta = arrow.rectTransform;
        }

        static Sprite State(JToken item, string name) => Load<Sprite>(HomeImporter.SpritesPath + (string)item["estados"][name]);

        internal static TextoHome Translated(TextMeshProUGUI label)
        {
            var text = Need<TextoHome>(label.gameObject);
            text.chave = label.text;
            return text;
        }

        static void NavigationItem(RectTransform parent, JToken item)
        {
            var area = item["area"];
            var group = Child(parent, (string)item["id"]);
            Place(group, (float)area["x"], (float)area["y"], (float)area["w"], (float)area["h"], true);
            Placed(group, "brilho", item["brilho"]);
            var glow = Placed(group, "brilho_hover", item["brilhoHover"]);
            if ((bool)item["destaque"])
            {
                glow.sprite = Load<Sprite>(HomeImporter.SpritesPath + (string)item["brilho"]["arquivo"]);
                glow.material = null;
            }
            glow.color = new Color(1f, 1f, 1f, 0f);
            Placed(group, "linha", item["linha"]);
            var icon = Placed(group, "icone", item["icone"], true);
            Translated(Label(group, item["texto"]));

            Need<AreaClique>(group.gameObject).raycastTarget = true;
            var element = Element(group, ElementoHome.Tipo.Navegacao, (string)item["acao"]);
            element.brilhoHover = glow;
            element.icone = icon.rectTransform;
        }

        internal static TextMeshProUGUI Label(RectTransform parent, JToken data, string content = null, float width = 0f, bool shadow = true)
        {
            var rect = Child(parent, (string)data["id"]);
            var label = Need<TextMeshProUGUI>(rect.gameObject);
            var size = (float)data["tamanho"];
            var font = (string)data["fonte"];
            label.font = Load<TMP_FontAsset>(FontPath + font + " SDF.asset");
            label.fontSharedMaterial = shadow ? Shadow(label.font, font, size) : label.font.material;
            label.enableAutoSizing = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            label.raycastTarget = false;
            label.fontStyle = FontStyles.Normal;
            label.fontSize = size;
            label.characterSpacing = (float)data["espacamento"] / size * 100f;
            label.text = content ?? (string)data["texto"];

            if (data["cor"] is JArray gradient)
            {
                label.color = Color.white;
                label.enableVertexGradient = true;
                label.colorGradient = new VertexGradient(Parse(gradient[0]), Parse(gradient[0]), Parse(gradient[1]), Parse(gradient[1]));
            }
            else
            {
                label.enableVertexGradient = false;
                label.color = Parse(data["cor"]);
            }

            var align = (string)data["alinhamento"];
            label.horizontalAlignment = align == "centro" ? HorizontalAlignmentOptions.Center
                : align == "direita" ? HorizontalAlignmentOptions.Right : HorizontalAlignmentOptions.Left;
            label.verticalAlignment = VerticalAlignmentOptions.Baseline;

            // linhaBase e a linha de base: o centro vertical do retangulo fica nela.
            var origin = origins[parent];
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(align == "centro" ? 0.5f : align == "direita" ? 1f : 0f, 0.5f);
            rect.anchoredPosition = new Vector2((float)data["x"] - origin.x, origin.y - (float)data["linhaBase"]);
            rect.sizeDelta = new Vector2(width > 0f ? width : 480f, size * 2f);
            return label;
        }

        // Sombra preta a 60%, 2 px para baixo. O Underlay mede em fracao da margem do SDF, entao depende do tamanho.
        static Material Shadow(TMP_FontAsset font, string name, float size)
        {
            var path = $"{FontPath}Materiais/{name} Sombra {Mathf.RoundToInt(size * 10f)}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Directory.CreateDirectory(FontPath + "Materiais");
                material = new Material(font.material);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = Shader.Find("TextMeshPro/Distance Field");
            material.SetTexture(ShaderUtilities.ID_MainTex, font.atlasTexture);
            var pixel = font.faceInfo.pointSize / size / (font.atlasPadding + 1);
            material.EnableKeyword("UNDERLAY_ON");
            material.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0f, 0f, 0f, 0.6f));
            material.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0f);
            material.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -Mathf.Min(1f, 2f * pixel));
            material.SetFloat(ShaderUtilities.ID_UnderlaySoftness, Mathf.Min(0.5f, 2f * pixel));
            ShaderUtilities.UpdateShaderRatios(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        internal static void BuildFonts()
        {
            var characters = new string(Enumerable.Range(0x20, 0x5F).Concat(Enumerable.Range(0xA0, 0x60)).Select(c => (char)c).ToArray()) + "…–—‘’“”•™€";
            foreach (var file in Directory.GetFiles(FontPath, "*.ttf"))
            {
                var name = Path.GetFileNameWithoutExtension(file);
                var path = FontPath + name + " SDF.asset";
                if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path) != null)
                    continue;
                var asset = TMP_FontAsset.CreateFontAsset(Load<Font>(FontPath + Path.GetFileName(file)), 90, 9,
                    GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, false);
                if (!asset.TryAddCharacters(characters, out var missing))
                    Debug.LogWarning($"[Home] {name}: sem os caracteres {string.Join(" ", missing.Select(c => ((int)c).ToString("X4")))}");
                AssetDatabase.CreateAsset(asset, path);
                asset.atlasTexture.name = name + " Atlas";
                asset.material.name = name + " Material";
                AssetDatabase.AddObjectToAsset(asset.atlasTexture, asset);
                AssetDatabase.AddObjectToAsset(asset.material, asset);
                asset.atlasPopulationMode = AtlasPopulationMode.Static;
                // Japones, coreano e chines vem das fontes que o jogo ja usa.
                asset.fallbackFontAssetTable = new List<TMP_FontAsset>
                    { Load<TMP_FontAsset>($"Assets/Fonts/SourceHanSansSC-{(name == "NotoSans-Regular" ? "Medium" : "Bold")}.asset") };
                EditorUtility.SetDirty(asset);
                Debug.Log($"[Home] fonte {name}: {asset.characterTable.Count} caracteres");
            }
            AssetDatabase.SaveAssets();
        }

        internal static void BuildAtlas(string path, string folder, params string[] patterns) => BuildAtlas(path, folder, true, patterns);

        internal static void BuildAtlas(string path, string folder, bool mipmaps, params string[] patterns)
        {
            if (AssetDatabase.LoadAssetAtPath<SpriteAtlas>(path) != null)
                return;
            var atlas = new SpriteAtlas();
            atlas.SetPackingSettings(new SpriteAtlasPackingSettings { enableRotation = false, enableTightPacking = false, padding = 4 });
            atlas.SetTextureSettings(new SpriteAtlasTextureSettings { generateMipMaps = mipmaps, sRGB = true, filterMode = FilterMode.Bilinear });
            var icons = patterns.SelectMany(pattern => Directory.GetFiles(folder, pattern, SearchOption.AllDirectories))
                .Select(p => AssetDatabase.LoadAssetAtPath<Sprite>(p.Replace('\\', '/'))).Where(s => s != null).ToArray<UnityEngine.Object>();
            atlas.Add(icons);
            AssetDatabase.CreateAsset(atlas, path);
            Debug.Log($"[Home] atlas com {icons.Length} icones");
        }

        internal static Image Placed(Transform parent, string name, JToken item, bool centered = false)
        {
            var image = Picture(parent, name, (string)item["arquivo"]);
            Place(image.rectTransform, (float)item["x"], (float)item["y"], (float)item["w"], (float)item["h"], centered);
            return image;
        }

        internal static Image Picture(Transform parent, string name, string file)
        {
            var image = Need<Image>(Child(parent, name).gameObject);
            image.sprite = Load<Sprite>(sprites + file);
            image.raycastTarget = false;
            image.material = ThemeFor(file);
            return image;
        }

        // Pecas azuis acompanham a cor do papel de parede; Loja, presente, espadas e logo mantem a cor propria.
        static Material ThemeFor(string file)
        {
            var name = Path.GetFileNameWithoutExtension(file);
            if (sprites != HomeImporter.SpritesPath)
                return AcessoBuilder.ThemeOf(name) is string own ? Load<Material>(MaterialPath + own + ".mat") : null;
            var material = name.StartsWith("btn_online") ? "TemaOnline"
                : name.StartsWith("raio") ? "TemaAditivo"
                : Themed.Contains(name) || name.StartsWith("btn_ia") ? "TemaTudo" : null;
            return material == null ? null : Load<Material>(MaterialPath + material + ".mat");
        }

        static void BuildMaterials()
        {
            foreach (var (name, mode, blend) in new[] { ("TemaInterface", 0f, 10f), ("TemaTudo", 1f, 10f), ("TemaOnline", 2f, 10f), ("TemaAditivo", 1f, 1f), ("TemaFundoMundo", 1f, 10f) })
            {
                var path = MaterialPath + name + ".mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null)
                {
                    material = new Material(Load<Shader>("Assets/OmniDeck/Shaders/OmniTema.shader"));
                    AssetDatabase.CreateAsset(material, path);
                }
                material.SetFloat("_Modo", mode);
                material.SetFloat("_DstBlend", blend);
                EditorUtility.SetDirty(material);
            }
            AssetDatabase.SaveAssets();
        }

        internal static RectTransform Group(RectTransform parent, string name, Vector2 size)
        {
            var rect = Child(parent, name);
            Place(rect, 0f, 0f, size.x, size.y);
            return rect;
        }

        internal static void Place(RectTransform rect, float x, float y, float w, float h, bool centered = false)
        {
            var origin = origins[rect.parent];
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = centered ? new Vector2(0.5f, 0.5f) : new Vector2(0f, 1f);
            rect.sizeDelta = new Vector2(w, h);
            rect.anchoredPosition = new Vector2(x - origin.x + (centered ? w / 2f : 0f), origin.y - y - (centered ? h / 2f : 0f));
            origins[rect] = new Vector2(x, y);
        }

        internal static void Center(RectTransform rect, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = size;
        }

        internal static RectTransform Child(Transform parent, string name)
        {
            var child = parent.Find(name) as RectTransform;
            if (child == null)
            {
                child = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
                child.SetParent(parent, false);
                child.gameObject.layer = LayerMask.NameToLayer("UI");
            }
            order.TryGetValue(parent, out var index);
            child.SetSiblingIndex(index);
            order[parent] = index + 1;
            return child;
        }

        internal static T Need<T>(GameObject target) where T : Component =>
            target.TryGetComponent<T>(out var component) ? component : target.AddComponent<T>();

        internal static T Load<T>(string path) where T : UnityEngine.Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new FileNotFoundException("[Home] recurso ausente: " + path);

        internal static Color Parse(JToken value) =>
            ColorUtility.TryParseHtmlString((string)value, out var color) ? color : throw new FormatException("[Home] cor invalida: " + value);
    }
}
