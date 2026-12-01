using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Markup;
using System.Windows.Media;

namespace TraduzPrint;

/// <summary>Tema escuro da janela de configuracoes: cores, fontes e estilos prontos.</summary>
internal static class Tema
{
    public static readonly FontFamily Fonte = new("Segoe UI Variable Text, Segoe UI");
    public static readonly FontFamily Mono = new("Cascadia Mono, Consolas");

    public static ResourceDictionary Recursos() => (ResourceDictionary)XamlReader.Parse(Xaml);

    private const string Xaml = @"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                    xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
                    >


  <SolidColorBrush x:Key='Fundo' Color='#131316'/>
  <SolidColorBrush x:Key='CartaoFundo' Color='#191920'/>
  <SolidColorBrush x:Key='Linha' Color='#25252D'/>
  <SolidColorBrush x:Key='Texto' Color='#EDEDF2'/>
  <SolidColorBrush x:Key='Fraco' Color='#8D8D9E'/>
  <SolidColorBrush x:Key='Acento' Color='#3E7BFA'/>

  <Style x:Key='RotuloSecao' TargetType='TextBlock'>
    <Setter Property='Foreground' Value='#8D8D9E'/>
    <Setter Property='FontSize' Value='10.5'/>
    <Setter Property='FontWeight' Value='SemiBold'/>
    <Setter Property='Margin' Value='2,0,0,7'/>
  </Style>

  <Style x:Key='Dica' TargetType='TextBlock'>
    <Setter Property='Foreground' Value='#8D8D9E'/>
    <Setter Property='FontSize' Value='11.5'/>
    <Setter Property='TextWrapping' Value='Wrap'/>
  </Style>

  <Style x:Key='Cartao' TargetType='Border'>
    <Setter Property='Background' Value='#191920'/>
    <Setter Property='BorderBrush' Value='#26262E'/>
    <Setter Property='BorderThickness' Value='1'/>
    <Setter Property='CornerRadius' Value='12'/>
    <Setter Property='Padding' Value='15,12,15,12'/>
  </Style>

  <Style x:Key='Botao' TargetType='Button'>
    <Setter Property='Foreground' Value='#EDEDF2'/>
    <Setter Property='FontSize' Value='12.5'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Padding' Value='14,7'/>
    <Setter Property='Background' Value='#232329'/>
    <Setter Property='BorderBrush' Value='#31313A'/>
    <Setter Property='SnapsToDevicePixels' Value='True'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='Button'>
          <Border x:Name='fundo' CornerRadius='8' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' Padding='{TemplateBinding Padding}'>
            <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'>
              <Setter TargetName='fundo' Property='Background' Value='#2B2B34'/>
              <Setter TargetName='fundo' Property='BorderBrush' Value='#3A3A46'/>
            </Trigger>
            <Trigger Property='IsPressed' Value='True'>
              <Setter TargetName='fundo' Property='Background' Value='#34343F'/>
            </Trigger>
            <Trigger Property='IsEnabled' Value='False'>
              <Setter Property='Opacity' Value='0.45'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style x:Key='BotaoPrimario' TargetType='Button' BasedOn='{StaticResource Botao}'>
    <Setter Property='Background' Value='#3E7BFA'/>
    <Setter Property='BorderBrush' Value='#3E7BFA'/>
    <Setter Property='FontWeight' Value='SemiBold'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='Button'>
          <Border x:Name='fundo' CornerRadius='8' Background='{TemplateBinding Background}' BorderThickness='1' BorderBrush='{TemplateBinding BorderBrush}' Padding='{TemplateBinding Padding}'>
            <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'>
              <Setter TargetName='fundo' Property='Background' Value='#5A8FFC'/>
              <Setter TargetName='fundo' Property='BorderBrush' Value='#5A8FFC'/>
            </Trigger>
            <Trigger Property='IsPressed' Value='True'>
              <Setter TargetName='fundo' Property='Background' Value='#3168DE'/>
              <Setter TargetName='fundo' Property='BorderBrush' Value='#3168DE'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style x:Key='BotaoFantasma' TargetType='Button' BasedOn='{StaticResource Botao}'>
    <Setter Property='Background' Value='Transparent'/>
    <Setter Property='BorderBrush' Value='Transparent'/>
    <Setter Property='Foreground' Value='#8D8D9E'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='Button'>
          <Border x:Name='fundo' CornerRadius='8' Background='{TemplateBinding Background}' Padding='{TemplateBinding Padding}'>
            <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'>
              <Setter TargetName='fundo' Property='Background' Value='#232329'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style x:Key='Chip' TargetType='Button' BasedOn='{StaticResource Botao}'>
    <Setter Property='Padding' Value='11,5'/>
    <Setter Property='FontSize' Value='11.5'/>
    <Setter Property='Background' Value='#1F1F26'/>
    <Setter Property='BorderBrush' Value='#2C2C36'/>
    <Setter Property='Foreground' Value='#C9C9D6'/>
    <Setter Property='FontFamily' Value='Cascadia Mono, Consolas'/>
  </Style>

