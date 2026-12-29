using UnityEngine;

namespace MDPro3
{
    /// <summary>
    /// O Shader Graph mais novo acrescenta "_Texture2D" ao nome das texturas embutidas no grafo.
    /// Estes metodos aceitam o nome antigo nos dois formatos de pacote.
    /// </summary>
    public static class MaterialExtension
    {
        const string RenamedSuffix = "_Texture2D";

        static string Resolve(Material material, string name) =>
            !material.HasProperty(name) && material.HasProperty(name + RenamedSuffix) ? name + RenamedSuffix : name;

        public static void SetGraphTexture(this Material material, string name, Texture texture)
        {
            name = Resolve(material, name);
            if (material.HasProperty(name))
                material.SetTexture(name, texture);
        }

        public static Texture GetGraphTexture(this Material material, string name)
        {
            name = Resolve(material, name);
            return material.HasProperty(name) ? material.GetTexture(name) : null;
        }
    }
}
