using System.IO;
using System.Text;

namespace WindBot.Game
{
    internal static class TextoAutomatico
    {
        /// <summary>Texto em UTF-16 com o zero no fim, cortado em maxlen letras.</summary>
        public static void WriteUnicodeAutoLength(this BinaryWriter writer, string text, int maxlen)
        {
            if (text.Length >= maxlen)
                text = text.Substring(0, maxlen - 1);
            writer.Write(Encoding.Unicode.GetBytes(text + "\0"));
        }
    }
}
