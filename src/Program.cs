using System;
using System.Threading;
using System.Windows;

namespace TraduzPrint;

internal static class Program
{
    private static Application _app = null!;
    private static Bandeja? _bandeja;
    private static Atalho? _atalho;
    private static Mutex? _trava;
    private static EventWaitHandle? _pedido;
    private static EventWaitHandle? _pedidoConfig;
    private static JanelaConfig? _config;

    [STAThread]
    private static void Main(string[] args)
    {
        Config.Carregar();
        _app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };

        // erro nao tratado vira linha no log em vez de sumir calado
        _app.DispatcherUnhandledException += (_, e) => Log("erro na interface: " + e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log("erro grave: " + e.ExceptionObject);

        bool bench = Array.IndexOf(args, "--bench") >= 0;
        string? salvarTeste = null;
        string? imagemTeste = null;
        string? editorTeste = null;
        bool autoTeste = false;
        bool soOcr = Array.IndexOf(args, "--ocr-teste") >= 0;
        bool capturarAoAbrir = Array.IndexOf(args, "--capturar") >= 0;
        bool abrirConfig = Array.IndexOf(args, "--config") >= 0 ||
                           Array.IndexOf(args, "--configuracoes") >= 0;
        string idioma = "en";
        foreach (var argumento in args)
        {
            if (argumento.StartsWith("--salvar-teste=", StringComparison.Ordinal))
                salvarTeste = argumento["--salvar-teste=".Length..];
            else if (argumento.StartsWith("--traduzir-teste=", StringComparison.Ordinal))
                imagemTeste = argumento["--traduzir-teste=".Length..];
            else if (argumento.StartsWith("--editor-teste=", StringComparison.Ordinal))
                editorTeste = argumento["--editor-teste=".Length..];
            else if (argumento.StartsWith("--teste-editor=", StringComparison.Ordinal))
            {
                editorTeste = argumento["--teste-editor=".Length..];
                autoTeste = true;
            }
            else if (argumento.StartsWith("--idioma=", StringComparison.Ordinal))
                idioma = argumento["--idioma=".Length..];
        }

        // desliga a traducao de proposito: serve para conferir o caminho da falha
        if (Array.IndexOf(args, "--sem-rede") >= 0)
            Traducao.SemRede = true;

        if (imagemTeste is not null)
        {
            _app.Startup += async (_, _) =>
            {
                await Bancada.RodarAsync(imagemTeste!, idioma, soOcr);
                _app.Shutdown();
            };
            _app.Run();
            return;
        }

        if (bench || salvarTeste is not null || editorTeste is not null)
        {
            // modo de teste: uma janela, sem bandeja e sem atalho
            _app.Startup += (_, _) =>
            {
                var janela = new JanelaCaptura(bench, salvarTeste, editorTeste, autoTeste);
                janela.Closed += (_, _) => _app.Shutdown();
                janela.Show();
            };
            _app.Run();
            return;
        }

        // modo normal: fica de tocaia, PrtScr abre a captura
        bool dono;
        _trava = new Mutex(true, "TraduzPrint.instancia", out dono);
        _pedido = new EventWaitHandle(false, EventResetMode.AutoReset, "TraduzPrint.capturar");
        _pedidoConfig = new EventWaitHandle(false, EventResetMode.AutoReset, "TraduzPrint.config");
        if (!dono)
        {
            // ja' existe uma instancia de tocaia: manda o recado e esta' sai calada
            if (capturarAoAbrir)
                _pedido.Set();
            else
                _pedidoConfig.Set();
            return;
        }

        _app.Startup += (_, _) =>
        {
            _atalho = new Atalho(Config.AtalhoCaptura);
            _atalho.Pressionado += Capturar;

            _bandeja = new Bandeja(_atalho.Registrado, _atalho.Especificacao);
            _bandeja.CapturarPedido += Capturar;
            _bandeja.PastaPedido += EscolherPasta;
            _bandeja.AbrirPastaPedido += AbrirPasta;
            _bandeja.InicioPedido += AlternarInicio;
            _bandeja.SairPedido += Sair;
            _bandeja.MostrarPasta(Config.PastaSalvar);
            _bandeja.MostrarInicio(Inicio.Ativo());

            // abrir de novo (atalho da area de trabalho) vira pedido de captura
            new Thread(() =>
            {
                var esperas = new WaitHandle[] { _pedido!, _pedidoConfig! };
                while (true)
                {
                    int quem = WaitHandle.WaitAny(esperas);
                    _app.Dispatcher.BeginInvoke(quem == 0 ? new Action(Capturar) : AbrirConfig);
                }
            })
            { IsBackground = true, Name = "pedidos" }.Start();

            if (capturarAoAbrir)
                _app.Dispatcher.BeginInvoke(new Action(Capturar));
            else if (abrirConfig)
                _app.Dispatcher.BeginInvoke(new Action(AbrirConfig));

            if (!_atalho.Registrado)
                Log(_atalho.Especificacao + " ja estava ocupado por outro programa; use a bandeja");
        };
        _app.Run();
    }

