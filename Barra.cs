using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;

namespace TraduzPrint;

/// <summary>
/// Barra de ferramentas flutuante. A ordem e as palavras sao as mesmas da versao
/// Python: quem ja' usava nao precisa reaprender nada.
/// </summary>
internal sealed class Barra : Border
{
    private const string Modelo = @"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                 xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
                 TargetType='Button'>
  <Border x:Name='fundo' CornerRadius='4' Background='{TemplateBinding Background}' Padding='11,6'>
    <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
  </Border>
  <ControlTemplate.Triggers>
    <Trigger Property='IsMouseOver' Value='True'>
      <Setter TargetName='fundo' Property='Background' Value='#3B3B3B'/>
    </Trigger>
    <Trigger Property='IsPressed' Value='True'>
      <Setter TargetName='fundo' Property='Background' Value='#525252'/>
    </Trigger>
    <Trigger Property='IsEnabled' Value='False'>
      <Setter Property='Opacity' Value='0.45'/>
    </Trigger>
  </ControlTemplate.Triggers>
</ControlTemplate>";

    private readonly Button _copiar;
    private readonly Button _salvar;
    private readonly Button _traduzir;
    private readonly Button _texto;
    private readonly Button _refazer;
    private readonly Button _fechar;

    public event Action? CopiarPedido;
    public event Action? SalvarPedido;
    public event Action? TraduzirPedido;
    public event Action? TextoPedido;
    public event Action? RefazerPedido;
    public event Action? FecharPedido;

    public Barra()
    {
        Background = new SolidColorBrush(Color.FromArgb(238, 30, 30, 30));
        BorderBrush = new SolidColorBrush(Color.FromArgb(60, 255, 255, 255));
        BorderThickness = new Thickness(1);
        CornerRadius = new CornerRadius(7);
        Padding = new Thickness(4);

        var pilha = new StackPanel { Orientation = Orientation.Horizontal };
        _copiar = Botao("Copiar", () => CopiarPedido?.Invoke(), "#2F6F3F");
        _salvar = Botao("Salvar…", () => SalvarPedido?.Invoke());
        _traduzir = Botao("Traduzir", () => TraduzirPedido?.Invoke(), "#7A3D1F");
        _texto = Botao("Texto", () => TextoPedido?.Invoke());
        _refazer = Botao("Tentar de novo", () => RefazerPedido?.Invoke());
        _fechar = Botao("Fechar", () => FecharPedido?.Invoke());

        pilha.Children.Add(_copiar);
        pilha.Children.Add(_salvar);
        pilha.Children.Add(_traduzir);
        pilha.Children.Add(_texto);
        pilha.Children.Add(_refazer);
        pilha.Children.Add(_fechar);
        Child = pilha;
    }

    /// <summary>O botao de traduzir vira "Original" quando a traducao esta na tela.</summary>
    public bool MostrandoTraduzido
    {
        set => _traduzir.Content = value ? "Original" : "Traduzir";
    }

    /// <summary>Enquanto le' e traduz, a barra avisa e nao aceita clique.</summary>
    public bool Ocupado
    {
        set
        {
            _traduzir.Content = value ? "lendo e traduzindo…" : "Traduzir";
            _copiar.IsEnabled = _salvar.IsEnabled = _texto.IsEnabled = _refazer.IsEnabled = !value;
            _traduzir.IsEnabled = !value;
        }
    }

    private static Button Botao(string texto, Action acao, string? fundo = null)
    {
        var botao = new Button
        {
            Content = texto,
            Foreground = Brushes.White,
            Background = fundo is null ? Brushes.Transparent : new SolidColorBrush((Color)ColorConverter.ConvertFromString(fundo)),
            BorderThickness = new Thickness(0),
            FontSize = 12,
            Cursor = Cursors.Hand,
            Template = (ControlTemplate)XamlReader.Parse(Modelo),
            Focusable = false,
        };
        botao.Click += (_, _) => acao();
        return botao;
    }
}
