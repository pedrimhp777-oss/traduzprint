using System;
using Microsoft.Win32;

namespace TraduzPrint;

/// <summary>
/// Ligar e desligar a entrada do programa na inicializacao do Windows, pelo
/// HKCU\...\Run — sem admin, sem atalho na pasta de inicializacao.
/// </summary>
internal static class Inicio
{
    private const string Chave = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Nome = "TraduzPrint";

    public static bool Ativo()
    {
        try
        {
            using var chave = Registry.CurrentUser.OpenSubKey(Chave);
            return chave?.GetValue(Nome) is string valor &&
                   valor.Contains(Executavel, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    public static void Definir(bool ligado)
    {
        try
        {
            using var chave = Registry.CurrentUser.CreateSubKey(Chave);
            if (chave is null)
                return;
            if (ligado)
                chave.SetValue(Nome, "\"" + Executavel + "\"");
            else
                chave.DeleteValue(Nome, false);
        }
        catch (Exception exc)
        {
            Program.Log("nao consegui mexer na inicializacao: " + exc.Message);
        }
    }

    private static string Executavel => Environment.ProcessPath ?? "";
}
