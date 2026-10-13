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

/// <summary>O que os botões <c>Passar</c> e <c>Deixar</c> da pergunta de <c>/feito</c> carregam: a lista concluída e qual dos dois foi tocado.</summary>
public sealed record BotaoDeConclusao(TipoDeLista Tipo, long CriadaEm, bool Passar);

/// <summary>Uma Lista de Compras como mensagem do Telegram: o texto e o teclado (os botões de Item e o "➕ Adicionar"; null só na conclusão sem pendentes).</summary>
public sealed record VisaoDaLista(string Texto, InlineKeyboardMarkup? Teclado);

/// <summary>Os textos e a leitura do comando <c>/compras</c> e das respostas dele.</summary>
public static partial class ComprasMensagens
{
    public const string CommandName = "compras";

    /// <summary>O comando <c>/lista</c>, que mostra as listas (o <c>/compras</c> sem Itens pergunta o que anotar).</summary>
    public const string ListCommandName = "lista";

    public const string UsageReply = "Use /compras <itens>, /compras /mes <itens> ou /compras /feito";
    public const string ListUsageReply = "Use /lista ou /lista /mes";
    public const string SaveFailedReply = "❌ Erro ao salvar lista";
    public const string ReadFailedReply = "❌ Erro ao ler lista";
    public const string ListChangedToast = "A lista mudou";
    public const string ListConcludedToast = "Essa lista já foi concluída";
    public const string ListNotFoundToast = "Essa lista não existe mais";

    /// <summary>Quantos botões de Item cabem numa mensagem: o Telegram aceita 100 por teclado.</summary>
    public const int MaxButtons = 99;

    /// <summary>Quantos caracteres do Item aparecem no botão; o resto vira reticências.</summary>
    public const int MaxButtonTextLength = 60;

    /// <summary>Quantos nomes de Itens pendentes a pergunta de <c>/feito</c> lista; o resto vira "e mais N".</summary>
    public const int MaxPendingNames = 20;

    /// <summary>O comando <c>/feito</c>, que também vale como subcomando: <c>/compras /feito</c>.</summary>
    public const string FinishCommandName = "feito";

    private const string FinishFlag = "/" + FinishCommandName;
    private const string CallbackPrefix = "cmp";
    private const string ToggleAction = "t";
    private const string PassAction = "p";
    private const string LeaveAction = "d";
    private const string AddAction = "a";

    /// <summary>
    /// Lê o que vem depois de <c>/compras</c>: um <c>/mes</c> (ou <c>/mês</c>) opcional escolhe a lista do Mês, senão é a da
    /// Semana, e o resto são os Itens. Devolve false se não há Itens ou se o resto começa com <c>/</c> (um subcomando que
    /// este comando não conhece).
    /// </summary>
    public static bool TryParseAdicao(string arguments, out TipoDeLista tipo, out IReadOnlyList<string> itens)
    {
        var rest = TakeTipo(arguments, out var explicitTipo);
        tipo = explicitTipo ?? TipoDeLista.Semana;
        itens = [];
        if (rest.Length == 0 || rest.StartsWith('/'))
            return false;

        itens = ChecklistDeCompras.Split(rest);
        return itens.Count > 0;
    }

    /// <summary>
    /// Lê um pedido sem Itens: nada depois do comando (<paramref name="tipo"/> null, as duas listas) ou só <c>/mes</c> (a do Mês).
    /// Vale para o <c>/lista</c> (mostrar) e para o <c>/compras</c> (perguntar o que anotar). Qualquer outra coisa não é um pedido sem Itens.
    /// </summary>
    public static bool TryParseSemItens(string arguments, out TipoDeLista? tipo) =>
        TakeTipo(arguments, out tipo).Length == 0;

