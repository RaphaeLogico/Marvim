namespace MarvimAssistant;

/// <summary>
/// Como o bot mostra "digitando…" no chat enquanto espera uma resposta lenta da IA. A porta esconde o Telegram: nos testes não faz
/// nada. É de melhor esforço: nunca lança, uma falha aqui não pode impedir o trabalho de verdade.
/// </summary>
public interface IIndicadorDeDigitacao
{
    Task DigitandoAsync(CancellationToken ct);
}

/// <summary>Não mostra nada: o indicador quando não há Telegram para mostrá-lo (os testes, por exemplo).</summary>
public sealed class SemIndicadorDeDigitacao : IIndicadorDeDigitacao
{
    public Task DigitandoAsync(CancellationToken ct) => Task.CompletedTask;
}
