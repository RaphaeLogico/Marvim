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

    /// <param name="loadApelidos">
    /// Entrega os Apelidos por chave de Categoria. Só é chamada quando o texto tem alguma hashtag,
    /// para que uma mensagem comum não custe uma leitura de disco.
    /// </param>
    /// <param name="fallbackTitle">O título quando o texto não dá nenhum (uma imagem sem legenda): vazio, o nome do arquivo é só a data.</param>
    /// <param name="anexos">Os Anexos (caminhos a partir da raiz do Vault) mostrados no fim da Nota, um <c>![[…]]</c> por linha, na ordem dada.</param>
    public static Nota Compose(
        int messageId, DateTime utcDate, string text, Func<IReadOnlyDictionary<string, string>> loadApelidos,
        string fallbackTitle = "", IReadOnlyList<string>? anexos = null, string? mediaGroupId = null)
    {
        var created = FusoLisboa.ToLisbon(utcDate);
        var fileStem = FileStemFor(utcDate, text, fallbackTitle);
        var (hashtags, hubNames) = CategoriasDe(text, loadApelidos);

        return new Nota(
            messageId, fileStem, Render(messageId, created, hashtags, hubNames, text, anexos ?? [], mediaGroupId), hubNames);
    }

    /// <summary>As Hashtags de um texto e os nomes dos Hubs das suas Categorias (com os Apelidos aplicados, sem Hubs repetidos).</summary>
    internal static (IReadOnlyList<Hashtag> Hashtags, IReadOnlyList<string> HubNames) CategoriasDe(
        string text, Func<IReadOnlyDictionary<string, string>> loadApelidos)
    {
        var hashtags = Hashtag.ExtractAll(text);
        var apelidos = hashtags.Count > 0 ? loadApelidos() : ApelidoStore.None;
        // Duas Categorias podem apontar para o mesmo Hub (Categorias com o mesmo Apelido): o Hub aparece uma vez só.
        var hubNames = hashtags
            .Select(h => apelidos.TryGetValue(h.Key, out var apelido) ? apelido : h.HubName)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return (hashtags, hubNames);
    }

    /// <summary>
    /// O nome-base do arquivo da Nota (sem extensão): a data e hora em Lisboa e o título. Um Anexo usa o mesmo nome-base.
    /// Sem título (texto vazio, só Hashtags ou só caracteres proibidos), usa <paramref name="fallbackTitle"/>; sem ele, só a data.
    /// </summary>
    public static string FileStemFor(DateTime utcDate, string text, string fallbackTitle = "")
    {
        var title = TitleFrom(text);
        if (title.Length == 0)
            title = fallbackTitle;

        var datePrefix = $"{FusoLisboa.ToLisbon(utcDate):yyyy-MM-dd HHmm}";
        return title.Length > 0 ? $"{datePrefix} - {title}" : datePrefix;
    }

    /// <summary>
    /// As três primeiras palavras do texto que não são hashtags, separadas por qualquer espaço em branco,
    /// sem caracteres proibidos.
    /// </summary>
    internal static string TitleFrom(string text)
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
    internal static string YamlTag(string key) =>
        YamlReservedWords.Contains(key) || char.IsDigit(key[0]) || key[0] == '-' ? $"\"{key}\"" : key;

    private static string Render(
        int messageId, DateTimeOffset created, IReadOnlyList<Hashtag> hashtags, IReadOnlyList<string> hubNames, string text,
        IReadOnlyList<string> anexos, string? mediaGroupId)
    {
        var frontmatter = new StringBuilder("---\n")
            .Append($"created: {FusoLisboa.Iso(created)}\n")
            .Append("source: telegram\n")
            .Append($"{Nota.MessageIdLine(messageId)}\n");

        // A primeira imagem de um álbum guarda o id do álbum e a lista das mensagens, para as seguintes acharem a Nota.
        if (mediaGroupId is not null)
        {
            frontmatter.Append($"{Nota.MediaGroupIdLine(mediaGroupId)}\n");
            frontmatter.Append($"{Nota.MessageIdsKey}: [{messageId}]\n");
        }

        if (hashtags.Count > 0)
        {
            frontmatter.Append($"tags: [{string.Join(", ", hashtags.Select(h => YamlTag(h.Key)))}]\n");
            frontmatter.Append($"categorias: [{string.Join(", ", hubNames.Select(name => $"\"[[{name}]]\""))}]\n");
        }

        frontmatter.Append("---\n\n").Append(text);
        if (anexos.Count > 0)
        {
            // A imagem fica depois do texto, uma por linha, na ordem em que chegou.
            if (text.Length > 0)
                frontmatter.Append("\n\n");

            frontmatter.Append(string.Join('\n', anexos.Select(anexo => $"![[{anexo}]]")));
        }

        return frontmatter.ToString();
    }
}
