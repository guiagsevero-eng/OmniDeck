using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace OmniDeck.Entrega
{
    /// <summary>Uso: Captura fonte pasta-vazia pasta-das-imagens. Nao cria atalho nem abre o jogo.</summary>
    static class Captura
    {
        [STAThread]
        static int Main(string[] a)
        {
            Fonte.Freio = 250;
            Programa.Registra = false;
            var app = new Application();
            var j = new Janela(new Fonte(a[0]), null, false) { WindowStartupLocation = WindowStartupLocation.Manual, Left = -9000, Top = 0, ShowInTaskbar = false, ShowActivated = false };
            var palco = (Canvas)j.FindName("palco");
            T Peca<T>(string nome) where T : class => (T)j.FindName(nome);
            void Foto(string nome)
            {
                var b = new RenderTargetBitmap(1180, 700, 96, 96, PixelFormats.Pbgra32);
                b.Render(palco);
                var p = new PngBitmapEncoder { Frames = { BitmapFrame.Create(b) } };
                using (var f = File.Create(Path.Combine(a[2], nome + ".png")))
                    p.Save(f);
            }
            void Clicar(string nome) => Peca<Button>(nome).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            j.Loaded += async (s, e) =>
            {
                try
                {
                    j.Comecar();
                    await Task.Delay(2500);
                    Foto("1_convite");
                    Peca<TextBox>("campo").Text = a[1];
                    Peca<CheckBox>("atalho").IsChecked = false;
                    Peca<CheckBox>("abrir").IsChecked = false;
                    Clicar("principal");
                    await Task.Delay(1500);
                    Foto("2_comeco");
                    await Task.Delay(3500);
                    Foto("3_meio");
                    Clicar("segundo");
                    await Task.Delay(1500);
                    Foto("4_parou");
                    var antes = Peca<TextBlock>("porcento").Text;
                    Clicar("principal");
                    await Task.Delay(1500);
                    Console.WriteLine("parou em " + antes + ", voltou em " + Peca<TextBlock>("porcento").Text);
                    for (var i = 0; i < 80 && Peca<TextBlock>("titulo").Text == "Baixando o OmniDeck"; i++)
                        await Task.Delay(500);
                    await Task.Delay(700);
                    Foto("5_pronto");
                    Console.WriteLine("fim: " + Peca<TextBlock>("titulo").Text + " | " + Peca<TextBlock>("contagem").Text + " | " + Peca<TextBlock>("aviso").Text);
                }
                catch (Exception x) { Console.WriteLine("ERRO " + x); }
                j.Close();
            };
            app.Run(j);
            return 0;
        }
    }
}
