using Telegram.Bot;
using Telegram.Bot.Exceptions;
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
    ILogger<TelegramPollingWorker> logger,
    TimeSpan? retryDelay = null) : BackgroundService
{
    private static readonly UpdateType[] AllowedUpdates = [UpdateType.Message, UpdateType.CallbackQuery];

    /// <summary>Quanto o Telegram segura cada busca de updates esperando que chegue algum (o Long Polling).</summary>
    public static readonly TimeSpan LongPollingTimeout = TimeSpan.FromSeconds(30);

    /// <summary>Espera entre uma busca de updates que falhou e a próxima.</summary>
    public static readonly TimeSpan DefaultRetryDelay = TimeSpan.FromSeconds(5);

    private readonly TimeSpan _retryDelay = retryDelay ?? DefaultRetryDelay;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        int? offset = null;

        while (!stoppingToken.IsCancellationRequested)
        {
            Update[] updates;
            try
            {
                updates = await bot.GetUpdates(
                    offset, timeout: (int)LongPollingTimeout.TotalSeconds, allowedUpdates: AllowedUpdates, cancellationToken: stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                // Rede instável (timeout, conexão derrubada, PC que acordou do repouso) acontece e se resolve sozinha na tentativa
                // seguinte: basta uma linha com o motivo, sem o stack trace. O resto continua sendo erro.
                if (ex is RequestException { InnerException: HttpRequestException or TaskCanceledException } and not ApiRequestException)
                    logger.LogWarning("Sem resposta do Telegram ({Reason}); tentando de novo em {Delay}", ex.InnerException.Message, _retryDelay);
                else
                    logger.LogError(ex, "Falha ao buscar updates do Telegram; tentando de novo em {Delay}", _retryDelay);

                await Task.Delay(_retryDelay, stoppingToken);
                continue;
            }

            foreach (var update in updates)
            {
                try
                {
                    var reply = await handler.HandleAsync(update, stoppingToken);
                    await AplicarRespostaAsync(update, reply, stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "Falha ao processar o update {UpdateId}", update.Id);
                }

                offset = update.Id + 1;
            }
        }
    }

    /// <summary>
    /// Traduz a <see cref="Resposta"/> em chamadas ao Telegram. O chat e a mensagem vêm do próprio update:
    /// a resposta de texto vai para a mensagem que chegou (ou, no toque num botão, para a mensagem em que o botão estava),
    /// e a edição, para a mensagem em que o botão foi tocado.
    /// O callback é respondido por último: uma falha dele ("query is too old", por exemplo) não pode impedir a edição nem os envios.
    /// </summary>
    private async Task AplicarRespostaAsync(Update update, Resposta reply, CancellationToken ct)
    {
        if (reply.Edicao is { } edit)
        {
            if (update.CallbackQuery?.Message is { } edited)
            {
                try
                {
                    await bot.EditMessageText(edited.Chat.Id, edited.Id, edit.Texto, replyMarkup: edit.Teclado, cancellationToken: ct);
                }
                catch (ApiRequestException ex) when (ex.Message.Contains("message is not modified", StringComparison.OrdinalIgnoreCase))
                {
                    // O texto e os botões novos são iguais aos que já estão na tela (a lista não mudou): não é uma falha, e o
                    // callback abaixo ainda precisa ser respondido para encerrar o "carregando".
                }
            }
            else
                logger.LogWarning("Edição descartada no update {UpdateId}: não há mensagem acessível para editar", update.Id);
        }

        // A prévia que o usuário acabou de corrigir respondendo a ela. É de melhor esforço (a mensagem pode ser antiga demais ou ter
        // sido apagada) e vem antes dos envios, para a nova prévia aparecer depois do "Corrigido abaixo".
        if (reply.EdicaoDeOutra is { } other && update.Message is { } incoming)
        {
            try
            {
                await bot.EditMessageText(incoming.Chat.Id, other.MessageId, other.Texto, cancellationToken: ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Não foi possível editar a mensagem {MessageId} no update {UpdateId}", other.MessageId, update.Id);
            }
        }

        var sends = new[] { reply.Envio, reply.SegundoEnvio }.OfType<EnvioDeTexto>().ToList();
        if (sends.Count > 0)
        {
            // A mensagem que chegou, ou, no toque num botão, aquela em que o botão estava.
            var origin = update.Message ?? update.CallbackQuery?.Message;
            if (origin is null)
            {
                logger.LogWarning("Envio descartado no update {UpdateId}: não há mensagem a que responder", update.Id);
            }
            else
            {
                foreach (var send in sends)
                    await bot.SendMessage(origin.Chat.Id, send.Texto, replyParameters: origin.Id, replyMarkup: send.Teclado, cancellationToken: ct);
            }
        }

        if (reply.Callback is { } callbackReply && update.CallbackQuery is { } callback)
            await bot.AnswerCallbackQuery(callback.Id, callbackReply.Toast, cancellationToken: ct);
    }
}
