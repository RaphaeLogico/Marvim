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
public sealed class TelegramUpdateHandler(long allowedUserId, string vaultPath, ILogger<TelegramUpdateHandler> logger)
{
    private const int TitleWordCount = 3;
    private const int MaxTitleLength = 60;

    private const string StartCommand = "/start";
    private const string NoteCreatedReply = "✅ Nota criada";
    private const string TextOnlyReply = "Por enquanto só aceito texto";
    private const string WelcomeReply = "Marvim pronto. Mande um texto para criar uma nota";
    private const string UnknownCommandReply = "Comando desconhecido";

    /// <summary>Caracteres inválidos no Windows ou que quebram wikilinks no Obsidian.</summary>
    private const string ForbiddenTitleChars = "\\/:*?\"<>|#^[]";

    private static readonly TimeZoneInfo Lisbon = TimeZoneInfo.FindSystemTimeZoneById("Europe/Lisbon");
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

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

        if (!Directory.Exists(vaultPath))
            throw new DirectoryNotFoundException($"Vault não encontrado: {vaultPath}");

        var inbox = Directory.CreateDirectory(Path.Combine(vaultPath, "inbox"));
        await WriteNotaAsync(inbox.FullName, fileStem, Render(message.Id, created, text), ct);

        return NoteCreatedReply;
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
            try
            {
                await using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
                await using var writer = new StreamWriter(stream, Utf8NoBom);
                await writer.WriteAsync(content.AsMemory(), ct);
                return;
            }
            catch (IOException) when (File.Exists(path))
            {
                // Nome já ocupado: tenta o próximo sufixo.
            }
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

    private static string Render(int messageId, DateTimeOffset created, string text) =>
        "---\n" +
        $"created: {created.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture)}\n" +
        "source: telegram\n" +
        $"telegram_message_id: {messageId}\n" +
        "---\n\n" +
        text;
}
