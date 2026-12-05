using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace TraduzPrint;

/// <summary>
/// Janela de configuracoes: pasta dos prints, inicio com o Windows, tecla de
/// captura e a chave opcional da API. Aberta pelo atalho da area de trabalho;
/// o icone da bandeja continua so capturando.
/// </summary>
internal sealed class JanelaConfig : Window
{
    private static readonly Brush Texto = new SolidColorBrush(Color.FromRgb(0xED, 0xED, 0xF2));
    private static readonly Brush Fraco = new SolidColorBrush(Color.FromRgb(0x8D, 0x8D, 0x9E));
    private static readonly Brush Linha = new SolidColorBrush(Color.FromRgb(0x25, 0x25, 0x2D));
    private static readonly Brush Verde = new SolidColorBrush(Color.FromRgb(0x3F, 0xB9, 0x50));
    private static readonly Brush Ambar = new SolidColorBrush(Color.FromRgb(0xE3, 0xB3, 0x41));

    private readonly Atalho _atalho;
    private readonly TextBlock _caminho;
    private readonly CheckBox _inicio;
    private readonly TextBox _chave;
    private readonly TextBlock _avisoChave;
    private readonly TextBlock _textoAtalho;
    private readonly Border _pilula;
    private readonly TextBlock _pilulaTexto;
    private readonly TextBlock _status;
    private readonly TextBlock _avisoAtalho;
    private readonly Dictionary<string, Button> _chips = new();
    private ScrollViewer _rolagem = null!;
    private ScrollBar? _barra;
    private bool _capturando;

    public event Action? PastaMudou;
    public event Action? AtalhoMudou;

    public JanelaConfig(Atalho atalho)
    {
        _atalho = atalho;
        Resources = Tema.Recursos();

        Title = "TraduzPrint — configurações";
        Width = 620;
        SizeToContent = SizeToContent.Height;
        MaxHeight = SystemParameters.WorkArea.Height - 32;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FontFamily = Tema.Fonte;
        Foreground = Texto;
        UseLayoutRounding = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);

        var raiz = new Grid();
        raiz.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        raiz.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        raiz.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // ---- cabecalho ----
        var cabecalho = new Grid { Margin = new Thickness(16, 12, 12, 10), Background = Brushes.Transparent };
        cabecalho.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        cabecalho.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        cabecalho.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var marca = MontarMarca();
        cabecalho.Children.Add(marca);

        var titulos = new StackPanel
        {
            Margin = new Thickness(11, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        titulos.Children.Add(new TextBlock
        {
            Text = "TraduzPrint",
            FontSize = 16,
            FontWeight = FontWeights.SemiBold,
            Foreground = Texto,
        });
        titulos.Children.Add(new TextBlock
        {
            Text = "configurações",
            FontSize = 11.5,
            Foreground = Fraco,
            Margin = new Thickness(0, 1, 0, 0),
        });
        Grid.SetColumn(titulos, 1);
        cabecalho.Children.Add(titulos);

        Button fechar = Botao("✕", Fechar, "BotaoFantasma");
        fechar.Width = 32;
        fechar.Height = 32;
        fechar.Padding = new Thickness(0);
        fechar.FontSize = 12;
        fechar.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(fechar, 2);
        cabecalho.Children.Add(fechar);

        cabecalho.MouseLeftButtonDown += (_, e) =>
        {
            if (e.ButtonState == MouseButtonState.Pressed)
                DragMove();
        };

        var topo = new StackPanel();
        topo.Children.Add(cabecalho);
        topo.Children.Add(new Border { Height = 1, Background = Linha });
        Grid.SetRow(topo, 0);
        raiz.Children.Add(topo);

        // ---- corpo ----
        var corpo = new StackPanel { Margin = new Thickness(18, 12, 18, 0) };

        // pasta
        var pilhaPasta = new StackPanel();
        _caminho = new TextBlock
        {
            Text = Config.PastaSalvar.Length == 0 ? "nenhuma pasta escolhida" : Config.PastaSalvar,
            Foreground = Texto,
            FontFamily = Tema.Mono,
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
        };
        pilhaPasta.Children.Add(_caminho);
        var botoesPasta = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0) };
        botoesPasta.Children.Add(Botao("Escolher pasta", EscolherPasta, "BotaoPrimario"));
        Button abrir = Botao("Abrir pasta", AbrirPasta);
        abrir.Margin = new Thickness(8, 0, 0, 0);
        botoesPasta.Children.Add(abrir);
        pilhaPasta.Children.Add(botoesPasta);
        corpo.Children.Add(Bloco("ONDE SALVAR OS PRINTS", pilhaPasta));

