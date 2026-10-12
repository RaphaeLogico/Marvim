using System.Globalization;

namespace MarvimAssistant;

/// <summary>
/// O Painel de Compras: a nota fixa de <c>Compras/</c> com os links para as Listas de Compras ativas e para o histórico das
/// concluídas. O Marvim a refaz do zero a partir dos arquivos das listas, então ela nunca é a fonte da verdade.
/// </summary>
public static class PainelDeCompras
{
    /// <summary>O nome do arquivo do Painel, sem extensão.</summary>
    public const string FileStem = "Painel de Compras";

    public static string FileName => FileStem + ".md";

    /// <summary>
    /// O texto do Painel para as listas ativas dadas (null: nenhuma ativa daquele tipo) e as concluídas, que formam o Histórico do
    /// <c>concluida_em</c> mais recente para o mais antigo (uma lista sem data vem depois, pela data de criação).
    /// </summary>
    public static string Render(ListaDeCompras? semana, ListaDeCompras? mes, IEnumerable<ListaDeCompras> concluidas)
    {
        var historico = string.Concat(concluidas
            .OrderByDescending(l => l.ConcluidaEm is not null)
            .ThenByDescending(l => l.ConcluidaEm ?? l.CriadaEm)
            .ThenByDescending(l => l.Path, StringComparer.Ordinal)
            .Select(l => $"- {Link(l)}{Quando(l)}\n"));
        var text = "## Ativas\n\n" +
                   $"- Semana: {Link(semana)}\n" +
                   $"- Mês: {Link(mes)}\n\n" +
                   "## Histórico\n";
        return historico.Length == 0 ? text : text + "\n" + historico;
    }

    private static string Quando(ListaDeCompras lista) =>
        lista.ConcluidaEm is { } quando
            ? $" (concluída em {FusoLisboa.ToLisbon(quando).ToString("dd'/'MM'/'yyyy", CultureInfo.InvariantCulture)})"
            : "";

    private static string Link(ListaDeCompras? lista)
    {
        if (lista is null)
            return "nenhuma ativa";

        var stem = Path.GetFileNameWithoutExtension(lista.Path);
        return $"[[{VaultFiles.ComprasFolder}/{stem}|{stem}]]";
    }
}
