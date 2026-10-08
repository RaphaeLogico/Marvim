using System.Globalization;

namespace MarvimAssistant;

/// <summary>
/// Monta a Nota (título, nome do arquivo e conteúdo com frontmatter) a partir do texto de uma mensagem.
/// Não conhece o Telegram nem o disco.
/// </summary>
public static class NotaComposer
{
    private const int TitleWordCount = 3;
    private const int MaxTitleLength = 60;

    /// <summary>Caracteres inválidos no Windows ou que quebram wikilinks no Obsidian.</summary>
    private const string ForbiddenTitleChars = "\\/:*?\"<>|#^[]";

    private static readonly TimeZoneInfo Lisbon = TimeZoneInfo.FindSystemTimeZoneById("Europe/Lisbon");

    public static Nota Compose(int messageId, DateTime utcDate, string text)
    {
        var created = ToLisbon(utcDate);
        var title = TitleFrom(text);
        var datePrefix = $"{created:yyyy-MM-dd HHmm}";
        var fileStem = title.Length > 0 ? $"{datePrefix} - {title}" : datePrefix;

        return new Nota(messageId, fileStem, Render(messageId, created, text));
    }

    /// <summary>As três primeiras palavras do texto, separadas por qualquer espaço em branco, sem caracteres proibidos.</summary>
    private static string TitleFrom(string text)
    {
        var words = text.Split((char[]?)null, TitleWordCount + 1, StringSplitOptions.RemoveEmptyEntries).Take(TitleWordCount);
        var sanitized = words.Select(StripForbiddenChars).Where(word => word.Length > 0);
        return Truncate(string.Join(' ', sanitized));
    }

    private static string StripForbiddenChars(string word) =>
        string.Concat(word.Where(c => !char.IsControl(c) && !ForbiddenTitleChars.Contains(c)));

    /// <summary>Corta em <see cref="MaxTitleLength"/> sem partir um par substituto (emoji) ao meio.</summary>
    private static string Truncate(string title)
    {
        if (title.Length <= MaxTitleLength)
            return title;

        var length = char.IsHighSurrogate(title[MaxTitleLength - 1]) ? MaxTitleLength - 1 : MaxTitleLength;
        return title[..length].TrimEnd();
    }

    private static DateTimeOffset ToLisbon(DateTime utc) =>
        TimeZoneInfo.ConvertTime(new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)), Lisbon);

    private static string Render(int messageId, DateTimeOffset created, string text) =>
        "---\n" +
        $"created: {created.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture)}\n" +
        "source: telegram\n" +
        $"{Nota.MessageIdLine(messageId)}\n" +
        "---\n\n" +
        text;
}
