using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace TraduzPrint;

/// <summary>
/// Janela unica do editor: tela congelada, veu escuro, buraco nitido que segue o
/// mouse, alcas para redimensionar e a barra de ferramentas.
///
/// Ainda nao traduz — esta fase entrega captura, recorte, copiar e salvar com o
/// mesmo comportamento da versao Python.
/// </summary>
internal sealed class JanelaCaptura : Window
{
    private enum Estado { Esperando, Arrastando, Marcada, Movendo, Redimensionando }

    private const byte Escurecimento = 140;      // 0 = cru, 255 = preto
    private const double Pega = 6;               // distancia para agarrar a borda
    private const double Minimo = 8;             // menor selecao aceita

    private readonly Selecao _selecao;
    private readonly Barra _barra;
    private readonly Canvas _camada;
    private readonly Border _toast;
    private readonly TextBlock _toastTexto;
    private readonly DispatcherTimer _toastRelogio;
    private readonly BitmapSource _tela;
    private readonly double _escala;             // pixel fisico por DIP
    private readonly bool _bench;
    private readonly string? _salvarTeste;

    private Estado _estado = Estado.Esperando;
    private Point _origem;
    private Vector _deslocamento;
    private Point _ancora;
    private bool _pegaEsquerda, _pegaDireita, _pegaCima, _pegaBaixo;

    private BitmapSource? _traduzido;            // tela congelada com a traducao escrita
    private List<Linha>? _linhas;                // o que foi lido, para o botao Texto
    private bool _mostrandoTraduzido;
    private bool _ocupado;

