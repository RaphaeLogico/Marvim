using System.Globalization;
using System.Text.RegularExpressions;

namespace MarvimAssistant;

/// <summary>
/// Acrescenta uma imagem a uma Nota de álbum que já está na Inbox. Trabalha só sobre o texto da Nota: mexe no que o Marvim
/// escreveu (o id da mensagem, as Categorias, a legenda e o link da imagem) e deixa o resto como o usuário o deixou, inclusive
/// propriedades que ele acrescentou, o texto que escreveu e o tipo de quebra de linha.
/// </summary>
/// <remarks>
/// As listas do frontmatter (<c>tags</c>, <c>categorias</c>, <c>telegram_message_ids</c>) podem estar em uma linha
/// (<c>[a, b]</c>, como o Marvim escreve) ou em bloco (<c>chave:</c> e uma linha <c>- a</c> por item), como o Obsidian as
/// reescreve quando o usuário edita as propriedades; as duas formas são lidas, e o Marvim reescreve em uma linha.
/// </remarks>
public static partial class NotaDeAlbum
{
    private const string TagsKey = "tags";
    private const string CategoriasKey = "categorias";

    /// <summary>
    /// O nome-base dos Anexos de um álbum, a partir do nome do arquivo da Nota (sem extensão): o sufixo " (2)", " (3)"… que a
    /// Nota ganhou por colisão de nome sai, para os Anexos seguirem uma sequência só (<c>Recibo</c>, <c>Recibo (2)</c>…).
    /// </summary>
    public static string BaseStem(string notaFileStem) => TrailingSuffix().Replace(notaFileStem, "");

    /// <summary>Os ids das mensagens do álbum que a Nota já guarda (<c>telegram_message_ids</c>); vazio se não é uma Nota de álbum.</summary>
    public static IReadOnlyList<int> MessageIds(string text)
    {
        var lines = Normalize(text, out _);
        var index = IndexOfProperty(lines, Nota.MessageIdsKey);
        if (index < 0)
            return [];

        return ItemsOf(lines, index)
            .Select(item => int.TryParse(item, CultureInfo.InvariantCulture, out var id) ? id : (int?)null)
            .OfType<int>()
            .ToList();
    }

    /// <summary>
    /// A Nota com a imagem a mais: o id da mensagem entra em <c>telegram_message_ids</c>, as Categorias da legenda se juntam às que a
    /// Nota já tem, a legenda (se houver) vira um parágrafo antes das imagens e o link do Anexo vai para o fim.
    /// </summary>
    /// <exception cref="InvalidDataException">O frontmatter da Nota não existe ou não fecha (o usuário o estragou).</exception>
    public static string AddImage(
        string text, int messageId, string anexo, string caption, IReadOnlyList<Hashtag> hashtags, IReadOnlyList<string> hubNames)
    {
        var lines = Normalize(text, out var crlf);
        if (lines[0] != VaultFiles.FrontmatterDelimiter || IndexOfClosing(lines) < 0)
            throw new InvalidDataException("A Nota não tem um frontmatter fechado; o Marvim não a altera.");

        AddMessageId(lines, messageId);
        if (hashtags.Count > 0)
        {
            MergeTags(lines, hashtags.Select(h => h.Key).ToList());
            MergeCategorias(lines, hubNames);
        }

        var captionAtEnd = !string.IsNullOrWhiteSpace(caption) && !InsertCaption(lines, caption);
        AppendLink(lines, anexo, blankLineBefore: captionAtEnd);
        return string.Join(crlf ? "\r\n" : "\n", lines);
    }

    /// <summary>As linhas do texto sem o fim de linha; <paramref name="crlf"/> diz se o arquivo usa o padrão do Windows.</summary>
    private static List<string> Normalize(string text, out bool crlf)
    {
        crlf = text.Contains("\r\n");
        return text.Replace("\r\n", "\n").Split('\n').ToList();
    }

    /// <summary>O índice do <c>---</c> que fecha o frontmatter, ou -1.</summary>
    private static int IndexOfClosing(List<string> lines)
    {
        if (lines.Count == 0 || lines[0].TrimEnd() != VaultFiles.FrontmatterDelimiter)
            return -1;

        for (var i = 1; i < lines.Count; i++)
        {
            if (lines[i].TrimEnd() == VaultFiles.FrontmatterDelimiter)
                return i;
        }

        return -1;
    }

    /// <summary>O índice da propriedade <paramref name="key"/> dentro do frontmatter, ou -1.</summary>
    private static int IndexOfProperty(List<string> lines, string key)
    {
        var closing = IndexOfClosing(lines);
        for (var i = 1; i < closing; i++)
        {
            if (lines[i].StartsWith(key + ":", StringComparison.Ordinal))
                return i;
        }

        return -1;
    }

    /// <summary>
    /// Grava a propriedade em uma linha (<c>chave: valor</c>), no lugar da que existia, inclusive as linhas <c>- item</c> da
    /// forma em bloco; se não existia, vai para o fim do frontmatter.
    /// </summary>
    private static void SetProperty(List<string> lines, string key, string value)
    {
        var line = $"{key}: {value}";
        var index = IndexOfProperty(lines, key);
        if (index < 0)
        {
            lines.Insert(IndexOfClosing(lines), line);
            return;
        }

        lines[index] = line;
        while (index + 1 < lines.Count && IsBlockItem(lines[index + 1]))
            lines.RemoveAt(index + 1);
    }

