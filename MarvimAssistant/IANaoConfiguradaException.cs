namespace MarvimAssistant;

/// <summary>
/// Uma porta de IA foi usada sem a chave de API configurada. Não é uma falha passageira: repetir não adianta, e o handler responde
/// que o recurso não está configurado em vez de tentar de novo.
/// </summary>
public sealed class IANaoConfiguradaException() : Exception("A IA não está configurada (falta LLM_API_KEY no .env)");

/// <summary>As portas de IA quando não há chave de API: o Marvim sobe e funciona, e só os recursos de IA avisam que não estão configurados.</summary>
public sealed class IASemConfiguracao : ILeitorDeRecibos, ITranscricaoDeAudio, IInterpretacaoDeFala
{
    /// <summary>Sem IA, nada é lido: dizer que aceita faz o usuário ouvir "Leitura de recibos não configurada", que é o que ajuda.</summary>
    public bool AceitaPdf => true;

    public Task<LeituraDoRecibo> LerAsync(Stream imagem, string mimeType, IReadOnlyList<string> pendentes, CancellationToken ct) =>
        throw new IANaoConfiguradaException();

    public Task<string> TranscreverAsync(Stream audio, string mimeType, CancellationToken ct) =>
        throw new IANaoConfiguradaException();

    public Task<Intencao> InterpretarAsync(string fala, string? falaAnterior, DateTimeOffset agoraEmLisboa, CancellationToken ct) =>
        throw new IANaoConfiguradaException();
}
