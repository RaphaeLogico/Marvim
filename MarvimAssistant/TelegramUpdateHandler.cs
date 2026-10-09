using Microsoft.Extensions.Logging;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace MarvimAssistant;

/// <summary>
/// Decide o que fazer com uma atualização do Telegram: filtra quem e o que é aceito, responde aos
/// comandos e entrega o texto para virar Nota. Devolve a <see cref="Resposta"/> que o adaptador do Telegram
/// deve executar, ou <see cref="Resposta.Nenhuma"/> quando não há o que fazer.
/// </summary>
/// <param name="timeProvider">O relógio, para as funções que dependem da hora de agora (ainda sem uso nas Notas, que usam a data da mensagem).</param>
public sealed class TelegramUpdateHandler(
    long allowedUserId, string vaultPath, ILogger<TelegramUpdateHandler> logger, TimeProvider timeProvider, TimeSpan? retryDelay = null)
{
    private const string StartCommand = "/start";
    private const string NoteCreatedReply = "✅ Nota criada";
    private const string TextOnlyReply = "Por enquanto só aceito texto";
    private const string WelcomeReply = "Marvim pronto. Mande um texto para criar uma nota";
    private const string UnknownCommandReply = "Comando desconhecido";
    private const string SaveFailedReply = "❌ Erro ao salvar nota";

    private readonly TimeProvider _timeProvider = timeProvider; // Entra já na seam; os Lembretes (ticket 02) são os primeiros a precisar da hora de agora.
    private readonly InboxStore _inbox = new(vaultPath, logger, retryDelay);
    private readonly HubStore _hubs = new(vaultPath, logger);
    private readonly ApelidoStore _apelidos = new(vaultPath, logger);

    /// <remarks>
    /// Não lança por falhas de gravação: elas viram a resposta de erro. A única exceção deliberada é
    /// <see cref="OperationCanceledException"/> (o bot está sendo desligado): o worker não avança o offset,
    /// a mensagem é reprocessada na próxima partida e a detecção de duplicata evita uma segunda Nota.
    /// </remarks>
    public async Task<Resposta> HandleAsync(Update update, CancellationToken ct)
    {
        if (update.CallbackQuery is { } callback)
            return HandleCallback(callback);

        if (update.Message is not { } message)
            return Resposta.Nenhuma;

        if (message.From?.Id != allowedUserId)
        {
            logger.LogWarning("Mensagem ignorada de usuário não autorizado {UserId}", message.From?.Id);
            return Resposta.Nenhuma;
        }

        if (message.Chat.Type != ChatType.Private)
            return Resposta.Nenhuma;

        if (message.Text is not { } text)
            return Resposta.Texto(TextOnlyReply);

        if (text.StartsWith('/'))
            return Resposta.Texto(ReplyToCommand(text));

        var nota = NotaComposer.Compose(message.Id, message.Date, text, _apelidos.Read);
        if (!await _inbox.SaveAsync(nota, ct))
            return Resposta.Texto(SaveFailedReply);

        var newHubs = _hubs.EnsureExist(nota.Categorias);
        return Resposta.Texto(ReplyForSavedNota(nota, newHubs));
    }

    /// <summary>
    /// Toque num botão inline. Por ora nenhum botão tem ação: o usuário autorizado só tem o "carregando" encerrado,
    /// e qualquer outro é ignorado.
    /// </summary>
    private Resposta HandleCallback(CallbackQuery callback)
    {
        if (callback.From.Id != allowedUserId)
        {
            logger.LogWarning("Callback ignorado de usuário não autorizado {UserId}", callback.From.Id);
            return Resposta.Nenhuma;
        }

        return new Resposta(Callback: new RespostaDeCallback());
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
