using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;

namespace OmniDeck.Entrega
{
    /// <summary>
    /// Instala, ou atualiza e abre o jogo. O arco fecha com o download, cada parte do jogo tem a sua barra,
    /// e a carta do meio vira para mostrar a arte que acabou de chegar.
    /// </summary>
    public partial class Janela : Window
    {
        sealed class Parte
        {
            public string Nome;
            public Func<string, bool> Tem;
            public long Total, Feito;
            public int Arquivos, Prontos;
            public FrameworkElement Barra;
            public TextBlock Texto;
            public bool Fechada;
        }

        const double LarguraDaBarra = 385;
        const int LinhasGuardadas = 5000;
        const string Artes = "Picture/Art/";

        readonly Fonte fonte;
        readonly bool instalar;
        bool reparar, medido;
        string pasta;
        CancellationTokenSource parar;
        Action aoClicar, aoSegundo;
        Motor motor;

        // A ultima regra pega o que sobrou.
        readonly List<Parte> partes = new List<Parte>
        {
            new Parte { Nome = "Campos, monstros e efeitos 3D", Tem = c => c.StartsWith("OmniDeck_Data/StandaloneWindows64/", StringComparison.OrdinalIgnoreCase) },
            new Parte { Nome = "Artes das cartas", Tem = c => c.StartsWith("Picture/", StringComparison.OrdinalIgnoreCase) },
            new Parte { Nome = "Entradas e visuais extras", Tem = c => c.StartsWith("Cosmetics/", StringComparison.OrdinalIgnoreCase) },
            new Parte { Nome = "Cartas, regras e textos", Tem = c => c.StartsWith("Data/", StringComparison.OrdinalIgnoreCase) || c.StartsWith("Expansions/", StringComparison.OrdinalIgnoreCase) || c.StartsWith("Puzzle/", StringComparison.OrdinalIgnoreCase) },
            new Parte { Nome = "O jogo", Tem = c => true }
        };
        readonly ConcurrentDictionary<Arquivo, Parte> deQuem = new ConcurrentDictionary<Arquivo, Parte>();
        readonly ConcurrentQueue<string> chegaram = new ConcurrentQueue<string>();
        readonly ObservableCollection<string> linhas = new ObservableCollection<string>();
        readonly Dictionary<string, string> nomes = new Dictionary<string, string>();
        readonly Queue<(double quando, long quanto)> medidas = new Queue<(double, long)>();
        readonly System.Diagnostics.Stopwatch relogio = System.Diagnostics.Stopwatch.StartNew();
        string novaArte, agora;
        volatile string fase = "";
        double daFase = -1, ultimaArte = -10;
        bool baixando;

        public Janela(Fonte fonte, string pastaInstalada, bool reparar)
        {
            this.fonte = fonte;
            this.reparar = reparar;
            instalar = pastaInstalada == null;
            pasta = pastaInstalada ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "OmniDeck");
            InitializeComponent();
            var raiz = new Uri("pack://application:,,,/");
            FontFamily = new FontFamily(raiz, "./arte/#Noto Sans Regular");
            porcento.FontFamily = new FontFamily(raiz, "./arte/#Saira Expanded ExtraBold Italic");
            (porcento.FontStyle, porcento.FontWeight, porcento.FontStretch) = (FontStyles.Italic, FontWeights.ExtraBold, FontStretches.Expanded);
            foreach (var t in new[] { titulo, pesoDownload, pesoDisco, livre })
                (t.FontFamily, t.FontWeight) = (new FontFamily(raiz, "./arte/#Noto Sans SemiBold"), FontWeights.SemiBold);
            Title = instalar ? "Instalar OmniDeck" : "OmniDeck";
            using (var i = System.Drawing.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location))
                Icon = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(i.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());

            // Em tela pequena a janela encolhe inteira.
            var cabe = Math.Min(1, Math.Min(SystemParameters.WorkArea.Width / 1200, SystemParameters.WorkArea.Height / 720));
            (Width, Height) = (1180 * cabe, 700 * cabe);

