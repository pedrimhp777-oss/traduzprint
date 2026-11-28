using System;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace TraduzPrint;

/// <summary>Fotografia da tela: um BitBlt so', direto para um BitmapSource congelado.</summary>
internal static class Tela
{
    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFOHEADER
    {
        public uint biSize;
        public int biWidth;
        public int biHeight;
        public ushort biPlanes;
        public ushort biBitCount;
        public uint biCompression;
        public uint biSizeImage;
        public int biXPelsPerMeter;
        public int biYPelsPerMeter;
        public uint biClrUsed;
        public uint biClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFO
    {
        public BITMAPINFOHEADER bmiHeader;
        public uint bmiColors;
    }

    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int indice);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleBitmap(IntPtr dc, int largura, int altura);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc, IntPtr objeto);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr objeto);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern bool BitBlt(IntPtr destino, int x, int y, int largura, int altura,
        IntPtr origem, int xOrigem, int yOrigem, uint rop);
    [DllImport("gdi32.dll")] private static extern int GetDIBits(IntPtr dc, IntPtr bitmap, uint inicio, uint linhas,
        byte[] bits, ref BITMAPINFO info, uint uso);

    private const int SM_CXSCREEN = 0;
    private const int SM_CYSCREEN = 1;
    private const uint SRCCOPY = 0x00CC0020;

    /// <summary>Resolucao fisica do monitor principal, em pixels.</summary>
    public static (int Largura, int Altura) Resolucao() =>
        (GetSystemMetrics(SM_CXSCREEN), GetSystemMetrics(SM_CYSCREEN));

    /// <summary>Copia a tela inteira do monitor principal.</summary>
    public static BitmapSource Capturar()
    {
        var (largura, altura) = Resolucao();
        IntPtr tela = GetDC(IntPtr.Zero);
        IntPtr memoria = CreateCompatibleDC(tela);
        IntPtr bitmap = CreateCompatibleBitmap(tela, largura, altura);
        IntPtr anterior = SelectObject(memoria, bitmap);
        try
        {
            if (!BitBlt(memoria, 0, 0, largura, altura, tela, 0, 0, SRCCOPY))
                throw new InvalidOperationException("BitBlt falhou ao copiar a tela.");

            var info = new BITMAPINFO();
            info.bmiHeader.biSize = (uint)Marshal.SizeOf<BITMAPINFOHEADER>();
            info.bmiHeader.biWidth = largura;
            info.bmiHeader.biHeight = -altura;      // negativo = de cima para baixo
            info.bmiHeader.biPlanes = 1;
            info.bmiHeader.biBitCount = 32;
            info.bmiHeader.biCompression = 0;       // BI_RGB

            int passo = largura * 4;
            var bits = new byte[passo * altura];
            if (GetDIBits(memoria, bitmap, 0, (uint)altura, bits, ref info, 0) == 0)
                throw new InvalidOperationException("GetDIBits falhou.");

            var fonte = BitmapSource.Create(largura, altura, 96, 96, PixelFormats.Bgr32, null, bits, passo);
            fonte.Freeze();
            return fonte;
        }
        finally
        {
            SelectObject(memoria, anterior);
            DeleteObject(bitmap);
            DeleteDC(memoria);
            ReleaseDC(IntPtr.Zero, tela);
        }
    }

    /// <summary>Versao escurecida da mesma imagem: feita uma vez, reaproveitada em cada quadro.</summary>
    public static BitmapSource Escurecer(BitmapSource origem, byte alfa)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            var area = new System.Windows.Rect(0, 0, origem.PixelWidth, origem.PixelHeight);
            dc.DrawImage(origem, area);
            dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(alfa, 0, 0, 0)), null, area);
        }
        var alvo = new RenderTargetBitmap(origem.PixelWidth, origem.PixelHeight, 96, 96, PixelFormats.Pbgra32);
        alvo.Render(visual);
        alvo.Freeze();
        return alvo;
    }
}
