using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;

namespace TraduzPrint;

/// <summary>
/// Guarda as traducoes ja' feitas em %APPDATA%\TraduzPrint\cache-traducao.json.
///
/// Serve para tres coisas: nao repetir a mesma consulta, deixar o "Tentar de novo"
/// instantaneo e reduzir a chance de o Google apertar o throttle de quem usa muito.
/// </summary>
internal static class CacheTraducao
{
    private const int Limite = 3000;   // passa disso, sai o que faz mais tempo que ninguem pede

    private static readonly Dictionary<string, Dictionary<string, string>> Mapas =
        new(StringComparer.Ordinal);

    private static readonly Dictionary<(string Par, string Texto), long> Uso = new();

    private static long _relogio;
    private static bool _carregado;
    private static bool _sujo;

    private static string Caminho => Path.Combine(Config.Pasta, "cache-traducao.json");

    public static bool Tentar(string de, string para, string texto, out string traducao)
    {
        Carregar();
        traducao = "";
        string par = Par(de, para);
        if (!Mapas.TryGetValue(par, out var mapa) || !mapa.TryGetValue(texto, out var achado))
            return false;

        Uso[(par, texto)] = ++_relogio;
        traducao = achado;
        return true;
    }

    public static void Guardar(string de, string para, string texto, string traducao)
    {
        Carregar();
        string par = Par(de, para);
        if (!Mapas.TryGetValue(par, out var mapa))
            Mapas[par] = mapa = new Dictionary<string, string>(StringComparer.Ordinal);

        mapa[texto] = traducao;
        Uso[(par, texto)] = ++_relogio;
        _sujo = true;
    }

    /// <summary>Grava se mudou alguma coisa. Cache nao pode atrapalhar a captura: falhou, segue.</summary>
    public static void Salvar()
    {
        if (!_sujo)
            return;

        try
        {
            Aparar();
            var raiz = new JsonObject();
            foreach (var (par, mapa) in Mapas)
            {
                var objeto = new JsonObject();
                foreach (var (texto, traducao) in mapa)
                    objeto[texto] = traducao;
                raiz[par] = objeto;
            }

            Directory.CreateDirectory(Config.Pasta);
            string temporario = Caminho + ".tmp";
            File.WriteAllText(temporario, raiz.ToJsonString());
            File.Move(temporario, Caminho, true);
            _sujo = false;
        }
        catch
        {
            // nao ter onde gravar nao pode impedir a traducao de aparecer
        }
    }

    private static void Carregar()
    {
        if (_carregado)
            return;
        _carregado = true;

        try
        {
            if (!File.Exists(Caminho))
                return;
            if (JsonNode.Parse(File.ReadAllText(Caminho)) is not JsonObject raiz)
                return;

            foreach (var (par, valor) in raiz)
            {
                if (valor is not JsonObject objeto)
                    continue;

                var mapa = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var (texto, traducao) in objeto)
                {
                    if (traducao is JsonValue v && v.TryGetValue<string>(out var s) &&
                        !string.IsNullOrWhiteSpace(s))
                    {
                        mapa[texto] = s;
                        Uso[(par, texto)] = ++_relogio;
                    }
                }

                if (mapa.Count > 0)
                    Mapas[par] = mapa;
            }
        }
        catch
        {
            Mapas.Clear();
            Uso.Clear();
        }
    }

    private static void Aparar()
    {
        int total = Mapas.Sum(m => m.Value.Count);
        if (total <= Limite)
            return;

        foreach (var chave in Uso.OrderBy(u => u.Value).Take(total - Limite).Select(u => u.Key).ToList())
        {
            if (Mapas.TryGetValue(chave.Par, out var mapa))
                mapa.Remove(chave.Texto);
            Uso.Remove(chave);
        }
    }

    private static string Par(string de, string para) => de + "|" + para;
}