            lista.ItemsSource = linhas;
            campo.Text = pasta;
            campo.TextChanged += (s, e) => MostrarLivre();
            escolher.Click += (s, e) => Escolher();
            Discos();
            principal.Click += (s, e) => aoClicar?.Invoke();
            segundo.Click += (s, e) => aoSegundo?.Invoke();
            fechar.Click += (s, e) => Close();
            minimizar.Click += (s, e) => WindowState = WindowState.Minimized;
            MouseLeftButtonDown += (s, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
            Closing += (s, e) => { parar?.Cancel(); Acordado(false); };
            foreach (var p in partes)
                Desenhar(p);
            Animar();
            var tique = new DispatcherTimer(TimeSpan.FromMilliseconds(100), DispatcherPriority.Background, (s, e) => Pintar(), Dispatcher);
            tique.Start();
            Task.Run((Action)LerNomes);
        }

        public void Comecar()
        {
            if (instalar)
                Convidar();
            else
                Atualizar();
        }

        // ---------------------------------------------------------------- cena

        void Animar()
        {
            if (!SystemParameters.ClientAreaAnimation)
                return; // o Windows esta com as animacoes desligadas
            ((RotateTransform)circulo.RenderTransform).BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, 360, TimeSpan.FromSeconds(120)) { RepeatBehavior = RepeatBehavior.Forever });
            ((TranslateTransform)((TransformGroup)carta.RenderTransform).Children[1]).BeginAnimation(TranslateTransform.YProperty,
                new DoubleAnimation(-6, 6, TimeSpan.FromSeconds(2.6)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } });
            var ponto = new BitmapImage(new Uri("pack://application:,,,/arte/particula.png"));
            var acaso = new Random(7);
            for (var i = 0; i < 22; i++)
            {
                var lado = 8 + acaso.NextDouble() * 18;
                var f = new Image { Source = ponto, Width = lado, Height = lado, Opacity = 0 };
                Canvas.SetLeft(f, 90 + acaso.NextDouble() * 490);
                faiscas.Children.Add(f);
                var dura = TimeSpan.FromSeconds(5 + acaso.NextDouble() * 6);
                var comeca = TimeSpan.FromSeconds(-acaso.NextDouble() * 10);
                f.BeginAnimation(Canvas.TopProperty, new DoubleAnimation(540, 60 + acaso.NextDouble() * 200, dura) { BeginTime = comeca, RepeatBehavior = RepeatBehavior.Forever });
                f.BeginAnimation(OpacityProperty, new DoubleAnimationUsingKeyFrames { Duration = dura, BeginTime = comeca, RepeatBehavior = RepeatBehavior.Forever,
                    KeyFrames = { new LinearDoubleKeyFrame(0, KeyTime.FromPercent(0)), new LinearDoubleKeyFrame(0.7, KeyTime.FromPercent(0.3)), new LinearDoubleKeyFrame(0, KeyTime.FromPercent(1)) } });
            }
        }

        void Arco(double parte)
        {
            const double cx = 335, cy = 292, r = 225;
            parte = Math.Max(0, Math.Min(0.9999, parte));
            if (parte <= 0.001)
            {
                arco.Data = null;
                return;
            }
            var a = parte * Math.PI * 2;
            var fim = new Point(cx + Math.Sin(a) * r, cy - Math.Cos(a) * r);
            var figura = new PathFigure { StartPoint = new Point(cx, cy - r) };
            figura.Segments.Add(new ArcSegment(fim, new Size(r, r), 0, parte > 0.5, SweepDirection.Clockwise, true));
            arco.Data = new PathGeometry(new[] { figura });
        }

        void VirarCarta(string arquivo)
        {
            BitmapImage arte;
            try
            {
                arte = new BitmapImage();
                using (var s = new FileStream(arquivo, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    arte.BeginInit();
                    arte.CacheOption = BitmapCacheOption.OnLoad;
                    arte.DecodePixelWidth = 472;
                    arte.StreamSource = s;
                    arte.EndInit();
                }
            }
            catch (Exception)
            {
                return; // so enfeite: uma arte que nao abre nao atrapalha a instalacao
            }
            nomes.TryGetValue(Path.GetFileNameWithoutExtension(arquivo), out var nome);
            var escalaDoQuadro = (ScaleTransform)quadro.RenderTransform;
            var fecha = new DoubleAnimation(0, TimeSpan.FromMilliseconds(150));
            void Trocar()
            {
                carta.Visibility = Visibility.Hidden;
                quadro.Visibility = Visibility.Visible;
                quadro.Background = new ImageBrush(arte) { Stretch = Stretch.UniformToFill };
                legenda.Text = nome ?? "";
                escalaDoQuadro.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)) { EasingFunction = new BackEase { Amplitude = 0.3, EasingMode = EasingMode.EaseOut } });
            }
            if (!SystemParameters.ClientAreaAnimation)
            {
                Trocar();
                escalaDoQuadro.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                return;
            }
            fecha.Completed += (s, e) => Trocar();
            escalaDoQuadro.BeginAnimation(ScaleTransform.ScaleXProperty, fecha);
        }

        void CartaFechada()
        {
            quadro.Visibility = Visibility.Hidden;
            carta.Visibility = Visibility.Visible;
            legenda.Text = "";
        }

        void Desenhar(Parte p)
        {
            var nome = new TextBlock { Text = p.Nome };
            p.Texto = new TextBlock { HorizontalAlignment = HorizontalAlignment.Right, Foreground = Pincel("#a9c3e6"), FontSize = 13.5 };
            var topo = new Grid { Margin = new Thickness(0, 5, 0, 4) };
            topo.Children.Add(nome);
            topo.Children.Add(p.Texto);
            p.Barra = new Border { Background = (Brush)FindResource("Energia"), CornerRadius = new CornerRadius(3), HorizontalAlignment = HorizontalAlignment.Left, Width = 0 };
            barras.Children.Add(topo);
            barras.Children.Add(new Border { Height = 6, CornerRadius = new CornerRadius(3), Background = Pincel("#142440"), Child = p.Barra });
        }

        static Brush Pincel(string cor) => (Brush)new BrushConverter().ConvertFromString(cor);

        void LerNomes()
        {
            var lidos = new List<string>();
            using (var s = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("nomes"))
            using (var gz = new GZipStream(s, CompressionMode.Decompress))
            using (var texto = new StreamReader(gz))
                while (texto.ReadLine() is string l)
                    lidos.Add(l);
            Dispatcher.BeginInvoke((Action)(() => { foreach (var c in lidos.Select(l => l.Split('\t'))) nomes[c[0]] = c[1]; }));
        }

        // ---------------------------------------------------------------- andamento

        void Ligar(Motor m)
        {
            m.Progresso = (texto, parte) => (fase, daFase) = (texto, parte);
            m.Escolheu = arquivos =>
            {
                foreach (var a in arquivos)
                {
                    var p = partes.First(x => x.Tem(a.Caminho));
                    deQuem[a] = p;
                    p.Total += a.Tamanho;
                    p.Arquivos++;
                }
                baixando = true;
            };
            m.Comecou = a => agora = a.Caminho;
            m.Recebeu = (a, n) => Interlocked.Add(ref deQuem[a].Feito, n);
            m.Completou = (a, onde) =>
            {
                Interlocked.Increment(ref deQuem[a].Prontos);
                chegaram.Enqueue(a.Caminho);
                if (a.Caminho.StartsWith(Artes, StringComparison.OrdinalIgnoreCase))
                    novaArte = onde;
            };
        }

        void Zerar()
        {
            deQuem.Clear();
            medidas.Clear();
            linhas.Clear();
            while (chegaram.TryDequeue(out _)) { }
            foreach (var p in partes)
                (p.Total, p.Feito, p.Arquivos, p.Prontos, p.Fechada) = (0, 0, 0, 0, false);
            (baixando, fase, daFase, novaArte, agora) = (false, "", -1, null, null);
        }

        // "Dragao Branco de Olhos Azuis" diz mais que "89631139.jpg".
        string Contar(string caminho)
        {
            if (caminho.StartsWith("Picture/", StringComparison.OrdinalIgnoreCase) && nomes.TryGetValue(Path.GetFileNameWithoutExtension(caminho), out var nome))
                return nome + (caminho.StartsWith(Artes, StringComparison.OrdinalIgnoreCase) ? "" : " · " + caminho.Split('/')[1]);
            return caminho.Replace("OmniDeck_Data/StandaloneWindows64/", "");
        }

        void Pintar()
        {
            if (motor == null || !IsLoaded)
                return;
            if (!baixando)
            {
                if (fase.Length > 0)
                    linha.Text = fase;
                return;
            }
            andamento.Visibility = Visibility.Visible;
            long feito = motor.Baixado, total = motor.ABaixar;
            var tudoAqui = total == 0 || feito >= total;
            var parte = total == 0 ? 1 : Math.Min(1, feito / (double)total);
            Arco(parte);
            porcento.Text = Math.Floor(parte * 100) + "%";
            (tarefa.ProgressState, tarefa.ProgressValue) = (TaskbarItemProgressState.Normal, parte);

            // Velocidade dos ultimos 8 segundos.
            var t = relogio.Elapsed.TotalSeconds;
            medidas.Enqueue((t, feito));
            while (medidas.Count > 2 && t - medidas.Peek().quando > 8)
                medidas.Dequeue();
            var passou = t - medidas.Peek().quando;
            var porSegundo = passou > 1 ? (feito - medidas.Peek().quanto) / passou : 0;
            if (tudoAqui)
                linha.Text = fase.StartsWith("Baixando") ? "Conferindo o que chegou…" : fase + (daFase >= 0 ? $" {Math.Floor(daFase * 100)}%" : "");
            else if (fase.StartsWith("Sem internet"))
                linha.Text = fase;
            else
                linha.Text = $"{Motor.Tamanho(feito)} de {Motor.Tamanho(total)}" + (porSegundo > 100 * 1024 ? $" · {Motor.Tamanho((long)porSegundo)}/s · faltam {Motor.Tempo(TimeSpan.FromSeconds((total - feito) / porSegundo))}" : "");

            foreach (var p in partes)
            {
                if (p.Fechada)
                    continue;
                var quanto = p.Arquivos == 0 ? 1 : p.Total == 0 ? p.Prontos / (double)p.Arquivos : Math.Min(1, Interlocked.Read(ref p.Feito) / (double)p.Total);
                p.Barra.Width = LarguraDaBarra * quanto;
                p.Fechada = p.Prontos >= p.Arquivos;
                p.Texto.Text = p.Arquivos == 0 ? "sem mudanças" : p.Fechada ? $"✓ {Motor.Tamanho(p.Total)}" : $"{p.Prontos:N0} de {p.Arquivos:N0} arquivos";
                if (p.Fechada)
                    p.Texto.Foreground = Pincel("#3fe08a");
            }

            // A lista acompanha o fim, a nao ser que o jogador esteja olhando para tras.
            var rolagem = Achar<ScrollViewer>(lista);
            var noFim = rolagem == null || rolagem.VerticalOffset >= rolagem.ScrollableHeight - 2;
            for (var i = 0; i < 400 && chegaram.TryDequeue(out var c); i++)
                linhas.Add("✓ " + Contar(c));
            while (linhas.Count > LinhasGuardadas)
                linhas.RemoveAt(0);
            if (noFim && linhas.Count > 0)
                lista.ScrollIntoView(linhas[linhas.Count - 1]);
            var agora_ = agora;
            contagem.Text = tudoAqui ? $"{partes.Sum(p => p.Prontos):N0} arquivos prontos" : agora_ == null ? "" : "Baixando agora: " + Contar(agora_);
            contagem.TextTrimming = TextTrimming.CharacterEllipsis;

            if (novaArte != null && t - ultimaArte > 1.6)
            {
                ultimaArte = t;
                VirarCarta(Interlocked.Exchange(ref novaArte, null));
            }
        }

        static T Achar<T>(DependencyObject de) where T : DependencyObject
        {
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(de); i++)
            {
                var f = VisualTreeHelper.GetChild(de, i);
                if (f is T achado || (achado = Achar<T>(f)) != null)
                    return achado;
            }
            return null;
        }

        void Botoes(string um, Action fazer, string dois, Action outro)
        {
            principal.Visibility = um == null ? Visibility.Collapsed : Visibility.Visible;
            principal.Content = um;
            aoClicar = fazer;
            segundo.Visibility = dois == null ? Visibility.Collapsed : Visibility.Visible;
            segundo.Content = dois;
            aoSegundo = outro;
        }

        [DllImport("kernel32.dll")]
        static extern uint SetThreadExecutionState(uint estado);

        // Sem isto o computador dorme no meio de um download longo.
        static void Acordado(bool sim) => SetThreadExecutionState(sim ? 0x80000001 : 0x80000000);

        // ---------------------------------------------------------------- instalar

        void Escolher()
        {
            using (var d = new System.Windows.Forms.FolderBrowserDialog { Description = "Onde instalar o OmniDeck", SelectedPath = Directory.Exists(campo.Text) ? campo.Text : "" })
                if (d.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                    Usar(d.SelectedPath.TrimEnd('\\').EndsWith("OmniDeck", StringComparison.OrdinalIgnoreCase) ? d.SelectedPath : Path.Combine(d.SelectedPath, "OmniDeck"));
        }

        void Usar(string escolhida)
        {
            aviso.Text = "";
            try
            {
                campo.Text = Programa.Sugerir(escolhida);
            }
            catch (Exception e)
            {
                aviso.Text = Programa.Explicar(e);
            }
        }

        // Com mais de um disco, trocar entre eles e um clique.
        void Discos()
        {
            var padrao = pasta;
            var fixos = DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady).ToList();
            if (fixos.Count < 2)
                return;
            foreach (var d in fixos)
            {
                var letra = d.Name;
                var b = new System.Windows.Controls.Button { Content = "Disco " + letra.TrimEnd('\\'), Height = 38, FontSize = 15, Margin = new Thickness(0, 0, 10, 8), Padding = new Thickness(14, 0, 14, 0) };
                b.Click += (s, e) => Usar(letra.Equals(Path.GetPathRoot(padrao), StringComparison.OrdinalIgnoreCase) ? padrao : letra);
                discos.Children.Add(b);
            }
        }

        void MostrarLivre()
        {
            try
            {
                livre.Text = Motor.Tamanho(new DriveInfo(Path.GetPathRoot(campo.Text)).AvailableFreeSpace);
            }
            catch (Exception)
            {
                livre.Text = "…"; // caminho ainda sendo escrito
            }
        }

        void Convidar()
        {
            titulo.Text = "Instalar o OmniDeck";
            linha.Text = "As próximas versões chegam sozinhas quando você abrir o jogo.";
            convite.Visibility = Visibility.Visible;
            andamento.Visibility = Visibility.Collapsed;
            MostrarLivre();
            Botoes("Instalar", Instalar, "Fechar", Close);
            Medir();
        }

        async void Medir()
        {
            if (medido)
                return;
            try
            {
                var m = new Motor(pasta, fonte, Programa.ChavePublica);
                var (download, disco, _) = await Task.Run(() => m.Medir(m.Consultar(15000)));
                (pesoDownload.Text, pesoDisco.Text) = (Motor.Tamanho(download), Motor.Tamanho(disco));
                medido = true;
            }
            catch (Exception e)
            {
                aviso.Text = Programa.Explicar(e);
            }
        }

        async void Instalar()
        {
            aviso.Text = "";
            try
            {
                pasta = Programa.Sugerir(campo.Text);
                if (!pasta.Equals(campo.Text.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    campo.Text = pasta;
                    Dizer("Esse lugar já tem arquivos. Separei uma pasta nova: confira abaixo e clique em Instalar.", true);
                    return;
                }
                Programa.Aceitar(pasta);
            }
            catch (Exception e)
            {
                aviso.Text = Programa.Explicar(e);
                return;
            }
            convite.Visibility = Visibility.Collapsed;
            titulo.Text = "Baixando o OmniDeck";
            Botoes(null, null, "Parar", () => parar?.Cancel());
            if (await Rodar(true))
            {
                try
                {
                    Programa.Registrar(pasta, atalho.IsChecked == true);
                    Dizer("Abra sempre pelo atalho do OmniDeck: é ele que procura versões novas.", false);
                }
                catch (Exception e)
                {
                    Programa.Anotar(pasta, "atalho: " + e.Message);
                    linha.Text = "O Windows não deixou criar os atalhos. Abra o " + Motor.Atualizador + " na pasta do jogo.";
                }
                titulo.Text = "Tudo pronto!";
                Arco(1);
                porcento.Text = "100%";
                Botoes("Jogar", Jogar, "Fechar", Close);
                if (abrir.IsChecked == true)
                {
                    await Task.Delay(1800);
                    if (IsVisible)
                        Jogar();
                }
            }
            else if (IsVisible)
            {
                titulo.Text = "A instalação parou";
                Botoes("Continuar", Instalar, "Fechar", Close);
            }
        }

        // ---------------------------------------------------------------- atualizar e abrir

        async void Atualizar()
        {
            convite.Visibility = Visibility.Collapsed;
            aviso.Text = "";
            titulo.Text = "Preparando o OmniDeck";
            linha.Text = "Procurando atualização…";
            Botoes(null, null, "Cancelar", () => parar?.Cancel());
            if (Motor.JogoAberto(pasta))
            {
                titulo.Text = "O OmniDeck já está aberto";
                linha.Text = "";
                Botoes("Fechar", Close, null, null);
                return;
            }
            if (await Rodar(false))
                Jogar();
            else if (IsVisible)
            {
                titulo.Text = "A atualização não terminou";
                // Com a troca pela metade o jogo nao pode abrir; nos outros casos a versao de antes esta inteira.
                var inteiro = !File.Exists(Path.Combine(pasta, Motor.PastaPropria, "trocar"));
                Botoes("Tentar de novo", Atualizar, inteiro ? "Jogar assim" : "Fechar", inteiro ? (Action)Jogar : Close);
            }
        }

        void Jogar()
        {
            try
            {
                Programa.AbrirJogo(pasta);
                Close();
            }
            catch (Exception e)
            {
                titulo.Text = "Não foi possível abrir o jogo";
                Dizer(Programa.Explicar(e), true);
                reparar = true;
                Botoes("Reparar", Atualizar, "Fechar", Close);
            }
        }

        void Dizer(string texto, bool alerta)
        {
            linha.Text = texto;
            linha.Foreground = Pincel(alerta ? "#ffc24a" : "#a9c3e6");
        }

        /// <summary>Verdadeiro quando a pasta tem um jogo inteiro para abrir.</summary>
        async Task<bool> Rodar(bool precisaDeRede)
        {
            parar = new CancellationTokenSource();
            var sinal = parar.Token;
            Zerar();
            CartaFechada();
            Dizer("Preparando…", false);
            motor = new Motor(pasta, fonte, Programa.ChavePublica);
            Ligar(motor);
            Acordado(true);
            var certo = false;
            var dito = "";
            try
            {
                await Task.Run(() =>
                {
                    motor.TerminarTroca();
                    Aviso novo;
                    try
                    {
                        novo = motor.Consultar(precisaDeRede ? 15000 : 6000);
                    }
                    catch (Exception e) when (!precisaDeRede && !reparar)
                    {
                        // Sem internet ou servidor fora do ar: joga a versao que tem.
                        Programa.Anotar(pasta, "consulta: " + e.GetType().Name + " " + e.Message);
                        return;
                    }
                    sinal.ThrowIfCancellationRequested();
                    var tem = motor.Atual()?.Versao ?? 0;
                    if (novo.Versao > tem || reparar && novo.Versao == tem)
                    {
                        if (tem > 0)
                            Dispatcher.BeginInvoke((Action)(() => titulo.Text = reparar ? "Consertando o OmniDeck" : "Atualizando o OmniDeck"));
                        motor.Atualizar(novo, reparar, sinal);
                        Programa.Anotar(pasta, $"versao {tem} para {novo.Versao}");
                    }
                });
                reparar = false;
                Pintar();
                return certo = true;
            }
            catch (OperationCanceledException)
            {
                dito = "O que já foi baixado fica guardado. Você pode continuar quando quiser.";
                return false;
            }
            catch (Exception e)
            {
                Programa.Anotar(pasta, "ERRO " + e.GetType().Name + ": " + e.Message);
                dito = Programa.Explicar(e);
                return false;
            }
            finally
            {
                motor = null;
                Dizer(dito, true);
                contagem.Text = certo ? contagem.Text : "";
                tarefa.ProgressState = certo ? TaskbarItemProgressState.None : TaskbarItemProgressState.Paused;
                Acordado(false);
            }
        }

    }
}
