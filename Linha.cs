using System.Windows;

namespace TraduzPrint;

/// <summary>Uma linha de texto achada na tela: onde ela esta e o que diz.</summary>
internal sealed class Linha
{
    public Rect Caixa;
    public string Texto = "";
    public string Traduzido = "";

    /// <summary>Ha' traducao para escrever? Se nao, os pixels originais ficam como estao.</summary>
    public bool Traduzida;

    public Linha(Rect caixa, string texto)
    {
        Caixa = caixa;
        Texto = texto;
    }

    /// <summary>O que vai ser escrito: a traducao, se houver; senao o original.</summary>
    public string Saida => string.IsNullOrWhiteSpace(Traduzido) ? Texto : Traduzido;
}
