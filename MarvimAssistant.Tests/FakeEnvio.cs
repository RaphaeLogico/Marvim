namespace MarvimAssistant.Tests;

/// <summary>O Telegram dos testes do Lembrete: grava cada tentativa de envio e responde o que o teste mandar. Seguro entre threads.</summary>
internal sealed class FakeEnvio : IEnvioDeLembrete
{
    private readonly object _gate = new();
    private readonly List<(int ReplyTo, string Text)> _sent = [];

    /// <summary>Cada tentativa de envio que chegou ao Telegram (inclusive as que ele recusou), numa cópia.</summary>
    public List<(int ReplyTo, string Text)> Sent
    {
        get
        {
            lock (_gate)
                return [.. _sent];
        }
    }

    /// <summary>Roda antes de cada envio: pode lançar (falha inesperada) ou mexer no Vault (o usuário no Obsidian).</summary>
    public Action<int>? BeforeSend { get; set; }

    /// <summary>O que o Telegram respondeu; sem isto, o envio dá certo.</summary>
    public Func<int, ResultadoDoEnvio>? Result { get; set; }

    public Task<ResultadoDoEnvio> EnviarAsync(int replyToMessageId, string texto, CancellationToken ct)
    {
        BeforeSend?.Invoke(replyToMessageId);
        lock (_gate)
            _sent.Add((replyToMessageId, texto));

        return Task.FromResult(Result?.Invoke(replyToMessageId) ?? new ResultadoDoEnvio.Enviado());
    }
}
