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

    /// <summary>Combinacao que abre a captura, no formato "PrtScr", "Ctrl+PrtScr"...</summary>
    public static string AtalhoCaptura { get; set; } = "PrtScr";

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

            if (documento.RootElement.TryGetProperty("atalho", out var atalho) &&
                atalho.ValueKind == JsonValueKind.String)
            {
                string texto = (atalho.GetString() ?? "").Trim();
                if (texto.Length > 0)
                    AtalhoCaptura = texto;
            }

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
        GravarCampo("pasta_salvar", pasta);
    }

    public static void GravarChaveApi(string chave)
    {
        ChaveApi = (chave ?? "").Trim();
        GravarCampo("chave_api", ChaveApi);
    }

    public static void GravarAtalho(string especificacao)
    {
        AtalhoCaptura = especificacao;
        GravarCampo("atalho", especificacao);
    }

    /// <summary>Grava um campo sem atropelar o resto do arquivo (que a versao Python tambem le').</summary>
    private static void GravarCampo(string campo, string valor)
    {
        try
        {
            Directory.CreateDirectory(Pasta);
            JsonNode? raiz = null;
            if (File.Exists(Caminho))
            {
                try { raiz = JsonNode.Parse(File.ReadAllText(Caminho)); } catch { raiz = null; }
            }
            raiz ??= new JsonObject();
            raiz[campo] = valor;
            File.WriteAllText(Caminho, raiz.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        }
        catch
        {
            // nao ter onde gravar a preferencia nao pode quebrar o salvamento
        }
    }
}
