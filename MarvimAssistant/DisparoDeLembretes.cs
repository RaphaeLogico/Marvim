using Microsoft.Extensions.Logging;

namespace MarvimAssistant;

/// <summary>
/// Um ciclo do disparo: envia os Lembretes pendentes cujo horário chegou e os marca como enviados. Não tem timer
/// nem conhece o Telegram: o relógio é o <see cref="TimeProvider"/> e o envio é um <see cref="IEnvioDeLembrete"/>.
/// </summary>
/// <remarks>
/// A entrega é pelo menos uma vez: o envio acontece primeiro e o <c>enviado</c> é gravado depois. Uma queda entre os
/// dois gera um aviso duplicado, nunca um perdido. Um Lembrete que vence com o bot desligado é enviado no primeiro
/// ciclo depois que ele volta, com o horário original indicado.
/// </remarks>
public sealed class DisparoDeLembretes(
    LembreteStore lembretes, IEnvioDeLembrete envio, TimeProvider timeProvider, ILogger<DisparoDeLembretes> logger)
{
    /// <summary>Acima deste atraso o aviso diz para quando era; abaixo, é pontual para quem lê.</summary>
    private static readonly TimeSpan PunctualityMargin = TimeSpan.FromMinutes(1);

    /// <summary>
    /// Falhas com um Lembrete (envio ou gravação) vão para o log e não impedem os outros; ele fica pendente e é
    /// tentado de novo no ciclo seguinte. O que distingue o desligamento de uma falha é o próprio <paramref name="ct"/>:
    /// um timeout do Telegram também chega como <see cref="OperationCanceledException"/>, e esse não pode parar o ciclo.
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
                logger.LogError(ex, "Falha ao enviar o Lembrete da mensagem {MessageId}; tentando no próximo ciclo", due.MessageId);
            }
        }
    }

    private async Task DispararAsync(Lembrete listed, CancellationToken ct)
    {
        var now = timeProvider.GetUtcNow();

        // Na fila, o Lembrete pode ter sido cancelado ou adiado no Obsidian: vale o que está no arquivo agora.
        if (await lembretes.ReloadDueAsync(listed, now, ct) is not { } lembrete)
            return;

        await envio.EnviarAsync(lembrete.MessageId, Message(lembrete, now), ct);
        await MarkSentAsync(lembrete);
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
                logger.LogWarning("O Lembrete da mensagem {MessageId} mudou enquanto era enviado; o arquivo ficou como estava", lembrete.MessageId);
        }
        catch (Exception ex) when (VaultFiles.IsFileSystemError(ex))
        {
            logger.LogError(ex, "O Lembrete da mensagem {MessageId} foi enviado, mas não foi possível marcá-lo como enviado; ele será enviado de novo", lembrete.MessageId);
        }
    }

    private static string Message(Lembrete lembrete, DateTimeOffset now)
    {
        var text = $"⏰ {lembrete.Texto}";
        return now - lembrete.RemindAt > PunctualityMargin
            ? $"{text} · era para {LembreteMensagens.Quando(lembrete.RemindAt!.Value)}"
            : text;
    }
}
