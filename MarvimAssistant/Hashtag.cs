using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace MarvimAssistant;

/// <summary>
/// Uma hashtag que indica a Categoria de uma Nota. <see cref="Key"/> identifica a Categoria
/// (minúsculas, sem acento) e <see cref="HubName"/> é o nome do Hub quando não há Apelido.
/// </summary>
public sealed partial record Hashtag(string Key, string HubName)
{
    /// <summary>
    /// Reconhece uma hashtag no início de uma palavra: <c>#</c> seguido de letras, números, <c>_</c> ou <c>-</c>,
    /// terminando no primeiro outro caractere (inclusive <c>/</c>). Precisa ter ao menos uma letra,
    /// então <c>#123</c> não conta.
    /// </summary>
    public static bool TryParse(string word, [NotNullWhen(true)] out Hashtag? hashtag)
    {
        hashtag = null;

        var match = HashtagAtStart().Match(word);
        if (!match.Success)
            return false;

        var body = match.Groups[1].Value;
        if (!body.Any(char.IsLetter))
            return false;

        hashtag = new Hashtag(KeyOf(body), char.ToUpperInvariant(body[0]) + body[1..]);
        return true;
    }

    /// <summary>
    /// As hashtags do texto na ordem da primeira aparição, sem repetir a mesma Categoria. Só conta a hashtag
    /// que começa uma palavra (início do texto ou depois de espaço ou quebra de linha).
    /// </summary>
    public static IReadOnlyList<Hashtag> ExtractAll(string text)
    {
        var found = new List<Hashtag>();
        foreach (var word in text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            if (TryParse(word, out var hashtag) && found.All(other => other.Key != hashtag.Key))
                found.Add(hashtag);
        }

        return found;
    }

    /// <summary>A chave de uma Categoria: minúsculas e sem acentos, para que <c>Finanças</c> e <c>financas</c> sejam a mesma.</summary>
    public static string KeyOf(string body)
    {
        var withoutAccents = body.Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark);
        return string.Concat(withoutAccents).Normalize(NormalizationForm.FormC).ToLowerInvariant();
    }

    [GeneratedRegex(@"^#([\p{L}\p{N}_-]+)")]
    private static partial Regex HashtagAtStart();
}
