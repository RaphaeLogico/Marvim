#pragma warning disable MEAI001 // ISpeechToTextClient ainda é experimental no Microsoft.Extensions.AI.

using Microsoft.Extensions.AI;

namespace MarvimAssistant.Tests;

/// <summary>Os adapters da IA contra clientes Microsoft.Extensions.AI falsos: o que eles mandam e como tratam a resposta, sem rede nem custo.</summary>
public sealed class AdaptersMeaiTests
{
    private const string Resposta = """{ "legivel": true, "motivo": null, "total_centimos": 249, "linhas": [ { "no_recibo": "ARROZ", "nome": "arroz", "valor_centimos": 249, "item": 0 } ] }""";

    private sealed class FakeChatClient(string text) : IChatClient
    {
        public List<ChatMessage> Messages { get; } = [];
        public ChatOptions? Options { get; private set; }
        public Exception? Failure { get; init; }

        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            Messages.AddRange(messages);
            Options = options;
            if (Failure is not null)
                throw Failure;

            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, text)));
        }

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }

    private sealed class FakeSpeechToTextClient(string text) : ISpeechToTextClient
    {
        public string? FileName { get; private set; }
        public byte[]? Received { get; private set; }
        public SpeechToTextOptions? Options { get; private set; }
        public bool ExistedWhileReading { get; private set; }

        public async Task<SpeechToTextResponse> GetTextAsync(Stream audioSpeechStream, SpeechToTextOptions? options = null, CancellationToken cancellationToken = default)
        {
            Options = options;
            if (audioSpeechStream is FileStream file)
            {
                FileName = Path.GetFileName(file.Name);
                ExistedWhileReading = File.Exists(file.Name);
            }

            using var copy = new MemoryStream();
            await audioSpeechStream.CopyToAsync(copy, cancellationToken);
            Received = copy.ToArray();
            return new SpeechToTextResponse(text);
        }

        public IAsyncEnumerable<SpeechToTextResponseUpdate> GetStreamingTextAsync(Stream audioSpeechStream, SpeechToTextOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }

    // ----- Leitura de Recibos -----

    [Fact]
    public async Task O_leitor_manda_instrucoes_pendentes_numerados_e_a_imagem()
    {
        var chat = new FakeChatClient(Resposta);
        byte[] foto = [1, 2, 3, 4];

        var leitura = await new LeitorDeRecibosMeai(chat).LerAsync(new MemoryStream(foto), "image/jpeg", ["arroz", "leite"], CancellationToken.None);

        Assert.Equal([new CompraCasada(0, 249)], leitura.Casadas);
        Assert.Equal(2, chat.Messages.Count);
        Assert.Equal(ChatRole.System, chat.Messages[0].Role);
        Assert.Equal(ContratoDoRecibo.Instrucoes, chat.Messages[0].Text);
        Assert.Equal(ChatRole.User, chat.Messages[1].Role);
        var texto = chat.Messages[1].Contents.OfType<TextContent>().Single().Text;
        Assert.Contains("0: arroz", texto);
        Assert.Contains("1: leite", texto);
        var imagem = chat.Messages[1].Contents.OfType<DataContent>().Single();
        Assert.Equal("image/jpeg", imagem.MediaType);
        Assert.Equal(foto, imagem.Data.ToArray());
    }

    [Fact]
    public async Task O_leitor_pede_a_resposta_no_JSON_Schema_do_contrato()
    {
        var chat = new FakeChatClient(Resposta);

        await new LeitorDeRecibosMeai(chat).LerAsync(new MemoryStream([1]), "image/png", ["arroz"], CancellationToken.None);

        var format = Assert.IsType<ChatResponseFormatJson>(chat.Options!.ResponseFormat);
        Assert.NotNull(format.Schema);
        Assert.Equal("leitura_do_recibo", format.SchemaName);
        Assert.Equal("legivel", format.Schema.Value.GetProperty("required")[0].GetString());
    }

    [Fact]
    public async Task O_leitor_valida_a_resposta_com_o_contrato()
    {
        var chat = new FakeChatClient("desculpe, não consegui");

        await Assert.ThrowsAsync<RespostaDaIAInvalidaException>(
            () => new LeitorDeRecibosMeai(chat).LerAsync(new MemoryStream([1]), "image/jpeg", ["arroz"], CancellationToken.None));
    }

    [Fact]
    public async Task O_leitor_deixa_passar_a_falha_do_provedor()
    {
        var chat = new FakeChatClient(Resposta) { Failure = new HttpRequestException("sem rede") };

        await Assert.ThrowsAsync<HttpRequestException>(
            () => new LeitorDeRecibosMeai(chat).LerAsync(new MemoryStream([1]), "image/jpeg", ["arroz"], CancellationToken.None));
    }

    [Fact]
    public async Task O_leitor_devolve_o_recibo_ilegivel_como_leitura_e_nao_como_erro()
    {
        var chat = new FakeChatClient("""{ "legivel": false, "motivo": "foto desfocada", "total_centimos": null, "linhas": [] }""");

        var leitura = await new LeitorDeRecibosMeai(chat).LerAsync(new MemoryStream([1]), "image/jpeg", [], CancellationToken.None);

        Assert.False(leitura.Legivel);
        Assert.Equal("foto desfocada", leitura.Motivo);
    }

    // ----- Interpretação da fala -----

    private const string RespostaDaFala = """{ "acao": "compras", "itens": ["leite", "pão"], "lista": "semana", "texto": null, "quando": null, "periodo": null }""";

    [Fact]
    public async Task O_interprete_manda_instrucoes_agora_e_a_fala_e_le_a_intencao()
    {
        var chat = new FakeChatClient(RespostaDaFala);
        var agora = new DateTimeOffset(2026, 10, 13, 10, 5, 0, TimeSpan.FromHours(1));

        var intencao = await new InterpretacaoDeFalaMeai(chat).InterpretarAsync("compra leite e pão", null, agora, CancellationToken.None);

        Assert.Equal(AcaoDaFala.Compras, intencao.Acao);
        Assert.Equal(["leite", "pão"], intencao.Itens);
        Assert.Equal(2, chat.Messages.Count);
        Assert.Equal(ContratoDaFala.Instrucoes, chat.Messages[0].Text);
        Assert.Contains("Agora: terça-feira, 13/10/2026 10:05", chat.Messages[1].Text);
        Assert.Contains("Fala: \"compra leite e pão\"", chat.Messages[1].Text);
        var format = Assert.IsType<ChatResponseFormatJson>(chat.Options!.ResponseFormat);
        Assert.Equal("intencao_da_fala", format.SchemaName);
    }

    [Fact]
    public async Task O_interprete_leva_a_fala_anterior_numa_correcao()
    {
        var chat = new FakeChatClient(RespostaDaFala);

        await new InterpretacaoDeFalaMeai(chat).InterpretarAsync("não, é pro mês", "compra leite", DateTimeOffset.UnixEpoch, CancellationToken.None);

        Assert.Contains("Fala anterior: \"compra leite\"", chat.Messages[1].Text);
        Assert.Contains("Correção: \"não, é pro mês\"", chat.Messages[1].Text);
    }

    [Fact]
    public async Task O_interprete_valida_a_resposta_com_o_contrato()
    {
        var chat = new FakeChatClient("não sei");

        await Assert.ThrowsAsync<RespostaDaIAInvalidaException>(
            () => new InterpretacaoDeFalaMeai(chat).InterpretarAsync("oi", null, DateTimeOffset.UnixEpoch, CancellationToken.None));
    }

    // ----- Transcrição -----

    [Fact]
    public async Task A_transcricao_entrega_o_audio_num_arquivo_ogg_e_apaga_o_arquivo_depois()
    {
        var fala = new FakeSpeechToTextClient("  compra leite e pão \n");
        byte[] audio = [9, 8, 7];

        var texto = await new TranscricaoDeAudioMeai(fala).TranscreverAsync(new MemoryStream(audio), "audio/ogg", CancellationToken.None);

        Assert.Equal("compra leite e pão", texto);
        Assert.Equal(audio, fala.Received);
        Assert.EndsWith(".ogg", fala.FileName);
        Assert.True(fala.ExistedWhileReading);
        Assert.Equal("pt", fala.Options!.SpeechLanguage);
        Assert.Empty(Directory.GetFiles(Path.GetTempPath(), fala.FileName!));
    }

    [Theory]
    [InlineData("audio/ogg", ".ogg")]
    [InlineData("audio/ogg; codecs=opus", ".ogg")]
    [InlineData("audio/mpeg", ".mp3")]
    [InlineData("audio/mp4", ".m4a")]
    [InlineData("audio/x-wav", ".wav")]
    [InlineData("audio/desconhecido", ".ogg")]
    public void A_extensao_do_arquivo_segue_o_tipo_do_audio(string mimeType, string extensao)
    {
        Assert.Equal(extensao, TranscricaoDeAudioMeai.ExtensaoDoAudio(mimeType.Split(';')[0]));
    }

    [Fact]
    public async Task A_transcricao_apaga_o_arquivo_temporario_mesmo_se_a_API_falhar()
    {
        var fala = new ThrowingSpeechToTextClient();

        await Assert.ThrowsAsync<HttpRequestException>(
            () => new TranscricaoDeAudioMeai(fala).TranscreverAsync(new MemoryStream([1]), "audio/ogg", CancellationToken.None));

        Assert.Empty(Directory.GetFiles(Path.GetTempPath(), fala.FileName!));
    }

    private sealed class ThrowingSpeechToTextClient : ISpeechToTextClient
    {
        public string? FileName { get; private set; }

        public Task<SpeechToTextResponse> GetTextAsync(Stream audioSpeechStream, SpeechToTextOptions? options = null, CancellationToken cancellationToken = default)
        {
            FileName = Path.GetFileName(((FileStream)audioSpeechStream).Name);
            throw new HttpRequestException("sem rede");
        }

        public IAsyncEnumerable<SpeechToTextResponseUpdate> GetStreamingTextAsync(Stream audioSpeechStream, SpeechToTextOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }
}
