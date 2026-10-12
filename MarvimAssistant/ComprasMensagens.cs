using System.Text.RegularExpressions;

namespace MarvimAssistant;

/// <summary>Os textos e a leitura do comando <c>/compras</c> e das respostas dele.</summary>
public static partial class ComprasMensagens
{
    public const string CommandName = "compras";

    public const string UsageReply = "Use /compras <itens>, /compras /mes <itens> ou /compras /feito";
    public const string SaveFailedReply = "❌ Erro ao salvar lista";

    /// <summary>
    /// Lê o que vem depois de <c>/compras</c>: um <c>/mes</c> (ou <c>/mês</c>) opcional escolhe a lista do Mês, senão é a da
    /// Semana, e o resto são os Itens. Devolve false se não há Itens ou se o resto começa com <c>/</c> (um subcomando que
    /// este comando não conhece).
    /// </summary>
    public static bool TryParseAdicao(string arguments, out TipoDeLista tipo, out IReadOnlyList<string> itens)
    {
        var rest = arguments.Trim();
        tipo = TipoDeLista.Semana;
        itens = [];

        var mes = MonthFlag().Match(rest);
        if (mes.Success)
        {
            tipo = TipoDeLista.Mes;
            rest = rest[mes.Length..].Trim();
        }

        if (rest.Length == 0 || rest.StartsWith('/'))
            return false;

        itens = ChecklistDeCompras.Split(rest);
        return itens.Count > 0;
    }

    /// <summary>
    /// A resposta a uma adição, sem as partes vazias:
    /// <c>🛒 Lista da Semana: arroz</c>, <c>Já estavam na lista: sal</c> e <c>Voltaram para a lista: café</c>.
    /// </summary>
    public static string Adicao(TipoDeLista tipo, ResultadoDaAdicao result)
    {
        var lines = new List<string>();
        if (result.Adicionados.Count > 0)
            lines.Add($"🛒 {(result.ListaCriada ? "Nova lista" : "Lista")} {tipo.ComArtigo()}: {string.Join(", ", result.Adicionados)}");

        if (result.JaEstavam.Count > 0)
            lines.Add($"Já estavam na lista: {string.Join(", ", result.JaEstavam)}");

        if (result.Voltaram.Count > 0)
            lines.Add($"Voltaram para a lista: {string.Join(", ", result.Voltaram)}");

        return string.Join('\n', lines);
    }

    [GeneratedRegex(@"^/m[eê]s(?=\s|$)", RegexOptions.IgnoreCase)]
    private static partial Regex MonthFlag();
}
