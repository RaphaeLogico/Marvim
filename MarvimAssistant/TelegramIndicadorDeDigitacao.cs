using Microsoft.Extensions.Logging;
using Telegram.Bot;
using Telegram.Bot.Types.Enums;

namespace MarvimAssistant;

/// <summary>Mostra "digitando…" no chat privado do usuário (que tem o mesmo id do usuário). De melhor esforço: uma falha só vai para o log.</summary>
public sealed class TelegramIndicadorDeDigitacao(ITelegramBotClient bot, long allowedUserId, ILogger<TelegramIndicadorDeDigitacao> logger) : IIndicadorDeDigitacao
{
    public async Task DigitandoAsync(CancellationToken ct)
    {
        try
        {
            await bot.SendChatAction(allowedUserId, ChatAction.Typing, cancellationToken: ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogDebug(ex, "Não foi possível mostrar \"digitando…\"");
        }
    }
}
