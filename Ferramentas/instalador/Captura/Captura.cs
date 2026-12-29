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
                    string Campo() => Peca<TextBox>("campo").Text;
                    foreach (var b in ((Panel)j.FindName("discos")).Children)
                        if (b != Peca<Button>("escolher"))
                        {
                            ((Button)b).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                            Console.WriteLine(((Button)b).Content + " -> " + Campo());
                        }
                    // Pasta de outra coisa: propoe um nome livre e espera confirmar.
                    var ocupada = Path.Combine(a[2], "ocupada", "OmniDeck");
                    Directory.CreateDirectory(ocupada);
                    File.WriteAllText(Path.Combine(ocupada, "foto.txt"), "x");
                    foreach (var escrita in new[] { ocupada, Path.GetDirectoryName(ocupada), "D:\\", "D:" })
                    {
                        Peca<TextBox>("campo").Text = escrita;
                        Clicar("principal");
                        Console.WriteLine(escrita + " -> " + Campo() + " | " + Peca<TextBlock>("titulo").Text + " | " + Peca<TextBlock>("linha").Text);
                    }
                    await Task.Delay(300);
                    Foto("1_disco_d");
                    Directory.Delete(Path.GetDirectoryName(ocupada), true);
                    Peca<TextBox>("campo").Text = a[1];
                    Peca<CheckBox>("atalho").IsChecked = false;
                    Peca<CheckBox>("abrir").IsChecked = false;
                    Clicar("principal");
                    // Pela internet a consulta e a preparacao das pastas demoram mais que com arquivos locais.
                    for (var i = 0; i < 140 && (Peca<TextBlock>("porcento").Text is "" or "0%"); i++)
                        await Task.Delay(500);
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
                    for (var i = 0; i < int.Parse(a.Length > 3 ? a[3] : "80") && Peca<TextBlock>("titulo").Text == "Baixando o OmniDeck"; i++)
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
