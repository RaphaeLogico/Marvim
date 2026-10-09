using Microsoft.Extensions.Logging;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace MarvimAssistant;

/// <summary>
/// Decide o que fazer com uma atualização do Telegram: filtra quem e o que é aceito, responde aos
/// comandos e entrega o texto para virar Nota. Devolve a resposta a enviar, ou null quando não há resposta.
/// </summary>
public sealed class TelegramUpdateHandler(
    long allowedUserId, string vaultPath, ILogger<TelegramUpdateHandler> logger, TimeSpan? retryDelay = null)
{
    private const string StartCommand = "/start";
    private const string NoteCreatedReply = "✅ Nota criada";
    private const string TextOnlyReply = "Por enquanto só aceito texto";
    private const string WelcomeReply = "Marvim pronto. Mande um texto para criar uma nota";
    private const string UnknownCommandReply = "Comando desconhecido";
    private const string SaveFailedReply = "❌ Erro ao salvar nota";

    private readonly InboxStore _inbox = new(vaultPath, logger, retryDelay);
    private readonly HubStore _hubs = new(vaultPath, logger);
    private readonly ApelidoStore _apelidos = new(vaultPath, logger);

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

        var nota = NotaComposer.Compose(message.Id, message.Date, text, _apelidos.Read);
        if (!await _inbox.SaveAsync(nota, ct))
            return SaveFailedReply;

        var newHubs = _hubs.EnsureExist(nota.Categorias);
        return ReplyForSavedNota(nota, newHubs);
    }

    private static string ReplyForSavedNota(Nota nota, IReadOnlyList<string> newHubs)
    {
        var reply = nota.Categorias.Count == 0 ? NoteCreatedReply : $"{NoteCreatedReply} · {string.Join(", ", nota.Categorias)}";
        return newHubs.Count == 0 ? reply : $"{reply} · novo Hub: {string.Join(", ", newHubs)}";
    }

    /// <summary>Resposta a um comando do Telegram ("/start", "/start@bot"…); comandos nunca viram Nota.</summary>
    private static string ReplyToCommand(string text)
    {
        var command = text.Split((char[]?)null, 2, StringSplitOptions.RemoveEmptyEntries)[0].Split('@')[0];
        return command == StartCommand ? WelcomeReply : UnknownCommandReply;
    }
}
