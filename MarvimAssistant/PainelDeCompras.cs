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

    /// <summary>O texto do Painel para as listas ativas dadas (null: nenhuma ativa daquele tipo).</summary>
    public static string Render(ListaDeCompras? semana, ListaDeCompras? mes) =>
        "## Ativas\n\n" +
        $"- Semana: {Link(semana)}\n" +
        $"- Mês: {Link(mes)}\n\n" +
        "## Histórico\n";

    private static string Link(ListaDeCompras? lista)
    {
        if (lista is null)
            return "nenhuma ativa";

        var stem = Path.GetFileNameWithoutExtension(lista.Path);
        return $"[[{VaultFiles.ComprasFolder}/{stem}|{stem}]]";
    }
}