    public JanelaCaptura(bool bench = false, string? salvarTeste = null, string? editorTeste = null,
                         bool autoTeste = false)
    {
        _bench = bench;
        _salvarTeste = salvarTeste;

        // tela de teste: o PNG entra no lugar da captura, com a area ja' marcada
        var telaTeste = editorTeste is null ? null : Bancada.Carregar(editorTeste);
        _tela = telaTeste ?? Tela.Capturar();

        if (telaTeste is not null)
        {
            // no teste a imagem entra 1:1 com o DIP: nem escala, nem tela do sistema
            Width = telaTeste.PixelWidth;
            Height = telaTeste.PixelHeight;
            _escala = 1;
        }
        else
        {
            Width = SystemParameters.PrimaryScreenWidth;
            Height = SystemParameters.PrimaryScreenHeight;
            _escala = _tela.PixelWidth / Width;
        }

        _selecao = new Selecao(_tela, Tela.Escurecer(_tela, Escurecimento));
        _barra = new Barra { Visibility = Visibility.Collapsed };
        _camada = new Canvas { Background = null, IsHitTestVisible = true };

        // o aviso e' um recado curto que aparece perto da selecao e some sozinho
        _toastTexto = new TextBlock { Foreground = Brushes.White, FontSize = 12 };
        _toast = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(238, 30, 30, 30)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(60, 255, 255, 255)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(12, 7, 12, 7),
            Child = _toastTexto,
            Visibility = Visibility.Collapsed,
        };
        _toastRelogio = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.2) };
        _toastRelogio.Tick += (_, _) =>
        {
            _toastRelogio.Stop();
            _toast.Visibility = Visibility.Collapsed;
        };

        var raiz = new Grid();
        raiz.Children.Add(_selecao);
        raiz.Children.Add(_camada);
        _camada.Children.Add(_barra);
        _camada.Children.Add(_toast);

        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = 0;
        Top = 0;
        Topmost = true;
        ShowInTaskbar = false;
        Background = Brushes.Black;
        Cursor = Cursors.Cross;
        Content = raiz;

        _barra.CopiarPedido += Copiar;
        _barra.SalvarPedido += Salvar;
        _barra.TraduzirPedido += Traduzir;
        _barra.TextoPedido += CopiarTexto;
        _barra.RefazerPedido += Refazer;
        _barra.FecharPedido += Fechar;

        MouseLeftButtonDown += AoPressionar;
        MouseMove += AoMover;
        MouseLeftButtonUp += AoSoltar;
        MouseRightButtonDown += (_, _) => Fechar();
        PreviewKeyDown += (_, e) =>
        {
            bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
            bool shift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;

            if (e.Key == Key.Escape) { Fechar(); e.Handled = true; }
            else if (e.Key == Key.Return) { Traduzir(); e.Handled = true; }
            else if (ctrl && e.Key == Key.T) { Traduzir(); e.Handled = true; }
            else if (ctrl && shift && e.Key == Key.C) { CopiarTexto(); e.Handled = true; }
            else if (ctrl && e.Key == Key.C) { Copiar(); e.Handled = true; }
            else if (ctrl && shift && e.Key == Key.S) { SalvarRapido(); e.Handled = true; }
            else if (ctrl && e.Key == Key.S) { Salvar(); e.Handled = true; }
        };

        if (_bench)
            Loaded += (_, _) => RodarBench();
        else if (_salvarTeste is not null)
            Loaded += (_, _) => SalvarTeste();

        if (telaTeste is not null)
        {
            Loaded += async (_, _) =>
            {
                _selecao.Area = new Rect(0, 0, telaTeste.PixelWidth, telaTeste.PixelHeight);
                _selecao.Marcada = true;
                _estado = Estado.Marcada;
                MostrarBarra();

                if (!autoTeste)
                    return;

                // teste sem teclado: traduz e salva sozinho, para conferir o resultado
                var relogio = System.Diagnostics.Stopwatch.StartNew();
                bool deu = await TraduzirAsync();
                Log($"editor: traducao {(deu ? "ok" : "vazia")} em {relogio.ElapsedMilliseconds} ms");
                SalvarEm(Path.Combine(Path.GetDirectoryName(editorTeste!) ?? ".",
                                      Path.GetFileNameWithoutExtension(editorTeste!) + "-editor.png"));
            };
        }
    }

    // ------------------------------------------------------------ interacao

    private void Fechar()
    {
        _estado = Estado.Esperando;
        if (IsMouseCaptured)
            ReleaseMouseCapture();
        Close();
    }

    private void AoPressionar(object origem, MouseButtonEventArgs e)
    {
        if (_bench || _barra.IsMouseOver)
            return;

        var ponto = e.GetPosition(this);

        switch (_estado)
        {
            case Estado.Esperando:
                _origem = ponto;
                _estado = Estado.Arrastando;
                CaptureMouse();
                e.Handled = true;
                break;

            case Estado.Marcada:
                var area = _selecao.Area;
                if (!Perto(area, ponto, out _pegaEsquerda, out _pegaDireita, out _pegaCima, out _pegaBaixo))
                {
                    if (area.Contains(ponto))
                    {
                        _deslocamento = ponto - area.TopLeft;
                        _estado = Estado.Movendo;
                    }
                    else
                    {
                        Fechar();                    // clique fora da area encerra
                    }
                }
                else
                {
                    _ancora = new Point(_pegaEsquerda ? area.Right : area.Left,
                                        _pegaCima ? area.Bottom : area.Top);
                    _estado = Estado.Redimensionando;
                }
                if (_estado is Estado.Movendo or Estado.Redimensionando)
                    EsquecerTraducao();      // a traducao e' da area antiga
                CaptureMouse();
                e.Handled = true;
                break;
        }
    }

    private void AoMover(object origem, MouseEventArgs e)
    {
        var ponto = e.GetPosition(this);

        switch (_estado)
        {
            case Estado.Arrastando:
                _selecao.Area = Retangulo(_origem, ponto);
                break;

            case Estado.Movendo:
                var nova = new Rect(
                    Math.Round(Math.Clamp(ponto.X - _deslocamento.X, 0, Width - _selecao.Area.Width)),
                    Math.Round(Math.Clamp(ponto.Y - _deslocamento.Y, 0, Height - _selecao.Area.Height)),
                    _selecao.Area.Width, _selecao.Area.Height);
                _selecao.Area = nova;
                break;

            case Estado.Redimensionando:
                _selecao.Area = Retangulo(_ancora, ponto);
                break;

            case Estado.Marcada:
                Cursor = Perto(_selecao.Area, ponto, out bool esq, out bool dir, out bool cima, out bool baixo)
                    ? CursorDaPega(esq, dir, cima, baixo)
                    : _selecao.Area.Contains(ponto) ? Cursors.SizeAll : Cursors.Cross;
                break;
        }
    }

    private void AoSoltar(object origem, MouseButtonEventArgs e)
    {
        if (_estado is not (Estado.Arrastando or Estado.Movendo or Estado.Redimensionando))
            return;

        if (_estado == Estado.Arrastando)
            _selecao.Area = Retangulo(_origem, e.GetPosition(this));

        bool eraArrasto = _estado == Estado.Arrastando;
        _estado = Estado.Marcada;

        if (IsMouseCaptured)
            ReleaseMouseCapture();

        var area = _selecao.Area;
        if (area.Width < Minimo || area.Height < Minimo)
        {
            if (eraArrasto)                          // clique sem arrastar: recomeca
            {
                _selecao.Area = Rect.Empty;
                _selecao.Marcada = false;
                _estado = Estado.Esperando;
            }
            return;
        }

        _selecao.Marcada = true;
        MostrarBarra();
    }

    private void MostrarBarra()
    {
        _barra.Visibility = Visibility.Visible;
        _barra.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var tamanho = _barra.DesiredSize;
        var area = _selecao.Area;

        double x = Math.Clamp(area.Left, 8, Math.Max(8, Width - tamanho.Width - 8));
        double abaixo = area.Bottom + 10;
        double acima = area.Top - tamanho.Height - 10;
        double y = abaixo + tamanho.Height <= Height - 8 ? abaixo : Math.Max(8, acima);

        Canvas.SetLeft(_barra, Math.Round(x));
        Canvas.SetTop(_barra, Math.Round(y));
    }

    /// <summary>Diz qual beirada o ponto esta pegando, se estiver perto de alguma.</summary>
    private static bool Perto(Rect area, Point p, out bool esquerda, out bool direita,
                              out bool cima, out bool baixo)
    {
        esquerda = direita = cima = baixo = false;
        if (area.IsEmpty)
            return false;

        var folga = Rect.Inflate(area, Pega, Pega);
        if (!folga.Contains(p))
            return false;

        esquerda = Math.Abs(p.X - area.Left) <= Pega;
        direita = Math.Abs(p.X - area.Right) <= Pega;
        cima = Math.Abs(p.Y - area.Top) <= Pega;
        baixo = Math.Abs(p.Y - area.Bottom) <= Pega;
        return esquerda || direita || cima || baixo;
    }

    private static Cursor CursorDaPega(bool esquerda, bool direita, bool cima, bool baixo)
    {
        bool horizontal = esquerda || direita;
        bool vertical = cima || baixo;
        if (horizontal && vertical)
        {
            bool invertido = (esquerda && cima) || (direita && baixo);
            return invertido ? Cursors.SizeNWSE : Cursors.SizeNESW;
        }
        return horizontal ? Cursors.SizeWE : Cursors.SizeNS;
    }

    private static Rect Retangulo(Point a, Point b)
    {
        double x = Math.Min(a.X, b.X), y = Math.Min(a.Y, b.Y);
        double largura = Math.Abs(a.X - b.X), altura = Math.Abs(a.Y - b.Y);
        return new Rect(Math.Round(x), Math.Round(y), Math.Round(largura), Math.Round(altura));
    }

    // -------------------------------------------------------------- recorte

    /// <summary>A selecao em pixels da imagem congelada.</summary>
    private Int32Rect AreaPixels()
    {
        var a = _selecao.Area;
        int x = (int)Math.Round(a.X * _escala);
        int y = (int)Math.Round(a.Y * _escala);
        int largura = (int)Math.Round(a.Width * _escala);
        int altura = (int)Math.Round(a.Height * _escala);

        x = Math.Clamp(x, 0, _tela.PixelWidth - 1);
        y = Math.Clamp(y, 0, _tela.PixelHeight - 1);
        largura = Math.Clamp(largura, 1, _tela.PixelWidth - x);
        altura = Math.Clamp(altura, 1, _tela.PixelHeight - y);
        return new Int32Rect(x, y, largura, altura);
    }

    /// <summary>A imagem que esta' valendo: a traducao, quando ela esta' na tela.</summary>
    private BitmapSource Atual =>
        _mostrandoTraduzido && _traduzido is not null ? _traduzido : _tela;

    /// <summary>Recorte da selecao em pixels da imagem que esta' na tela.</summary>
    private BitmapSource Recorte()
    {
        var recorte = new CroppedBitmap(Atual, AreaPixels());
        recorte.Freeze();
        return recorte;
    }

    private void Copiar()
    {
        try
        {
            Clipboard.SetImage(Recorte());
        }
        catch (Exception exc)
        {
            Aviso("nao consegui copiar: " + exc.Message);
            return;
        }
        Fechar();
    }

    private void Salvar()
    {
        var dialogo = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Salvar print",
            Filter = "PNG (*.png)|*.png|Todos os arquivos (*.*)|*.*",
            DefaultExt = ".png",
            FileName = "print-" + DateTime.Now.ToString("yyyy-MM-dd-HHmmss") + ".png",
        };

        string pasta = Config.PastaSalvar;
        if (Directory.Exists(pasta))
            dialogo.InitialDirectory = pasta;

        Topmost = false;                             // senao o dialogo nasce atras
        bool salvou;
        string? destino;
        try
        {
            salvou = dialogo.ShowDialog(this) == true;
            destino = dialogo.FileName;
        }
        finally
        {
            Topmost = true;
            Activate();
        }

        if (!salvou || string.IsNullOrWhiteSpace(destino))
            return;

        SalvarEm(destino);
    }

    /// <summary>Ctrl+Shift+S: sem dialogo, direto na pasta do ultimo salvamento.</summary>
    private void SalvarRapido()
    {
        string nome = "print-" + DateTime.Now.ToString("yyyy-MM-dd-HHmmss") + ".png";
        SalvarEm(Path.Combine(Config.PastaSalvar, nome));
    }

    private void SalvarEm(string destino)
    {
        var codificador = new PngBitmapEncoder();
        codificador.Frames.Add(BitmapFrame.Create(Recorte()));
        try
        {
            using (var fluxo = File.Create(destino))
                codificador.Save(fluxo);
        }
        catch (Exception exc)
        {
            Aviso("nao consegui salvar: " + exc.Message);
            return;
        }

        // junto da imagem fica o texto lado a lado, que e' o que da' para reaproveitar
        if (_mostrandoTraduzido && _linhas is { Count: > 0 })
        {
            try
            {
                File.WriteAllLines(Path.ChangeExtension(destino, ".txt"),
                    _linhas.Select(l => l.Texto + "\t=>\t" + l.Saida));
            }
            catch
            {
                // o texto e' extra: se nao der, a imagem ja' foi salva
            }
        }

        var onde = Path.GetDirectoryName(destino);
        if (!string.IsNullOrEmpty(onde))
            Config.GravarPastaSalvar(onde);

        Fechar();
    }

    // ------------------------------------------------------------- traducao

    /// <summary>
    /// Le' a selecao, traduz e escreve no lugar do original.
    ///
    /// A primeira vez faz o trabalho todo; depois o botao so' alterna entre a tela
    /// original e a traduzida (traduzir de novo escreveria em cima do que ja' esta').
    /// </summary>
    private async void Traduzir() => await TraduzirAsync();

    private async Task<bool> TraduzirAsync()
    {
        if (_ocupado)
            return false;

        if (_traduzido is not null)
        {
            Mostrar(!_mostrandoTraduzido);
            return true;
        }

        _ocupado = true;
        _barra.Ocupado = true;
        ReposicionarBarra();
        Cursor = Cursors.Wait;

        var relogio = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            var linhas = await LerLinhasAsync();
            long msLeitura = relogio.ElapsedMilliseconds;
            if (!IsLoaded)
                return false;                  // fechou a janela enquanto lia: nao ha' onde escrever
            if (linhas.Count == 0)
            {
                Aviso("nenhum texto nessa area");
                return false;
            }

            // a caixa esticada apaga a sobra do original: se ela passou do que o OCR
            // leu, a linha e' relida inteira para nao perder o fim (a hora depois da data)
            var analises = Pintura.Analisar(_tela, linhas);
            await Bancada.RefinarAsync(_tela, analises);

            var traducoes = await Traducao.TraduzirAsync(linhas.Select(l => l.Texto).ToList(), "en", "pt");
            if (!IsLoaded)
                return false;

            // nenhuma linha veio: nao adianta pintar, e reescrever o ingles seria pior
            if (!traducoes.Algo)
            {
                Aviso("nao consegui traduzir agora. Tente de novo.");
                Log("editor: traducao indisponivel");
                return false;
            }

            for (int i = 0; i < linhas.Count; i++)
            {
                linhas[i].Traduzido = traducoes.Textos[i];
                linhas[i].Traduzida = traducoes.Traduzidas[i];
            }

            if (traducoes.Total < linhas.Count)
                Log($"editor: {traducoes.Total} de {linhas.Count} linhas traduzidas");

            long msTraducao = relogio.ElapsedMilliseconds;
            _linhas = linhas;
            _traduzido = Pintura.Desenhar(_tela, analises);
            Mostrar(true);
            Log($"editor: {linhas.Count} linhas | leitura {msLeitura} ms | " +
                $"traducao {msTraducao - msLeitura} ms | pintura {relogio.ElapsedMilliseconds - msTraducao} ms");
            return true;
        }
        catch (Exception exc)
        {
            Aviso("traducao falhou: " + exc.Message);
            return false;
        }
        finally
        {
            _ocupado = false;
            _barra.Ocupado = false;
            Cursor = Cursors.Cross;
            _barra.MostrandoTraduzido = _mostrandoTraduzido;
            ReposicionarBarra();
        }
    }

    private async Task<List<Linha>> LerLinhasAsync()
    {
        var area = AreaPixels();
        var recorte = new CroppedBitmap(_tela, area);
        var linhas = await Ocr.LerAsync(recorte, "en");

        // o OCR leu o recorte, mas a pintura acontece na tela inteira
        foreach (var linha in linhas)
            linha.Caixa.Offset(area.X, area.Y);
        return linhas;
    }

    private void Mostrar(bool traduzido)
    {
        if (traduzido && _traduzido is null)
            return;

        _mostrandoTraduzido = traduzido;
        _selecao.Claro = traduzido ? _traduzido! : _tela;
        _barra.MostrandoTraduzido = traduzido;
        ReposicionarBarra();
    }

    private void CopiarTexto()
    {
        string texto = _linhas is null
            ? ""
            : string.Join(Environment.NewLine, _linhas.Select(l => l.Saida));

        if (texto.Trim().Length == 0)
        {
            Aviso("nada traduzido ainda");
            return;
        }

        try
        {
            Clipboard.SetText(texto);
        }
        catch (Exception exc)
        {
            Aviso("nao consegui copiar o texto: " + exc.Message);
        }
    }

    /// <summary>Marca de novo, sobre a mesma tela congelada: nada e' capturado outra vez.</summary>
    private void Refazer()
    {
        EsquecerTraducao();
        _selecao.Area = Rect.Empty;
        _selecao.Marcada = false;
        _barra.Visibility = Visibility.Collapsed;
        _estado = Estado.Esperando;
        Cursor = Cursors.Cross;
    }

    private void EsquecerTraducao()
    {
        _traduzido = null;
        _linhas = null;
        _mostrandoTraduzido = false;
        _selecao.Claro = _tela;
        _barra.MostrandoTraduzido = false;
    }

    private void ReposicionarBarra()
    {
        if (_barra.Visibility == Visibility.Visible)
            MostrarBarra();
    }

    /// <summary>Recado curto na tela: o log fica para o depois, o aviso e' para agora.</summary>
    private void Aviso(string texto)
    {
        Log(texto);

        _toastTexto.Text = texto;
        _toast.Visibility = Visibility.Visible;
        _toast.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));

        double largura = _toast.DesiredSize.Width;
        double altura = _toast.DesiredSize.Height;
        var area = _selecao.Area;

        double x = area.IsEmpty || area.Width <= 0 ? (ActualWidth - largura) / 2 : area.Left + (area.Width - largura) / 2;
        double y = area.IsEmpty || area.Height <= 0 ? (ActualHeight - altura) / 2 : area.Bottom + 10;
        if (y + altura > ActualHeight - 8)
            y = Math.Max(8, (area.IsEmpty ? ActualHeight / 2 : area.Top) - altura - 10);

        x = Math.Clamp(x, 8, Math.Max(8, ActualWidth - largura - 8));
        Canvas.SetLeft(_toast, x);
        Canvas.SetTop(_toast, y);

        _toastRelogio.Stop();
        _toastRelogio.Start();
    }

    private static void Log(string texto) => Program.Log(texto);

    // ------------------------------------------------- teste de salvamento

    private void SalvarTeste()
    {
        _selecao.Area = new Rect(200, 150, 500, 300);
        _selecao.Marcada = true;
        SalvarEm(_salvarTeste!);
    }

    // ---------------------------------------------------------------- teste

    /// <summary>
    /// Faz o papel de um mouse automatico: a cada quadro de composicao move um
    /// retangulo e conta quantos quadros couberam no intervalo.
    /// </summary>
    private void RodarBench()
    {
        var relogio = new List<string>();
        var roteiro = new List<(string Nome, Size Tamanho, double Passo)>();

        foreach (var (largura, altura) in new (double, double)[]
                 { (200, 150), (500, 350), (900, 600), (1300, 740) })
            roteiro.Add(("parado " + (int)largura + "x" + (int)altura, new Size(largura, altura), 0));

        roteiro.Add(("movendo 600x400", new Size(600, 400), 1));
        roteiro.Add(("movendo 900x600", new Size(900, 600), 1));
        roteiro.Add(("sacudindo 600x400", new Size(600, 400), -61));

        int fase = 0;
        double x = 40, y = 40, sentido = 1;
        double inicio = 0;
        int quadros = 0;
        var cronometro = System.Diagnostics.Stopwatch.StartNew();

        void Quadro(object? _, EventArgs __)
        {
            if (inicio == 0)
            {
                inicio = cronometro.Elapsed.TotalSeconds;
                Selecao.SomaMs = 0;
                Selecao.Contagem = 0;
                quadros = 0;
            }

            var (nome, tamanho, passo) = roteiro[fase];
            if (passo != 0)
            {
                x += passo * sentido;
                if (x < 0 || x + tamanho.Width > Width)
                {
                    sentido = -sentido;
                    x = Math.Clamp(x, 0, Width - tamanho.Width);
                }
            }

            _selecao.Area = new Rect(Math.Round(x), Math.Round(y), tamanho.Width, tamanho.Height);
            _selecao.InvalidateVisual();
            quadros++;

            double decorrido = cronometro.Elapsed.TotalSeconds - inicio;
            if (decorrido < 1.5)
                return;

            double fps = quadros / decorrido;
            double ms = Selecao.Contagem > 0 ? Selecao.SomaMs / Selecao.Contagem : 0;
            relogio.Add(string.Format("{0,-20} {1,7:0.0} fps   {2,6:0.00} ms/quadro   {3} quadros",
                nome, fps, ms, quadros));

            fase++;
            inicio = 0;
            y = fase % 2 == 0 ? 40 : 60;

            if (fase >= roteiro.Count)
            {
                CompositionTarget.Rendering -= Quadro;
                File.WriteAllLines(Path.Combine(AppContext.BaseDirectory, "bench.log"), relogio);
                Close();
            }
        }

        CompositionTarget.Rendering += Quadro;
    }
}
