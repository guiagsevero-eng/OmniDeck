using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;

namespace OmniDeck.UI
{
    /// <summary>Papel de parede sorteado a cada abertura e a cor que ele da ao aplicativo inteiro.</summary>
    public static class Tema
    {
        [Serializable]
        public class Papel
        {
            public string nome;
            public float matiz;
            public float saturacao = 1f;
        }

        const string UltimoKey = "UltimoPapel";
        static readonly int Global = Shader.PropertyToID("_OmniTema");
        static List<Papel> papeis;
        static Material interfaceAntiga, tudo, online, aditivo, fundoMundo;

        public static event Action Mudou;
        public static Papel Atual { get; private set; }

        public static List<Papel> Papeis => papeis ??=
            JsonConvert.DeserializeObject<List<Papel>>(Resources.Load<TextAsset>("temas").text);

        public static Material InterfaceAntiga => Carregar(ref interfaceAntiga, "TemaInterface");
        public static Material Tudo => Carregar(ref tudo, "TemaTudo");
        public static Material Online => Carregar(ref online, "TemaOnline");
        public static Material FundoMundo => Carregar(ref fundoMundo, "TemaFundoMundo");
        public static Material Aditivo => Carregar(ref aditivo, "TemaAditivo");

        /// <summary>Sorteia um papel diferente do da abertura anterior. So age uma vez por execucao.</summary>
        public static void Garantir()
        {
            if (Atual == null)
                Sortear();
        }

        public static void Sortear()
        {
            var anterior = MDPro3.Config.Get(UltimoKey, string.Empty);
            var indice = UnityEngine.Random.Range(0, Papeis.Count);
            if (Papeis[indice].nome == anterior)
                indice = (indice + 1) % Papeis.Count;
            Aplicar(Papeis[indice]);
            MDPro3.Config.Set(UltimoKey, Atual.nome);
            MDPro3.Config.Save();
        }

        /// <summary>Usa um papel especifico nesta sessao. Devolve falso se ele nao tem cor cadastrada.</summary>
        public static bool Usar(string nome)
        {
            var papel = Papeis.Find(p => string.Equals(p.nome, nome, StringComparison.OrdinalIgnoreCase));
            if (papel == null)
                return false;
            Aplicar(papel);
            return true;
        }

        public static void Aplicar(Papel papel)
        {
            Atual = papel;
            // Jogar Online e vermelho; com tema avermelhado passa a azul para os dois botoes nao se confundirem.
            var avermelhado = papel.matiz < 0.07f || papel.matiz > 0.90f;
            Shader.SetGlobalVector(Global, new Vector4(papel.matiz, papel.saturacao, 1f, avermelhado ? 0.58f : 0.975f));
            Debug.Log($"[Tema] {papel.nome} matiz={papel.matiz:0.00} saturacao={papel.saturacao:0.00}");
            foreach (var par in vinculos)
                if (par.Key != null)
                    par.Value();
            Mudou?.Invoke();
        }

        /// <summary>Cor clara do tema para textos e destaques; clareia para continuar legivel sobre fundo escuro.</summary>
        public static Color Realce(float saturacao = 0.6f, float alfa = 1f)
        {
            var cor = Color.HSVToRGB(Atual?.matiz ?? 0.58f, saturacao * (Atual?.saturacao ?? 1f), 1f);
            cor.a = alfa;
            return cor;
        }

        /// <summary>Verdadeiro para o verde-limao e o azul que identificam a interface original.</summary>
        public static bool EhIdentidade(Color cor)
        {
            Color.RGBToHSV(cor, out var h, out var s, out _);
            return s > 0.3f && (h > 0.14f && h < 0.31f || h > 0.49f && h < 0.69f);
        }

        public static Color Texto(Color cor) => Atual != null && EhIdentidade(cor) ? Realce(0.6f, cor.a) : cor;

        static readonly Dictionary<UnityEngine.Object, Action> vinculos = new Dictionary<UnityEngine.Object, Action>();

        static Color Trocar(Color cor)
        {
            if (Atual == null || !EhIdentidade(cor))
                return cor;
            Color.RGBToHSV(cor, out _, out var s, out var v);
            var nova = Color.HSVToRGB(Atual.matiz, s * Atual.saturacao, v);
            nova.a = cor.a;
            return nova;
        }

        /// <summary>Mantem na cor do tema um material de efeito proprio, que nao pode usar o shader do tema.</summary>
        public static void Vincular(Material material)
        {
            if (vinculos.ContainsKey(material))
                return;
            var cores = new List<(int id, Color cor)>();
            for (var i = 0; i < material.shader.GetPropertyCount(); i++)
                if (material.shader.GetPropertyType(i) == UnityEngine.Rendering.ShaderPropertyType.Color)
                    cores.Add((material.shader.GetPropertyNameId(i), material.GetColor(material.shader.GetPropertyNameId(i))));
            vinculos[material] = () => cores.ForEach(c => material.SetColor(c.id, Trocar(c.cor)));
            vinculos[material]();
        }

        /// <summary>Recolore o desenho de uma imagem que usa material de efeito proprio.</summary>
        public static void Vincular(UnityEngine.UI.Image imagem)
        {
            if (vinculos.ContainsKey(imagem) || imagem.sprite == null)
                return;
            var original = imagem.sprite;
            Sprite copia = null;
            vinculos[imagem] = () =>
            {
                if (copia != null)
                {
                    UnityEngine.Object.Destroy(copia.texture);
                    UnityEngine.Object.Destroy(copia);
                }
                imagem.sprite = copia = Recolorir(original);
            };
            vinculos[imagem]();
        }

        static Sprite Recolorir(Sprite sprite)
        {
            var area = sprite.textureRect;
            var origem = sprite.texture;
            var rt = RenderTexture.GetTemporary(origem.width, origem.height, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(origem, rt);
            var anterior = RenderTexture.active;
            RenderTexture.active = rt;
            var copia = new Texture2D((int)area.width, (int)area.height, TextureFormat.RGBA32, false);
            copia.ReadPixels(area, 0, 0);
            RenderTexture.active = anterior;
            RenderTexture.ReleaseTemporary(rt);
            var pixels = copia.GetPixels();
            for (var i = 0; i < pixels.Length; i++)
                pixels[i] = Trocar(pixels[i]);
            copia.SetPixels(pixels);
            copia.Apply();
            var nova = Sprite.Create(copia, new Rect(0f, 0f, copia.width, copia.height), sprite.pivot / sprite.rect.size, sprite.pixelsPerUnit, 0, SpriteMeshType.FullRect, sprite.border);
            nova.name = sprite.name;
            return nova;
        }

        /// <summary>Coloca o fundo das telas, com suas particulas, na cor do tema.</summary>
        public static void PintarFundo(GameObject fundo)
        {
            foreach (var parte in fundo.GetComponentsInChildren<Renderer>(true))
            {
                var material = parte.sharedMaterial;
                if (material == null)
                    continue;
                var shader = material.shader.name;
                if (parte is SpriteRenderer && shader.StartsWith("Sprites/"))
                    parte.sharedMaterial = FundoMundo;
                else if (parte is ParticleSystemRenderer && (shader.EndsWith("kirashader_Add") || shader.EndsWith("ParticleAdd") || shader == "Mobile/Particles/Additive"))
                    parte.material = new Material(Aditivo) { mainTexture = material.mainTexture };
            }
        }

        static Material Carregar(ref Material material, string nome) =>
            material != null ? material : material = Resources.Load<Material>(nome);
    }
}
