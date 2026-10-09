namespace MarvimAssistant;

/// <summary>
/// Como o disparo entrega o aviso de um Lembrete ao usuário. A porta esconde o Telegram: nos testes é um envio
/// falso. Lança exceção se não conseguiu entregar; o Lembrete então continua pendente.
/// </summary>
public interface IEnvioDeLembrete
{
    /// <param name="replyToMessageId">A mensagem do <c>/lembrete</c>, à qual o aviso responde (se ela ainda existir).</param>
    Task EnviarAsync(int replyToMessageId, string texto, CancellationToken ct);
}
