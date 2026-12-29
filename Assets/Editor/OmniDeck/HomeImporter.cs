using UnityEditor;
using UnityEngine;

namespace OmniDeck.EditorTools
{
    /// <summary>Ajustes de importacao das imagens da tela inicial, do acesso, das moedas, do editor de deck e dos pacotes.</summary>
    public class HomeImporter : AssetPostprocessor
    {
        public const string SpritesPath = "Assets/OmniDeck/UI/Home/Sprites/";
        public const string AcessoPath = "Assets/OmniDeck/UI/Acesso/Sprites/";
        public const string MoedasPath = "Assets/OmniDeck/UI/Moedas/";

        public const string EditorPath = "Assets/OmniDeck/UI/Editor/";
        public const string PacotesPath = "Assets/OmniDeck/UI/Pacotes/";
        public const string EssenciasPath = "Assets/OmniDeck/UI/Essencias/";

        public const string AberturaPath = "Assets/OmniDeck/UI/Abertura/";

        public const string ConfrontoPath = "Assets/OmniDeck/UI/Confronto/";
        public const string CorrentePath = "Assets/OmniDeck/UI/Corrente/";
        public const string OponentesPath = "Assets/OmniDeck/UI/Oponentes/";

        // Fatias das pecas do editor: vem do layout.json, em pontos da tela.
        static float Fatia(string peca)
        {
            var pecas = Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(EditorPath + "layout.json"))["pecas"];
            return pecas[peca] == null ? 0f : (float)pecas[peca]["fatia"];
        }

        void OnPreprocessTexture()
        {
            var acesso = assetPath.StartsWith(AcessoPath);
            var abertura = assetPath.StartsWith(AberturaPath);
            var editor = assetPath.StartsWith(EditorPath) || assetPath.StartsWith(PacotesPath) || assetPath.StartsWith(EssenciasPath);
            var corrente = assetPath.StartsWith(CorrentePath);
            var confronto = corrente || assetPath.StartsWith(ConfrontoPath);
            var retrato = assetPath.StartsWith(OponentesPath);
            if (!acesso && !editor && !abertura && !confronto && !retrato && !assetPath.StartsWith(MoedasPath) && !assetPath.StartsWith(SpritesPath))
                return;

            var importer = (TextureImporter)assetImporter;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.textureType = TextureImporterType.Sprite;
            settings.spriteMode = (int)SpriteImportMode.Single;
            settings.spriteMeshType = SpriteMeshType.FullRect; // Tight cortaria o brilho
            settings.spritePixelsPerUnit = 200f;               // imagens 2x sobre referencia 100
            settings.spriteGenerateFallbackPhysicsShape = false;
            settings.alphaIsTransparency = true;               // evita contorno escuro
            settings.sRGBTexture = true;
            settings.wrapMode = TextureWrapMode.Clamp;
            settings.filterMode = FilterMode.Bilinear;
            settings.mipmapEnabled = true;                     // a 2x e reduzida em 1080p
            settings.npotScale = TextureImporterNPOTScale.None;
            if (assetPath.EndsWith("/barra_preenchimento.png"))
            {
                settings.spriteBorder = new Vector4(74f, 48f, 74f, 48f); // em pixels da imagem 2x
                settings.mipmapEnabled = false; // com a barra curta, o meio espremido cairia em um mip borrado
            }
            if (assetPath.StartsWith(EditorPath + "pecas/"))
                settings.spriteBorder = Vector4.one * Fatia(System.IO.Path.GetFileNameWithoutExtension(assetPath)) * 2f;
            if (abertura || confronto)
                settings.mipmapEnabled = false;
            if (assetPath.StartsWith(CorrentePath + "anuncio"))
                settings.spriteBorder = Vector4.one * 48f; // 24 px em 1x
            if (retrato)
                settings.spritePixelsPerUnit = 100f;
            if (assetPath.StartsWith(ConfrontoPath + "cartao_") && !assetPath.EndsWith("_fundo.png"))
                settings.spriteBorder = Vector4.one * 56f;
            if (assetPath.StartsWith(ConfrontoPath + "tesoura_") && !assetPath.Contains("_parte_"))
            {
                settings.spriteAlignment = (int)SpriteAlignment.Custom;
                settings.spritePivot = new Vector2(230f / 560f, 0.5f); // o parafuso da tesoura
            }
            if (assetPath == AberturaPath + "pacote_aurora_folha.png")
                settings.textureType = TextureImporterType.Default; // a malha do rasgo le os quatro quadros direto
            importer.SetTextureSettings(settings);

            importer.GetSourceTextureWidthAndHeight(out var width, out var height);
            var platform = importer.GetPlatformTextureSettings("Standalone");
            platform.overridden = true;
            platform.maxTextureSize = acesso ? 8192 : 4096;
            platform.format = width % 4 == 0 && height % 4 == 0 ? TextureImporterFormat.BC7 : TextureImporterFormat.RGBA32;
            importer.SetPlatformTextureSettings(platform);
        }
    }
}
