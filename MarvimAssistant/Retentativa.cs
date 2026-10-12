using Microsoft.Extensions.Logging;

namespace MarvimAssistant;

/// <summary>A política de retentativa das gravações do bot (a Nota, o download da imagem, as Listas de Compras): quantas vezes e com que intervalo.</summary>
public static class Retentativa
{
    public const int MaxAttempts = 3;

    public static readonly TimeSpan DefaultDelay = TimeSpan.FromMilliseconds(500);

    /// <summary>
    /// Roda a operação até <see cref="MaxAttempts"/> vezes, esperando <paramref name="delay"/> (ou <see cref="DefaultDelay"/>) entre elas.
    /// Devolve false se todas falharem, em vez de lançar, para que uma falha permanente não trave as mensagens seguintes.
    /// <see cref="OperationCanceledException"/> é a única exceção deixada passar (o bot está sendo desligado).
    /// </summary>
    /// <param name="description">O que a operação faz, no infinitivo ("salvar a lista"), para o log.</param>
    public static async Task<bool> TryAsync(Func<Task> operation, ILogger logger, string description, TimeSpan? delay, CancellationToken ct)
    {
        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            try
            {
                await operation();
                return true;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                if (attempt == MaxAttempts)
                {
                    logger.LogError(ex, "Não foi possível {Description} depois de {Attempts} tentativas", description, attempt);
                    return false;
                }

                logger.LogWarning(ex, "Falha ao {Description} (tentativa {Attempt} de {Max})", description, attempt, MaxAttempts);
                await Task.Delay(delay ?? DefaultDelay, ct);
            }
        }

        return false;
    }
}
