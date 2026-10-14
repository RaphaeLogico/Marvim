#pragma warning disable MEAI001 // ISpeechToTextClient ainda é experimental no Microsoft.Extensions.AI.

using System.ClientModel;
using System.ClientModel.Primitives;
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using OpenAI;

namespace MarvimAssistant.Tests;

/// <summary>
/// O cliente real da OpenAI (o SDK por baixo do Microsoft.Extensions.AI) contra um servidor falso: confere o que realmente sai pela
/// rede (endereço, chave, modelo, JSON Schema, imagem, nome do arquivo de áudio) sem usar a rede nem gastar API.
/// </summary>
public sealed class ClienteOpenAITests
{
    private sealed record Requisicao(string Metodo, string Url, string? Autorizacao, string Corpo, byte[] CorpoBytes);

    private sealed class ServidorFalso(Func<Requisicao, string> responder) : HttpMessageHandler
    {
        public List<Requisicao> Requisicoes { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var bytes = request.Content is null ? [] : await request.Content.ReadAsByteArrayAsync(cancellationToken);
            var requisicao = new Requisicao(
                request.Method.Method, request.RequestUri!.ToString(), request.Headers.Authorization?.ToString(), Encoding.UTF8.GetString(bytes), bytes);
            Requisicoes.Add(requisicao);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(responder(requisicao), Encoding.UTF8, "application/json") };
        }
    }

    private static readonly LlmOptions Llm = new() { Provedor = "openai", ApiKey = "sk-teste", ModeloVisao = "modelo-visao", ModeloTexto = "modelo-texto", ModeloTranscricao = "modelo-voz" };

    private static string Completion(string conteudo) =>
        JsonSerializer.Serialize(new
        {
            id = "chatcmpl-1",
            @object = "chat.completion",
            created = 1,
            model = "modelo-visao",
            choices = new[] { new { index = 0, message = new { role = "assistant", content = conteudo }, finish_reason = "stop" } },
        });

    private static ServiceProvider Provider(ServidorFalso servidor) => new ServiceCollection().AddIA(Llm, servidor).BuildServiceProvider();

    [Fact]
    public async Task A_leitura_do_recibo_sai_para_o_chat_da_OpenAI_com_chave_modelo_schema_e_imagem()
    {
        var servidor = new ServidorFalso(_ => Completion("""{ "legivel": true, "motivo": null, "total_centimos": 249, "linhas": [ { "no_recibo": "ARROZ", "nome": "arroz", "valor_centimos": 249, "item": 0 } ] }"""));
        using var provider = Provider(servidor);
        byte[] foto = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3];

        var leitura = await provider.GetRequiredService<ILeitorDeRecibos>().LerAsync(new MemoryStream(foto), "image/jpeg", ["arroz"], CancellationToken.None);

        Assert.Equal([new CompraCasada(0, 249)], leitura.Casadas);
        var requisicao = Assert.Single(servidor.Requisicoes);
        Assert.Equal("POST", requisicao.Metodo);
        Assert.EndsWith("/chat/completions", requisicao.Url);
        Assert.Equal("Bearer sk-teste", requisicao.Autorizacao);

        using var body = JsonDocument.Parse(requisicao.Corpo);
        var root = body.RootElement;
        Assert.Equal("modelo-visao", root.GetProperty("model").GetString());
        var formato = root.GetProperty("response_format");
        Assert.Equal("json_schema", formato.GetProperty("type").GetString());
        Assert.Equal("leitura_do_recibo", formato.GetProperty("json_schema").GetProperty("name").GetString());
        Assert.Contains("valor_centimos", formato.GetProperty("json_schema").GetProperty("schema").GetRawText());
        var partes = root.GetProperty("messages")[1].GetProperty("content");
        Assert.Contains("0: arroz", partes[0].GetProperty("text").GetString());
        var url = partes[1].GetProperty("image_url").GetProperty("url").GetString()!;
        Assert.StartsWith("data:image/jpeg;base64,", url);
        Assert.Equal(foto, Convert.FromBase64String(url["data:image/jpeg;base64,".Length..]));
    }

    [Fact]
    public async Task A_fala_sai_para_o_chat_da_OpenAI_com_o_modelo_de_texto_e_o_schema_da_intencao()
    {
        var servidor = new ServidorFalso(_ => Completion("""{ "acao": "nota", "itens": [], "lista": "semana", "texto": "ideia", "quando": null, "periodo": null }"""));
        using var provider = Provider(servidor);

        var intencao = await provider.GetRequiredService<IInterpretacaoDeFala>().InterpretarAsync("uma ideia", null, DateTimeOffset.UnixEpoch, CancellationToken.None);

        Assert.Equal(AcaoDaFala.Nota, intencao.Acao);
        var requisicao = Assert.Single(servidor.Requisicoes);
        Assert.EndsWith("/chat/completions", requisicao.Url);
        using var body = JsonDocument.Parse(requisicao.Corpo);
        Assert.Equal("modelo-texto", body.RootElement.GetProperty("model").GetString());
        var formato = body.RootElement.GetProperty("response_format");
        Assert.Equal("intencao_da_fala", formato.GetProperty("json_schema").GetProperty("name").GetString());
        Assert.Contains("compras", formato.GetProperty("json_schema").GetProperty("schema").GetRawText());
    }

    [Fact]
    public async Task A_voz_sai_para_a_transcricao_da_OpenAI_com_o_arquivo_chamado_ogg()
    {
        var servidor = new ServidorFalso(_ => """{ "text": " compra leite e pão " }""");
        using var provider = Provider(servidor);
        byte[] voz = [(byte)'O', (byte)'g', (byte)'g', (byte)'S', 0, 2, 3, 4];

        var texto = await provider.GetRequiredService<ITranscricaoDeAudio>().TranscreverAsync(new MemoryStream(voz), "audio/ogg", CancellationToken.None);

        Assert.Equal("compra leite e pão", texto);
        var requisicao = Assert.Single(servidor.Requisicoes);
        Assert.EndsWith("/audio/transcriptions", requisicao.Url);
        Assert.Equal("Bearer sk-teste", requisicao.Autorizacao);
        var multipart = Encoding.Latin1.GetString(requisicao.CorpoBytes);
        Assert.Contains("modelo-voz", multipart);
        Assert.Matches(@"filename=""?[^""\r\n]*\.ogg""?", multipart);
        Assert.DoesNotContain(".mp3", multipart);
        Assert.Contains("OggS", multipart);
        Assert.Matches(@"name=""?language""?\s+pt", multipart.Replace("\r\n", " "));
    }

    [Fact]
    public async Task Caracterizacao_sem_o_arquivo_temporario_o_adaptador_da_OpenAI_presume_mp3()
    {
        // Se este teste falhar numa atualização do pacote, o adaptador passou a respeitar o tipo do áudio e o arquivo temporário
        // de TranscricaoDeAudioMeai deixou de ser necessário.
        var servidor = new ServidorFalso(_ => """{ "text": "oi" }""");
        var openAi = new OpenAIClient(
            new ApiKeyCredential("sk-teste"), new OpenAIClientOptions { Transport = new HttpClientPipelineTransport(new HttpClient(servidor)) });
        ISpeechToTextClient fala = openAi.GetAudioClient("modelo-voz").AsISpeechToTextClient();

        await fala.GetTextAsync(new MemoryStream([(byte)'O', (byte)'g', (byte)'g', (byte)'S']));

        var multipart = Encoding.Latin1.GetString(Assert.Single(servidor.Requisicoes).CorpoBytes);
        Assert.Matches(@"filename=""?[^""
]*\.mp3""?", multipart);
    }

    [Fact]
    public async Task Erro_do_provedor_chega_como_excecao_e_nao_e_repetido_pelo_SDK()
    {
        var chamadas = 0;
        var servidor = new ServidorFalso(_ =>
        {
            chamadas++;
            return "{}";
        });
        var errado = new ErroDoServidor(HttpStatusCode.InternalServerError);
        using var provider = new ServiceCollection().AddIA(Llm, errado).BuildServiceProvider();

        await Assert.ThrowsAnyAsync<Exception>(
            () => provider.GetRequiredService<ILeitorDeRecibos>().LerAsync(new MemoryStream([1]), "image/jpeg", [], CancellationToken.None));

        Assert.Equal(1, errado.Chamadas); // quem repete é o Marvim (Retentativa), não o SDK
        Assert.Equal(0, chamadas);
        Assert.Empty(servidor.Requisicoes);
    }

    private sealed class ErroDoServidor(HttpStatusCode status) : HttpMessageHandler
    {
        public int Chamadas { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Chamadas++;
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent("""{ "error": { "message": "falhou" } }""", Encoding.UTF8, "application/json") });
        }
    }
}
