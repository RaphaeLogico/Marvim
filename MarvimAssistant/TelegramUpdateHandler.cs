using System.Globalization;
using System.Text;
using Microsoft.Extensions.Logging;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace MarvimAssistant;

/// <summary>
/// Decide o que fazer com uma atualização do Telegram: grava a Nota na Inbox do Vault
/// e devolve a resposta a enviar ao usuário, ou null quando não há resposta.
/// </summary>
public sealed class TelegramUpdateHandler(
    long allowedUserId, string vaultPath, ILogger<TelegramUpdateHandler> logger, TimeSpan? retryDelay = null)
{
    private const int TitleWordCount = 3;
    private const int MaxTitleLength = 60;
    private const int MaxSaveAttempts = 3;
    private const int FrontmatterLineCount = 5;
    private const string InboxFolder = "inbox";
    private static readonly TimeSpan DefaultRetryDelay = TimeSpan.FromMilliseconds(500);

    private const string StartCommand = "/start";
    private const string NoteCreatedReply = "✅ Nota criada";
    private const string TextOnlyReply = "Por enquanto só aceito texto";
    private const string WelcomeReply = "Marvim pronto. Mande um texto para criar uma nota";
    private const string UnknownCommandReply = "Comando desconhecido";
    private const string SaveFailedReply = "❌ Erro ao salvar nota";

    /// <summary>Caracteres inválidos no Windows ou que quebram wikilinks no Obsidian.</summary>
    private const string ForbiddenTitleChars = "\\/:*?\"<>|#^[]";

    private static readonly TimeZoneInfo Lisbon = TimeZoneInfo.FindSystemTimeZoneById("Europe/Lisbon");
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    /// <remarks>
    /// Não lança por falhas de gravação: elas viram a resposta de erro. A única exceção deliberada é
    /// <see cref="OperationCanceledException"/> (o bot está sendo desligado): o worker não avança o offset,
    /// a mensagem é reprocessada na próxima partida e a detecção de duplicata evita uma segunda Nota.
    /// </remarks>
    public async Task<string?> HandleAsync(Update update, CancellationToken ct)
    {
        if (update.Message is not { } message)
            return null;

        if (message.From?.Id != allowedUserId)
        {
            logger.LogWarning("Mensagem ignorada de usuário não autorizado {UserId}", message.From?.Id);
            return null;
        }

        if (message.Chat.Type != ChatType.Private)
            return null;

        if (message.Text is not { } text)
            return TextOnlyReply;

        if (text.StartsWith('/'))
            return ReplyToCommand(text);

        var created = ToLisbon(message.Date);
        var title = TitleFrom(text);
        var datePrefix = $"{created:yyyy-MM-dd HHmm}";
        var fileStem = title.Length > 0 ? $"{datePrefix} - {title}" : datePrefix;

        var saved = await SaveWithRetriesAsync(message.Id, fileStem, Render(message.Id, created, text), ct);
        return saved ? NoteCreatedReply : SaveFailedReply;
    }

    /// <summary>
    /// Tenta gravar a Nota até <see cref="MaxSaveAttempts"/> vezes. Devolve false se todas falharem,
    /// em vez de lançar, para que uma mensagem com erro permanente não trave as seguintes.
    /// </summary>
    private async Task<bool> SaveWithRetriesAsync(int messageId, string fileStem, string content, CancellationToken ct)
    {
        for (var attempt = 1; attempt <= MaxSaveAttempts; attempt++)
        {
            try
            {
                await SaveNoteOnceAsync(messageId, fileStem, content, ct);
                return true;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                if (attempt == MaxSaveAttempts)
                {
                    logger.LogError(ex, "Não foi possível salvar a mensagem {MessageId} depois de {Attempts} tentativas", messageId, attempt);
                    return false;
                }

                logger.LogWarning(ex, "Falha ao salvar a mensagem {MessageId} (tentativa {Attempt} de {Max})", messageId, attempt, MaxSaveAttempts);
                await Task.Delay(retryDelay ?? DefaultRetryDelay, ct);
            }
        }

        return false;
    }

    private async Task SaveNoteOnceAsync(int messageId, string fileStem, string content, CancellationToken ct)
    {
        if (!Directory.Exists(vaultPath))
            throw new DirectoryNotFoundException($"Vault não encontrado: {vaultPath}");

        var inbox = Directory.CreateDirectory(Path.Combine(vaultPath, InboxFolder));
        if (AlreadySaved(inbox.FullName, messageId))
            return;

        await WriteNotaAsync(inbox.FullName, fileStem, content, ct);
    }

    /// <summary>Procura na Inbox uma Nota que já tenha o <c>telegram_message_id</c> no frontmatter.</summary>
    private static bool AlreadySaved(string inbox, int messageId)
    {
        var marker = MessageIdLine(messageId);
        foreach (var file in Directory.EnumerateFiles(inbox, "*.md"))
        {
            try
            {
                if (File.ReadLines(file).Take(FrontmatterLineCount).Contains(marker))
                    return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Arquivo em uso ou sem permissão: um arquivo ilegível não deve impedir a captura.
            }
        }

        return false;
    }

    /// <summary>Resposta a um comando do Telegram ("/start", "/start@bot"…); comandos nunca viram Nota.</summary>
    private static string ReplyToCommand(string text)
    {
        var command = text.Split((char[]?)null, 2, StringSplitOptions.RemoveEmptyEntries)[0].Split('@')[0];
        return command == StartCommand ? WelcomeReply : UnknownCommandReply;
    }

    /// <summary>Grava a Nota sem nunca sobrescrever outra: se o nome já existe, tenta " (2)", " (3)"…</summary>
    private static async Task WriteNotaAsync(string directory, string fileStem, string content, CancellationToken ct)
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

    /// <summary>Linha do frontmatter que identifica a mensagem; gravada por <see cref="Render"/> e procurada por <see cref="AlreadySaved"/>.</summary>
    private static string MessageIdLine(int messageId) => $"telegram_message_id: {messageId}";

    private static string Render(int messageId, DateTimeOffset created, string text) =>
        "---\n" +
        $"created: {created.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture)}\n" +
        "source: telegram\n" +
        $"{MessageIdLine(messageId)}\n" +
        "---\n\n" +
        text;
}
