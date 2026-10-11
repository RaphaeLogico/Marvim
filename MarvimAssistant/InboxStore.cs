using Microsoft.Extensions.Logging;

namespace MarvimAssistant;

/// <summary>
/// Guarda Notas na Inbox do Vault: não duplica uma mensagem já gravada, tenta de novo em caso de falha,
/// nunca sobrescreve outra Nota e não deixa arquivo parcial para trás.
/// </summary>
public sealed class InboxStore(string vaultPath, ILogger logger, TimeSpan? retryDelay = null)
{
    /// <summary>
    /// Tenta gravar a Nota até <see cref="Retentativa.MaxAttempts"/> vezes. Devolve false se todas falharem,
    /// em vez de lançar, para que uma mensagem com erro permanente não trave as seguintes.
    /// <see cref="OperationCanceledException"/> é a única exceção deixada passar (o bot está sendo desligado).
    /// </summary>
    public async Task<bool> SaveAsync(Nota nota, CancellationToken ct)
    {
        for (var attempt = 1; attempt <= Retentativa.MaxAttempts; attempt++)
        {
            try
            {
                await SaveOnceAsync(nota, ct);
                return true;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                if (attempt == Retentativa.MaxAttempts)
                {
                    logger.LogError(ex, "Não foi possível salvar a mensagem {MessageId} depois de {Attempts} tentativas", nota.MessageId, attempt);
                    return false;
                }

                logger.LogWarning(ex, "Falha ao salvar a mensagem {MessageId} (tentativa {Attempt} de {Max})", nota.MessageId, attempt, Retentativa.MaxAttempts);
                await Task.Delay(retryDelay ?? Retentativa.DefaultDelay, ct);
            }
        }

        return false;
    }

    private async Task SaveOnceAsync(Nota nota, CancellationToken ct)
    {
        if (!Directory.Exists(vaultPath))
            throw new DirectoryNotFoundException($"Vault não encontrado: {vaultPath}");

        var inbox = Directory.CreateDirectory(Path.Combine(vaultPath, VaultFiles.InboxFolder));
        if (AlreadySaved(inbox.FullName, nota.MessageId))
            return;

        await VaultFiles.WriteNewFileAsync(inbox.FullName, nota.FileStem, nota.Content, ct);
    }

    /// <summary>Diz se a Inbox já tem a Nota desta mensagem (uma mensagem reprocessada depois de uma queda).</summary>
    public bool Exists(int messageId)
    {
        try
        {
            var inbox = Path.Combine(vaultPath, VaultFiles.InboxFolder);
            return Directory.Exists(inbox) && AlreadySaved(inbox, messageId);
        }
        catch (Exception ex) when (VaultFiles.IsFileSystemError(ex))
        {
            return false; // A gravação que vem a seguir enfrenta o mesmo problema e responde com o erro de gravação.
        }
    }

    /// <summary>
    /// O caminho da Nota da Inbox que guarda as imagens do álbum <paramref name="mediaGroupId"/>; null se nenhuma (a primeira
    /// imagem ainda não chegou, ou a Nota já saiu da Inbox).
    /// </summary>
    /// <exception cref="IOException">Algum arquivo da Inbox não pôde ser lido e a Nota não apareceu entre os outros.</exception>
    public string? FindAlbum(string mediaGroupId)
    {
        var inbox = Path.Combine(vaultPath, VaultFiles.InboxFolder);
        if (!Directory.Exists(inbox))
            return null;

        var found = FindInInbox(inbox, Nota.MediaGroupIdLine(mediaGroupId), out var unreadable);
        // Se algum arquivo não pôde ser lido, a Nota do álbum pode ser ele: concluir que ela não existe partiria o álbum em duas Notas.
        if (found is null && unreadable)
            throw new IOException("Não foi possível ler toda a Inbox; a Nota do álbum pode estar entre os arquivos ilegíveis.");

        return found;
    }

    /// <summary>Diz se alguma Nota de álbum da Inbox já guarda a imagem desta mensagem (uma imagem do meio do álbum reprocessada).</summary>
    public bool HasAlbumMessage(int messageId)
    {
        try
        {
            var inbox = Path.Combine(vaultPath, VaultFiles.InboxFolder);
            return Directory.Exists(inbox) && Directory.EnumerateFiles(inbox, "*.md").Any(file => ListsMessage(file, messageId));
        }
        catch (Exception ex) when (VaultFiles.IsFileSystemError(ex))
        {
            return false;
        }
    }

    /// <summary>Troca o texto de uma Nota de álbum da Inbox pelo que <paramref name="transform"/> devolve, de forma atômica.</summary>
    public async Task UpdateAlbumAsync(string path, Func<string, string> transform, CancellationToken ct)
    {
        var text = await File.ReadAllTextAsync(path, ct);
        await VaultFiles.ReplaceAtomicallyAsync(path, transform(text), ct);
    }

    private static bool ListsMessage(string file, int messageId)
    {
        try
        {
            var text = File.ReadAllText(file);
            return text.Contains(Nota.MessageIdsKey, StringComparison.Ordinal) && NotaDeAlbum.MessageIds(text).Contains(messageId);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false; // Arquivo em uso ou sem permissão: não impede a captura.
        }
    }

    /// <summary>Procura na Inbox uma Nota que já tenha o <c>telegram_message_id</c> no frontmatter.</summary>
    private static bool AlreadySaved(string inbox, int messageId) =>
        FindInInbox(inbox, Nota.MessageIdLine(messageId)) is not null;

    /// <summary>O caminho da primeira Nota da Inbox que tem, no frontmatter, exatamente esta linha; null se nenhuma tem.</summary>
    private static string? FindInInbox(string inbox, string frontmatterLine) => FindInInbox(inbox, frontmatterLine, out _);

    /// <param name="unreadable">Verdadeiro se algum arquivo da Inbox não pôde ser lido (preso pelo Obsidian, por exemplo): a Nota procurada pode ser ele.</param>
    private static string? FindInInbox(string inbox, string frontmatterLine, out bool unreadable)
    {
        unreadable = false;
        foreach (var file in Directory.EnumerateFiles(inbox, "*.md"))
        {
            try
            {
                if (FrontmatterContains(file, frontmatterLine))
                    return file;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                unreadable = true;
                // Arquivo em uso ou sem permissão: um arquivo ilegível não deve impedir a captura.
            }
        }

        return null;
    }

    /// <summary>
    /// Diz se o bloco de frontmatter do arquivo (do <c>---</c> inicial ao <c>---</c> final) tem a linha dada.
    /// Lê o bloco inteiro, e não um número fixo de linhas, porque o usuário pode acrescentar ou reordenar propriedades.
    /// </summary>
    private static bool FrontmatterContains(string file, string line) => FrontmatterHasLine(file, current => current == line);

    private static bool FrontmatterHasLine(string file, Func<string, bool> matches)
    {
        var insideFrontmatter = false;
        foreach (var current in File.ReadLines(file))
        {
            if (!insideFrontmatter)
            {
                if (current != VaultFiles.FrontmatterDelimiter)
                    return false;

                insideFrontmatter = true;
            }
            else if (current == VaultFiles.FrontmatterDelimiter)
            {
                return false;
            }
            else if (matches(current))
            {
                return true;
            }
        }

        return false;
    }
}
