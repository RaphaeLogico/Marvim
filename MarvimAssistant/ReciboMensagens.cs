using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.RegularExpressions;
using Telegram.Bot.Types.ReplyMarkups;

namespace MarvimAssistant;

/// <summary>O que um botão da prévia do Recibo faz.</summary>
public enum AcaoDoRecibo
{
    Confirmar,
    TrocarLista,
    Descartar,
}

/// <summary>O que um botão da prévia do Recibo carrega: a ação e o id da mensagem do usuário com a foto (a chave da Confirmação).</summary>
public sealed record BotaoDeRecibo(AcaoDoRecibo Acao, int MessageId);

/// <summary>A prévia da Conciliação como mensagem do Telegram.</summary>
public sealed record VisaoDoRecibo(string Texto, InlineKeyboardMarkup Teclado);

/// <summary>Os textos e a leitura dos comandos do Recibo: a legenda <c>/recibo</c>, a prévia da Conciliação e os botões dela.</summary>
public static partial class ReciboMensagens
{
    public const string CommandName = "recibo";

    public const string UsageReply = "Mande a foto do recibo com a legenda /recibo (ou /recibo /mes para a lista do Mês)";
    public const string NotConfiguredReply = "Leitura de recibos não configurada";
    public const string AlbumReply = "Manda um Recibo por vez";
    public const string UnsupportedFormatReply = "📷 Não consigo ler esse formato de imagem. Manda o recibo como foto, JPG ou PNG";
    public const string ReadFailedReply = "❌ Não consegui ler o recibo agora, tenta de novo daqui a pouco";
    public const string DownloadFailedReply = "❌ Não consegui baixar a foto do recibo, tenta de novo";
    public const string PdfSemLegendaReply = "📄 Para ler um PDF como recibo, manda ele com a legenda /recibo (ou /recibo /mes)";
    public const string PdfNaoSuportadoReply = "📄 Essa IA não lê PDF (só o Gemini lê). Manda o recibo como foto";
    public const string OverloadedReply = "❌ A IA está sobrecarregada agora. Manda a foto de novo daqui a pouco";
    public const string RefusedReply = "❌ A IA recusou o pedido (chave, modelo ou cota). Veja o log do Marvim";
    public const string SaveFailedReply = "❌ Erro ao salvar o recibo";
    public const string ExpiredToast = "Essa confirmação expirou";
    public const string PhotoGoneToast = "A foto do recibo não existe mais";
    public const string DiscardedText = "🗑️ Descartado";

    /// <summary>Quantos nomes de cada parte da prévia aparecem; o resto vira "e mais N" (o Telegram limita a mensagem a 4096 caracteres).</summary>
    public const int MaxNames = 25;

    private const int MaxTextLength = 4000;
    private const string CallbackPrefix = "rec";

    /// <summary>
    /// Lê a legenda de uma foto: <c>/recibo</c> (lista da Semana) ou <c>/recibo /mes</c> (do Mês), e nada mais. Qualquer outra legenda
    /// não é um Recibo e a foto continua virando Nota.
    /// </summary>
    public static bool TryParseLegenda(string? caption, out TipoDeLista tipo)
    {
        tipo = TipoDeLista.Semana;
        if (caption is null || CaptionPattern().Match(caption.Trim()) is not { Success: true } match)
            return false;

        tipo = match.Groups["mes"].Success ? TipoDeLista.Mes : TipoDeLista.Semana;
        return true;
    }

    /// <summary>
    /// Diz se a foto é um Recibo e de qual lista: pela legenda (<see cref="TryParseLegenda"/>) ou por ser a resposta à pergunta do
    /// <c>/recibo</c> sem foto. A legenda vale mais que a pergunta.
    /// </summary>
    public static bool TryTipoDoRecibo(Telegram.Bot.Types.Message message, out TipoDeLista tipo) =>
        TryParseLegenda(message.Caption, out tipo) || PerguntasGuiadas.RespondidaDeRecibo(message, out tipo);

