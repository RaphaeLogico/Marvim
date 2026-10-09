using System.Globalization;
using System.Text;

namespace MarvimAssistant;

/// <summary>
/// Monta a Nota (título, nome do arquivo e conteúdo com frontmatter) a partir do texto de uma mensagem.
/// Não conhece o Telegram nem o disco.
/// </summary>
public static class NotaComposer
{
    private const int TitleWordCount = 3;
    private const int MaxTitleLength = 60;

    private static readonly HashSet<string> YamlReservedWords =
        new(["true", "false", "null", "yes", "no", "on", "off", "y", "n", "nan", "inf"], StringComparer.Ordinal);

    private static readonly TimeZoneInfo Lisbon = TimeZoneInfo.FindSystemTimeZoneById("Europe/Lisbon");

    /// <param name="loadApelidos">
    /// Entrega os Apelidos por chave de Categoria. Só é chamada quando o texto tem alguma hashtag,
    /// para que uma mensagem comum não custe uma leitura de disco.
    /// </param>
    public static Nota Compose(
        int messageId, DateTime utcDate, string text, Func<IReadOnlyDictionary<string, string>> loadApelidos)
    {
        var created = ToLisbon(utcDate);
        var title = TitleFrom(text);
        var datePrefix = $"{created:yyyy-MM-dd HHmm}";
        var fileStem = title.Length > 0 ? $"{datePrefix} - {title}" : datePrefix;

        var hashtags = Hashtag.ExtractAll(text);
        var apelidos = hashtags.Count > 0 ? loadApelidos() : ApelidoStore.None;
        // Duas Categorias podem apontar para o mesmo Hub (Categorias com o mesmo Apelido): o Hub aparece uma vez só.
        var hubNames = hashtags
            .Select(h => apelidos.TryGetValue(h.Key, out var apelido) ? apelido : h.HubName)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new Nota(messageId, fileStem, Render(messageId, created, hashtags, hubNames, text), hubNames);
    }

    /// <summary>
    /// As três primeiras palavras do texto que não são hashtags, separadas por qualquer espaço em branco,
    /// sem caracteres proibidos.
    /// </summary>
    private static string TitleFrom(string text)
    {
        var words = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .Where(word => !Hashtag.TryParse(word, out _))
            .Take(TitleWordCount);
        var sanitized = words.Select(StripForbiddenChars).Where(word => word.Length > 0);
        return Truncate(string.Join(' ', sanitized));
    }

    private static string StripForbiddenChars(string word) =>
        string.Concat(word.Where(c => !char.IsControl(c) && !VaultFiles.ForbiddenNameChars.Contains(c)));

    /// <summary>Corta em <see cref="MaxTitleLength"/> sem partir um par substituto (emoji) ao meio.</summary>
    private static string Truncate(string title)
    {
        if (title.Length <= MaxTitleLength)
            return title;

        var length = char.IsHighSurrogate(title[MaxTitleLength - 1]) ? MaxTitleLength - 1 : MaxTitleLength;
        return title[..length].TrimEnd();
    }

    /// <summary>
    /// A tag como item de uma lista YAML. Fica entre aspas quando o YAML a leria como outra coisa que não texto:
    /// <c>true</c>, <c>null</c>, <c>yes</c>… viram booleano ou nulo, e começar por dígito ou <c>-</c> pode virar número (<c>1e3</c>, <c>0x1f</c>).
    /// </summary>
    private static string YamlTag(string key) =>
        YamlReservedWords.Contains(key) || char.IsDigit(key[0]) || key[0] == '-' ? $"\"{key}\"" : key;

    private static DateTimeOffset ToLisbon(DateTime utc) =>
        TimeZoneInfo.ConvertTime(new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)), Lisbon);

    private static string Render(
        int messageId, DateTimeOffset created, IReadOnlyList<Hashtag> hashtags, IReadOnlyList<string> hubNames, string text)
    {
        var frontmatter = new StringBuilder("---\n")
            .Append($"created: {created.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture)}\n")
            .Append("source: telegram\n")
            .Append($"{Nota.MessageIdLine(messageId)}\n");

        if (hashtags.Count > 0)
        {
            frontmatter.Append($"tags: [{string.Join(", ", hashtags.Select(h => YamlTag(h.Key)))}]\n");
            frontmatter.Append($"categorias: [{string.Join(", ", hubNames.Select(name => $"\"[[{name}]]\""))}]\n");
        }

        return frontmatter.Append("---\n\n").Append(text).ToString();
    }
}
