using System;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace TraduzPrint;

/// <summary>Atalho global do PrtScr, registrado numa janela invisivel.</summary>
internal sealed class Atalho : IDisposable
{
    private const int Id = 0xB001;
    private const uint ModNoRepeat = 0x4000;
    private const uint VkSnapshot = 0x2C;         // PrtScr
    private const int WM_HOTKEY = 0x0312;

    private readonly HwndSource _fonte;

    [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modificadores, uint tecla);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hwnd, int id);

    public event Action? Pressionado;

    public bool Registrado { get; }

    public Atalho()
    {
        var parametros = new HwndSourceParameters("TraduzPrint atalho")
        {
            Width = 0,
            Height = 0,
            WindowStyle = 0,
        };
        _fonte = new HwndSource(parametros);
        _fonte.AddHook(Filtrar);
        Registrado = RegisterHotKey(_fonte.Handle, Id, ModNoRepeat, VkSnapshot);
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
        if (Registrado)
            UnregisterHotKey(_fonte.Handle, Id);
        _fonte.RemoveHook(Filtrar);
        _fonte.Dispose();
    }
}