    private static bool IsBlockItem(string line)
    {
        var trimmed = line.TrimStart();
        return trimmed == "-" || trimmed.StartsWith("- ", StringComparison.Ordinal);
    }

    /// <summary>
    /// Os itens de uma propriedade de lista, sem espaços nas pontas: <c>[a, b]</c>, <c>chave: a</c> (um item só) ou o bloco
    /// de linhas <c>- a</c>. Aspas ficam como estão.
    /// </summary>
    private static List<string> ItemsOf(List<string> lines, int index)
    {
        var value = lines[index][(lines[index].IndexOf(':') + 1)..].Trim();
        if (value.StartsWith('['))
        {
            var close = value.LastIndexOf(']');
            value = close > 0 ? value[1..close] : value[1..];
            return value.Split(',').Select(item => item.Trim()).Where(item => item.Length > 0).ToList();
        }

        if (value.Length > 0)
            return [value];

        var items = new List<string>();
        for (var i = index + 1; i < lines.Count && IsBlockItem(lines[i]); i++)
        {
            var item = lines[i].TrimStart()[1..].Trim();
            if (item.Length > 0)
                items.Add(item);
        }

        return items;
    }

    private static void AddMessageId(List<string> lines, int messageId)
    {
        var index = IndexOfProperty(lines, Nota.MessageIdsKey);
        var ids = index < 0 ? [] : ItemsOf(lines, index);
        ids.Add(messageId.ToString(CultureInfo.InvariantCulture));
        SetProperty(lines, Nota.MessageIdsKey, $"[{string.Join(", ", ids)}]");
    }

    private static void MergeTags(List<string> lines, IReadOnlyList<string> keys)
    {
        var index = IndexOfProperty(lines, TagsKey);
        var existing = index < 0 ? [] : ItemsOf(lines, index);
        var known = existing.Select(item => item.Trim('"', '\'')).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var key in keys)
        {
            if (known.Add(key))
                existing.Add(NotaComposer.YamlTag(key));
        }

        SetProperty(lines, TagsKey, $"[{string.Join(", ", existing)}]");
    }

    private static void MergeCategorias(List<string> lines, IReadOnlyList<string> hubNames)
    {
        var index = IndexOfProperty(lines, CategoriasKey);
        // Cada item é um wikilink entre aspas ("[[Hub]]"); lê o nome do Hub de dentro dele, em qualquer forma da lista.
        var names = index < 0
            ? []
            : ItemsOf(lines, index).Select(item => Wikilink().Match(item)).Where(match => match.Success).Select(match => match.Groups[1].Value).ToList();
        foreach (var name in hubNames)
        {
            if (!names.Contains(name, StringComparer.OrdinalIgnoreCase))
                names.Add(name);
        }

        SetProperty(lines, CategoriasKey, $"[{string.Join(", ", names.Select(name => $"\"[[{name}]]\""))}]");
    }

    /// <summary>
    /// A legenda vira um parágrafo logo antes da primeira imagem do Marvim e a função devolve true. Sem imagem do Marvim no corpo
    /// (o usuário as tirou), vai para o fim e devolve false: o link do Anexo vem depois dela.
    /// </summary>
    private static bool InsertCaption(List<string> lines, string caption)
    {
        var captionLines = caption.Trim().Replace("\r\n", "\n").Split('\n').ToList();
        var firstImage = IndexOfFirstImage(lines);
        if (firstImage >= 0)
        {
            lines.InsertRange(firstImage, [.. captionLines, ""]);
            return true;
        }

        TrimTrailingBlankLines(lines);
        lines.AddRange(["", .. captionLines]);
        return false;
    }

    private static void AppendLink(List<string> lines, string anexo, bool blankLineBefore)
    {
        var endsWithNewline = lines[^1].Length == 0;
        TrimTrailingBlankLines(lines);
        if (blankLineBefore)
            lines.Add("");

        lines.Add($"![[{anexo}]]");
        if (endsWithNewline)
            lines.Add("");
    }

    private static int IndexOfFirstImage(List<string> lines)
    {
        for (var i = IndexOfClosing(lines) + 1; i < lines.Count; i++)
        {
            if (AnexoLink().IsMatch(lines[i]))
                return i;
        }

        return -1;
    }

    private static void TrimTrailingBlankLines(List<string> lines)
    {
        while (lines.Count > IndexOfClosing(lines) + 1 && lines[^1].Trim().Length == 0)
            lines.RemoveAt(lines.Count - 1);
    }

    [GeneratedRegex(@"\[\[(.*?)\]\]")]
    private static partial Regex Wikilink();

    [GeneratedRegex(@"^!\[\[Anexos/.+\]\]\s*$")]
    private static partial Regex AnexoLink();

    [GeneratedRegex(@" \(\d+\)$")]
    private static partial Regex TrailingSuffix();
}
