using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;

namespace MarvimAssistant.Tests;

/// <summary>
/// Os adapters do Gemini contra um servidor falso: confere o que realmente sai pela rede (endereço, chave no cabeçalho, modelo, schema,
/// imagem, áudio) e como a resposta e os erros são tratados, sem usar a rede nem gastar API.
/// </summary>
public sealed class ClienteGeminiTests
{
    private sealed record Requisicao(string Url, string? Chave, string? Autorizacao, JsonNode Corpo);

    private sealed class ServidorFalso(Func<Requisicao, (HttpStatusCode, string)> responder) : HttpMessageHandler
    {
        public List<Requisicao> Requisicoes { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var corpo = JsonNode.Parse(await request.Content!.ReadAsStringAsync(cancellationToken))!;
            var chave = request.Headers.TryGetValues("x-goog-api-key", out var valores) ? valores.Single() : null;
            var requisicao = new Requisicao(request.RequestUri!.ToString(), chave, request.Headers.Authorization?.ToString(), corpo);
            Requisicoes.Add(requisicao);
            var (status, texto) = responder(requisicao);
            return new HttpResponseMessage(status) { Content = new StringContent(texto, Encoding.UTF8, "application/json") };
        }
    }

    private static readonly LlmOptions Llm = new() { ApiKey = "chave-secreta-123", ModeloVisao = "modelo-visao", ModeloTexto = "modelo-texto", ModeloTranscricao = "modelo-voz" };

    private static ServiceProvider Provider(ServidorFalso servidor) => new ServiceCollection().AddIA(Llm, servidor).BuildServiceProvider();

    private static (HttpStatusCode, string) Ok(string texto) => (HttpStatusCode.OK, JsonSerializer.Serialize(new
    {
        candidates = new[] { new { content = new { role = "model", parts = new[] { new { text = texto } } }, finishReason = "STOP" } },
    }));

    private const string ReciboJson = """{ "legivel": true, "motivo": null, "total_centimos": 249, "linhas": [ { "no_recibo": "ARROZ", "nome": "arroz", "valor_centimos": 249, "item": 0 } ] }""";

    [Fact]
    public async Task A_leitura_do_recibo_sai_para_o_modelo_de_visao_com_chave_no_cabecalho_schema_e_imagem()
    {
        var servidor = new ServidorFalso(_ => Ok(ReciboJson));
        using var provider = Provider(servidor);
        byte[] foto = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3];

        var leitura = await provider.GetRequiredService<ILeitorDeRecibos>().LerAsync(new MemoryStream(foto), "image/jpeg", ["arroz"], CancellationToken.None);

        Assert.Equal([new CompraCasada(0, 249)], leitura.Casadas);
        var requisicao = Assert.Single(servidor.Requisicoes);
        Assert.Equal("https://generativelanguage.googleapis.com/v1beta/models/modelo-visao:generateContent", requisicao.Url);
        Assert.Equal("chave-secreta-123", requisicao.Chave);
        Assert.Null(requisicao.Autorizacao);
        Assert.DoesNotContain("chave-secreta-123", requisicao.Url);