        // comportamento
        _inicio = new CheckBox
        {
            Content = "Abrir junto com o Windows",
            Style = Estilo("Marcar"),
            IsChecked = Inicio.Ativo(),
        };
        _inicio.Checked += (_, _) => TrocarInicio(true);
        _inicio.Unchecked += (_, _) => TrocarInicio(false);
        corpo.Children.Add(Bloco("COMPORTAMENTO", _inicio));

        // atalho
        var pilhaAtalho = new StackPanel();

        _pilula = new Border
        {
            CornerRadius = new CornerRadius(20),
            Padding = new Thickness(9, 3, 9, 3),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _pilulaTexto = new TextBlock { FontSize = 9.5, FontWeight = FontWeights.SemiBold };
        _pilula.Child = _pilulaTexto;

        var linhaAtalho = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(_pilula, Dock.Right);
        linhaAtalho.Children.Add(_pilula);

        _textoAtalho = new TextBlock
        {
            FontFamily = Tema.Mono,
            FontSize = 18,
            FontWeight = FontWeights.SemiBold,
            Foreground = Texto,
            VerticalAlignment = VerticalAlignment.Center,
        };
        linhaAtalho.Children.Add(_textoAtalho);
        pilhaAtalho.Children.Add(linhaAtalho);

        _status = new TextBlock
        {
            Style = Estilo("Dica"),
            Margin = new Thickness(0, 7, 0, 0),
        };
        pilhaAtalho.Children.Add(_status);

        var atalhos = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
        foreach (string pronto in new[] { "PrtScr", "Ctrl+PrtScr", "Alt+PrtScr", "F9" })
        {
            Button escolha = Botao(pronto, () => TentarAplicar(pronto), "Chip");
            escolha.Margin = new Thickness(0, 0, 6, 6);
            _chips[pronto] = escolha;
            atalhos.Children.Add(escolha);
        }

        Button outro = Botao("Outra combinação…", ComecarCaptura, "BotaoFantasma");
        outro.Margin = new Thickness(0, 0, 0, 6);
        outro.Padding = new Thickness(10, 5, 10, 5);
        outro.FontSize = 11.5;
        outro.Foreground = new SolidColorBrush(Color.FromRgb(0x8F, 0xB6, 0xFF));
        atalhos.Children.Add(outro);
        pilhaAtalho.Children.Add(atalhos);

        _avisoAtalho = new TextBlock
        {
            FontSize = 11,
            Foreground = Fraco,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 2, 0, 0),
        };
        pilhaAtalho.Children.Add(_avisoAtalho);
        corpo.Children.Add(Bloco("ATALHO DE CAPTURA", pilhaAtalho));

        // chave da api
        var pilhaChave = new StackPanel();
        pilhaChave.Children.Add(new TextBlock
        {
            Text = "Sem chave o app traduz pelos endpoints livres, com limites. Com a sua chave, o limite passa a ser o da sua conta.",
            Style = Estilo("Dica"),
        });
        _chave = new TextBox
        {
            Text = Config.ChaveApi,
            Style = Estilo("Caixa"),
        };
        var dicaChave = new TextBlock
        {
            Text = "cole a chave aqui",
            FontFamily = Tema.Mono,
            FontSize = 12,
            Foreground = Fraco,
            Margin = new Thickness(13, 0, 12, 0),
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false,
            Visibility = Config.ChaveApi.Length == 0 ? Visibility.Visible : Visibility.Collapsed,
        };
        _chave.TextChanged += (_, _) => dicaChave.Visibility = _chave.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        var molduraChave = new Grid { Margin = new Thickness(0, 11, 0, 0) };
        molduraChave.Children.Add(_chave);
        molduraChave.Children.Add(dicaChave);
        pilhaChave.Children.Add(molduraChave);

