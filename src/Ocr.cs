using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using WImagem = Windows.Graphics.Imaging;
using Windows.Storage.Streams;
using Fundacao = Windows.Foundation;

namespace TraduzPrint;

/// <summary>
/// Leitura de texto com o OCR que ja vem no Windows — o mesmo motor que a versao
/// Python usava, so' que sem o servidor PowerShell no meio: aqui e' chamada nativa.
/// </summary>
internal static class Ocr
{
    private static OcrEngine? _motor;

    private const int MaximoPixels = 3200;   // acima disso nao adianta ampliar

    public static async Task<List<Linha>> LerAsync(BitmapSource imagem, string idioma = "en")
    {
        var motor = Motor(idioma);
        var linhas = new List<Linha>();
        if (motor is null)
            return linhas;

        // 2x antes de ler: sem isso o motor do Windows devolve "Windows 1 1",
        // "60061J" e "2.OOGHz" — medido nesta tela, e' o que separa o texto bom do ruim
        var (grande, escala) = Ampliar(imagem);

        using var fluxo = await ParaFluxoAsync(grande);
        var decodificador = await WImagem.BitmapDecoder.CreateAsync(fluxo);
        using var bitmap = await decodificador.GetSoftwareBitmapAsync();

        var resultado = await motor.RecognizeAsync(bitmap);
        foreach (var linha in resultado.Lines)
        {
            var palavras = new List<OcrWord>(linha.Words);
            if (palavras.Count == 0)
                continue;

            double x1 = double.MaxValue, y1 = double.MaxValue, x2 = 0, y2 = 0;
            foreach (var palavra in palavras)
            {
                Fundacao.Rect caixa = palavra.BoundingRect;
                x1 = Math.Min(x1, caixa.X);
                y1 = Math.Min(y1, caixa.Y);
                x2 = Math.Max(x2, caixa.X + caixa.Width);
                y2 = Math.Max(y2, caixa.Y + caixa.Height);
            }

            var texto = string.Join(" ", palavras.Select(p => p.Text));
            if (texto.Trim().Length == 0)
                continue;

            linhas.Add(new Linha(
                new Rect(x1 / escala, y1 / escala, (x2 - x1) / escala, (y2 - y1) / escala),
                texto));
        }
        return linhas;
    }

    /// <summary>
    /// Le' uma faixa da imagem (uma linha so').
    ///
    /// Serve para reler a linha quando a caixa foi esticada ate' a tinta: o OCR as
    /// vezes corta o fim ("Last boot time: 26/11/2026" sem a hora), a caixa esticada
    /// apaga a sobra e, sem reler, a hora desaparecia da tela.
    /// </summary>
    public static async Task<string> LerFaixaAsync(BitmapSource imagem, Rect caixa, string idioma = "en")
    {
        var motor = Motor(idioma);
        if (motor is null)
            return "";

        int x = (int)Math.Max(0, caixa.X), y = (int)Math.Max(0, caixa.Y);
        int largura = (int)Math.Min(imagem.PixelWidth - x, caixa.Width);
        int altura = (int)Math.Min(imagem.PixelHeight - y, caixa.Height);
        if (largura < 4 || altura < 4)
            return "";

        try
        {
            var recorte = new CroppedBitmap(imagem, new Int32Rect(x, y, largura, altura));
            var (grande, _) = Ampliar(recorte);

            using var fluxo = await ParaFluxoAsync(grande);
            var decodificador = await WImagem.BitmapDecoder.CreateAsync(fluxo);
            using var bitmap = await decodificador.GetSoftwareBitmapAsync();

            var resultado = await motor.RecognizeAsync(bitmap);
            return string.Join(" ", resultado.Lines.Select(l => l.Text)).Trim();
        }
        catch
        {
            return "";
        }
    }

    /// <summary>Amplia a imagem para o motor enxergar melhor letra pequena de tela.</summary>
    private static (BitmapSource Imagem, double Escala) Ampliar(BitmapSource imagem)
    {
        double fator = Math.Min(2.0, MaximoPixels / (double)Math.Max(1, imagem.PixelWidth));
        if (fator <= 1.05)
            return (imagem, 1);

        int largura = (int)(imagem.PixelWidth * fator);
        int altura = (int)(imagem.PixelHeight * fator);

        var visual = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.HighQuality);
        using (var dc = visual.RenderOpen())
            dc.DrawImage(imagem, new Rect(0, 0, largura, altura));

        var alvo = new RenderTargetBitmap(largura, altura, 96, 96, PixelFormats.Pbgra32);
        alvo.Render(visual);
        alvo.Freeze();
        return (alvo, fator);
    }

    private static OcrEngine? Motor(string idioma)
    {
        if (_motor is not null)
            return _motor;
        try
        {
            _motor = OcrEngine.TryCreateFromLanguage(new Language(idioma))
                     ?? OcrEngine.TryCreateFromUserProfileLanguages();
        }
        catch
        {
            _motor = null;
        }
        return _motor;
    }

    /// <summary>A imagem vira PNG na memoria porque o OCR do Windows so' le SoftwareBitmap.</summary>
    private static async Task<InMemoryRandomAccessStream> ParaFluxoAsync(BitmapSource imagem)
    {
        var memoria = new MemoryStream();
        var codificador = new PngBitmapEncoder();
        codificador.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(imagem));
        codificador.Save(memoria);
        byte[] bytes = memoria.ToArray();

        var fluxo = new InMemoryRandomAccessStream();
        using (var escritor = new DataWriter(fluxo.GetOutputStreamAt(0)))
        {
            escritor.WriteBytes(bytes);
            await escritor.StoreAsync();
        }
        fluxo.Seek(0);
        return fluxo;
    }
}
