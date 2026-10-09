using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Types;

namespace MarvimAssistant;

/// <summary>
/// Envia o aviso do Lembrete pelo Telegram, no chat privado do usuário (que tem o mesmo id do usuário), como resposta
/// à mensagem do <c>/lembrete</c>. Se ela foi apagada, o aviso vai mesmo assim, sem a resposta. Traduz o que o
/// Telegram respondeu em <see cref="ResultadoDoEnvio"/>.
/// </summary>
public sealed class TelegramEnvioDeLembrete(ITelegramBotClient bot, long allowedUserId) : IEnvioDeLembrete
{
    public async Task<ResultadoDoEnvio> EnviarAsync(int replyToMessageId, string texto, CancellationToken ct)
    {
        try
        {
            await bot.SendMessage(
                allowedUserId,
                texto,
                replyParameters: new ReplyParameters { MessageId = replyToMessageId, AllowSendingWithoutReply = true },
                cancellationToken: ct);
            return new ResultadoDoEnvio.Enviado();
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            // Com o token cancelado é o desligamento, e a exceção segue. Sem ele, até um timeout (que chega como
            // TaskCanceledException ou RequestException) é uma falha como outra qualquer.
            return Classify(ex);
        }
    }

    /// <summary>
    /// Permanentes: 400 e 403 (bot bloqueado pelo usuário, chat não encontrado), que repetir não conserta.
    /// Transitórias: 429 (com o <c>retry_after</c> pedido) e todo o resto, inclusive rede, timeout e 5xx. Um erro que
    /// não conhecemos fica como transitório de propósito: melhor repetir (e registrar o motivo) do que descartar o aviso.
    /// </summary>
    private static ResultadoDoEnvio Classify(Exception ex) => ex switch
    {
        ApiRequestException { ErrorCode: 429 } api =>
            new ResultadoDoEnvio.FalhaTransitoria(Describe(api), api.Parameters?.RetryAfter is { } seconds ? TimeSpan.FromSeconds(seconds) : null),
        ApiRequestException { ErrorCode: 400 or 403 } api =>
            new ResultadoDoEnvio.FalhaPermanente(Describe(api)),
        _ => new ResultadoDoEnvio.FalhaTransitoria(ex.Message),
    };

    private static string Describe(ApiRequestException api) => $"{api.ErrorCode} {api.Message}";
}
