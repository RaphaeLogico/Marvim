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

        if (message.Chat.Type != ChatType.Private || message.Text is not { } text)
            return null;

        var created = ToLisbon(message.Date);
        var title = TitleFrom(text);
        var fileName = $"{created:yyyy-MM-dd HHmm} - {title}.md";

        if (!Directory.Exists(vaultPath))
            throw new DirectoryNotFoundException($"Vault não encontrado: {vaultPath}");

        var inbox = Directory.CreateDirectory(Path.Combine(vaultPath, "inbox"));
        await File.WriteAllTextAsync(Path.Combine(inbox.FullName, fileName), Render(message.Id, created, text), Utf8NoBom, ct);

        return "✅ Nota criada";
    }

    /// <summary>As três primeiras palavras do texto, separadas por qualquer espaço em branco.</summary>
    private static string TitleFrom(string text) =>
        string.Join(' ', text.Split((char[]?)null, TitleWordCount + 1, StringSplitOptions.RemoveEmptyEntries).Take(TitleWordCount));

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
