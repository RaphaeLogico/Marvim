namespace MarvimAssistant;

/// <summary>
/// Como o bot transforma uma mensagem de voz em texto. A porta esconde a API de fala para texto: nos testes é uma transcrição pronta.
/// Lança exceção se não conseguiu (rede, timeout, <see cref="IANaoConfiguradaException"/> sem chave de API). Um áudio sem fala
/// devolve texto vazio.
/// </summary>
public interface ITranscricaoDeAudio
{
    /// <param name="audio">O áudio como o Telegram o entrega (uma mensagem de voz é OGG/Opus).</param>
    /// <param name="mimeType">O tipo do áudio (<c>audio/ogg</c>…).</param>
    Task<string> TranscreverAsync(Stream audio, string mimeType, CancellationToken ct);
}
