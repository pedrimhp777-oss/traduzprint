using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Interop;

namespace TraduzPrint;

/// <summary>
/// Atalho global de captura, configuravel: guarda a combinacao como texto
/// ("PrtScr", "Ctrl+PrtScr", "Alt+F9"...) e registra numa janela invisivel.
/// </summary>
internal sealed class Atalho : IDisposable
{
    private const int Id = 0xB001;
    private const uint ModNoRepeat = 0x4000;
    private const int WM_HOTKEY = 0x0312;

    internal const uint ModAlt = 0x0001;
    internal const uint ModCtrl = 0x0002;
    internal const uint ModShift = 0x0004;
    internal const uint ModWin = 0x0008;

    private readonly HwndSource _fonte;
    private bool _ligado;

    [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modificadores, uint tecla);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hwnd, int id);

    public event Action? Pressionado;

    public bool Registrado { get; private set; }

    /// <summary>A combinacao que esta valendo, no formato que o config.json guarda.</summary>
    public string Especificacao { get; private set; } = "PrtScr";

    public Atalho(string? especificacao = null)
    {
        var parametros = new HwndSourceParameters("TraduzPrint atalho")
        {
            Width = 0,
            Height = 0,
            WindowStyle = 0,
        };
        _fonte = new HwndSource(parametros);
        _fonte.AddHook(Filtrar);
        Aplicar(string.IsNullOrWhiteSpace(especificacao) ? "PrtScr" : especificacao!);
    }

    /// <summary>Troca a combinacao. Devolve false quando outro programa ja tomou a tecla.</summary>
    public bool Aplicar(string especificacao)
    {
        if (_ligado)
        {
            UnregisterHotKey(_fonte.Handle, Id);
            _ligado = false;
        }

        (uint mods, uint vk) = Analisar(especificacao);
        Registrado = RegisterHotKey(_fonte.Handle, Id, mods | ModNoRepeat, vk);
        if (Registrado)
        {
            _ligado = true;
            Especificacao = Descrever(mods, vk);
        }
        return Registrado;
    }

    private IntPtr Filtrar(IntPtr hwnd, int mensagem, IntPtr wParam, IntPtr lParam, ref bool tratado)
    {
        if (mensagem == WM_HOTKEY && wParam.ToInt32() == Id)
        {
            tratado = true;
            Pressionado?.Invoke();
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        if (_ligado)
            UnregisterHotKey(_fonte.Handle, Id);
        _fonte.RemoveHook(Filtrar);
        _fonte.Dispose();
    }

    // ---------- texto <-> teclas ----------

    public static string Descrever(uint mods, Key tecla) =>
        Descrever(mods, (uint)KeyInterop.VirtualKeyFromKey(tecla));

    public static string Descrever(uint mods, uint vk)
    {
        var partes = new List<string>();
        if ((mods & ModCtrl) != 0) partes.Add("Ctrl");
        if ((mods & ModAlt) != 0) partes.Add("Alt");
        if ((mods & ModShift) != 0) partes.Add("Shift");
        if ((mods & ModWin) != 0) partes.Add("Win");
        partes.Add(Nome(vk));
        return string.Join("+", partes);
    }

    public static (uint mods, uint vk) Analisar(string? texto)
    {
        uint mods = 0;
        uint vk = 0x2C;                     // sem nada valido, PrtScr
        foreach (string bruto in (texto ?? "").Split('+', StringSplitOptions.RemoveEmptyEntries))
        {
            string parte = bruto.Trim();
            switch (parte.ToLowerInvariant())
            {
                case "ctrl":
                case "control":
                    mods |= ModCtrl;
                    continue;
                case "alt":
                    mods |= ModAlt;
                    continue;
                case "shift":
                    mods |= ModShift;
                    continue;
                case "win":
                case "windows":
                    mods |= ModWin;
                    continue;
            }
            vk = VirtualKey(parte);
        }
        return (mods, vk);
    }

    private static uint VirtualKey(string parte)
    {
        string p = parte.ToUpperInvariant();
        if (p is "PRTSCR" or "PRINTSCREEN" or "SNAPSHOT") return 0x2C;
        if (p == "SPACE") return 0x20;
        if (p.Length >= 2 && p[0] == 'F' && int.TryParse(p[1..], out int numero) && numero >= 1 && numero <= 24)
            return (uint)(0x70 + numero - 1);
        if (p.Length == 1 && char.IsLetter(p[0])) return p[0];
        if (p.Length == 1 && char.IsDigit(p[0])) return p[0];
        if (p.Length == 2 && p[0] == 'D' && char.IsDigit(p[1])) return p[1];
        return 0x2C;
    }

    private static string Nome(uint vk)
    {
        if (vk == 0x2C) return "PrtScr";
        if (vk >= 0x70 && vk <= 0x87) return "F" + (vk - 0x70 + 1);
        if (vk >= 0x41 && vk <= 0x5A) return ((char)vk).ToString();
        if (vk >= 0x30 && vk <= 0x39) return ((char)vk).ToString();
        if (vk == 0x20) return "Space";
        return "0x" + vk.ToString("X2");
    }
}