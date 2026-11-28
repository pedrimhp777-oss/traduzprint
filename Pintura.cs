using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace TraduzPrint;

/// <summary>
/// Escreve a traducao por cima do original, no lugar dele.
///
/// As ideias vieram da versao Python, que ja' estava acertada: apagar o texto com
/// a cor de fundo coluna por coluna (para nao deixar remendo em degrade), usar a
/// cor de verdade do traco, escolher o tamanho medindo a TINTA do texto e manter
/// um tamanho por nivel (linha sem descendente nao pode sair menor que a vizinha).
/// </summary>
internal static class Pintura
{
    private const double Margem = 2;          // folga ao redor da caixa do OCR
    private const double TintaMinima = 30;    // distancia de luminosidade para ser tinta
    private const double TintaEstender = 45;  // limiar para achar tinta ao esticar a caixa

    /// <summary>O que foi medido de uma linha antes de apagar e escrever.</summary>
    internal sealed class Item
    {
        public Linha Linha = null!;
        public Rect Caixa = Rect.Empty;       // caixa apertada do OCR
        public Rect Tinta = Rect.Empty;       // onde a tinta do original realmente vai
        public Rect Pintada = Rect.Empty;     // caixa esticada ate a tinta
        public Color Fundo;
        public Color Cor;
        public double RazaTraco;
        public double Tamanho;
    }

    /// <summary>
    /// Mede cada linha: cor do fundo, cor do traco, espessura e ate' onde a caixa
    /// precisa chegar para apagar a tinta toda. Roda antes da traducao porque a
    /// caixa esticada e' o que manda reler a linha no OCR.
    /// </summary>
    public static List<Item> Analisar(BitmapSource origem, IReadOnlyList<Linha> linhas)
    {
        int largura = origem.PixelWidth, altura = origem.PixelHeight;
        var dados = Pixéis(origem, largura, altura);
        var itens = new List<Item>();

        foreach (var linha in linhas)
        {
            var caixa = CaixaAjustada(linha.Caixa, largura, altura);
            if (caixa.Width < 4 || caixa.Height < 4 || (linha.Texto ?? "").Trim().Length == 0)
                continue;

            var (fundo, lumFundo) = Perfil(dados, largura, caixa);
            var cor = CorDoTexto(dados, largura, caixa, fundo);
            double espessura = Espessura(dados, largura, caixa, lumFundo, Luminosidade(cor));
            var tinta = TintaApertada(dados, largura, caixa, lumFundo);

            itens.Add(new Item
            {
                Linha = linha,
                Caixa = caixa,
                Tinta = tinta,
                Pintada = Estender(dados, largura, altura, caixa, lumFundo),
                Fundo = fundo,
                Cor = cor,
                RazaTraco = tinta.Height > 0 ? espessura / tinta.Height : 0,
            });
        }
        return itens;
    }

    private static byte[] Pixéis(BitmapSource origem, int largura, int altura)
    {
        BitmapSource bgra = origem.Format == PixelFormats.Bgra32
            ? origem
            : new FormatConvertedBitmap(origem, PixelFormats.Bgra32, null, 0);
        var dados = new byte[largura * altura * 4];
        bgra.CopyPixels(dados, largura * 4, 0);
        return dados;
    }

