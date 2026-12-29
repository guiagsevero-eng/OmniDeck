using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace OmniDeck.UI
{
    /// <summary>Botoes da janela e janela sem borda no Windows. No Editor so registra no console.</summary>
    public static class JanelaWindows
    {
        public static bool Exclusiva => Screen.fullScreenMode == FullScreenMode.ExclusiveFullScreen;

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        const int Estilo = -16, Titulo = 0x00C00000, Moldura = 0x00040000;
        static IntPtr janela;

        delegate bool Visita(IntPtr janela, IntPtr dado);
        [DllImport("user32.dll")] static extern bool EnumThreadWindows(uint thread, Visita visita, IntPtr dado);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr janela, System.Text.StringBuilder nome, int tamanho);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr janela, int comando);
        [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr janela);
        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr janela, uint mensagem, IntPtr a, IntPtr b);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr janela, int indice);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr janela, int indice, int valor);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr janela, IntPtr depois, int x, int y, int w, int h, uint opcoes);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr janela, int atributo, ref int valor, int tamanho);
        [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint acao, uint parametro, out bool valor, uint opcoes);

        static IntPtr Janela
        {
            get
            {
                if (janela == IntPtr.Zero)
                    EnumThreadWindows(GetCurrentThreadId(), (alca, _) =>
                    {
                        var nome = new System.Text.StringBuilder(64);
                        GetClassName(alca, nome, 64);
                        if (nome.ToString() != "UnityWndClass")
                            return true;
                        janela = alca;
                        return false;
                    }, IntPtr.Zero);
                return janela;
            }
        }

        [DllImport("user32.dll")] static extern short GetKeyState(int tecla);
        public static bool CapsLock => (GetKeyState(0x14) & 1) != 0;

        /// <summary>Opcao "Efeitos de animacao" do Windows desligada.</summary>
        public static bool MovimentoReduzido => SystemParametersInfo(0x1042, 0, out var animar, 0) && !animar;

        /// <summary>Em modo janela, tira a borda do sistema e arredonda os cantos.</summary>
        public static void AjustarBorda()
        {
            if (Screen.fullScreenMode != FullScreenMode.Windowed || Janela == IntPtr.Zero)
                return;
            var estilo = GetWindowLong(Janela, Estilo);
            if ((estilo & Titulo) == 0)
                return;
            SetWindowLong(Janela, Estilo, estilo & ~Titulo & ~Moldura);
            // Fica com o tamanho da area do jogo; senao a borda removida viraria area e a janela cresceria a cada abertura.
            SetWindowPos(Janela, IntPtr.Zero, 0, 0, Screen.width, Screen.height, 0x0002 | 0x0004 | 0x0020);
            var arredondar = 2;
            DwmSetWindowAttribute(Janela, 33, ref arredondar, sizeof(int));
        }

        public static void Minimizar() => ShowWindow(Janela, 6);

        public static void Maximizar()
        {
            if (Screen.fullScreenMode == FullScreenMode.FullScreenWindow)
            {
                Screen.SetResolution(Screen.currentResolution.width * 5 / 6, Screen.currentResolution.height * 5 / 6, FullScreenMode.Windowed);
                MDPro3.Config.Set("ScreenMode", "2");
            }
            else
                ShowWindow(Janela, IsZoomed(Janela) ? 9 : 3);
        }

        public static void Arrastar()
        {
            if (Screen.fullScreenMode != FullScreenMode.Windowed)
                return;
            ReleaseCapture();
            SendMessage(Janela, 0x00A1, (IntPtr)2, IntPtr.Zero);
        }
#else
        public static bool CapsLock => false;
        public static bool MovimentoReduzido => false;
        public static void AjustarBorda() { }
        public static void Minimizar() => Debug.Log("[Home] janela: minimizar");
        public static void Maximizar() => Debug.Log("[Home] janela: maximizar");
        public static void Arrastar() => Debug.Log("[Home] janela: arrastar");
#endif
    }
}
