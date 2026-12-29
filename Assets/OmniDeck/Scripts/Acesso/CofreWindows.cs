using System;
using System.Runtime.InteropServices;
using System.Text;

namespace OmniDeck.Acesso
{
    /// <summary>Guarda o token de renovacao no Gerenciador de Credenciais do Windows, protegido pela conta do usuario.</summary>
    public static class CofreWindows
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        const int Generica = 1, NestaMaquina = 2, Limite = 2560;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct Credencial
        {
            public uint Opcoes, Tipo;
            public string Alvo, Comentario;
            public System.Runtime.InteropServices.ComTypes.FILETIME Escrita;
            public uint Tamanho;
            public IntPtr Dados;
            public uint Persistencia, Atributos;
            public IntPtr ListaAtributos;
            public string Apelido, Usuario;
        }

        [DllImport("advapi32.dll", EntryPoint = "CredWriteW", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool CredWrite(ref Credencial credencial, uint opcoes);
        [DllImport("advapi32.dll", EntryPoint = "CredReadW", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool CredRead(string alvo, uint tipo, uint opcoes, out IntPtr credencial);
        [DllImport("advapi32.dll", EntryPoint = "CredDeleteW", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool CredDelete(string alvo, uint tipo, uint opcoes);
        [DllImport("advapi32.dll")] static extern void CredFree(IntPtr credencial);

        public static bool Guardar(string alvo, string usuario, string token)
        {
            var dados = Encoding.UTF8.GetBytes(token);
            if (dados.Length > Limite)
                return false;
            var memoria = Marshal.AllocHGlobal(dados.Length);
            try
            {
                Marshal.Copy(dados, 0, memoria, dados.Length);
                var credencial = new Credencial { Tipo = Generica, Alvo = alvo, Usuario = usuario ?? string.Empty, Dados = memoria, Tamanho = (uint)dados.Length, Persistencia = NestaMaquina };
                return CredWrite(ref credencial, 0);
            }
            finally
            {
                Marshal.Copy(new byte[dados.Length], 0, memoria, dados.Length);
                Marshal.FreeHGlobal(memoria);
                Array.Clear(dados, 0, dados.Length);
            }
        }

        public static bool Ler(string alvo, out string usuario, out string token)
        {
            usuario = token = null;
            if (!CredRead(alvo, Generica, 0, out var ponteiro))
                return false;
            try
            {
                var credencial = Marshal.PtrToStructure<Credencial>(ponteiro);
                var dados = new byte[credencial.Tamanho];
                if (dados.Length > 0)
                    Marshal.Copy(credencial.Dados, dados, 0, dados.Length);
                usuario = credencial.Usuario;
                token = Encoding.UTF8.GetString(dados);
                return token.Length > 0;
            }
            finally { CredFree(ponteiro); }
        }

        public static void Apagar(string alvo) => CredDelete(alvo, Generica, 0);
#else
        public static bool Guardar(string alvo, string usuario, string token) => false;
        public static bool Ler(string alvo, out string usuario, out string token) { usuario = token = null; return false; }
        public static void Apagar(string alvo) { }
#endif
    }
}
