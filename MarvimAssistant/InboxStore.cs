using System.Text;
using Microsoft.Extensions.Logging;

namespace MarvimAssistant;

/// <summary>
/// Guarda Notas na Inbox do Vault: não duplica uma mensagem já gravada, tenta de novo em caso de falha,
/// nunca sobrescreve outra Nota e não deixa arquivo parcial para trás.
/// </summary>
public sealed class InboxStore(string vaultPath, ILogger logger, TimeSpan? retryDelay = null)
{
    private const int MaxSaveAttempts = 3;
    private const string FrontmatterDelimiter = "---";
    private const string InboxFolder = "inbox";
    private static readonly TimeSpan DefaultRetryDelay = TimeSpan.FromMilliseconds(500);

    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>
    /// Tenta gravar a Nota até <see cref="MaxSaveAttempts"/> vezes. Devolve false se todas falharem,
    /// em vez de lançar, para que uma mensagem com erro permanente não trave as seguintes.
    /// <see cref="OperationCanceledException"/> é a única exceção deixada passar (o bot está sendo desligado).
    /// </summary>
    public async Task<bool> SaveAsync(Nota nota, CancellationToken ct)
    {
        for (var attempt = 1; attempt <= MaxSaveAttempts; attempt++)
        {
            try
            {
                await SaveOnceAsync(nota, ct);
                return true;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                if (attempt == MaxSaveAttempts)
                {
                    logger.LogError(ex, "Não foi possível salvar a mensagem {MessageId} depois de {Attempts} tentativas", nota.MessageId, attempt);
                    return false;
                }

                logger.LogWarning(ex, "Falha ao salvar a mensagem {MessageId} (tentativa {Attempt} de {Max})", nota.MessageId, attempt, MaxSaveAttempts);
                await Task.Delay(retryDelay ?? DefaultRetryDelay, ct);
            }
        }

        return false;
    }

    private async Task SaveOnceAsync(Nota nota, CancellationToken ct)
    {
        if (!Directory.Exists(vaultPath))
            throw new DirectoryNotFoundException($"Vault não encontrado: {vaultPath}");

        var inbox = Directory.CreateDirectory(Path.Combine(vaultPath, InboxFolder));
        if (AlreadySaved(inbox.FullName, nota.MessageId))
            return;

        await WriteAsync(inbox.FullName, nota.FileStem, nota.Content, ct);
    }

    /// <summary>Procura na Inbox uma Nota que já tenha o <c>telegram_message_id</c> no frontmatter.</summary>
    private static bool AlreadySaved(string inbox, int messageId)
    {
        var marker = Nota.MessageIdLine(messageId);
        foreach (var file in Directory.EnumerateFiles(inbox, "*.md"))
        {
            try
            {
                if (FrontmatterContains(file, marker))
                    return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Arquivo em uso ou sem permissão: um arquivo ilegível não deve impedir a captura.
            }
        }

        return false;
    }

    /// <summary>
    /// Diz se o bloco de frontmatter do arquivo (do <c>---</c> inicial ao <c>---</c> final) tem a linha dada.
    /// Lê o bloco inteiro, e não um número fixo de linhas, porque o usuário pode acrescentar ou reordenar propriedades.
    /// </summary>
    private static bool FrontmatterContains(string file, string line)
    {
        var insideFrontmatter = false;
        foreach (var current in File.ReadLines(file))
        {
            if (!insideFrontmatter)
            {
                if (current != FrontmatterDelimiter)
                    return false;

                insideFrontmatter = true;
            }
            else if (current == FrontmatterDelimiter)
            {
                return false;
            }
            else if (current == line)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Grava a Nota sem nunca sobrescrever outra: se o nome já existe, tenta " (2)", " (3)"…</summary>
    private static async Task WriteAsync(string directory, string fileStem, string content, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            var suffix = attempt == 1 ? "" : $" ({attempt})";
            var path = Path.Combine(directory, $"{fileStem}{suffix}.md");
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
                {
                    await using var writer = new StreamWriter(stream, Utf8NoBom);
                    await writer.WriteAsync(content.AsMemory(), ct);
                }

                return;
            }
            catch
            {
                DeleteQuietly(path); // Não deixa um arquivo parcial que a próxima tentativa tomaria por colisão.
                throw;
            }
        }
    }

    private static void DeleteQuietly(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Melhor esforço: o erro original é o que importa.
        }
    }
}
