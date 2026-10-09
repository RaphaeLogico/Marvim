using Telegram.Bot;
using Telegram.Bot.Types;

namespace MarvimAssistant;

/// <summary>
/// Envia o aviso do Lembrete pelo Telegram, no chat privado do usuário (que tem o mesmo id do usuário), como resposta
/// à mensagem do <c>/lembrete</c>. Se ela foi apagada, o aviso vai mesmo assim, sem a resposta.
/// </summary>
public sealed class TelegramEnvioDeLembrete(ITelegramBotClient bot, long allowedUserId) : IEnvioDeLembrete
{
    public async Task EnviarAsync(int replyToMessageId, string texto, CancellationToken ct) =>
        await bot.SendMessage(
            allowedUserId,
            texto,
            replyParameters: new ReplyParameters { MessageId = replyToMessageId, AllowSendingWithoutReply = true },
            cancellationToken: ct);
}