    public static BitmapSource Desenhar(BitmapSource origem, IReadOnlyList<Item> todos)
    {
        // linha que nao foi traduzida fica com os pixels originais: reescrever o
        // ingles com outra fonte seria pior do que nao ter feito nada
        var itens = todos.Where(i => i.Linha.Traduzida).ToList();
        if (itens.Count == 0)
            return origem;

        int largura = origem.PixelWidth, altura = origem.PixelHeight;
        var dados = Pixéis(origem, largura, altura);

        // 2) negrito: quem esta mais grosso que 1,4x a mediana da propria tela
        var razoes = itens.Select(i => i.RazaTraco).OrderBy(v => v).ToList();
        double mediana = razoes[razoes.Count / 2];
        bool Negrito(Item item) => mediana > 0 && item.RazaTraco > mediana * 1.4;

        // 3) tamanho candidato por linha (so' pela altura) e depois por nivel
        foreach (var item in itens)
            item.Tamanho = Buscar(Texto(item), TipoFace(Negrito(item)),
                                  item.Tinta.Height * 1.02, double.PositiveInfinity, out _);
        var niveis = Niveis(itens.Select(i => (int)Math.Round(i.Tamanho)).ToList());

        // 4) apaga o original e desenha tudo de uma vez
        var desenhos = new List<(Item Item, string Texto, Typeface Fonte, double Tamanho)>();
        for (int i = 0; i < itens.Count; i++)
        {
            var item = itens[i];
            PintarFundo(dados, largura, altura, item.Pintada, Luminosidade(item.Fundo));

            var fonte = TipoFace(Negrito(item));
            double limite = Math.Max(8, item.Caixa.Width) * 1.02;
            double alturaMax = item.Pintada.Height * 1.02;
            string texto = Texto(item);
            double tamanho = Math.Max(item.Tamanho, niveis[i]);

            var tinta = Tinta(texto, fonte, tamanho);
            if (tinta is null || tinta.Bounds.Width > limite)
            {
                tamanho = Buscar(texto, fonte, alturaMax, limite, out tinta);
                if (tinta is not null && tinta.Bounds.Width > limite)
                {
                    texto = Encurtar(texto, fonte, tamanho, limite);
                    tamanho = Buscar(texto, fonte, alturaMax, limite, out tinta);
                }
            }
            if (texto.Length == 0 || tinta is null || tinta.Bounds.IsEmpty)
                continue;
            desenhos.Add((item, texto, fonte, tamanho));
        }

        var pintada = BitmapSource.Create(largura, altura, origem.DpiX, origem.DpiY,
            PixelFormats.Bgra32, null, dados, largura * 4);
        pintada.Freeze();

        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawImage(pintada, new Rect(0, 0, largura, altura));
            foreach (var (item, texto, fonte, tamanho) in desenhos)
            {
                var medida = Medir(texto, fonte, tamanho);
                var caixa = medida.BuildGeometry(new Point(0, 0)).Bounds;
                if (caixa.IsEmpty || caixa.Height <= 0)
                    continue;

                // o texto novo entra onde a tinta do antigo entrava: a caixa do OCR
                // tem folga e alinhar por ela deixava a traducao alguns pixels fora
                double x = item.Tinta.X - caixa.Left;
                double y = item.Tinta.Y + item.Tinta.Height / 2 - (caixa.Top + caixa.Height / 2);

                // a cor precisa estar no texto ANTES de desenhar: o DrawText pinta
                // com o pincel do momento, trocar depois nao muda o que ja' foi pintado
                var pincel = new SolidColorBrush(item.Cor);
                pincel.Freeze();
                medida.SetForegroundBrush(pincel);
                dc.DrawText(medida, new Point(x, y));
            }
        }

