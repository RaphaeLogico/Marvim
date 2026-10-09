namespace MarvimAssistant;

/// <summary>
/// Como o disparo entrega o aviso de um Lembrete ao usuário. A porta esconde o Telegram: nos testes é um envio falso.
/// Uma falha esperada vem como resultado, para o disparo decidir se tenta de novo; só o desligamento é exceção.
/// </summary>
public interface IEnvioDeLembrete
{
    /// <param name="replyToMessageId">A mensagem do <c>/lembrete</c>, à qual o aviso responde (se ela ainda existir).</param>
    Task<ResultadoDoEnvio> EnviarAsync(int replyToMessageId, string texto, CancellationToken ct);
}

/// <summary>O que aconteceu quando se tentou entregar o aviso de um Lembrete.</summary>
public abstract record ResultadoDoEnvio
{
    /// <summary>O aviso foi entregue.</summary>
    public sealed record Enviado : ResultadoDoEnvio;

    /// <summary>
    /// Não entregou, mas pode funcionar mais tarde (rede, timeout, erro do servidor, limite de requisições):
    /// o Lembrete continua pendente. <paramref name="RetryAfter"/> é a espera que o Telegram pediu, se pediu.
    /// </summary>
    public sealed record FalhaTransitoria(string Motivo, TimeSpan? RetryAfter = null) : ResultadoDoEnvio;

    /// <summary>Não entregou e nunca vai entregar (o bot foi bloqueado, o chat não existe): o Lembrete falhou.</summary>
    public sealed record FalhaPermanente(string Motivo) : ResultadoDoEnvio;
}
