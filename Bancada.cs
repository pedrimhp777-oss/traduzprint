using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;

namespace TraduzPrint;

/// <summary>Bancada de teste por linha de comando: le um PNG do disco e mostra o resultado.</summary>
internal static class Bancada
{
    public static async Task RodarAsync(string caminho, string idioma, bool soOcr)
    {
        var relogio = Stopwatch.StartNew();
        var imagem = Carregar(caminho);
        if (imagem is null)
        {
            Program.Log("nao consegui abrir " + caminho);
            return;
        }

        var linhas = await Ocr.LerAsync(imagem, idioma);
        long msOcr = relogio.ElapsedMilliseconds;

        string texto = string.Join(Environment.NewLine, linhas.Select(l => l.Texto));
        File.WriteAllText(caminho + ".ocr.txt", texto);

        if (soOcr)
        {
            Program.Log($"ocr: {linhas.Count} linhas em {msOcr} ms");
            return;
        }

        var analises = Pintura.Analisar(imagem, linhas);
        int relidas = await RefinarAsync(imagem, analises, idioma);
        if (relidas > 0)
            texto = string.Join(Environment.NewLine, linhas.Select(l => l.Texto));

        var traducoes = await Traducao.TraduzirAsync(linhas.Select(l => l.Texto).ToList(), idioma, "pt");
        long msTraducao = relogio.ElapsedMilliseconds;
        for (int i = 0; i < linhas.Count; i++)
        {
            linhas[i].Traduzido = traducoes.Textos[i];
            linhas[i].Traduzida = traducoes.Traduzidas[i];
        }

        var final = Pintura.Desenhar(imagem, analises);
        long msPintura = relogio.ElapsedMilliseconds;

        string destino = Path.Combine(
            Path.GetDirectoryName(caminho) ?? ".",
            Path.GetFileNameWithoutExtension(caminho) + "-pt.png");
        var codificador = new PngBitmapEncoder();
        codificador.Frames.Add(BitmapFrame.Create(final));
        using (var fluxo = File.Create(destino))
            codificador.Save(fluxo);

        File.WriteAllLines(destino + ".pares.txt",
            linhas.Select(l => string.Format("{0,4} {1,4} {2,4} {3,3}\t{4}\t=>\t{5}",
                (int)l.Caixa.X, (int)l.Caixa.Y, (int)l.Caixa.Width, (int)l.Caixa.Height,
                l.Texto, l.Traduzido)));

        Program.Log($"teste {Path.GetFileName(caminho)}: {linhas.Count} linhas | ocr {msOcr} ms | " +
                    $"traducao {msTraducao - msOcr} ms | pintura {msPintura - msTraducao} ms | " +
                    $"total {msPintura} ms -> {Path.GetFileName(destino)}");
    }

    /// <summary>
    /// A caixa esticada apaga a sobra do original. Quando o OCR leu menos do que a
    /// tinta ocupa (a hora depois da data), a linha e' relida com a faixa inteira; se
    /// a releitura nao melhorar, a caixa volta ao tamanho do OCR — apagar o que nao
    /// foi lido e' perder informacao.
    /// </summary>
    internal static async Task<int> RefinarAsync(BitmapSource imagem, IReadOnlyList<Pintura.Item> analises,
                                                string idioma = "en")
    {
        int relidas = 0;
        foreach (var analise in analises)
        {
            if (analise.Pintada.Width <= analise.Caixa.Width + 6)
                continue;

            double esquerda = Math.Max(0, analise.Caixa.Left - 4);
            double topo = Math.Max(0, analise.Caixa.Top - 2);
            double direita = Math.Min(analise.Pintada.Right + 10, imagem.PixelWidth);
            double altura = Math.Min(analise.Caixa.Height + 4, imagem.PixelHeight - topo);
            var faixa = new System.Windows.Rect(esquerda, topo, direita - esquerda, altura);

            string nova = await Ocr.LerFaixaAsync(imagem, faixa, idioma);
            if (MelhorLeitura(analise.Linha.Texto, nova))
            {
                analise.Linha.Texto = nova;
                relidas++;
            }
            else
            {
                analise.Pintada = analise.Caixa;
            }
        }
        return relidas;
    }

    /// <summary>
    /// A releitura so' substitui quando comeca igual e ficou maior: o OCR pode
    /// devolver outra coisa qualquer ao ler a faixa esticada, e aí o texto bom se perde.
    /// </summary>
    private static bool MelhorLeitura(string atual, string nova)
    {
        static string Normal(string s)
        {
            var saida = new System.Text.StringBuilder(s.Length);
            foreach (char c in s)
                if (!char.IsWhiteSpace(c))
                    saida.Append(char.ToLowerInvariant(c));
            return saida.ToString();
        }

        string a = Normal(atual), b = Normal(nova);
        if (b.Length <= a.Length)
            return false;
        int prefixo = Math.Min(8, a.Length);
        return prefixo > 0 && b[..prefixo] == a[..prefixo];
    }

    internal static BitmapSource? Carregar(string caminho)
    {
        try
        {
            var decodificador = new PngBitmapDecoder(
                new Uri(caminho), BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            var quadro = decodificador.Frames[0];
            quadro.Freeze();
            return quadro;
        }
        catch
        {
            return null;
        }
    }
}