    /// <summary>A pergunta de <c>/recibo</c> sem foto: diz em qual lista o Recibo será conciliado.</summary>
    public static string PerguntaDaFoto(TipoDeLista tipo) => $"🧾 Manda a foto do recibo para a lista {tipo.ComArtigo()}";

    /// <summary>
    /// A prévia da Conciliação (nada foi gravado na lista ainda): o que foi comprado e por quanto, o que não estava na lista, os
    /// descontos, o que faltou e o total, com os botões Confirmar, Descartar e a troca para a outra lista.
    /// </summary>
    /// <param name="pendentes">Os Itens pendentes enviados à IA; a posição de cada <see cref="CompraCasada"/> é nesta lista.</param>
    /// <param name="messageId">O id da mensagem do usuário com a foto, que os botões carregam.</param>
    public static VisaoDoRecibo Previa(TipoDeLista tipo, IReadOnlyList<string> pendentes, LeituraDoRecibo leitura, int messageId)
    {
        var casadas = leitura.Casadas.Where(c => c.Item >= 0 && c.Item < pendentes.Count).ToList();
        var lines = new List<string> { $"🧾 Recibo · Lista {tipo.ComArtigo()}" };

        if (casadas.Count > 0)
            lines.Add($"Comprados: {Names(casadas.Select(c => $"{Short(pendentes[c.Item])} {Dinheiro.Format(c.ValorCentimos)}"))}");

        if (leitura.Extras.Count > 0)
            lines.Add($"Fora da lista: {Names(leitura.Extras.Select(e => $"{Short(e.Nome)} {Dinheiro.Format(e.ValorCentimos)}"))}");

        if (leitura.DescontosCentimos != 0)
            lines.Add($"Descontos: {Dinheiro.Format(leitura.DescontosCentimos)}");

        var bought = casadas.Select(c => c.Item).ToHashSet();
        var missing = pendentes.Where((_, index) => !bought.Contains(index)).Select(Short).ToList();
        if (missing.Count > 0)
            lines.Add($"Faltaram: {Names(missing)}");

        lines.Add($"Total: {Dinheiro.Format(leitura.TotalCentimos)}{(leitura.TotalCalculado ? " (total calculado)" : "")}");
        if (leitura.SomaDiverge)
            lines.Add($"⚠️ A soma das linhas ({Dinheiro.Format(leitura.SomaCentimos)}) não bate com o total ({Dinheiro.Format(leitura.TotalCentimos)})");

        var text = string.Join('\n', lines);
        if (text.Length > MaxTextLength)
            text = text[..(MaxTextLength - 1)] + "…";

        var other = tipo == TipoDeLista.Semana ? TipoDeLista.Mes : TipoDeLista.Semana;
        var keyboard = new InlineKeyboardMarkup(
        [
            [
                InlineKeyboardButton.WithCallbackData("✅ Confirmar", CallbackData(AcaoDoRecibo.Confirmar, messageId)),
                InlineKeyboardButton.WithCallbackData("❌ Descartar", CallbackData(AcaoDoRecibo.Descartar, messageId)),
            ],
            [InlineKeyboardButton.WithCallbackData($"🔄 Lista {other.ComArtigo()}", CallbackData(AcaoDoRecibo.TrocarLista, messageId))],
        ]);
        return new VisaoDoRecibo(text, keyboard);
    }

    /// <summary>Quantos nomes de pendentes o resumo da Conciliação lista; com mais, só diz quantos faltaram.</summary>
    private const int MaxMissingNames = 5;

