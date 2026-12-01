using System;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using Desenho = System.Drawing;

namespace TraduzPrint;

/// <summary>Icone ao lado do relogio: capturar, escolher a pasta, iniciar com o Windows, sair.</summary>
internal sealed class Bandeja : IDisposable
{
    private readonly NotifyIcon _icone;
    private readonly ToolStripMenuItem _pasta;
    private readonly ToolStripMenuItem _inicio;
    private readonly ToolStripMenuItem _capturar;

    public event Action? CapturarPedido;
    public event Action? PastaPedido;
    public event Action? AbrirPastaPedido;
    public event Action? InicioPedido;
    public event Action? SairPedido;

    public Bandeja(bool atalhoOk, string atalho)
    {
        _icone = new NotifyIcon
        {
            Icon = CarregarIcone(),
            Text = atalhoOk ? "TraduzPrint — clique ou " + atalho + " captura" : "TraduzPrint — clique para capturar",
            Visible = true,
        };

        _pasta = new ToolStripMenuItem("Salvar em…", null, (_, _) => PastaPedido?.Invoke());
        _inicio = new ToolStripMenuItem("Iniciar com o Windows", null, (_, _) => InicioPedido?.Invoke());

        _capturar = new ToolStripMenuItem("Capturar agora", null, (_, _) => CapturarPedido?.Invoke())
        {
            ShortcutKeyDisplayString = atalhoOk ? atalho : "",
        };

        var menu = new ContextMenuStrip();
        menu.Items.Add(_capturar);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(_pasta);
        menu.Items.Add(new ToolStripMenuItem("Abrir a pasta dos prints", null, (_, _) => AbrirPastaPedido?.Invoke()));
        menu.Items.Add(_inicio);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem("Sair", null, (_, _) => SairPedido?.Invoke()));

        _icone.ContextMenuStrip = menu;

        // botao esquerdo captura direto; o duplo clique antigo sairia disparando duas vezes
        _icone.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
                CapturarPedido?.Invoke();
        };
    }

    /// <summary>Mostra na dica do menu a pasta que esta' valendo.</summary>
    public void MostrarPasta(string pasta)
    {
        string nome = string.IsNullOrWhiteSpace(pasta) ? "" : Path.GetFileName(pasta.TrimEnd('\\', '/'));
        _pasta.Text = nome.Length == 0 ? "Salvar em…" : "Salvar em: " + nome;
        _pasta.ToolTipText = pasta;
    }

    public void MostrarInicio(bool ligado) => _inicio.Checked = ligado;

    /// <summary>Reflete na dica e no menu a combinacao que acabou de ser escolhida.</summary>
    public void MostrarAtalho(string atalho, bool funcionando)
    {
        _capturar.ShortcutKeyDisplayString = funcionando ? atalho : "";
        _icone.Text = funcionando
            ? "TraduzPrint — clique ou " + atalho + " captura"
            : "TraduzPrint — clique para capturar";
    }

    private static Desenho.Icon CarregarIcone()
    {
        var fluxo = Assembly.GetExecutingAssembly().GetManifestResourceStream("TraduzPrint.icone.ico");
        return fluxo is null ? Desenho.SystemIcons.Application : new Desenho.Icon(fluxo);
    }

    public void Dispose()
    {
        _icone.Visible = false;
        _icone.Dispose();
    }
}
