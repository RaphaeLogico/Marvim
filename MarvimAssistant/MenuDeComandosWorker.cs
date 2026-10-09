using Telegram.Bot;
using Telegram.Bot.Types;

namespace MarvimAssistant;

/// <summary>
/// Na partida, registra no Telegram os comandos do bot, para o <c>/lembrete</c> aparecer no menu "/" (celular e Desktop).
/// Roda uma vez, fora da thread de partida, e uma falha (sem rede, por exemplo) só vira aviso no log: o bot inicia mesmo
/// assim, e o comando continua funcionando quando digitado.
/// </summary>
public sealed class MenuDeComandosWorker(ITelegramBotClient bot, ILogger<MenuDeComandosWorker> logger) : BackgroundService
{
    private static readonly BotCommand[] Commands =
    [
        new() { Command = LembreteMensagens.CommandName, Description = "Agendar um lembrete" },
    ];

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();

        try
        {
            await bot.SetMyCommands(Commands, cancellationToken: stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // O bot está sendo desligado.
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Não foi possível registrar os comandos no menu do Telegram; o bot segue sem o menu");
        }
    }
}