    /// <summary>
    /// O resumo que substitui a prévia depois do Confirmar: <c>✅ Recibo conciliado: 3 comprados, 1 fora da lista, faltaram azeite e
    /// sal · 8,77 €</c>, com <c> · Lista da Semana concluída</c> no fim quando o Recibo marcou tudo o que faltava.
    /// </summary>
    public static string Conciliado(TipoDeLista tipo, ResultadoDaConciliacao resultado, long totalCentimos)
    {
        var parts = new List<string> { $"{resultado.Comprados} comprados" };
        if (resultado.Extras > 0)
            parts.Add($"{resultado.Extras} fora da lista");

        if (resultado.Faltaram.Count > 0)
            parts.Add($"faltaram {Missing(resultado.Faltaram)}");

        var text = $"✅ Recibo conciliado: {string.Join(", ", parts)} · {Dinheiro.Format(totalCentimos)}";
        return resultado.ListaConcluida ? $"{text} · Lista {tipo.ComArtigo()} concluída" : text;
    }

    /// <summary>Os pendentes em português corrido ("a", "a e b", "a, b e c"); com mais de <see cref="MaxMissingNames"/>, só a quantidade.</summary>
    private static string Missing(IReadOnlyList<string> names)
    {
        if (names.Count > MaxMissingNames)
            return $"{names.Count} itens";

        var shown = names.Select(Short).ToList();
        return shown.Count == 1 ? shown[0] : $"{string.Join(", ", shown.Take(shown.Count - 1))} e {shown[^1]}";
    }

    /// <summary>A resposta a um Recibo ilegível: diz por que e pede outra foto.</summary>
    public static string Ilegivel(string? motivo) =>
        string.IsNullOrWhiteSpace(motivo) ? "📷 Não consegui ler o recibo. Manda outra foto" : $"📷 Não consegui ler o recibo ({motivo.Trim()}). Manda outra foto";

    /// <summary>Lê o <c>callback_data</c> de um botão da prévia: <c>rec:c:&lt;id&gt;</c> (Confirmar), <c>rec:t:&lt;id&gt;</c> (trocar a lista) ou <c>rec:d:&lt;id&gt;</c> (Descartar).</summary>
    public static bool TryParseCallback(string? data, [NotNullWhen(true)] out BotaoDeRecibo? botao)
    {
        botao = null;
        if (data?.Split(':') is not [CallbackPrefix, { Length: 1 } letter, var id]
            || !TryParseAction(letter[0], out var action)
            || !int.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var messageId))
            return false;

        botao = new BotaoDeRecibo(action, messageId);
        return true;
    }

    private static string CallbackData(AcaoDoRecibo action, int messageId) =>
        $"{CallbackPrefix}:{Letter(action)}:{messageId.ToString(CultureInfo.InvariantCulture)}";

    private static char Letter(AcaoDoRecibo action) => action switch
    {
        AcaoDoRecibo.Confirmar => 'c',
        AcaoDoRecibo.TrocarLista => 't',
        _ => 'd',
    };

    private static bool TryParseAction(char letter, out AcaoDoRecibo action)
    {
        action = letter switch
        {
            'c' => AcaoDoRecibo.Confirmar,
            't' => AcaoDoRecibo.TrocarLista,
            _ => AcaoDoRecibo.Descartar,
        };
        return letter is 'c' or 't' or 'd';
    }

    /// <summary>Os nomes separados por vírgula; passando de <see cref="MaxNames"/>, os primeiros e "e mais N".</summary>
    private static string Names(IEnumerable<string> names)
    {
        var all = names.ToList();
        var shown = string.Join(", ", all.Take(MaxNames));
        return all.Count > MaxNames ? $"{shown} e mais {all.Count - MaxNames}" : shown;
    }

    /// <summary>Um nome longo demais (o texto de um Item é livre) cortado com reticências, sem partir um emoji.</summary>
    private static string Short(string name)
    {
        const int max = ComprasMensagens.MaxButtonTextLength;
        if (name.Length <= max)
            return name;

        var cut = max - 1;
        if (char.IsHighSurrogate(name[cut - 1]))
            cut--;

        return name[..cut] + "…";
    }

    [GeneratedRegex(@"^/recibo(?:@\w+)?(?:\s+(?<mes>/m[eê]s))?$", RegexOptions.IgnoreCase)]
    private static partial Regex CaptionPattern();
}