    /// <summary>
    /// Lê um pedido para concluir a lista: <c>/feito</c> (a da Semana) ou <c>/mes /feito</c> (a do Mês), sem nada depois, depois
    /// de <c>/compras</c>. O <c>/feito</c> sozinho, como comando, o handler trata como <c>/compras /feito</c>.
    /// </summary>
    public static bool TryParseConcluir(string arguments, out TipoDeLista tipo)
    {
        var rest = TakeTipo(arguments, out var explicitTipo);
        tipo = explicitTipo ?? TipoDeLista.Semana;
        return rest.Equals(FinishFlag, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>O que sobra dos argumentos depois do <c>/mes</c> do início, se ele está lá; <paramref name="tipo"/> é null se não está.</summary>
    private static string TakeTipo(string arguments, out TipoDeLista? tipo)
    {
        var rest = arguments.Trim();
        tipo = null;
        var mes = MonthFlag().Match(rest);
        if (!mes.Success)
            return rest;

        tipo = TipoDeLista.Mes;
        return rest[mes.Length..].Trim();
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
            return new VisaoDaLista($"Não há lista {tipo.ComArtigo()} ativa. Use {command} <itens> para começar", AddButtonOnly(tipo));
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
                $"{(i.Item.Marcado ? "✅" : "⬜")} {Truncated(i.Item.Texto)}{(i.Item.ValorCentimos is { } valor ? Dinheiro.Sufixo(valor) : "")}",
                CallbackData(new BotaoDeItem(tipo, lista.Lista.CriadaEm.ToUnixTimeSeconds(), i.Index, ChecklistDeCompras.HashOf(i.Item.Texto)))),
        }).ToList();
        rows.Add([AddButton(tipo)]);
        return new VisaoDaLista(texto, new InlineKeyboardMarkup(rows));
    }

    private static InlineKeyboardMarkup AddButtonOnly(TipoDeLista tipo) => new([[AddButton(tipo)]]);

    /// <summary>O botão "➕ Adicionar" no fim da lista: pergunta o que anotar e dispensa digitar o comando. Conta no limite de 100 botões do teclado.</summary>
    private static InlineKeyboardButton AddButton(TipoDeLista tipo) =>
        InlineKeyboardButton.WithCallbackData("➕ Adicionar", $"{CallbackPrefix}:{AddAction}:{tipo.ToLetter()}");

    /// <summary>Lê o <c>callback_data</c> do botão "➕ Adicionar": <c>cmp:a:s</c> (Semana) ou <c>cmp:a:m</c> (Mês).</summary>
    public static bool TryParseAdicionar(string? data, out TipoDeLista tipo)
    {
        tipo = default;
        return data?.Split(':') is [CallbackPrefix, AddAction, { Length: 1 } letter]
               && TipoDeListaTexto.TryParseLetter(letter[0], out tipo);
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
        $"{CallbackPrefix}:{ToggleAction}:{ListToken(botao.Tipo, botao.CriadaEm)}:{botao.Index}:{botao.Hash}";

    /// <summary>Lê o <c>callback_data</c> de um botão de Item (ver <see cref="CallbackData"/>); false se não é um.</summary>
    public static bool TryParseToque(string? data, [NotNullWhen(true)] out BotaoDeItem? botao)
    {
        botao = null;
        if (data?.Split(':') is not [CallbackPrefix, ToggleAction, var lista, var rawIndex, { Length: ChecklistDeCompras.HashLength } hash]
            || !TryParseListToken(lista, out var tipo, out var criadaEm)
            || !int.TryParse(rawIndex, NumberStyles.None, CultureInfo.InvariantCulture, out var index)
            || !hash.All(Uri.IsHexDigit))
            return false;

        botao = new BotaoDeItem(tipo, criadaEm, index, hash);
        return true;
    }

    /// <summary>Lê o <c>callback_data</c> de <c>Passar</c> ou <c>Deixar</c>: <c>cmp:p:&lt;lista&gt;</c> ou <c>cmp:d:&lt;lista&gt;</c>.</summary>
    public static bool TryParseConclusao(string? data, [NotNullWhen(true)] out BotaoDeConclusao? botao)
    {
        botao = null;
        if (data?.Split(':') is not [CallbackPrefix, var action and (PassAction or LeaveAction), var lista]
            || !TryParseListToken(lista, out var tipo, out var criadaEm))
            return false;

        botao = new BotaoDeConclusao(tipo, criadaEm, action == PassAction);
        return true;
    }

    /// <summary>
    /// A lista nos botões: a letra do tipo seguida do <c>criada_em</c> em segundos Unix. O tipo vai junto porque uma lista da Semana
    /// e uma do Mês podem ter sido criadas no mesmo segundo.
    /// </summary>
    private static string ListToken(TipoDeLista tipo, long criadaEm) => $"{tipo.ToLetter()}{criadaEm}";

    private static bool TryParseListToken(string token, out TipoDeLista tipo, out long criadaEm)
    {
        tipo = default;
        criadaEm = 0;
        return token.Length > 1
               && TipoDeListaTexto.TryParseLetter(token[0], out tipo)
               && long.TryParse(token[1..], NumberStyles.None, CultureInfo.InvariantCulture, out criadaEm);
    }

    /// <summary>
    /// A resposta a <c>/feito</c> numa lista que existe: o resumo e, se sobraram Itens pendentes, a pergunta se eles passam para a
    /// próxima lista, com os botões <c>Passar</c> e <c>Deixar</c>. Nomes de pendentes demais ficam num "e mais N".
    /// </summary>
    public static VisaoDaLista Conclusao(TipoDeLista tipo, ConclusaoDaLista conclusao)
    {
        var title = Concluida(tipo);
        if (conclusao.Pendentes.Count == 0)
            return new VisaoDaLista($"{title} ({conclusao.Comprados} comprados)", null);

        var shown = conclusao.Pendentes.Take(MaxPendingNames).Select(Truncated).ToList();
        var names = string.Join(", ", shown);
        if (conclusao.Pendentes.Count > shown.Count)
            names += $" e mais {conclusao.Pendentes.Count - shown.Count}";

        var token = ListToken(tipo, conclusao.Lista!.CriadaEm.ToUnixTimeSeconds());
        var buttons = new InlineKeyboardMarkup(
        [
            [
                InlineKeyboardButton.WithCallbackData("Passar", $"{CallbackPrefix}:{PassAction}:{token}"),
                InlineKeyboardButton.WithCallbackData("Deixar", $"{CallbackPrefix}:{LeaveAction}:{token}"),
            ],
        ]);
        return new VisaoDaLista($"{title}. Ficaram {conclusao.Pendentes.Count} pendentes: {names}. Passo para a próxima lista {tipo.ComArtigo()}?", buttons);
    }

    /// <summary>A mensagem da pergunta depois de <c>Passar</c>.</summary>
    public static string PendentesPassaram(TipoDeLista tipo, int passaram) =>
        passaram == 0
            ? $"{Concluida(tipo)}. Nenhum pendente para passar"
            : $"{Concluida(tipo)}. {passaram} pendentes passaram para a lista {tipo.ComArtigo()}";

    /// <summary>A mensagem da pergunta depois de <c>Deixar</c>.</summary>
    public static string PendentesFicaram(TipoDeLista tipo) => $"{Concluida(tipo)}. Os pendentes ficaram na lista concluída";

    /// <summary>A resposta a <c>/feito</c> quando não há lista ativa do tipo.</summary>
    public static string SemListaAtiva(TipoDeLista tipo) => $"Não há lista {tipo.ComArtigo()} ativa";

    private static string Concluida(TipoDeLista tipo) => $"✅ Lista {tipo.ComArtigo()} concluída";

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
