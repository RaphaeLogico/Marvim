namespace MarvimAssistant;

/// <summary>
/// Adaptador fino do disparo: roda um ciclo assim que o bot parte (para enviar logo os Lembretes que venceram com ele
/// desligado) e depois um a cada 30 segundos. Toda a lógica está no <see cref="DisparoDeLembretes"/>.
/// </summary>
public sealed class LembretesWorker(
    DisparoDeLembretes disparo, TimeProvider timeProvider, ILogger<LembretesWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // O primeiro ciclo lê arquivos; sem isto ele rodaria na thread que inicia o host e atrasaria os outros serviços.
        await Task.Yield();

        using var timer = new PeriodicTimer(Interval, timeProvider);
        try
        {
            do
            {
                try
                {
                    await disparo.ExecutarAsync(stoppingToken);
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogError(ex, "Falha no ciclo de disparo dos Lembretes; tentando no próximo");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // O bot está sendo desligado.
        }
    }
}
