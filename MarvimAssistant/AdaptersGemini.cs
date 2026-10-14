namespace MarvimAssistant;

/// <summary>A leitura de Recibos pelo Gemini: a foto (ou o PDF) vai com o texto dos pendentes e a resposta é validada pelo <see cref="ContratoDoRecibo"/>.</summary>
public sealed class LeitorDeRecibosGemini(GeminiCliente gemini, string modelo) : ILeitorDeRecibos
{
    /// <summary>O Gemini lê PDF direto (<c>application/pdf</c>), pela mesma chamada da imagem.</summary>
    public bool AceitaPdf => true;

    public async Task<LeituraDoRecibo> LerAsync(Stream imagem, string mimeType, IReadOnlyList<string> pendentes, CancellationToken ct)
    {
        using var memory = new MemoryStream();
        await imagem.CopyToAsync(memory, ct);

        var resposta = await gemini.GerarAsync(
            modelo,
            ContratoDoRecibo.Instrucoes,
            [GeminiCliente.Texto(ContratoDoRecibo.PedidoDosPendentes(pendentes)), GeminiCliente.Dados(mimeType, memory.ToArray())],
            ContratoDoRecibo.Schema,
            ct);
        return ContratoDoRecibo.Ler(resposta, pendentes.Count);
    }
}

/// <summary>A interpretação da fala pelo Gemini, validada pelo <see cref="ContratoDaFala"/>.</summary>
public sealed class InterpretacaoDeFalaGemini(GeminiCliente gemini, string modelo) : IInterpretacaoDeFala
{
    public async Task<Intencao> InterpretarAsync(string fala, string? falaAnterior, DateTimeOffset agoraEmLisboa, CancellationToken ct)
    {
        var resposta = await gemini.GerarAsync(
            modelo,
            ContratoDaFala.Instrucoes,
            [GeminiCliente.Texto(ContratoDaFala.Pedido(fala, falaAnterior, agoraEmLisboa))],
            ContratoDaFala.Schema,
            ct);
        return ContratoDaFala.Ler(resposta);
    }
}

/// <summary>
/// A transcrição pelo Gemini, que entende o áudio direto (OGG/Opus do Telegram) pela mesma chamada do texto. Não há API de transcrição à
/// parte: o pedido é só "transcreva".
/// </summary>
public sealed class TranscricaoDeAudioGemini(GeminiCliente gemini, string modelo) : ITranscricaoDeAudio
{
    public const string Instrucoes =
        "Transcreva fielmente a mensagem de voz que o usuário enviou, no idioma em que foi falada (em geral português de Portugal). " +
        "Responda só com o que foi dito, sem aspas, sem comentários e sem descrever o áudio. Se não houver fala, responda com texto vazio.";

    public async Task<string> TranscreverAsync(Stream audio, string mimeType, CancellationToken ct)
    {
        using var memory = new MemoryStream();
        await audio.CopyToAsync(memory, ct);

        var resposta = await gemini.GerarAsync(modelo, Instrucoes, [GeminiCliente.Dados(mimeType, memory.ToArray())], schema: null, ct);
        return resposta.Trim();
    }
}
