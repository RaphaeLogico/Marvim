using Microsoft.Extensions.Logging;

namespace MarvimAssistant;

/// <summary>
/// Um ciclo do disparo: envia os Lembretes pendentes cujo horário chegou e registra o que aconteceu. Não tem timer
/// nem conhece o Telegram: o relógio é o <see cref="TimeProvider"/> e o envio é um <see cref="IEnvioDeLembrete"/>.
/// </summary>
/// <remarks>
/// A entrega é pelo menos uma vez: o envio acontece primeiro e o <c>enviado</c> é gravado depois. Uma queda entre os
/// dois gera um aviso duplicado, nunca um perdido. Um Lembrete que vence com o bot desligado é enviado no primeiro
/// ciclo depois que ele volta, com o horário original indicado. Uma falha que pode passar (rede, timeout, limite de
/// requisições) deixa o Lembrete pendente, com recuo crescente, e o bot nunca desiste dele; só uma recusa definitiva
/// do Telegram o marca como falho.
/// </remarks>
public sealed class DisparoDeLembretes(
    LembreteStore lembretes, IEnvioDeLembrete envio, TimeProvider timeProvider, ILogger<DisparoDeLembretes> logger)
{
    /// <summary>Acima deste atraso o aviso diz para quando era; abaixo, é pontual para quem lê.</summary>
    private static readonly TimeSpan PunctualityMargin = TimeSpan.FromMinutes(1);

    /// <summary>O recuo entre tentativas dobra a cada falha, mas nunca passa disto: um aviso não espera mais que isso para ser tentado.</summary>
    private static readonly TimeSpan MaxBackoff = TimeSpan.FromMinutes(30);

    /// <summary>
    /// Falhas com um Lembrete vão para o log e não impedem os outros. O que distingue o desligamento de uma falha é o
    /// próprio <paramref name="ct"/>: um timeout do Telegram também chega como <see cref="OperationCanceledException"/>,
    /// e esse não pode parar o ciclo.
    /// </summary>
    public async Task ExecutarAsync(CancellationToken ct)
    {
        foreach (var due in await lembretes.ListDueAsync(timeProvider.GetUtcNow(), ct))
        {
            try
            {
                await DispararAsync(due, ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogError(ex, "Falha ao processar o Lembrete da mensagem {MessageId}; tentando no próximo ciclo", due.MessageId);
            }
        }
    }

    private async Task DispararAsync(Lembrete listed, CancellationToken ct)
    {
        var now = timeProvider.GetUtcNow();

        // Na fila, o Lembrete pode ter sido cancelado ou adiado no Obsidian: vale o que está no arquivo agora.
        if (await lembretes.ReloadDueAsync(listed, now, ct) is not { } lembrete)
            return;

        var result = await SendAsync(lembrete, now, ct);
        switch (result)
        {
            case ResultadoDoEnvio.Enviado:
                await MarkSentAsync(lembrete);
                break;
            case ResultadoDoEnvio.FalhaTransitoria transient:
                await RegisterFailureAsync(lembrete, transient, ct);
                break;
            case ResultadoDoEnvio.FalhaPermanente permanent:
                await MarkFailedAsync(lembrete, permanent, ct);
                break;
            default:
                // Um resultado novo que este ciclo não conhece: o Lembrete fica como está e o erro aparece no log.
                throw new InvalidOperationException($"Resultado de envio desconhecido: {result.GetType().Name}");
        }
    }

    /// <summary>Uma exceção que o envio não previu conta como falha transitória: o Lembrete não pode se perder por ela.</summary>
    private async Task<ResultadoDoEnvio> SendAsync(Lembrete lembrete, DateTimeOffset now, CancellationToken ct)
    {
        try
        {
            return await envio.EnviarAsync(lembrete.MessageId, Message(lembrete, now), ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogError(ex, "Exceção inesperada ao enviar o Lembrete da mensagem {MessageId}", lembrete.MessageId);
            return new ResultadoDoEnvio.FalhaTransitoria(ex.Message);
        }
    }

    /// <summary>
    /// Grava o <c>enviado</c> sem o token de desligamento: o aviso já saiu, e deixar de registrá-lo só
    /// faria o próximo ciclo repeti-lo. Se a gravação falhar, o aviso chega de novo (pelo menos uma vez).
    /// </summary>
    private async Task MarkSentAsync(Lembrete lembrete)
    {
        try
        {
            if (!await lembretes.MarkSentAsync(lembrete, CancellationToken.None))
                LogChangedMeanwhile(lembrete);
        }
        catch (Exception ex) when (VaultFiles.IsFileSystemError(ex))
        {
            logger.LogError(ex, "O Lembrete da mensagem {MessageId} foi enviado, mas não foi possível marcá-lo como enviado; ele será enviado de novo", lembrete.MessageId);
        }
    }

    /// <summary>
    /// A próxima tentativa fica a 1, 2, 4, 8… minutos da falha (até 30), ou a espera que o Telegram pediu, se for maior.
    /// </summary>
    private async Task RegisterFailureAsync(Lembrete lembrete, ResultadoDoEnvio.FalhaTransitoria failure, CancellationToken ct)
    {
        var attempts = lembrete.Tentativas + 1;
        var delay = Backoff(attempts);
        if (failure.RetryAfter is { } requested && requested > delay)
            delay = requested;

        var next = timeProvider.GetUtcNow() + delay;
        logger.LogWarning(
            "O envio do Lembrete da mensagem {MessageId} falhou ({Reason}); tentativa {Attempt}, a próxima em {Delay}",
            lembrete.MessageId, failure.Motivo, attempts, delay);

        try
        {
            if (!await lembretes.RegisterFailureAsync(lembrete, attempts, next, ct))
                LogChangedMeanwhile(lembrete);
        }
        catch (Exception ex) when (VaultFiles.IsFileSystemError(ex))
        {
            logger.LogError(ex, "Não foi possível registrar a falha do Lembrete da mensagem {MessageId}; ele será tentado no próximo ciclo", lembrete.MessageId);
        }
    }

    private async Task MarkFailedAsync(Lembrete lembrete, ResultadoDoEnvio.FalhaPermanente failure, CancellationToken ct)
    {
        logger.LogError(
            "O Telegram recusou de vez o Lembrete da mensagem {MessageId}: {Reason}. Ele foi marcado como falhou e não será reenviado",
            lembrete.MessageId, failure.Motivo);

        try
        {
            if (!await lembretes.MarkFailedAsync(lembrete, ct))
                LogChangedMeanwhile(lembrete);
        }
        catch (Exception ex) when (VaultFiles.IsFileSystemError(ex))
        {
            logger.LogError(ex, "Não foi possível marcar o Lembrete da mensagem {MessageId} como falhou; ele será tentado no próximo ciclo", lembrete.MessageId);
        }
    }

    private void LogChangedMeanwhile(Lembrete lembrete) =>
        logger.LogWarning("O Lembrete da mensagem {MessageId} mudou enquanto era enviado; o arquivo ficou como estava", lembrete.MessageId);

    /// <summary>1 minuto na primeira falha, dobrando a cada uma, até o <see cref="MaxBackoff"/>.</summary>
    private static TimeSpan Backoff(int attempts)
    {
        var delay = TimeSpan.FromMinutes(1);
        for (var attempt = 1; attempt < attempts && delay < MaxBackoff; attempt++)
            delay *= 2;

        return delay < MaxBackoff ? delay : MaxBackoff;
    }

    private static string Message(Lembrete lembrete, DateTimeOffset now)
    {
        var text = $"⏰ {lembrete.Texto}";
        return now - lembrete.RemindAt > PunctualityMargin
            ? $"{text} · era para {LembreteMensagens.Quando(lembrete.RemindAt!.Value)}"
            : text;
    }
}