  <Style x:Key='ChipAtivo' TargetType='Button' BasedOn='{StaticResource Chip}'>
    <Setter Property='Background' Value='#1D2F55'/>
    <Setter Property='BorderBrush' Value='#4F8CFF'/>
    <Setter Property='Foreground' Value='#C6DAFF'/>
    <Setter Property='FontWeight' Value='SemiBold'/>
  </Style>

  <Style x:Key='Caixa' TargetType='TextBox'>
    <Setter Property='Foreground' Value='#EDEDF2'/>
    <Setter Property='CaretBrush' Value='#EDEDF2'/>
    <Setter Property='SelectionBrush' Value='#3E7BFA'/>
    <Setter Property='FontFamily' Value='Cascadia Mono, Consolas'/>
    <Setter Property='FontSize' Value='12'/>
    <Setter Property='Padding' Value='10,8,10,8'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='TextBox'>
          <Border x:Name='fundo' CornerRadius='8' Background='#141418' BorderBrush='#2C2C36' BorderThickness='1'>
            <ScrollViewer x:Name='PART_ContentHost' Margin='{TemplateBinding Padding}' VerticalAlignment='Center'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsKeyboardFocused' Value='True'>
              <Setter TargetName='fundo' Property='BorderBrush' Value='#3E7BFA'/>
            </Trigger>
            <Trigger Property='IsMouseOver' Value='True'>
              <Setter TargetName='fundo' Property='BorderBrush' Value='#3A3A48'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style x:Key='Marcar' TargetType='CheckBox'>
    <Setter Property='Foreground' Value='#EDEDF2'/>
    <Setter Property='FontSize' Value='12.5'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='CheckBox'>
          <StackPanel Orientation='Horizontal' Background='Transparent'>
            <Border x:Name='caixa' Width='18' Height='18' CornerRadius='5' Background='#141418' BorderBrush='#3A3A45' BorderThickness='1.5' VerticalAlignment='Center'>
              <Path x:Name='marca' Data='M 1.5 5 L 5 8.5 L 12 1.5' Stroke='#FFFFFF' StrokeThickness='1.8' StrokeStartLineCap='Round' StrokeEndLineCap='Round' StrokeLineJoin='Round' HorizontalAlignment='Center' VerticalAlignment='Center' Visibility='Collapsed'/>
            </Border>
            <ContentPresenter Margin='10,0,0,0' VerticalAlignment='Center'/>
          </StackPanel>
          <ControlTemplate.Triggers>
            <Trigger Property='IsChecked' Value='True'>
              <Setter TargetName='caixa' Property='Background' Value='#3E7BFA'/>
              <Setter TargetName='caixa' Property='BorderBrush' Value='#3E7BFA'/>
              <Setter TargetName='marca' Property='Visibility' Value='Visible'/>
            </Trigger>
            <Trigger Property='IsMouseOver' Value='True'>
              <Setter TargetName='caixa' Property='BorderBrush' Value='#5A8FFC'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style x:Key='BarraFina' TargetType='ScrollBar'>
    <Style.Setters>
      <Setter Property='Width' Value='8'/>
      <Setter Property='Background' Value='Transparent'/>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='ScrollBar'>
            <Grid Background='Transparent'>
              <Track x:Name='PART_Track' IsDirectionReversed='True'>
                <Track.Thumb>
                  <Thumb>
                    <Thumb.Template>
                      <ControlTemplate TargetType='Thumb'>
                        <Border CornerRadius='4' Background='#34343F' Margin='1,2,1,2' MinHeight='28'/>
                      </ControlTemplate>
                    </Thumb.Template>
                  </Thumb>
                </Track.Thumb>
              </Track>
            </Grid>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style.Setters>
    <Style.Triggers>
      <Trigger Property='Maximum' Value='0'>
        <Setter Property='Visibility' Value='Collapsed'/>
      </Trigger>
    </Style.Triggers>
  </Style>

  <Style x:Key='Rolagem' TargetType='ScrollViewer'>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='ScrollViewer'>
          <Grid>
            <Grid.ColumnDefinitions>
              <ColumnDefinition Width='*'/>
              <ColumnDefinition Width='Auto'/>
            </Grid.ColumnDefinitions>
            <ScrollContentPresenter x:Name='PART_ScrollContentPresenter' Grid.Column='0' Margin='{TemplateBinding Padding}'/>
            <ScrollBar x:Name='PART_VerticalScrollBar' Grid.Column='1' Orientation='Vertical' Margin='6,0,0,0' Style='{StaticResource BarraFina}'/>
          </Grid>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

</ResourceDictionary>";
}