        var alvo = new RenderTargetBitmap(largura, altura, origem.DpiX, origem.DpiY, PixelFormats.Pbgra32);
        alvo.Render(visual);
        alvo.Freeze();
        return alvo;
    }

    // ---------------------------------------------------------------- tamanho

    /// <summary>
    /// Funde tamanhos proximos (ate 2) e fica com o maior do grupo.
    ///
    /// A altura medida depende do conteudo: "Disk: 476 GB" nao tem descendente e
    /// mede menos que a linha vizinha, entao sairia com fonte menor mesmo sendo o
    /// mesmo corpo de texto. A medicao erra para baixo, nunca para cima.
    /// </summary>
    private static int[] Niveis(IReadOnlyList<int> candidatos)
    {
        var ordenados = candidatos.Distinct().OrderBy(v => v).ToList();
        var nivel = new Dictionary<int, int>();
        var atual = new List<int>();

        void Fechar()
        {
            if (atual.Count == 0)
                return;
            int maior = atual.Max();
            foreach (var v in atual)
                nivel[v] = maior;
            atual.Clear();
        }

        foreach (var valor in ordenados)
        {
            if (atual.Count > 0 && valor - atual[^1] > 2)
                Fechar();
            atual.Add(valor);
        }
        Fechar();
        return candidatos.Select(c => nivel.TryGetValue(c, out int n) ? n : c).ToArray();
    }

    private static string Texto(Item item) =>
        (item.Linha.Saida ?? "").Replace("\n", " ").Trim();

    private static Geometry? Tinta(string texto, Typeface fonte, double tamanho)
    {
        if (texto.Length == 0 || tamanho <= 0)
            return null;
        var geometria = Medir(texto, fonte, tamanho).BuildGeometry(new Point(0, 0));
        return geometria.Bounds.IsEmpty ? null : geometria;
    }

    private static Typeface TipoFace(bool negrito) => new(
        new FontFamily("Segoe UI"),
        FontStyles.Normal,
        negrito ? FontWeights.Bold : FontWeights.Normal,
        FontStretches.Normal);

    private static FormattedText Medir(string texto, Typeface fonte, double tamanho) => new(
        texto,
        CultureInfo.GetCultureInfo("pt-BR"),
        FlowDirection.LeftToRight,
        fonte,
        tamanho,
        Brushes.White,
        1.0);

    /// <summary>
    /// Maior tamanho cujo desenho do texto ainda cabe nos limites.
    ///
    /// Mede a TINTA (o contorno das letras), nao a caixa de linha da fonte: a caixa
    /// da fonte tem folga de entrelinha e o texto sairia menor que o original.
    /// </summary>
    private static double Buscar(string texto, Typeface fonte, double alturaMaxima,
                                 double larguraMaxima, out Geometry? tinta)
    {
        tinta = null;

        // a tinta cresce junto com o tamanho da fonte: medir uma vez num tamanho de
        // referencia ja' da' o tamanho certo, e duas correcoes acertam a sobra. Antes
        // eram 16 medidas por linha, cada uma construindo a geometria do texto todo —
        // era o que fazia a pintura demorar segundos.
        const double referencia = 20;
        var amostra = Medir(texto, fonte, referencia).BuildGeometry(new Point(0, 0));
        var medida = amostra.Bounds;
        if (medida.IsEmpty || medida.Width <= 0 || medida.Height <= 0)
            return 7;

        double tamanho = referencia;
        if (larguraMaxima != double.PositiveInfinity)
            tamanho = Math.Min(tamanho, referencia * larguraMaxima / medida.Width);
        if (alturaMaxima != double.PositiveInfinity)
            tamanho = Math.Min(tamanho, referencia * alturaMaxima / medida.Height);

        for (int volta = 0; volta < 4; volta++)
        {
            tamanho = Math.Max(5, tamanho);
            var geometria = Medir(texto, fonte, tamanho).BuildGeometry(new Point(0, 0));
            var caixa = geometria.Bounds;
            if (caixa.IsEmpty)
                return tamanho;

            bool cabe = (alturaMaxima == double.PositiveInfinity || caixa.Height <= alturaMaxima)
                        && (larguraMaxima == double.PositiveInfinity || caixa.Width <= larguraMaxima);
            if (cabe)
            {
                tinta = geometria;
                return tamanho;
            }

            double fator = 1;
            if (alturaMaxima != double.PositiveInfinity && caixa.Height > 0)
                fator = Math.Min(fator, alturaMaxima / caixa.Height);
            if (larguraMaxima != double.PositiveInfinity && caixa.Width > 0)
                fator = Math.Min(fator, larguraMaxima / caixa.Width);
            tamanho *= Math.Min(fator, 0.98);
        }
        return tamanho;
    }

    /// <summary>Corta o fim e poe reticencias: busca o maior pedaco que cabe.</summary>
    private static string Encurtar(string texto, Typeface fonte, double tamanho, double limite)
    {
        bool Cabe(string tentativa)
        {
            var geometria = Medir(tentativa, fonte, tamanho).BuildGeometry(new Point(0, 0));
            return !geometria.Bounds.IsEmpty && geometria.Bounds.Width <= limite;
        }

        if (Cabe(texto.TrimEnd() + "…"))
            return texto.TrimEnd() + "…";

        int baixo = 1, alto = texto.Length;
        while (baixo < alto)
        {
            int meio = (baixo + alto + 1) / 2;
            if (Cabe(texto[..meio].TrimEnd() + "…"))
                baixo = meio;
            else
                alto = meio - 1;
        }
        return texto[..Math.Max(1, baixo)].TrimEnd() + "…";
    }

    // --------------------------------------------------------------- corte

    private static Rect CaixaAjustada(Rect caixa, int largura, int altura)
    {
        double x1 = Math.Max(0, caixa.X - Margem);
        double y1 = Math.Max(0, caixa.Y - Margem);
        double x2 = Math.Min(largura - 1, caixa.X + caixa.Width + Margem);
        double y2 = Math.Min(altura - 1, caixa.Y + caixa.Height + Margem);
        return x2 <= x1 || y2 <= y1 ? Rect.Empty : new Rect(x1, y1, x2 - x1, y2 - y1);
    }

    /// <summary>
    /// Cresce a caixa ate onde ainda houver tinta.
    ///
    /// O OCR as vezes corta a linha ("Last boot time: 26/11/2026" sem a hora) e a
    /// sobra do texto original ficava aparecendo do lado da traducao. Tolerar
    /// lacunas de espaco deixar entrar as palavras seguintes sem atravessar o vazio.
    /// </summary>
    private static Rect Estender(byte[] dados, int largura, int altura, Rect caixa, double lumFundo)
    {
        int x1 = (int)caixa.X, y1 = (int)caixa.Y;
        int x2 = (int)(caixa.X + caixa.Width), y2 = (int)(caixa.Y + caixa.Height);
        int alto = Math.Max(1, y2 - y1);

        bool Tinta(int x, int y)
        {
            if (x < 0 || y < 0 || x >= largura || y >= altura)
                return false;
            int i = (y * largura + x) * 4;
            double lum = dados[i] * 0.114 + dados[i + 1] * 0.587 + dados[i + 2] * 0.299;
            return Math.Abs(lum - lumFundo) > TintaEstender;
        }

        bool Coluna(int x)
        {
            for (int y = y1; y < y2; y++)
                if (Tinta(x, y))
                    return true;
            return false;
        }

        bool Linha(int y)
        {
            int achados = 0;
            for (int x = x1; x < x2; x++)
                if (Tinta(x, y) && ++achados >= 2)
                    return true;
            return false;
        }

        int folga = Math.Max(6, alto / 2);
        int limite = Math.Min(largura, x1 + (int)((x2 - x1) * 1.8) + alto * 2);

        int direita = x2, lacuna = 0;
        for (int x = x2; x < limite; x++)
        {
            if (Coluna(x)) { direita = x + 1; lacuna = 0; }
            else if (++lacuna > folga) break;
        }

        int esquerda = x1, vazias = 0;
        for (int x = x1 - 1; x >= Math.Max(0, x1 - alto * 2); x--)
        {
            if (Coluna(x)) { esquerda = x; vazias = 0; }
            else if (++vazias > folga) break;
        }

        int folgaV = Math.Max(2, alto / 3);
        int cima = y1, cima1 = 0;
        for (int y = y1 - 1; y >= Math.Max(0, y1 - folgaV - 2); y--)
        {
            if (Linha(y)) { cima = y; cima1 = 0; }
            else if (++cima1 >= 2) break;
        }

        int baixo = y2, baixo1 = 0;
        for (int y = y2; y < Math.Min(altura, y2 + folgaV + 2); y++)
        {
            if (Linha(y)) { baixo = y + 1; baixo1 = 0; }
            else if (++baixo1 >= 2) break;
        }

        return new Rect(esquerda, cima, Math.Max(1, direita - esquerda), Math.Max(1, baixo - cima));
    }

    // ------------------------------------------------------------ fundo/tinta

    /// <summary>
    /// Onde a tinta do original realmente comeca e termina dentro da caixa do OCR.
    /// A caixa do Windows vem com folga; medir o tamanho da fonte por ela deixava a
    /// traducao maior que o texto original.
    /// </summary>
    private static Rect TintaApertada(byte[] dados, int largura, Rect caixa, double lumFundo)
    {
        int x1 = (int)caixa.X, x2 = (int)(caixa.X + caixa.Width);
        int y1 = (int)caixa.Y, y2 = (int)(caixa.Y + caixa.Height);
        int esquerda = int.MaxValue, direita = int.MinValue, cima = int.MaxValue, baixo = int.MinValue;

        for (int y = y1; y < y2; y++)
        {
            for (int x = x1; x < x2; x++)
            {
                int i = (y * largura + x) * 4;
                double lum = dados[i] * 0.114 + dados[i + 1] * 0.587 + dados[i + 2] * 0.299;
                if (Math.Abs(lum - lumFundo) <= TintaMinima)
                    continue;
                if (x < esquerda) esquerda = x;
                if (x > direita) direita = x;
                if (y < cima) cima = y;
                if (y > baixo) baixo = y;
            }
        }

        if (direita < esquerda || baixo < cima)
            return caixa;
        return new Rect(esquerda, cima, direita - esquerda + 1, baixo - cima + 1);
    }

    /// <summary>Cor dominante da borda (o fundo quase sempre encosta nela).</summary>
    private static (Color Fundo, double LumFundo) Perfil(byte[] dados, int largura, Rect caixa)
    {
        var contagem = new Dictionary<int, int>();
        int x1 = (int)caixa.X, x2 = (int)(caixa.X + caixa.Width) - 1;
        int y1 = (int)caixa.Y, y2 = (int)(caixa.Y + caixa.Height) - 1;

        void Contar(int x, int y)
        {
            int i = (y * largura + x) * 4;
            int chave = (dados[i] << 16) | (dados[i + 1] << 8) | dados[i + 2];
            contagem[chave] = contagem.TryGetValue(chave, out int n) ? n + 1 : 1;
        }

        for (int x = x1; x <= x2; x++)
        {
            Contar(x, y1);
            if (y2 != y1)
                Contar(x, y2);
        }
        for (int y = y1 + 1; y < y2; y++)
        {
            Contar(x1, y);
            if (x2 != x1)
                Contar(x2, y);
        }
        if (contagem.Count == 0)
            return (Colors.White, 255);

        var fundo = Cor(contagem.OrderByDescending(p => p.Value).First().Key);
        return (fundo, Luminosidade(fundo));
    }

    /// <summary>
    /// Cor de verdade das letras: o pixel que mais se afasta do fundo no percentil 97.
    ///
    /// Pegar "a cor mais diferente" devolve a borda suavizada do glifo (um cinza
    /// claro num texto quase preto). O percentil alto pega o miolo do traco, que e'
    /// a cor com que o texto foi realmente escrito na tela.
    /// </summary>
    private static Color CorDoTexto(byte[] dados, int largura, Rect caixa, Color fundo,
                                    double percentil = 0.97)
    {
        int x1 = (int)caixa.X, x2 = (int)(caixa.X + caixa.Width);
        int y1 = (int)caixa.Y, y2 = (int)(caixa.Y + caixa.Height);
        int total = Math.Max(0, x2 - x1) * Math.Max(0, y2 - y1);
        if (total == 0)
            return fundo;

        double baseLum = Luminosidade(fundo);
        var distancia = new double[total];
        var indice = new int[total];
        int n = 0;
        for (int y = y1; y < y2; y++)
        {
            for (int x = x1; x < x2; x++)
            {
                int i = (y * largura + x) * 4;
                double lum = dados[i] * 0.114 + dados[i + 1] * 0.587 + dados[i + 2] * 0.299;
                distancia[n] = Math.Abs(lum - baseLum);
                indice[n] = i;
                n++;
            }
        }

        Array.Sort(distancia, indice);
        int escolhido = indice[Math.Min(n - 1, (int)(n * percentil))];
        return Color.FromRgb(dados[escolhido + 2], dados[escolhido + 1], dados[escolhido]);
    }

    /// <summary>
    /// Apaga o texto original pintando, em cada coluna, a mediana dos pixels que NAO
    /// sao tinta. Fundo com degrade continua degrade; fundo liso continua liso.
    /// </summary>
    private static void PintarFundo(byte[] dados, int largura, int altura, Rect caixa, double lumFundo)
    {
        // 2 px de sangria: a ultima coluna do glifo tem anti-aliasing mais fraco que o
        // limiar e sobrava um pontinho do texto original do lado da traducao
        const int Sangria = 2;
        int x1 = Math.Max(0, (int)caixa.X - Sangria), x2 = Math.Min(largura, (int)(caixa.X + caixa.Width) + Sangria);
        int y1 = Math.Max(0, (int)caixa.Y - Sangria), y2 = Math.Min(altura, (int)(caixa.Y + caixa.Height) + Sangria);
        if (x2 <= x1 || y2 <= y1)
            return;

        int topo = Math.Max(0, y1 - 3), baseY = Math.Min(altura, y2 + 3);
        int linhas = baseY - topo;
        if (linhas <= 0)
            return;

        var lum = new double[linhas];
        var canais = new byte[linhas * 3];
        var cores = new (byte B, byte G, byte R)[x2 - x1];
        var vazias = new bool[x2 - x1];

        for (int x = x1; x < x2; x++)
        {
            for (int y = topo; y < baseY; y++)
            {
                int i = (y * largura + x) * 4;
                int n = y - topo;
                canais[n * 3] = dados[i];
                canais[n * 3 + 1] = dados[i + 1];
                canais[n * 3 + 2] = dados[i + 2];
                lum[n] = dados[i] * 0.114 + dados[i + 1] * 0.587 + dados[i + 2] * 0.299;
            }

            // a referencia e' a cor do FUNDO, nao a mediana da coluna: numa coluna
            // que e' quase toda traco (perna de letra grossa) a mediana e' a cor do
            // texto, e o filtro se inverteria — sobrava um risco do texto original
            int mantidos = 0;
            for (int n = 0; n < linhas; n++)
            {
                if (Math.Abs(lum[n] - lumFundo) > TintaMinima)
                    continue;
                if (mantidos != n)
                {
                    canais[mantidos * 3] = canais[n * 3];
                    canais[mantidos * 3 + 1] = canais[n * 3 + 1];
                    canais[mantidos * 3 + 2] = canais[n * 3 + 2];
                }
                mantidos++;
            }

            if (mantidos == 0)
            {
                vazias[x - x1] = true;
                continue;
            }

            cores[x - x1] = (MedianaCanal(canais, mantidos, 0),
                             MedianaCanal(canais, mantidos, 1),
                             MedianaCanal(canais, mantidos, 2));
        }

        // coluna inteira de tinta: herda da vizinha mais proxima que sobrou
        int primeiraBoa = Array.IndexOf(vazias, false);
        if (primeiraBoa < 0)
            return;
        for (int x = 0; x < vazias.Length; x++)
        {
            if (!vazias[x])
                continue;
            int melhor = primeiraBoa;
            for (int d = 1; d < vazias.Length; d++)
            {
                int esquerda = x - d, direita = x + d;
                if (esquerda >= 0 && !vazias[esquerda]) { melhor = esquerda; break; }
                if (direita < vazias.Length && !vazias[direita]) { melhor = direita; break; }
            }
            cores[x] = cores[melhor];
        }

        for (int x = x1; x < x2; x++)
        {
            var (b, g, r) = cores[x - x1];
            for (int y = y1; y < y2; y++)
            {
                int i = (y * largura + x) * 4;
                dados[i] = b;
                dados[i + 1] = g;
                dados[i + 2] = r;
                dados[i + 3] = 255;
            }
        }
    }

    /// <summary>Espessura media do traco: pixels de tinta divididos por numero de tracos verticais.</summary>
    private static double Espessura(byte[] dados, int largura, Rect caixa, double lumFundo, double lumTexto)
    {
        if (Math.Abs(lumTexto - lumFundo) < 20)
            return 0;

        double corte = (lumFundo + lumTexto) / 2;
        bool escuro = lumTexto < lumFundo;
        int x1 = (int)caixa.X, x2 = (int)(caixa.X + caixa.Width);
        int y1 = (int)caixa.Y, y2 = (int)(caixa.Y + caixa.Height);

        long tinta = 0, tracos = 0;
        for (int x = x1; x < x2; x++)
        {
            bool antes = false;
            for (int y = y1; y < y2; y++)
            {
                int i = (y * largura + x) * 4;
                double lum = dados[i] * 0.114 + dados[i + 1] * 0.587 + dados[i + 2] * 0.299;
                bool dentro = escuro ? lum < corte : lum > corte;
                if (dentro)
                {
                    tinta++;
                    if (!antes)
                        tracos++;
                }
                antes = dentro;
            }
        }
        return tracos > 0 ? (double)tinta / tracos : 0;
    }

    // ---------------------------------------------------------------- apoio

    private static Color Cor(int chave) => Color.FromRgb(
        (byte)((chave >> 16) & 0xFF), (byte)((chave >> 8) & 0xFF), (byte)(chave & 0xFF));

    private static double Luminosidade(Color cor) => cor.R * 0.299 + cor.G * 0.587 + cor.B * 0.114;

    private static double Mediana(double[] valores)
    {
        var copia = (double[])valores.Clone();
        Array.Sort(copia);
        int meio = copia.Length / 2;
        return copia.Length % 2 == 0 ? (copia[meio - 1] + copia[meio]) / 2 : copia[meio];
    }

    private static byte MedianaCanal(byte[] canais, int quantidade, int deslocamento)
    {
        var copia = new byte[quantidade];
        for (int i = 0; i < quantidade; i++)
            copia[i] = canais[i * 3 + deslocamento];
        Array.Sort(copia);
        return copia[quantidade / 2];
    }
}
