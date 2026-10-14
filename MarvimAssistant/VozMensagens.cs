using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.RegularExpressions;
using Telegram.Bot.Types;
using Telegram.Bot.Types.ReplyMarkups;

namespace MarvimAssistant;

/// <summary>O que um botão da prévia de uma mensagem de voz faz: confirmar ou descartar, e o id da mensagem de voz (a chave da Confirmação).</summary>
public sealed record BotaoDeVoz(bool Confirmar, int MessageId);

/// <summary>A prévia de uma mensagem de voz como mensagem do Telegram.</summary>
public sealed record VisaoDaVoz(string Texto, InlineKeyboardMarkup Teclado);

/// <summary>
/// A prévia de voz a que o usuário respondeu para corrigir: a transcrição que ela mostra (a primeira linha), a mensagem do bot a editar e,
/// se os botões vieram junto da resposta, o id da Confirmação que eles apontam.
/// </summary>
public sealed record VozRespondida(string Fala, int PreviewMessageId, int? ConfirmacaoMessageId);

/// <summary>Os textos e a leitura das mensagens de voz: a prévia do que foi entendido, os botões dela e a correção por resposta.</summary>
public static partial class VozMensagens
{
    /// <summary>A mensagem de voz mais longa que o bot transcreve, em segundos: o custo da transcrição cresce com a duração.</summary>
    public const int MaxSeconds = 180;

    public const string LongAudioReply = "🎙️ Áudio longo demais (máx. 3 min)";
    public const string TooBigReply = "❌ Áudio grande demais (máximo 20 MB)";
    public const string NotConfiguredReply = "Áudio não configurado";
    public const string UnderstandFailedReply = "❌ Não consegui entender o áudio. Manda outro ou escreve";
    public const string DownloadFailedReply = "❌ Não consegui baixar o áudio, tenta de novo";
    public const string OverloadedReply = "❌ A IA está sobrecarregada agora. Manda o áudio de novo daqui a pouco";
    public const string RefusedReply = "❌ A IA recusou o pedido (chave, modelo ou cota). Veja o log do Marvim";
    public const string CorrectionHint = "Responda a esta mensagem com outro áudio ou texto para corrigir.";

    /// <summary>O começo das duas dicas de resposta: é por ele que a prévia é reconhecida quando o usuário responde a ela.</summary>
    public const string CorrectionHintPrefix = "Responda a esta mensagem com outro áudio ou texto";

    /// <summary>A dica da prévia de um Lembrete sem horário: não há o que confirmar, só corrigir.</summary>
    public const string TimeHint = CorrectionHintPrefix + " dizendo o dia e a hora.";
    public const string CorrectedText = "↩️ Corrigido abaixo";
    public const string FallbackWarning = "⚠️ Não consegui interpretar; proponho guardar como Nota.";

    /// <summary>Quantos caracteres da transcrição a prévia mostra (e que viram a "fala anterior" de uma correção).</summary>
    public const int MaxQuoteLength = 1500;

    /// <summary>Quantos caracteres do texto de uma Nota a prévia mostra.</summary>
    public const int MaxNoteLength = 400;

    private const string Quote = "🎙️ \"";
    private const string CallbackPrefix = "voz";
    private const string ConfirmAction = "c";
    private const string DiscardAction = "d";

    /// <summary>
    /// A prévia do que foi entendido: a transcrição entre aspas (a correção por resposta a lê de volta daqui), a ação proposta, o aviso
    /// se a interpretação falhou e como corrigir. Os botões são Confirmar e Descartar.
    /// </summary>
    /// <param name="linhasDaAcao">O que o Marvim vai fazer, já em linhas (<see cref="AcaoDeNota"/>, por exemplo).</param>
    /// <param name="semHorario">Um Lembrete sem horário: a prévia pede o dia e a hora e só tem o Descartar, porque não há o que confirmar.</param>
    public static VisaoDaVoz Previa(string fala, IReadOnlyList<string> linhasDaAcao, bool interpretacaoFalhou, int messageId, bool semHorario = false)
    {
        var lines = new List<string> { $"{Quote}{Cut(OneLine(fala), MaxQuoteLength)}\"" };
        lines.AddRange(linhasDaAcao);
        if (interpretacaoFalhou)
            lines.Add(FallbackWarning);

        lines.Add(semHorario ? TimeHint : CorrectionHint);
        var discard = InlineKeyboardButton.WithCallbackData("❌ Descartar", CallbackData(DiscardAction, messageId));
        var keyboard = new InlineKeyboardMarkup(
            semHorario
                ? [[discard]]
                : [[InlineKeyboardButton.WithCallbackData("✅ Confirmar", CallbackData(ConfirmAction, messageId)), discard]]);
        return new VisaoDaVoz(string.Join('\n', lines), keyboard);
    }

