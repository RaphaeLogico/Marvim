using Telegram.Bot;
using Telegram.Bot.Types;

namespace MarvimAssistant;

/// <summary>
/// Na partida, registra no Telegram os comandos do bot, para o <c>/lembrete</c>, o <c>/compras</c>, o <c>/lista</c>, o <c>/feito</c> e o <c>/recibo</c> aparecerem no
/// menu "/" (celular e Desktop). Roda uma vez, fora da thread de partida, e uma falha (sem rede, por exemplo) só vira aviso no
/// log: o bot inicia mesmo assim, e os comandos continuam funcionando quando digitados.
/// </summary>
public sealed class MenuDeComandosWorker(ITelegramBotClient bot, ILogger<MenuDeComandosWorker> logger) : BackgroundService
{
    /// <summary>Os comandos do menu, na ordem em que o Telegram os mostra.</summary>
    public static IReadOnlyList<BotCommand> Commands { get; } =
    [
        new() { Command = LembreteMensagens.CommandName, Description = "Agendar um lembrete" },
        new() { Command = ComprasMensagens.CommandName, Description = "Anotar na lista de compras" },
        new() { Command = ComprasMensagens.ListCommandName, Description = "Ver as listas de compras" },
        new() { Command = ComprasMensagens.FinishCommandName, Description = "Concluir a lista de compras da semana" },
        new() { Command = ReciboMensagens.CommandName, Description = "Conciliar um recibo com a lista de compras" },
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
