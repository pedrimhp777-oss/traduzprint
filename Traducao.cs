using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace TraduzPrint;

/// <summary>
/// Traducao em tres camadas, na ordem:
///
/// 1. a chave da API oficial, se o usuario colocou uma em chave_api (Google Cloud v2);
/// 2. o Google livre, o mesmo clients5 que as extensoes do navegador usam;
/// 3. o MyMemory, de reserva.
///
/// O endpoint translate_a/single recusa o HttpClient do .NET com 429 (a pagina
/// "Sorry..."); o clients5 com client=dict-chrome-ex responde normal e devolve as
/// linhas inteiras.

/// Cada linha que volta e' guardada no cache local, entao o mesmo texto nunca e'
/// pedido duas vezes. Linha que falhou nao entra no resultado como "traduzida":
/// quem chama mantem os pixels do original em vez de reescrever o ingles.
/// </summary>
internal static class Traducao
{
    private const string Google = "https://clients5.google.com/translate_a/t";
    private const string GoogleOficial = "https://translation.googleapis.com/language/translate/v2";
    private const string MyMemory = "https://api.mymemory.translated.net/get";
    private const int Lote = 20;

    private const string Agente =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) " +
        "Chrome/124.0.0.0 Safari/537.36";

    private static readonly HttpClient Cliente = Criar();

    /// <summary>Desliga a rede: serve para conferir como a falha se comporta na tela.</summary>
    public static bool SemRede;

    /// <summary>O que saiu de uma traducao: o texto e quais linhas podem ser pintadas.</summary>
    public sealed class Resultado
    {
        public string[] Textos = Array.Empty<string>();
        public bool[] Traduzidas = Array.Empty<bool>();

        /// <summary>Pelo menos uma linha foi traduzida? Se nenhuma foi, nao vale pintar nada.</summary>
        public bool Algo
        {
            get
            {
                foreach (bool linha in Traduzidas)
                    if (linha)
                        return true;
                return false;
            }
        }

        internal int Total
        {
            get
            {
                int total = 0;
                foreach (bool linha in Traduzidas)
                    if (linha)
                        total++;
                return total;
            }
        }
    }

    private static HttpClient Criar()
    {
        // sem o proxy do sistema: com ele a requisicao ficava pendurada ate' o timeout
        var manipulador = new HttpClientHandler
        {
            UseProxy = false,
            AutomaticDecompression = DecompressionMethods.All,
        };

        var cliente = new HttpClient(manipulador) { Timeout = TimeSpan.FromSeconds(8) };
        cliente.DefaultRequestHeaders.UserAgent.ParseAdd(Agente);
        return cliente;
    }

    public static async Task<Resultado> TraduzirAsync(IReadOnlyList<string> textos, string de, string para)
    {
        string origem = de == "auto" ? "en" : de;
        var saida = new Resultado
        {
            Textos = new string[textos.Count],
            Traduzidas = new bool[textos.Count],
        };

        var faltando = new List<(int Indice, string Texto)>();
        for (int i = 0; i < textos.Count; i++)
        {
            saida.Textos[i] = textos[i];

            // numero solto, simbolo, traco: melhor deixar os pixels como estao
            if (textos[i].Trim().Length < 2)
                continue;

            if (CacheTraducao.Tentar(origem, para, textos[i], out string guardado))
            {
                saida.Textos[i] = guardado;
                saida.Traduzidas[i] = true;
            }
            else
            {
                faltando.Add((i, textos[i]));
            }
        }

        for (int inicio = 0; inicio < faltando.Count; inicio += Lote)
        {
            var grupo = faltando.Skip(inicio).Take(Lote).ToList();
            string bloco = string.Join("\n", grupo.Select(g => g.Texto));
            string? traduzido = await ConsultarAsync(bloco, origem, para);

            if (traduzido is not null)
            {
                var partes = traduzido.Split('\n');
                if (partes.Length == grupo.Count)
                {
                    for (int i = 0; i < grupo.Count; i++)
                        Aceitar(saida, grupo[i].Indice, grupo[i].Texto, partes[i], origem, para);
                    continue;
                }
            }

            // o servidor mexeu nas quebras (ou falhou no lote): entao linha a linha
            foreach (var (indice, texto) in grupo)
            {
                string? uma = await ConsultarAsync(texto, origem, para);
                if (uma is not null)
                    Aceitar(saida, indice, texto, uma, origem, para);
            }
        }

        CacheTraducao.Salvar();
        return saida;
    }

    private static void Aceitar(Resultado saida, int indice, string original, string traducao,
                                string de, string para)
    {
        traducao = traducao.Trim();
        if (traducao.Length == 0)
            return;                          // falhou: mantem os pixels do original

        saida.Textos[indice] = traducao;
        saida.Traduzidas[indice] = true;
        CacheTraducao.Guardar(de, para, original, traducao);
    }

    /// <summary>Devolve null quando nenhuma camada conseguiu traduzir.</summary>
    private static async Task<string?> ConsultarAsync(string texto, string de, string para)
    {
        if (SemRede)
            return null;

        // 1) chave propria: oficial, sem throttle e sem zona cinzenta
        if (Config.ChaveApi.Length > 0)
        {
            string? oficial = await TentarAsync(() => GoogleOficialAsync(texto, de, para));
            if (!string.IsNullOrWhiteSpace(oficial))
                return oficial;
        }

        // 2) Google livre: duas tentativas, porque 429 vem e passa
        for (int tentativa = 0; tentativa < 2; tentativa++)
        {
            string? google = await TentarAsync(() => GoogleAsync(texto, de, para));
            if (!string.IsNullOrWhiteSpace(google))
                return google;
        }

        // 3) reserva
        string? reserva = await TentarAsync(() => MyMemoryAsync(texto, de, para));
        return string.IsNullOrWhiteSpace(reserva) ? null : reserva;
    }

    private static async Task<string> GoogleOficialAsync(string texto, string de, string para)
    {
        string url = GoogleOficial + "?key=" + Uri.EscapeDataString(Config.ChaveApi);

        string corpo = "{\"q\":[" + JsonSerializer.Serialize(texto) +
                       "],\"source\":" + JsonSerializer.Serialize(de) +
                       ",\"target\":" + JsonSerializer.Serialize(para) +
                       ",\"format\":\"text\"}";

        using var conteudo = new StringContent(corpo, Encoding.UTF8, "application/json");
        using var resposta = await Cliente.PostAsync(url, conteudo);
        resposta.EnsureSuccessStatusCode();

        byte[] bytes = await resposta.Content.ReadAsByteArrayAsync();
        using var documento = JsonDocument.Parse(bytes);

        if (!documento.RootElement.TryGetProperty("data", out var dados) ||
            !dados.TryGetProperty("translations", out var lista) ||
            lista.GetArrayLength() == 0)
            return "";

        // com format=text o Google ainda escapa &quot; e cia
        return Desescapar(lista[0].GetProperty("translatedText").GetString() ?? "");
    }

    private static async Task<string> GoogleAsync(string texto, string de, string para)
    {
        string url = Google + "?client=dict-chrome-ex" +
                     "&sl=" + Uri.EscapeDataString(de) +
                     "&tl=" + Uri.EscapeDataString(para) +
                     "&q=" + Uri.EscapeDataString(texto);

        byte[] bytes = await Cliente.GetByteArrayAsync(url);
        using var documento = JsonDocument.Parse(bytes);

        // uma linha por elemento de texto; com uma consulta so' vem ["a\nb\nc"]
        var juntado = new StringBuilder();
        JuntarTexto(documento.RootElement, juntado);
        return juntado.ToString();
    }

    private static void JuntarTexto(JsonElement elemento, StringBuilder destino)
    {
        switch (elemento.ValueKind)
        {
            case JsonValueKind.String:
                destino.Append(elemento.GetString());
                break;
            case JsonValueKind.Array:
                foreach (var item in elemento.EnumerateArray())
                    JuntarTexto(item, destino);
                break;
        }
    }

    private static async Task<string> MyMemoryAsync(string texto, string de, string para)
    {
        string url = MyMemory + "?q=" + Uri.EscapeDataString(texto.Length > 480 ? texto[..480] : texto) +
                     "&langpair=" + Uri.EscapeDataString(de + "|" + para);

        byte[] bytes = await Cliente.GetByteArrayAsync(url);
        using var documento = JsonDocument.Parse(bytes);
        return documento.RootElement.TryGetProperty("responseData", out var dados) &&
               dados.TryGetProperty("translatedText", out var valor)
            ? Desescapar(valor.GetString() ?? "")
            : "";
    }

    private static string Desescapar(string texto) => WebUtility.HtmlDecode(texto ?? "").Trim();

    private static async Task<string?> TentarAsync(Func<Task<string>> acao)
    {
        try
        {
            return await acao();
        }
        catch
        {
            return null;
        }
    }
}
