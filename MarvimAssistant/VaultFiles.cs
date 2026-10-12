using System.Text;

namespace MarvimAssistant;

/// <summary>Como o Marvim enxerga o Vault: as pastas e arquivos que conhece e utilitários de arquivo compartilhados.</summary>
public static class VaultFiles
{
    public const string InboxFolder = "inbox";
    public const string HubsFolder = "Hubs";
    public const string LembretesFolder = "Lembretes";
    public const string ComprasFolder = "Compras";
    public const string AnexosFolder = "Anexos";

    /// <summary>A linha que abre e fecha o frontmatter YAML de uma nota.</summary>
    public const string FrontmatterDelimiter = "---";

    /// <summary>A nota, dentro da pasta de Hubs, onde o usuário define os Apelidos. O Marvim nunca a escreve.</summary>
    public const string ApelidosFileName = "_apelidos.md";

    /// <summary>Caracteres inválidos num nome de arquivo do Windows ou que quebram Wikilinks no Obsidian.</summary>
    public const string ForbiddenNameChars = "\\/:*?\"<>|#^[]";

    /// <summary>Diz se o texto serve como nome de nota: sem caracteres proibidos nem de controle, e sem ponto no fim.</summary>
    public static bool IsValidNoteName(string name) =>
        name.Length > 0
        && !name.EndsWith('.')
        && name.All(c => !char.IsControl(c) && !ForbiddenNameChars.Contains(c));

    public static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>Falhas esperadas ao mexer em arquivos: disco, permissão, ou um nome que o sistema não aceita.</summary>
    public static bool IsFileSystemError(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException;

    /// <summary>As linhas do texto sem o fim de linha; <paramref name="crlf"/> diz se o arquivo usa o padrão do Windows.</summary>
    public static List<string> SplitLines(string text, out bool crlf)
    {
        crlf = text.Contains("\r\n");
        return text.Replace("\r\n", "\n").Split('\n').ToList();
    }

    /// <summary>
    /// As propriedades do frontmatter (<c>chave: valor</c>) e o texto que vem depois dele, ou null se o texto
    /// não começa com um frontmatter fechado.
    /// </summary>
    public static (Dictionary<string, string> Properties, string Body)? ParseFrontmatter(string text)
    {
        var lines = text.Split('\n');
        if (lines[0].TrimEnd() != FrontmatterDelimiter)
            return null;

        var properties = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var i = 1; i < lines.Length; i++)
        {
            var line = lines[i];
            if (line.TrimEnd() == FrontmatterDelimiter)
                return (properties, string.Join('\n', lines[(i + 1)..]).Trim());

            if (line.IndexOf(':') is var colon and > 0)
                properties[line[..colon].Trim()] = line[(colon + 1)..].Trim();
        }

        return null; // Frontmatter nunca fechado.
    }

    /// <summary>
    /// O texto com o valor de algumas propriedades do frontmatter trocado (e as que não existem acrescentadas antes do <c>---</c>
    /// final); o resto do arquivo fica como está: outras propriedades, ordem, quebras de linha e o texto.
    /// </summary>
    /// <exception cref="IOException">O texto não tem um frontmatter fechado; nada é alterado.</exception>
    public static string WithFrontmatterProperties(string text, IReadOnlyDictionary<string, string> changes)
    {
        var lines = text.Split('\n').ToList();
        var pending = new Dictionary<string, string>(changes);
        var opened = false;
        var closing = -1;
        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i].TrimEnd();
            if (line == FrontmatterDelimiter)
            {
                if (opened)
                {
                    closing = i;
                    break;
                }

                opened = true;
            }
            else if (opened && line.IndexOf(':') is var colon and > 0 && pending.Remove(line[..colon].Trim(), out var value))
            {
                lines[i] = $"{line[..colon].Trim()}: {value}{LineEnding(lines[i])}";
            }
        }

        if (closing < 0)
            throw new IOException("O frontmatter não fecha; o arquivo não foi alterado");

        var ending = LineEnding(lines[closing]);
        foreach (var (key, value) in pending)
            lines.Insert(closing++, $"{key}: {value}{ending}");

        return string.Join('\n', lines);
    }

    /// <summary>O <c>\r</c> que sobra no fim da linha quando o arquivo usa CRLF, para a linha reescrita manter o padrão.</summary>
    private static string LineEnding(string line) => line.EndsWith('\r') ? "\r" : "";

    /// <summary>Grava um texto num arquivo Markdown novo, sem nunca sobrescrever outro. Devolve o caminho gravado. Ver <see cref="WriteNewFileAsync(string, string, string, Func{Stream, Task}, CancellationToken)"/>.</summary>
    public static Task<string> WriteNewFileAsync(string directory, string fileStem, string content, CancellationToken ct) =>
        WriteNewFileAsync(directory, fileStem, ".md", async stream =>
        {
            await using var writer = new StreamWriter(stream, Utf8NoBom, leaveOpen: true);
            await writer.WriteAsync(content.AsMemory(), ct);
        }, ct);

    /// <summary>
    /// Grava um arquivo novo sem nunca sobrescrever outro: se o nome já existe, tenta " (2)", " (3)"… O conteúdo é
    /// escrito por <paramref name="write"/>. Se a escrita falhar (ou for cancelada), o arquivo parcial é apagado.
    /// Devolve o caminho gravado.
    /// </summary>
    public static async Task<string> WriteNewFileAsync(
        string directory, string fileStem, string extension, Func<Stream, Task> write, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            ct.ThrowIfCancellationRequested();
            var suffix = attempt == 1 ? "" : $" ({attempt})";
            var path = Path.Combine(directory, $"{fileStem}{suffix}{extension}");
            FileStream stream;
            try
            {
                stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
            }
            catch (IOException) when (File.Exists(path))
            {
                continue; // Nome já ocupado: tenta o próximo sufixo.
            }

            try
            {
                await using (stream)
                    await write(stream);

                return path;
            }
            catch
            {
                DeleteQuietly(path); // Não deixa um arquivo parcial que a próxima tentativa tomaria por colisão.
                throw;
            }
        }
    }

    /// <summary>
    /// Troca o conteúdo de um arquivo que já existe de forma atômica: grava num arquivo temporário ao lado e o põe no lugar com
    /// <see cref="File.Replace(string, string, string?)"/>, para nunca deixar a nota pela metade. Se falhar, o original fica como estava.
    /// </summary>
    public static async Task ReplaceAtomicallyAsync(string path, string content, CancellationToken ct)
    {
        var temp = path + ".tmp";
        try
        {
            await File.WriteAllTextAsync(temp, content, Utf8NoBom, ct);
            File.Replace(temp, path, destinationBackupFileName: null);
        }
        catch
        {
            DeleteQuietly(temp);
            throw;
        }
    }

    /// <summary>Apaga o arquivo se der; o erro original é o que importa, então falhas aqui são ignoradas.</summary>
    public static void DeleteQuietly(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (IsFileSystemError(ex))
        {
            // Melhor esforço.
        }
    }
}
