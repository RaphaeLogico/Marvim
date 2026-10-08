using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace MarvimAssistant;

/// <summary>
/// Adaptador fino de Long Polling: busca updates, entrega cada um ao handler, envia a resposta
/// e só então avança o offset, para que uma queda no meio do processamento não perca a mensagem.
/// </summary>
public sealed class TelegramPollingWorker(
    ITelegramBotClient bot,
    TelegramUpdateHandler handler,
    ILogger<TelegramPollingWorker> logger) : BackgroundService
{
    private static readonly UpdateType[] AllowedUpdates = [UpdateType.Message];
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        int? offset = null;

        while (!stoppingToken.IsCancellationRequested)
        {
            Update[] updates;
            try
            {
                updates = await bot.GetUpdates(offset, timeout: 30, allowedUpdates: AllowedUpdates, cancellationToken: stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Falha ao buscar updates do Telegram; tentando de novo em {Delay}", RetryDelay);
                await Task.Delay(RetryDelay, stoppingToken);
                continue;
            }

            foreach (var update in updates)
            {
                try
                {
                    var reply = await handler.HandleAsync(update, stoppingToken);
                    if (reply is not null && update.Message is { } message)
                        await bot.SendMessage(message.Chat.Id, reply, replyParameters: message.Id, cancellationToken: stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "Falha ao processar o update {UpdateId}", update.Id);
                }

                offset = update.Id + 1;
            }
        }
    }
}
