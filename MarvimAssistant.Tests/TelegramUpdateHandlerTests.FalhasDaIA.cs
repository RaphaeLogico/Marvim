using System.Net;

namespace MarvimAssistant.Tests;

/// <summary>Como o bot trata cada tipo de falha da IA: sobrecarga é repetida e explicada, recusa não é repetida e aponta o log.</summary>
public sealed partial class TelegramUpdateHandlerTests
{
    private static HttpRequestException Http(int status) => new($"O Gemini respondeu {status}", null, (HttpStatusCode)status);

    [Theory]
    [InlineData(429)]
    [InlineData(500)]
    [InlineData(503)]
    public async Task IA_sobrecarregada_na_transcricao_tenta_3_vezes_e_diz_para_tentar_de_novo_daqui_a_pouco(int status)
    {
        _transcricao.Failure = _ => Http(status);

        var reply = await EnviarVoz();

        Assert.Equal(Resposta.Texto(VozMensagens.OverloadedReply), reply);
        Assert.Equal(3, _transcricao.Calls.Count);
        Assert.Empty(_interpretacao.Calls);
        Assert.Empty(InboxFiles());
    }

    [Theory]
    [InlineData(400)]
    [InlineData(401)]
    [InlineData(403)]
    [InlineData(404)]
    public async Task IA_que_recusa_o_pedido_na_transcricao_nao_e_repetida_e_aponta_o_log(int status)
    {
        _transcricao.Failure = _ => Http(status);

        var reply = await EnviarVoz();

        Assert.Equal(Resposta.Texto(VozMensagens.RefusedReply), reply);
        Assert.Single(_transcricao.Calls);
        Assert.Empty(InboxFiles());
    }

    [Fact]
    public async Task Sobrecarga_passageira_da_IA_na_transcricao_se_recupera_na_tentativa_seguinte()
    {
        _transcricao.Failure = attempt => attempt == 1 ? Http(503) : null;

        var reply = await EnviarVoz();

        Assert.Equal(2, _transcricao.Calls.Count);
        Assert.NotEqual(Resposta.Texto(VozMensagens.OverloadedReply), reply);
    }

    [Fact]
    public async Task IA_sobrecarregada_na_leitura_do_recibo_tenta_3_vezes_e_diz_para_mandar_a_foto_de_novo()
    {
        ListasComPendentes();
        _leitor.Failure = _ => Http(503);

        var reply = await EnviarRecibo();

        Assert.Equal(Resposta.Texto(ReciboMensagens.OverloadedReply), reply);
        Assert.Equal(3, _leitor.Calls.Count);
        Assert.Empty(AnexoFiles());
    }

    [Fact]
    public async Task IA_que_recusa_o_pedido_na_leitura_do_recibo_nao_e_repetida()
    {
        ListasComPendentes();
        _leitor.Failure = _ => Http(401);

        var reply = await EnviarRecibo();

        Assert.Equal(Resposta.Texto(ReciboMensagens.RefusedReply), reply);
        Assert.Single(_leitor.Calls);
        Assert.Empty(AnexoFiles());
    }

    [Fact]
    public void Sobrecarga_e_recusa_se_distinguem_pelo_status_http()
    {
        Assert.True(FalhaDaIA.Sobrecarregada(Http(503)));
        Assert.True(FalhaDaIA.Sobrecarregada(Http(429)));
        Assert.False(FalhaDaIA.Sobrecarregada(Http(404)));
        Assert.True(FalhaDaIA.Recusada(Http(404)));
        Assert.False(FalhaDaIA.Recusada(Http(503)));
        Assert.False(FalhaDaIA.Sobrecarregada(new HttpRequestException("sem rede")));
        Assert.False(FalhaDaIA.Recusada(new TaskCanceledException()));
    }
}
