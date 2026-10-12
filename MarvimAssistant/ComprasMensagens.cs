using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.RegularExpressions;
using Telegram.Bot.Types.ReplyMarkups;

namespace MarvimAssistant;

/// <summary>
/// O que um botão de Item da lista no Telegram carrega: a lista (o tipo e o <c>criada_em</c> em segundos Unix), a posição do Item
/// no arquivo e a assinatura dele (<see cref="ChecklistDeCompras.HashOf"/>), para achar o mesmo Item se a lista mudou.
/// </summary>
public sealed record BotaoDeItem(TipoDeLista Tipo, long CriadaEm, int Index, string Hash);

/// <summary>Uma Lista de Compras como mensagem do Telegram: o texto e o teclado de Itens (null se não há Itens).</summary>
public sealed record VisaoDaLista(string Texto, InlineKeyboardMarkup? Teclado);

/// <summary>Os textos e a leitura do comando <c>/compras</c> e das respostas dele.</summary>
public static partial class ComprasMensagens
{
    public const string CommandName = "compras";

    public const string UsageReply = "Use /compras <itens>, /compras /mes <itens> ou /compras /feito";
    public const string SaveFailedReply = "❌ Erro ao salvar lista";
    public const string ReadFailedReply = "❌ Erro ao ler lista";
    public const string ListChangedToast = "A lista mudou";
    public const string ListConcludedToast = "Essa lista já foi concluída";
    public const string ListNotFoundToast = "Essa lista não existe mais";

    /// <summary>Quantos botões de Item cabem numa mensagem: o Telegram aceita 100 por teclado.</summary>
    public const int MaxButtons = 99;

    /// <summary>Quantos caracteres do Item aparecem no botão; o resto vira reticências.</summary>
    public const int MaxButtonTextLength = 60;

    private const string CallbackPrefix = "cmp";
    private const string ToggleAction = "t";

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
    /// Lê um pedido para ver a lista: nada depois de <c>/compras</c> (as duas listas, <paramref name="tipo"/> null) ou só
    /// <c>/mes</c> (a do Mês). Qualquer outra coisa não é um pedido para ver.
    /// </summary>
    public static bool TryParseVer(string arguments, out TipoDeLista? tipo)
    {
        var rest = arguments.Trim();
        tipo = null;
        if (rest.Length == 0)
            return true;

        if (!MonthFlag().IsMatch(rest) || MonthFlag().Replace(rest, "").Trim().Length > 0)
            return false;

        tipo = TipoDeLista.Mes;
        return true;
    }

    /// <summary>
    /// A lista como mensagem: o resumo e um botão por Item (pendentes primeiro, depois os comprados). O Telegram aceita 100
    /// botões por teclado, então só os primeiros <see cref="MaxButtons"/> aparecem e o texto diz quantos ficaram no Obsidian.
    /// Sem lista ativa, a mensagem diz como começar uma.
    /// </summary>
    public static VisaoDaLista Lista(TipoDeLista tipo, ListaComItens? lista)
    {
        if (lista is null)
        {
            var command = tipo == TipoDeLista.Semana ? "/compras" : "/compras /mes";
            return new VisaoDaLista($"Não há lista {tipo.ComArtigo()} ativa. Use {command} <itens> para começar", null);
        }

        var itens = lista.Itens.Select((item, index) => (Item: item, Index: index)).ToList();
        var ordenados = itens.Where(i => !i.Item.Marcado).Concat(itens.Where(i => i.Item.Marcado)).ToList();
        var shown = ordenados.Take(MaxButtons).ToList();

        var desde = FusoLisboa.ToLisbon(lista.Lista.CriadaEm).ToString("dd'/'MM", CultureInfo.InvariantCulture);
        var texto = $"🛒 Lista {tipo.ComArtigo()} (desde {desde}): {itens.Count(i => !i.Item.Marcado)} pendentes, {itens.Count(i => i.Item.Marcado)} comprados";
        if (ordenados.Count > shown.Count)
            texto += $" (+{ordenados.Count - shown.Count} no Obsidian)";

        var rows = shown.Select(i => new[]
        {
            InlineKeyboardButton.WithCallbackData(
                $"{(i.Item.Marcado ? "✅" : "⬜")} {Truncated(i.Item.Texto)}",
                CallbackData(new BotaoDeItem(tipo, lista.Lista.CriadaEm.ToUnixTimeSeconds(), i.Index, ChecklistDeCompras.HashOf(i.Item.Texto)))),
        }).ToList();
        return new VisaoDaLista(texto, rows.Count == 0 ? null : new InlineKeyboardMarkup(rows));
    }

    /// <summary>
    /// O texto do Item no botão: os Itens são editáveis no Obsidian e o Telegram recusa um teclado grande demais, então um Item
    /// muito longo aparece cortado com reticências (o arquivo continua com o texto inteiro).
    /// </summary>
    private static string Truncated(string item)
    {
        if (item.Length <= MaxButtonTextLength)
            return item;

        var cut = MaxButtonTextLength - 1;
        if (char.IsHighSurrogate(item[cut - 1]))
            cut--; // Não corta um emoji ao meio.

        return item[..cut] + "…";
    }

    /// <summary>
    /// O <c>callback_data</c> de um botão de Item: <c>cmp:t:&lt;lista&gt;:&lt;posição&gt;:&lt;assinatura&gt;</c>, em que a lista é a
    /// letra do tipo (<c>s</c> ou <c>m</c>) seguida do <c>criada_em</c> em segundos Unix. O tipo vai junto porque uma lista da Semana
    /// e uma do Mês podem ter sido criadas no mesmo segundo.
    /// </summary>
    private static string CallbackData(BotaoDeItem botao) =>
        $"{CallbackPrefix}:{ToggleAction}:{botao.Tipo.ToLetter()}{botao.CriadaEm}:{botao.Index}:{botao.Hash}";

    /// <summary>Lê o <c>callback_data</c> de um botão de Item (ver <see cref="CallbackData"/>); false se não é um.</summary>
    public static bool TryParseToque(string? data, [NotNullWhen(true)] out BotaoDeItem? botao)
    {
        botao = null;
        if (data?.Split(':') is not [CallbackPrefix, ToggleAction, { Length: > 1 } lista, var rawIndex, { Length: ChecklistDeCompras.HashLength } hash])
            return false;

        if (!TipoDeListaTexto.TryParseLetter(lista[0], out var tipo)
            || !long.TryParse(lista[1..], NumberStyles.None, CultureInfo.InvariantCulture, out var criadaEm)
            || !int.TryParse(rawIndex, NumberStyles.None, CultureInfo.InvariantCulture, out var index)
            || !hash.All(Uri.IsHexDigit))
            return false;

        botao = new BotaoDeItem(tipo, criadaEm, index, hash);
        return true;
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