        var linhaChave = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 11, 0, 0) };
        linhaChave.Children.Add(Botao("Salvar chave", SalvarChave, "BotaoPrimario"));
        _avisoChave = new TextBlock
        {
            FontSize = 11,
            Foreground = Fraco,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(12, 0, 0, 0),
        };
        linhaChave.Children.Add(_avisoChave);
        pilhaChave.Children.Add(linhaChave);
        var blocoChave = Bloco("CHAVE DA API DO GOOGLE (OPCIONAL)", pilhaChave);
        blocoChave.Margin = new Thickness(0);
        corpo.Children.Add(blocoChave);

        _rolagem = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Style = Estilo("Rolagem"),
            Padding = new Thickness(0, 0, 4, 0),
            Content = corpo,
        };
        _rolagem.ScrollChanged += (_, _) => AjustarBarra();
        Loaded += (_, _) =>
        {
            _rolagem.ApplyTemplate();
            _barra = _rolagem.Template.FindName("PART_VerticalScrollBar", _rolagem) as ScrollBar;
            AjustarBarra();
        };
        Grid.SetRow(_rolagem, 1);
        raiz.Children.Add(_rolagem);

        // ---- rodape ----
        var versao = Assembly.GetExecutingAssembly().GetName().Version;
        var rodape = new Grid { Margin = new Thickness(16, 8, 16, 11) };
        rodape.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        rodape.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var esquerda = new StackPanel();
        esquerda.Children.Add(new TextBlock
        {
            Text = "A bandeja e o atalho continuam só capturando.",
            FontSize = 11,
            Foreground = Fraco,
            TextWrapping = TextWrapping.Wrap,
        });
        esquerda.Children.Add(new TextBlock
        {
            Text = "github.com/pedrimhp777-oss/traduzprint",
            FontSize = 10.5,
            Foreground = new SolidColorBrush(Color.FromRgb(0x63, 0x63, 0x72)),
            Margin = new Thickness(0, 2, 0, 0),
        });
        rodape.Children.Add(esquerda);

        var numero = new TextBlock
        {
            Text = "v" + (versao is null ? "1.0" : versao.ToString(3)),
            FontSize = 10.5,
            FontFamily = Tema.Mono,
            Foreground = new SolidColorBrush(Color.FromRgb(0x63, 0x63, 0x72)),
            VerticalAlignment = VerticalAlignment.Bottom,
        };
        Grid.SetColumn(numero, 1);
        rodape.Children.Add(numero);

        var baixo = new StackPanel();
        baixo.Children.Add(new Border { Height = 1, Background = Linha });
        baixo.Children.Add(rodape);
        Grid.SetRow(baixo, 2);
        raiz.Children.Add(baixo);

        Content = new Border
        {
            Margin = new Thickness(14),
            Background = new SolidColorBrush(Color.FromRgb(0x13, 0x13, 0x16)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(0x2A, 0x2A, 0x33)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14),
            Effect = new DropShadowEffect
            {
                BlurRadius = 26,
                ShadowDepth = 0,
                Opacity = 0.6,
                Color = Colors.Black,
            },
            Child = raiz,
        };

        PreviewKeyDown += AoTeclar;
        MostrarAtalho();
    }

    private static UIElement MontarMarca()
    {
        ImageSource? icone = IconeDoApp();
        var moldura = new Border
        {
            Width = 34,
            Height = 34,
            CornerRadius = new CornerRadius(9),
            VerticalAlignment = VerticalAlignment.Center,
        };

        if (icone is not null)
        {
            moldura.Child = new Image { Source = icone, Stretch = Stretch.Uniform, Margin = new Thickness(3) };
            return moldura;
        }

        moldura.Background = new LinearGradientBrush(
            Color.FromRgb(0x3E, 0x7B, 0xFA),
            Color.FromRgb(0x6B, 0x50, 0xF0),
            45);
        moldura.Child = new TextBlock
        {
            Text = "T",
            Foreground = Brushes.White,
            FontSize = 17,
            FontWeight = FontWeights.Bold,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        return moldura;
    }

    private static ImageSource? IconeDoApp()
    {
        try
        {
            string caminho = Path.Combine(AppContext.BaseDirectory, "icone.ico");
            if (!File.Exists(caminho))
                return null;
            return BitmapFrame.Create(new Uri(caminho), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        }
        catch
        {
            return null;
        }
    }

    private Style Estilo(string chave) => (Style)Resources[chave];

    private Button Botao(string texto, Action acao, string estilo = "Botao")
    {
        var botao = new Button { Content = texto, Style = Estilo(estilo) };
        botao.Click += (_, _) => acao();
        return botao;
    }

    private StackPanel Bloco(string titulo, UIElement conteudo)
    {
        var pilha = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
        pilha.Children.Add(new TextBlock
        {
            Text = titulo,
            Foreground = Fraco,
            FontSize = 10.5,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(2, 0, 0, 7),
        });
        pilha.Children.Add(new Border { Style = Estilo("Cartao"), Child = conteudo });
        return pilha;
    }

    /// <summary>A barra so' aparece quando o conteudo passa mesmo do que cabe.</summary>
    private void AjustarBarra()
    {
        if (_barra is null)
            return;

        var alvo = _rolagem.ExtentHeight - _rolagem.ViewportHeight > 4
            ? Visibility.Visible
            : Visibility.Collapsed;

        if (_barra.Visibility != alvo)
            _barra.Visibility = alvo;
    }

    private void Fechar() => Close();

    /// <summary>Poe a janela em modo de espera: a proxima combinacao apertada vira o atalho.</summary>
    private void ComecarCaptura()
    {
        _capturando = true;
        _textoAtalho.Text = "aperte a combinação…";
        _textoAtalho.FontSize = 15;
        _status.Text = "Escolha agora a tecla que abre a captura.";
        _pilula.Visibility = Visibility.Collapsed;
        _avisoAtalho.Text = "Aperte a combinação agora (Ctrl, Alt ou Shift + uma tecla, ou F1–F24). Esc cancela.";
    }

    private void AoTeclar(object sender, KeyEventArgs e)
    {
        if (!_capturando)
        {
            if (e.Key == Key.Escape)
                Close();
            return;
        }

        e.Handled = true;
        Key tecla = e.Key == Key.System ? e.SystemKey : e.Key;

        if (tecla == Key.Escape)
        {
            _capturando = false;
            _avisoAtalho.Text = "Troca cancelada.";
            MostrarAtalho();
            return;
        }

        if (tecla is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift
            or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin)
            return;

        uint mods = 0;
        if ((Keyboard.Modifiers & ModifierKeys.Control) != 0) mods |= Atalho.ModCtrl;
        if ((Keyboard.Modifiers & ModifierKeys.Alt) != 0) mods |= Atalho.ModAlt;
        if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0) mods |= Atalho.ModShift;
        if ((Keyboard.Modifiers & ModifierKeys.Windows) != 0) mods |= Atalho.ModWin;

        bool sozinhaServe = (tecla >= Key.F1 && tecla <= Key.F24) || tecla == Key.Snapshot;
        if (mods == 0 && !sozinhaServe)
        {
            _avisoAtalho.Text = "Sozinha assim não serve: segure Ctrl, Alt ou Shift junto.";
            return;
        }

        TentarAplicar(Atalho.Descrever(mods, tecla));
    }

    /// <summary>Aplica a combinacao, salva e avisa; se outro programa tomou a tecla, volta pra anterior.</summary>
    private void TentarAplicar(string combinacao)
    {
        string anterior = _atalho.Especificacao;
        _capturando = false;

        if (_atalho.Aplicar(combinacao))
        {
            Config.GravarAtalho(_atalho.Especificacao);
            _avisoAtalho.Text = "Atalho trocado e salvo.";
            AtalhoMudou?.Invoke();
        }
        else
        {
            _atalho.Aplicar(anterior);
            _avisoAtalho.Text = "Essa combinação já está em uso por outro programa — tente outra.";
        }

        MostrarAtalho();
    }

    private void MostrarAtalho()
    {
        _textoAtalho.Text = _atalho.Especificacao;
        _textoAtalho.FontSize = 18;
        _textoAtalho.Foreground = Texto;
        _pilula.Visibility = Visibility.Visible;

        bool ok = _atalho.Registrado;
        _pilula.Background = new SolidColorBrush(ok
            ? Color.FromArgb(0x24, 0x3F, 0xB9, 0x50)
            : Color.FromArgb(0x24, 0xE3, 0xB3, 0x41));
        _pilula.BorderThickness = new Thickness(1);
        _pilula.BorderBrush = new SolidColorBrush(ok
            ? Color.FromArgb(0x55, 0x3F, 0xB9, 0x50)
            : Color.FromArgb(0x55, 0xE3, 0xB3, 0x41));
        _pilulaTexto.Text = ok ? "ATIVO" : "OCUPADO";
        _pilulaTexto.Foreground = ok ? Verde : Ambar;

        _status.Text = ok
            ? "Aperte essa combinação em qualquer programa para capturar."
            : "Essa combinação está tomada por outro programa. Capture pelo ícone da bandeja.";

        foreach (var par in _chips)
            par.Value.Style = Estilo(string.Equals(par.Key, _atalho.Especificacao, StringComparison.OrdinalIgnoreCase)
                ? "ChipAtivo"
                : "Chip");
    }

    private void EscolherPasta()
    {
        using var dialogo = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = "Onde salvar os prints",
            UseDescriptionForTitle = true,
            SelectedPath = Directory.Exists(Config.PastaSalvar) ? Config.PastaSalvar : "",
        };
        if (dialogo.ShowDialog() != System.Windows.Forms.DialogResult.OK)
            return;
        Config.GravarPastaSalvar(dialogo.SelectedPath);
        _caminho.Text = Config.PastaSalvar;
        PastaMudou?.Invoke();
    }

    private void AbrirPasta()
    {
        string pasta = Config.PastaSalvar;
        if (pasta.Length == 0 || !Directory.Exists(pasta))
        {
            EscolherPasta();
            return;
        }
        Process.Start(new ProcessStartInfo("explorer.exe", "\"" + pasta + "\"") { UseShellExecute = true });
    }

    private static void TrocarInicio(bool ligado)
    {
        Inicio.Definir(ligado);
        Program.Log("iniciar com o Windows: " + (ligado ? "ligado" : "desligado"));
    }

    private void SalvarChave()
    {
        Config.GravarChaveApi(_chave.Text.Trim());
        _avisoChave.Text = Config.ChaveApi.Length == 0
            ? "Chave apagada: volta para os endpoints livres."
            : "Chave salva.";
    }
}