    /// <summary>A linha da prévia de um Lembrete: o que lembrar e quando, ou por que não há horário.</summary>
    public static IReadOnlyList<string> AcaoDeLembrete(string texto, HorarioResolvido horario) =>
        [$"→ ⏰ {Cut(OneLine(texto), MaxNoteLength)} · {(horario.Horario is { } remindAt ? LembreteMensagens.Quando(remindAt) : horario.Motivo)}"];

    /// <summary>As linhas da prévia de uma Nota: o texto (cortado se longo) e as Categorias que ele vai ter.</summary>
    public static IReadOnlyList<string> AcaoDeNota(string texto, IReadOnlyList<string> categorias)
    {
        var lines = new List<string> { $"→ 📝 Nota: {Cut(OneLine(texto), MaxNoteLength)}" };
        if (categorias.Count > 0)
            lines.Add($"Categorias: {string.Join(", ", categorias)}");

        return lines;
    }

    /// <summary>A linha da prévia de uma anotação de compras: a lista e os Itens, sem os repetidos (como a lista os trataria).</summary>
    public static IReadOnlyList<string> AcaoDeCompras(TipoDeLista tipo, IReadOnlyList<string> itens) =>
        [$"→ 🛒 Lista {tipo.ComArtigo()}: {string.Join(", ", ChecklistDeCompras.Classify([], itens, out _).Adicionados)}"];

    /// <summary>A fala e a correção dela numa só, com <see cref="ContratoDaFala.SeparadorDeCorrecao"/>: a IA recebe a cadeia toda e o que vale é a última.</summary>
    public static string Encadear(string falaAnterior, string correcao) =>
        Cut(falaAnterior + ContratoDaFala.SeparadorDeCorrecao + OneLine(correcao), MaxQuoteLength, fromEnd: true);

    /// <summary>A cadeia de falas como texto corrido, sem os separadores de correção (para guardar como Nota quando não deu para interpretar).</summary>
    public static string SemSeparadores(string fala) => fala.Replace(ContratoDaFala.SeparadorDeCorrecao, " ");

    /// <summary>
    /// Lê a mensagem do bot a que o usuário respondeu: se for a prévia de uma voz, devolve a transcrição que ela mostra. O Marvim não guarda
    /// estado para isso: a prévia carrega a fala, então a correção funciona até depois de um reinício.
    /// </summary>
    public static bool TryReadPreview(Message? replied, [NotNullWhen(true)] out VozRespondida? resposta)
    {
        resposta = null;
        if (replied is not { From.IsBot: true, Text: { } text } || !text.Contains(CorrectionHintPrefix, StringComparison.Ordinal))
            return false;

        var firstLine = text.Split('\n')[0].TrimEnd('\r');
        if (!firstLine.StartsWith(Quote, StringComparison.Ordinal) || !firstLine.EndsWith('"') || firstLine.Length <= Quote.Length + 1)
            return false;

        int? confirmacao = null;
        foreach (var button in replied.ReplyMarkup?.InlineKeyboard.SelectMany(row => row) ?? [])
        {
            if (TryParseCallback(button.CallbackData, out var botao))
                confirmacao = botao.MessageId;
        }

        resposta = new VozRespondida(firstLine[Quote.Length..^1], replied.Id, confirmacao);
        return true;
    }

    /// <summary>Lê o <c>callback_data</c> de um botão da prévia: <c>voz:c:&lt;id&gt;</c> (Confirmar) ou <c>voz:d:&lt;id&gt;</c> (Descartar).</summary>
    public static bool TryParseCallback(string? data, [NotNullWhen(true)] out BotaoDeVoz? botao)
    {
        botao = null;
        if (data?.Split(':') is not [CallbackPrefix, var action and (ConfirmAction or DiscardAction), var id]
            || !int.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var messageId))
            return false;

        botao = new BotaoDeVoz(action == ConfirmAction, messageId);
        return true;
    }

    private static string CallbackData(string action, int messageId) =>
        $"{CallbackPrefix}:{action}:{messageId.ToString(CultureInfo.InvariantCulture)}";

    /// <summary>O texto numa linha só (a primeira linha da prévia é a transcrição, e a correção a lê de volta por ela).</summary>
    private static string OneLine(string text) => Whitespace().Replace(text, " ").Trim();

    /// <summary>Corta com reticências, sem partir um emoji ao meio. Com <paramref name="fromEnd"/> guarda o fim do texto, que é o que a correção mais recente precisa.</summary>
    private static string Cut(string text, int max, bool fromEnd = false)
    {
        if (text.Length <= max)
            return text;

        if (fromEnd)
        {
            var start = text.Length - (max - 1);
            if (char.IsLowSurrogate(text[start]))
                start++;

            return "…" + text[start..];
        }

        var cut = max - 1;
        if (char.IsHighSurrogate(text[cut - 1]))
            cut--;

        return text[..cut] + "…";
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
