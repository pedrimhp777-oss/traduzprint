using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;

namespace TraduzPrint;

/// <summary>
/// Desenha a tela congelada escurecida e, por cima, a mesma tela nitida recortada
/// na area da selecao.
///
/// A tela nitida e' a mesma imagem ja carregada no cartao de video: cada quadro e'
/// um desenho recortado em GPU (PushClip + DrawImage), nao um recorte em CPU. E' a
/// razao de o C# nao perder quadro em selecao grande.
/// </summary>
internal sealed class Selecao : FrameworkElement
{
    private const double LadoAlca = 5;

    private ImageSource _claro;
    private readonly ImageSource _escuro;
    private Rect _area = Rect.Empty;
    private bool _marcada;

    private static readonly Pen Borda = CriarPen(220, 255, 255, 255, 1);
    private static readonly Pen BordaEscura = CriarPen(90, 0, 0, 0, 1);
    private static readonly Pen ContornoAlca = CriarPen(200, 0, 0, 0, 1);
    private static readonly Brush PincelAlca = CriarPincel();

    /// <summary>Tempo somado de OnRender, em ms, para o teste de quadros.</summary>
    public static double SomaMs;

    /// <summary>Quantos quadros foram desenhados, para o teste de quadros.</summary>
    public static int Contagem;

    public Selecao(ImageSource claro, ImageSource escuro)
    {
        _claro = claro;
        _escuro = escuro;
        SnapsToDevicePixels = true;
    }

    public Rect Area
    {
        get => _area;
        set
        {
            if (_area == value)
                return;
            _area = value;
            InvalidateVisual();
        }
    }

    /// <summary>
    /// A imagem nitida do buraco. Trocar por uma com a traducao escrita no lugar
    /// e' o que faz o "Traduzir / Original" — nada mais muda na tela.
    /// </summary>
    public ImageSource Claro
    {
        get => _claro;
        set
        {
            if (ReferenceEquals(_claro, value))
                return;
            _claro = value;
            InvalidateVisual();
        }
    }

    /// <summary>Depois de marcada, a area mostra as alcas de redimensionar.</summary>
    public bool Marcada
    {
        get => _marcada;
        set
        {
            if (_marcada == value)
                return;
            _marcada = value;
            InvalidateVisual();
        }
    }

    private static Pen CriarPen(byte alfa, byte r, byte g, byte b, double espessura)
    {
        var caneta = new Pen(new SolidColorBrush(Color.FromArgb(alfa, r, g, b)), espessura);
        caneta.Freeze();
        return caneta;
    }

    private static Brush CriarPincel()
    {
        var pincel = new SolidColorBrush(Color.FromRgb(255, 255, 255));
        pincel.Freeze();
        return pincel;
    }

    protected override void OnRender(DrawingContext dc)
    {
        long inicio = Stopwatch.GetTimestamp();

        var tela = new Rect(0, 0, ActualWidth, ActualHeight);
        dc.DrawImage(_escuro, tela);

        if (_area.Width >= 1 && _area.Height >= 1)
        {
            dc.PushClip(new RectangleGeometry(_area));
            dc.DrawImage(_claro, tela);
            dc.Pop();

            var borda = Rect.Inflate(_area, 0.5, 0.5);
            dc.DrawRectangle(null, BordaEscura, Rect.Inflate(borda, 0.5, 0.5));
            dc.DrawRectangle(null, Borda, borda);

            if (_marcada)
            {
                foreach (var ponto in Alcancas(_area))
                {
                    var alca = new Rect(ponto.X - LadoAlca / 2, ponto.Y - LadoAlca / 2, LadoAlca, LadoAlca);
                    dc.DrawRectangle(PincelAlca, ContornoAlca, alca);
                }
            }
        }

        SomaMs += (Stopwatch.GetTimestamp() - inicio) * 1000.0 / Stopwatch.Frequency;
        Contagem++;
    }

    /// <summary>Os oito pontos de pega: quatro cantos e quatro meios de lado.</summary>
    private static Point[] Alcancas(Rect r) => new[]
    {
        r.TopLeft, r.TopRight, r.BottomLeft, r.BottomRight,
        new Point(r.Left + r.Width / 2, r.Top),
        new Point(r.Left + r.Width / 2, r.Bottom),
        new Point(r.Left, r.Top + r.Height / 2),
        new Point(r.Right, r.Top + r.Height / 2),
    };
}