        var corpo = requisicao.Corpo;
        Assert.Equal(ContratoDoRecibo.Instrucoes, (string?)corpo["systemInstruction"]!["parts"]![0]!["text"]);
        var partes = corpo["contents"]![0]!["parts"]!.AsArray();
        Assert.Contains("arroz", (string?)partes[0]!["text"]);
        Assert.Equal("image/jpeg", (string?)partes[1]!["inlineData"]!["mimeType"]);
        Assert.Equal(foto, Convert.FromBase64String((string)partes[1]!["inlineData"]!["data"]!));
        Assert.Equal("application/json", (string?)corpo["generationConfig"]!["responseMimeType"]);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(ContratoDoRecibo.Schema), corpo["generationConfig"]!["responseJsonSchema"]));
    }

    [Fact]
    public async Task Um_PDF_vai_para_o_Gemini_como_application_pdf_na_mesma_chamada_da_imagem()
    {
        var servidor = new ServidorFalso(_ => Ok(ReciboJson));
        using var provider = Provider(servidor);
        byte[] pdf = [0x25, 0x50, 0x44, 0x46, 0x2D, 1, 2, 3];
        var leitor = provider.GetRequiredService<ILeitorDeRecibos>();

        await leitor.LerAsync(new MemoryStream(pdf), "application/pdf", ["arroz"], CancellationToken.None);

        Assert.True(leitor.AceitaPdf);
        var partes = Assert.Single(servidor.Requisicoes).Corpo["contents"]![0]!["parts"]!.AsArray();
        Assert.Equal("application/pdf", (string?)partes[1]!["inlineData"]!["mimeType"]);
        Assert.Equal(pdf, Convert.FromBase64String((string)partes[1]!["inlineData"]!["data"]!));
    }

    [Fact]
    public async Task A_transcricao_manda_o_audio_ogg_sem_schema_e_devolve_o_texto_sem_os_pensamentos_do_modelo()
    {
        var servidor = new ServidorFalso(_ => (HttpStatusCode.OK, JsonSerializer.Serialize(new
        {
            candidates = new[]
            {
                new
                {
                    content = new { role = "model", parts = new object[] { new { text = "(pensando)", thought = true }, new { text = "  me lembra amanhã de ligar pro banco\n" } } },
                    finishReason = "STOP",
                },
            },
        })));
        using var provider = Provider(servidor);
        byte[] audio = [0x4F, 0x67, 0x67, 0x53, 9, 8, 7];

        var texto = await provider.GetRequiredService<ITranscricaoDeAudio>().TranscreverAsync(new MemoryStream(audio), "audio/ogg", CancellationToken.None);

        Assert.Equal("me lembra amanhã de ligar pro banco", texto);
        var requisicao = Assert.Single(servidor.Requisicoes);
        Assert.EndsWith("/models/modelo-voz:generateContent", requisicao.Url);
        var partes = requisicao.Corpo["contents"]![0]!["parts"]!.AsArray();
        Assert.Equal("audio/ogg", (string?)partes[0]!["inlineData"]!["mimeType"]);
        Assert.Equal(audio, Convert.FromBase64String((string)partes[0]!["inlineData"]!["data"]!));
        Assert.Null(requisicao.Corpo["generationConfig"]!["responseJsonSchema"]);
        Assert.Equal(TranscricaoDeAudioGemini.Instrucoes, (string?)requisicao.Corpo["systemInstruction"]!["parts"]![0]!["text"]);
    }

    [Fact]
    public async Task Um_audio_sem_fala_devolve_texto_vazio()
    {
        var servidor = new ServidorFalso(_ => (HttpStatusCode.OK, """{ "candidates": [ { "content": { "role": "model" }, "finishReason": "STOP" } ] }"""));
        using var provider = Provider(servidor);

        var texto = await provider.GetRequiredService<ITranscricaoDeAudio>().TranscreverAsync(new MemoryStream([1]), "audio/ogg", CancellationToken.None);

        Assert.Equal("", texto);
    }

    [Fact]
    public async Task A_interpretacao_sai_para_o_modelo_de_texto_com_a_fala_e_o_schema()
    {
        var servidor = new ServidorFalso(_ => Ok("""{ "acao": "nota", "itens": [], "lista": "semana", "texto": "ideia", "quando": null, "periodo": null }"""));
        using var provider = Provider(servidor);

        var intencao = await provider.GetRequiredService<IInterpretacaoDeFala>()
            .InterpretarAsync("anota uma ideia", null, new DateTimeOffset(2026, 10, 14, 9, 0, 0, TimeSpan.FromHours(1)), CancellationToken.None);

        Assert.Equal(AcaoDaFala.Nota, intencao.Acao);
        var requisicao = Assert.Single(servidor.Requisicoes);
        Assert.EndsWith("/models/modelo-texto:generateContent", requisicao.Url);
        Assert.Contains("anota uma ideia", (string?)requisicao.Corpo["contents"]![0]!["parts"]![0]!["text"]);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(ContratoDaFala.Schema), requisicao.Corpo["generationConfig"]!["responseJsonSchema"]));
    }

    [Fact]
    public async Task Uma_resposta_fora_do_contrato_vira_RespostaDaIAInvalida()
    {
        var servidor = new ServidorFalso(_ => Ok("não sei ler esse recibo"));
        using var provider = Provider(servidor);

        await Assert.ThrowsAsync<RespostaDaIAInvalidaException>(
            () => provider.GetRequiredService<ILeitorDeRecibos>().LerAsync(new MemoryStream([1]), "image/jpeg", [], CancellationToken.None));
    }

    [Theory]
    [InlineData(400, "API key not valid. Please pass a valid API key.")]
    [InlineData(429, "Resource has been exhausted (e.g. check quota).")]
    [InlineData(404, "models/modelo-visao is not found")]
    public async Task Erro_do_Gemini_lanca_HttpRequestException_com_o_status_e_o_motivo_sem_a_chave(int status, string mensagem)
    {
        var servidor = new ServidorFalso(_ => ((HttpStatusCode)status, JsonSerializer.Serialize(new { error = new { code = status, message = mensagem, status = "X" } })));
        using var provider = Provider(servidor);

        var erro = await Assert.ThrowsAsync<HttpRequestException>(
            () => provider.GetRequiredService<ITranscricaoDeAudio>().TranscreverAsync(new MemoryStream([1]), "audio/ogg", CancellationToken.None));

        Assert.Equal((HttpStatusCode)status, erro.StatusCode);
        Assert.Contains(status.ToString(), erro.Message);
        Assert.Contains(mensagem, erro.Message);
        Assert.DoesNotContain("chave-secreta-123", erro.Message);
    }

    [Fact]
    public async Task Erro_sem_corpo_em_JSON_ainda_lanca_com_o_status()
    {
        var servidor = new ServidorFalso(_ => (HttpStatusCode.BadGateway, "<html>bad gateway</html>"));
        using var provider = Provider(servidor);

        var erro = await Assert.ThrowsAsync<HttpRequestException>(
            () => provider.GetRequiredService<ITranscricaoDeAudio>().TranscreverAsync(new MemoryStream([1]), "audio/ogg", CancellationToken.None));

        Assert.Equal(HttpStatusCode.BadGateway, erro.StatusCode);
    }

    [Fact]
    public async Task Pedido_bloqueado_pelo_Gemini_vira_RespostaDaIAInvalida_citando_o_motivo()
    {
        var servidor = new ServidorFalso(_ => (HttpStatusCode.OK, """{ "promptFeedback": { "blockReason": "SAFETY" } }"""));
        using var provider = Provider(servidor);

        var erro = await Assert.ThrowsAsync<RespostaDaIAInvalidaException>(
            () => provider.GetRequiredService<ITranscricaoDeAudio>().TranscreverAsync(new MemoryStream([1]), "audio/ogg", CancellationToken.None));

        Assert.Contains("SAFETY", erro.Message);
    }

    [Fact]
    public async Task Resposta_cortada_sem_texto_vira_RespostaDaIAInvalida()
    {
        var servidor = new ServidorFalso(_ => (HttpStatusCode.OK, """{ "candidates": [ { "finishReason": "MAX_TOKENS" } ] }"""));
        using var provider = Provider(servidor);

        var erro = await Assert.ThrowsAsync<RespostaDaIAInvalidaException>(
            () => provider.GetRequiredService<ITranscricaoDeAudio>().TranscreverAsync(new MemoryStream([1]), "audio/ogg", CancellationToken.None));

        Assert.Contains("MAX_TOKENS", erro.Message);
    }
}
