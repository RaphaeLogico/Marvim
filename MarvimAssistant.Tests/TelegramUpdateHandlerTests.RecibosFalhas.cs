namespace MarvimAssistant.Tests;

public sealed partial class TelegramUpdateHandlerTests
{
    private const string LeituraFalhou = "❌ Não consegui ler o recibo agora, tenta de novo daqui a pouco";

    // ----- A leitura da IA falha de vez -----

    [Fact]
    public async Task IA_fora_do_ar_tenta_3_vezes_avisa_e_nao_deixa_foto_nem_Confirmacao()
    {
        ListasComPendentes();
        _leitor.Failure = _ => new HttpRequestException("sem rede");

        var reply = await EnviarRecibo();

        Assert.Equal(Resposta.Texto(LeituraFalhou), reply);
        Assert.Equal(3, _leitor.Calls.Count);
        Assert.Empty(AnexoFiles());
        Assert.Null(Confirmacoes.Obter<ConfirmacaoDeRecibo>(1234));
        Assert.Equal(CabecalhoDaSemana + ListaPendente, ComprasContent(SemanaDeHoje));
    }

    [Fact]
    public async Task Timeout_da_IA_e_falha_passageira_e_tambem_e_repetido()
    {
        ListasComPendentes();
        _leitor.Failure = _ => new TaskCanceledException("o prazo de 60 s acabou");

        var reply = await EnviarRecibo();

        Assert.Equal(Resposta.Texto(LeituraFalhou), reply);
        Assert.Equal(3, _leitor.Calls.Count);
    }

    [Fact]
    public async Task Resposta_fora_do_contrato_conta_como_falha_da_IA_e_e_repetida()
    {
        ListasComPendentes();
        _leitor.Failure = _ => new RespostaDaIAInvalidaException("JSON truncado");

        var reply = await EnviarRecibo();

        Assert.Equal(Resposta.Texto(LeituraFalhou), reply);
        Assert.Equal(3, _leitor.Calls.Count);
        Assert.Empty(AnexoFiles());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Falha_passageira_que_se_recupera_mostra_a_previa_normal(int falhas)
    {
        ListasComPendentes();
        _leitor.Failure = attempt => attempt <= falhas ? new HttpRequestException("sem rede") : null;

        var reply = await EnviarRecibo();

        Assert.StartsWith("🧾 Recibo · Lista da Semana", reply.Envio!.Texto);
        Assert.Equal(falhas + 1, _leitor.Calls.Count);
        Assert.Equal(["Recibo 2026-10-08.jpg"], AnexoFiles());
    }

    [Fact]
    public async Task O_digitando_se_repete_a_cada_tentativa()
    {
        ListasComPendentes();
        _leitor.Failure = _ => new HttpRequestException("sem rede");

        await EnviarRecibo();

        Assert.Equal(3, _digitacao.Vezes);
    }

    [Fact]
    public async Task IA_sem_chave_nao_e_repetida()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + ListaPendente); // _leitor sem leitura = IA não configurada

        await EnviarRecibo();

