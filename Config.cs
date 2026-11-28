using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TraduzPrint;

/// <summary>
/// Configuracao em %APPDATA%\TraduzPrint\config.json — o MESMO arquivo que a versao
/// Python usa, para pasta de salvar e afins continuarem valendo depois da troca.
/// </summary>
internal static class Config
{
    internal static readonly string Pasta =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TraduzPrint");

    private static string Caminho => Path.Combine(Pasta, "config.json");

    public static string PastaSalvar { get; set; } = "";

    /// <summary>
    /// Chave de uma API oficial de traducao (Google Cloud, v2). Vazia = usa os
    /// endpoints livres. Serve para quem traduz em volume nao depender do throttle.
    /// </summary>
    public static string ChaveApi { get; set; } = "";

    public static void Carregar()
    {
        try
        {
            if (!File.Exists(Caminho))
                return;
            using var documento = JsonDocument.Parse(File.ReadAllText(Caminho));
            if (documento.RootElement.TryGetProperty("pasta_salvar", out var valor) &&
                valor.ValueKind == JsonValueKind.String)
                PastaSalvar = valor.GetString() ?? "";

            if (documento.RootElement.TryGetProperty("chave_api", out var chave) &&
                chave.ValueKind == JsonValueKind.String)
                ChaveApi = (chave.GetString() ?? "").Trim();

            // quem preferir nao mexer no arquivo pode por a chave na variavel de ambiente
            if (ChaveApi.Length == 0)
                ChaveApi = (Environment.GetEnvironmentVariable("TRADUZPRINT_CHAVE") ?? "").Trim();
        }
        catch
        {
            // configuracao quebrada nao pode impedir a captura
        }
    }

    public static void GravarPastaSalvar(string pasta)
    {
        PastaSalvar = pasta;
        try
        {
            Directory.CreateDirectory(Pasta);
            JsonNode? raiz = null;
            if (File.Exists(Caminho))
            {
                try { raiz = JsonNode.Parse(File.ReadAllText(Caminho)); } catch { raiz = null; }
            }
            raiz ??= new JsonObject();
            raiz["pasta_salvar"] = pasta;
            File.WriteAllText(Caminho, raiz.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        }
        catch
        {
            // nao ter onde gravar a preferencia nao pode quebrar o salvamento
        }
    }
}