    /// <summary>Configuracoes: uma janela so', reaproveitada se ja' estiver aberta.</summary>
    private static void AbrirConfig()
    {
        if (_config is { IsLoaded: true })
        {
            _config.Activate();
            return;
        }

        _config = new JanelaConfig(_atalho!);
        _config.PastaMudou += () => _bandeja?.MostrarPasta(Config.PastaSalvar);
        _config.AtalhoMudou += () => _bandeja?.MostrarAtalho(_atalho!.Especificacao, _atalho!.Registrado);
        _config.Closed += (_, _) => _config = null;
        _config.Show();
        _config.Activate();
    }

    private static void Capturar()
    {
        foreach (Window aberta in _app.Windows)
            if (aberta is JanelaCaptura)
                return;                        // ja tem uma captura em andamento

        try
        {
            var janela = new JanelaCaptura();
            janela.Show();
            janela.Activate();
        }
        catch (Exception exc)
        {
            Log("falha ao capturar: " + exc.Message);
        }
    }

    /// <summary>Pasta onde os prints caem: a mesma de antes, se o Pedro ja' escolheu.</summary>
    private static void EscolherPasta()
    {
        using var dialogo = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = "Onde salvar os prints",
            UseDescriptionForTitle = true,
            SelectedPath = System.IO.Directory.Exists(Config.PastaSalvar) ? Config.PastaSalvar : "",
        };

        if (dialogo.ShowDialog() != System.Windows.Forms.DialogResult.OK)
            return;

        Config.GravarPastaSalvar(dialogo.SelectedPath);
        _bandeja?.MostrarPasta(Config.PastaSalvar);
    }

    private static void AbrirPasta()
    {
        string pasta = Config.PastaSalvar;
        if (pasta.Length == 0 || !System.IO.Directory.Exists(pasta))
        {
            Log("pasta de salvar ainda nao existe: " + pasta);
            EscolherPasta();
            return;
        }

        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", $"\"{pasta}\"")
        {
            UseShellExecute = true,
        });
    }

    private static void AlternarInicio()
    {
        Inicio.Definir(!Inicio.Ativo());
        _bandeja?.MostrarInicio(Inicio.Ativo());
        Log("iniciar com o Windows: " + (Inicio.Ativo() ? "ligado" : "desligado"));
    }

    private static void Sair()
    {
        _bandeja?.Dispose();
        _atalho?.Dispose();
        _trava?.ReleaseMutex();
        _app.Shutdown();
    }

    internal static void Log(string texto)
    {
        try
        {
            System.IO.File.AppendAllText(
                System.IO.Path.Combine(AppContext.BaseDirectory, "eventos.log"),
                DateTime.Now.ToString("HH:mm:ss.fff") + " " + texto + Environment.NewLine);
        }
        catch
        {
            // registro e' conveniencia
        }
    }
}
