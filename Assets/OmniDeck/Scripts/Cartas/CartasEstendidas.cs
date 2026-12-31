using System.Collections.Generic;
using System.IO;
using MDPro3;
using UnityEngine;

namespace OmniDeck.Cartas
{
    /// <summary>
    /// Cartas OverFrame: quais existem e a imagem de cada uma. A imagem e a carta inteira, ja com a moldura, a caixa de texto
    /// translucida e o filete metalizado. O CardRenderer so escreve por cima: nome, estrelas, atributo, setas e textos.
    /// Imagem nova, na pasta ou no pacote de cartas, vale sem mudar o jogo.
    /// </summary>
    public static class CartasEstendidas
    {
        const string Pasta = "Picture/OverFrame/";
        const string NoPacote = "overframe/";

        /// <summary>Codigos com imagem. Chamar da thread principal.</summary>
        public static HashSet<int> Codigos()
        {
            var codigos = new HashSet<int>();
            if (Directory.Exists(Pasta))
                foreach (var arquivo in Directory.GetFiles(Pasta))
                    Somar(codigos, arquivo);
            foreach (var zip in ZipHelper.zips)
                foreach (var nome in zip.EntryFileNames)
                    if (nome.StartsWith(NoPacote))
                        Somar(codigos, nome);
            return codigos;
        }

        static void Somar(HashSet<int> codigos, string arquivo)
        {
            var extensao = Path.GetExtension(arquivo);
            int codigo;
            if ((extensao == Program.pngExpansion || extensao == Program.jpgExpansion) && int.TryParse(Path.GetFileNameWithoutExtension(arquivo), out codigo))
                codigos.Add(codigo);
        }

        /// <summary>A imagem da carta, ou null quando ela nao tem, sumiu ou nao abre. Quem pede destroi a textura depois de usar.</summary>
        public static Texture2D Abrir(int codigo)
        {
            byte[] bytes;
            try
            {
                bytes = Ler(codigo);
            }
            catch (System.Exception erro) // arquivo preso, sem permissao ou pacote quebrado: a carta sai com a arte normal
            {
                Debug.LogWarning("Carta estendida " + codigo + " nao pode ser lida: " + erro.Message);
                return null;
            }
            if (bytes == null)
                return null;
            var textura = new Texture2D(2, 2, TextureFormat.RGBA32, true);
            // Imagem quebrada pode devolver verdadeiro e virar um quadradinho: por isso o tamanho tambem conta.
            if (textura.LoadImage(bytes) && textura.width > 64 && textura.height > textura.width)
                return textura;
            Object.Destroy(textura);
            Debug.LogWarning("Carta estendida ilegivel: " + codigo);
            return null;
        }

        // O pacote de cartas novas vence a pasta: e por ele que uma imagem corrigida chega a quem ja tem o jogo.
        static byte[] Ler(int codigo)
        {
            foreach (var extensao in new[] { Program.pngExpansion, Program.jpgExpansion })
                foreach (var zip in ZipHelper.zips)
                    if (zip.ContainsEntry(NoPacote + codigo + extensao))
                        using (var memoria = new MemoryStream())
                        {
                            zip[NoPacote + codigo + extensao].Extract(memoria);
                            return memoria.ToArray();
                        }
            foreach (var extensao in new[] { Program.pngExpansion, Program.jpgExpansion })
                if (File.Exists(Pasta + codigo + extensao))
                    return File.ReadAllBytes(Pasta + codigo + extensao);
            return null;
        }
    }
}