        Assert.Single(_leitor.Calls);
    }

    [Fact]
    public async Task Recibo_ilegivel_nao_e_repetido()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + ListaPendente);
        _leitor.Leitura = LeituraDoRecibo.Ilegivel("foto desfocada");

        await EnviarRecibo();

        Assert.Single(_leitor.Calls);
    }

    [Fact]
    public async Task Falha_da_IA_nao_trava_o_Recibo_seguinte()
    {
        ListasComPendentes();
        _leitor.Failure = attempt => attempt <= 3 ? new HttpRequestException("sem rede") : null;
        await EnviarRecibo(messageId: 1);

        var reply = await EnviarRecibo(messageId: 2);

        Assert.StartsWith("🧾 Recibo", reply.Envio!.Texto);
        Assert.Equal(["Recibo 2026-10-08.jpg"], AnexoFiles());
    }

    // ----- Desligamento no meio -----

    [Fact]
    public async Task Desligar_durante_a_leitura_propaga_o_cancelamento_e_nao_deixa_nada_no_Vault()
    {
        ListasComPendentes();
        using var shutdown = new CancellationTokenSource();
        _leitor.Failure = _ =>
        {
            shutdown.Cancel();
            return new HttpRequestException("a conexão foi cortada");
        };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _handler.HandleAsync(PhotoUpdate("/recibo"), shutdown.Token));

        Assert.Single(_leitor.Calls); // sem retentativa: o bot está sendo desligado
        Assert.Empty(AnexoFiles());
        Assert.Null(Confirmacoes.Obter<ConfirmacaoDeRecibo>(1234));
    }

    [Fact]
    public async Task Desligar_durante_o_download_propaga_o_cancelamento_e_nao_chama_a_IA()
    {
        ListasComPendentes();
        using var shutdown = new CancellationTokenSource();
        _arquivos.Failure = (_, _) =>
        {
            shutdown.Cancel();
            return new IOException("rede caiu");
        };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _handler.HandleAsync(PhotoUpdate("/recibo"), shutdown.Token));

        Assert.Empty(_leitor.Calls);
        Assert.Empty(AnexoFiles());
    }

    // ----- Download -----

    [Fact]
    public async Task Telegram_recusando_o_arquivo_por_tamanho_nao_e_repetido()
    {
        ListasComPendentes();
        _arquivos.Failure = (_, _) => new ArquivoGrandeDemaisException("passa de 20 MB");

        var reply = await EnviarRecibo();

        Assert.Equal(Resposta.Texto("❌ Imagem grande demais (máximo 20 MB)"), reply);
        Assert.Single(_arquivos.Downloads);
        Assert.Empty(_leitor.Calls);
        Assert.Empty(AnexoFiles());
    }

    // ----- Trocar de lista com a IA falhando -----

    [Fact]
    public async Task Trocar_de_lista_com_a_IA_fora_do_ar_avisa_e_mantem_a_previa()
    {
        WriteCompras(MesDeHoje, CabecalhoDoMes + "- [ ] sabão\n");
        ListasComPendentes();
        await EnviarRecibo();
        _leitor.Failure = _ => new HttpRequestException("sem rede");

        var reply = await TocarRecibo('t');

        Assert.Equal(Aviso(LeituraFalhou), reply);
        Assert.Equal(1 + 3, _leitor.Calls.Count);
        var confirmacao = Confirmacoes.Obter<ConfirmacaoDeRecibo>(1234)!;
        Assert.Equal(TipoDeLista.Semana, confirmacao.Tipo);
        Assert.Equal(["Recibo 2026-10-08.jpg"], AnexoFiles());
    }

    [Fact]
    public async Task Trocar_de_lista_se_recupera_de_uma_falha_passageira()
    {
        WriteCompras(MesDeHoje, CabecalhoDoMes + "- [ ] sabão\n");
        ListasComPendentes();
        await EnviarRecibo();
        var antes = _leitor.Calls.Count;
        _leitor.Failure = attempt => attempt == antes + 1 ? new HttpRequestException("sem rede") : null;

        var reply = await TocarRecibo('t');

        Assert.StartsWith("🧾 Recibo · Lista do Mês", reply.Edicao!.Texto);
    }

    [Fact]
    public async Task Desligar_durante_a_troca_de_lista_propaga_o_cancelamento_e_mantem_a_Confirmacao()
    {
        WriteCompras(MesDeHoje, CabecalhoDoMes + "- [ ] sabão\n");
        ListasComPendentes();
        await EnviarRecibo();
        using var shutdown = new CancellationTokenSource();
        _leitor.Failure = _ =>
        {
            shutdown.Cancel();
            return new HttpRequestException("a conexão foi cortada");
        };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _handler.HandleAsync(CallbackUpdate(data: "rec:t:1234"), shutdown.Token));

        Assert.Equal(TipoDeLista.Semana, Confirmacoes.Obter<ConfirmacaoDeRecibo>(1234)!.Tipo);
    }

    // ----- Descoberta -----

    [Fact]
    public async Task Start_cita_o_recibo()
    {
        var reply = await _handler.HandleAsync(TextUpdate("/start"), CancellationToken.None);

        Assert.Contains("/recibo", reply.Envio!.Texto);
    }
}
