namespace MarvimAssistant;

/// <summary>O ritmo de uma Lista de Compras: a reposição da <see cref="Semana"/> ou a compra grande do <see cref="Mes"/>.</summary>
public enum TipoDeLista
{
    Semana,
    Mes,
}

/// <summary>Se a Lista de Compras ainda recebe Itens (<see cref="Ativa"/>) ou já foi dada como feita (<see cref="Concluida"/>).</summary>
public enum StatusDaLista
{
    Ativa,
    Concluida,
}

/// <summary>Os textos de cada <see cref="TipoDeLista"/>: como ele é escrito no frontmatter, no nome do arquivo e nas respostas.</summary>
public static class TipoDeListaTexto
{
    /// <summary>O valor de <c>tipo</c> no frontmatter: <c>semana</c> ou <c>mes</c>.</summary>
    public static string ToText(this TipoDeLista tipo) => tipo == TipoDeLista.Semana ? "semana" : "mes";

    /// <summary>O tipo com o artigo, para frases e nomes: "da Semana" ou "do Mês".</summary>
    public static string ComArtigo(this TipoDeLista tipo) => tipo == TipoDeLista.Semana ? "da Semana" : "do Mês";

    /// <summary>O nome do arquivo da lista sem a data: "Compras da Semana" ou "Compras do Mês".</summary>
    public static string NomeDoArquivo(this TipoDeLista tipo) => $"Compras {tipo.ComArtigo()}";

    /// <summary>A letra do tipo nos botões do Telegram: <c>s</c> ou <c>m</c>.</summary>
    public static char ToLetter(this TipoDeLista tipo) => tipo == TipoDeLista.Semana ? 's' : 'm';

    public static bool TryParseLetter(char letter, out TipoDeLista tipo)
    {
        tipo = letter == 'm' ? TipoDeLista.Mes : TipoDeLista.Semana;
        return letter is 's' or 'm';
    }

    public static bool TryParse(string? text, out TipoDeLista tipo)
    {
        switch (text)
        {
            case "semana":
                tipo = TipoDeLista.Semana;
                return true;
            case "mes":
                tipo = TipoDeLista.Mes;
                return true;
            default:
                tipo = default;
                return false;
        }
    }
}

/// <summary>Os textos de cada <see cref="StatusDaLista"/> no frontmatter.</summary>
public static class StatusDaListaTexto
{
    public static string ToText(this StatusDaLista status) => status == StatusDaLista.Ativa ? "ativa" : "concluida";

    public static bool TryParse(string? text, out StatusDaLista status)
    {
        switch (text)
        {
            case "ativa":
                status = StatusDaLista.Ativa;
                return true;
            case "concluida":
                status = StatusDaLista.Concluida;
                return true;
            default:
                status = default;
                return false;
        }
    }
}

/// <summary>Uma Lista de Compras como está no arquivo: o tipo, o estado, quando foi criada, quando foi concluída (se foi e o arquivo diz) e onde está.</summary>
public sealed record ListaDeCompras(TipoDeLista Tipo, StatusDaLista Status, DateTimeOffset CriadaEm, string Path, DateTimeOffset? ConcluidaEm = null);

/// <summary>Uma Lista de Compras com os Itens que o arquivo tinha quando foi lido.</summary>
public sealed record ListaComItens(ListaDeCompras Lista, IReadOnlyList<ItemNoArquivo> Itens);
