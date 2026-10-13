using System.Globalization;
using System.Text.RegularExpressions;

namespace MarvimAssistant;

/// <summary>
/// Valores em euros: sempre em cêntimos inteiros dentro do código, e escritos no formato pt-PT nos arquivos e nas mensagens
/// (<c>2,49 €</c>: vírgula decimal, símbolo depois, sem separador de milhar). O formato é estrito porque o valor de um Item é lido
/// de volta do arquivo, que o usuário também edita.
/// </summary>
public static partial class Dinheiro
{
    /// <summary>O valor como se escreve: <c>2,49 €</c>, <c>-0,50 €</c>, <c>1234,00 €</c>.</summary>
    public static string Format(long centimos)
    {
        var sign = centimos < 0 ? "-" : "";
        var abs = centimos < 0 ? (ulong)(-(centimos + 1)) + 1 : (ulong)centimos;
        return $"{sign}{(abs / 100).ToString(CultureInfo.InvariantCulture)},{(abs % 100).ToString("00", CultureInfo.InvariantCulture)} €";
    }

    /// <summary>O que o Item ganha no fim da linha quando tem valor: <c> · 2,49 €</c>.</summary>
    public static string Sufixo(long centimos) => $" · {Format(centimos)}";

    /// <summary>
    /// Separa o sufixo de valor do fim do texto de uma linha de Item. Devolve o texto sem o sufixo e o valor em cêntimos, ou o texto
    /// inteiro e null se a linha não termina com um valor no formato exato (<c>· 2.49 €</c> ou <c>· 2 €</c> ficam no texto).
    /// </summary>
    public static (string Texto, long? Centimos) SepararSufixo(string linha)
    {
        var match = SufixoDeValor().Match(linha);
        if (!match.Success)
            return (linha, null);

        var digits = match.Groups["inteiro"].Value + match.Groups["fracao"].Value;
        if (!long.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var centimos))
            return (linha, null);

        return (match.Groups["texto"].Value, match.Groups["sinal"].Success ? -centimos : centimos);
    }

    [GeneratedRegex(@"^(?<texto>.*\S)\s+·\s+(?<sinal>-)?(?<inteiro>\d+),(?<fracao>\d{2})\s+€$", RegexOptions.Singleline)]
    private static partial Regex SufixoDeValor();
}
