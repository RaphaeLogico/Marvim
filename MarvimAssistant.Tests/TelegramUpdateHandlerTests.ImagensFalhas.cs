using System.Diagnostics;

namespace MarvimAssistant.Tests;

public sealed partial class TelegramUpdateHandlerTests
{
    private const long MaxImageBytes = 20L * 1024 * 1024;

    [Fact]
    public async Task Falha_passageira_no_download_e_tentada_de_novo_e_a_Nota_sai_normal()
    {
        _arquivos.Failure = (_, attempt) => attempt < 3 ? new HttpRequestException("rede caiu") : null;

        var reply = await SendPhoto("Recibo");

        Assert.Equal(Resposta.Texto("✅ Nota criada"), reply);
        Assert.Equal(["photo-big", "photo-big", "photo-big"], _arquivos.Downloads);
        Assert.Equal(["2026-10-08 1432 - Recibo.jpg"], AnexoFiles());
        Assert.Equal(BigPhoto, await File.ReadAllBytesAsync(Path.Combine(AnexosFolder, "2026-10-08 1432 - Recibo.jpg")));
        AssertNoteExists("2026-10-08 1432 - Recibo.md");
    }

    [Fact]
    public async Task Download_que_falha_sempre_tenta_tres_vezes_e_responde_erro_sem_Nota_nem_Anexo()
    {
        _arquivos.Failure = (_, _) => new HttpRequestException("rede caiu");

        var reply = await SendPhoto("Recibo");

        Assert.Equal(Resposta.Texto("❌ Erro ao salvar nota"), reply);
        Assert.Equal(3, _arquivos.Downloads.Count);
        Assert.Empty(InboxFiles());
        Assert.Empty(AnexoFiles());
    }

    [Fact]
    public async Task Download_que_morre_no_meio_nao_deixa_arquivo_parcial_e_a_nova_tentativa_grava_inteiro()
    {
        _arquivos.WriteBeforeFailing = true;
        _arquivos.Failure = (_, attempt) => attempt == 1 ? new IOException("conexão interrompida") : null;

        await SendPhoto("Recibo");

        Assert.Equal(["2026-10-08 1432 - Recibo.jpg"], AnexoFiles()); // sem " (2)": o pedaço da primeira tentativa foi apagado
        Assert.Equal(BigPhoto, await File.ReadAllBytesAsync(Path.Combine(AnexosFolder, "2026-10-08 1432 - Recibo.jpg")));
    }

    [Fact]
    public async Task Download_que_morre_no_meio_em_todas_as_tentativas_nao_deixa_nenhum_pedaco()
    {
        _arquivos.WriteBeforeFailing = true;
        _arquivos.Failure = (_, _) => new IOException("conexão interrompida");

        await SendPhoto("Recibo");

        Assert.Empty(AnexoFiles());
    }

    [Fact]
    public async Task Timeout_do_Telegram_tambem_e_tentado_de_novo()
    {
        // O HttpClient lança TaskCanceledException (uma OperationCanceledException) quando a requisição estoura o tempo.
        _arquivos.Failure = (_, attempt) => attempt == 1 ? new TaskCanceledException("a requisição estourou o tempo") : null;

        var reply = await SendPhoto("Recibo");

        Assert.Equal(Resposta.Texto("✅ Nota criada"), reply);
        Assert.Equal(2, _arquivos.Downloads.Count);
    }

    [Fact]
    public async Task Intervalo_entre_as_tentativas_do_download_e_o_mesmo_da_Nota()
    {
        var handler = NewHandler(TimeSpan.FromMilliseconds(300));
        _arquivos.Failure = (_, attempt) => attempt < 3 ? new HttpRequestException("rede caiu") : null;

        var clock = Stopwatch.StartNew();
        await handler.HandleAsync(PhotoUpdate("Recibo"), CancellationToken.None);

        Assert.True(clock.ElapsedMilliseconds >= 550, $"duas esperas de 300 ms, mas levou {clock.ElapsedMilliseconds} ms");
    }

    [Theory]
    [InlineData(1)] // ainda há outra tentativa: a espera já seria interrompida
    [InlineData(3)] // a última: não há espera depois, e a falha viraria "Erro ao salvar nota" e a mensagem se perderia
    public async Task Desligar_durante_as_tentativas_deixa_a_excecao_passar_e_nao_conta_como_falha(int cancelOnAttempt)
    {
        using var shutdown = new CancellationTokenSource();
        _arquivos.Failure = (_, attempt) =>
        {
            if (attempt == cancelOnAttempt)
                shutdown.Cancel();

            return new HttpRequestException("rede caiu"); // com o bot desligando, até um erro comum vira cancelamento
        };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _handler.HandleAsync(PhotoUpdate("Recibo"), shutdown.Token));

        Assert.Equal(cancelOnAttempt, _arquivos.Downloads.Count);
        Assert.Empty(InboxFiles());
        Assert.Empty(AnexoFiles());
    }

    [Fact]
    public async Task Foto_acima_de_20_MB_responde_grande_demais_sem_baixar_nem_gravar_nada()
    {
        var reply = await _handler.HandleAsync(PhotoUpdate("Recibo", bigFileSize: MaxImageBytes + 1), CancellationToken.None);

        Assert.Equal(Resposta.Texto("❌ Imagem grande demais (máximo 20 MB)"), reply);
        Assert.Empty(_arquivos.Downloads);
        Assert.Empty(InboxFiles());
        Assert.Empty(AnexoFiles());
    }

    [Fact]
    public async Task Imagem_como_arquivo_acima_de_20_MB_responde_grande_demais_sem_baixar_nem_gravar_nada()
    {
        var reply = await _handler.HandleAsync(DocumentUpdate("scan.png", "image/png", fileSize: MaxImageBytes + 1), CancellationToken.None);

        Assert.Equal(Resposta.Texto("❌ Imagem grande demais (máximo 20 MB)"), reply);
        Assert.Empty(_arquivos.Downloads);
        Assert.Empty(InboxFiles());
        Assert.Empty(AnexoFiles());
    }

    [Fact]
    public async Task Imagem_de_exatamente_20_MB_ainda_e_baixada()
    {
        var reply = await _handler.HandleAsync(DocumentUpdate("scan.png", "image/png", fileSize: MaxImageBytes), CancellationToken.None);

        Assert.Equal(Resposta.Texto("✅ Nota criada"), reply);
        Assert.Single(_arquivos.Downloads);
    }

    [Fact]
    public async Task Imagem_sem_tamanho_informado_e_baixada()
    {
        var reply = await _handler.HandleAsync(DocumentUpdate("scan.png", "image/png", fileSize: null), CancellationToken.None);

        Assert.Equal(Resposta.Texto("✅ Nota criada"), reply);
    }

    [Fact]
    public async Task Imagem_que_o_Telegram_recusa_por_tamanho_responde_grande_demais_sem_tentar_de_novo()
    {
        _arquivos.Failure = (_, _) => new ArquivoGrandeDemaisException("file is too big");

        var reply = await SendPhoto("Recibo");

        Assert.Equal(Resposta.Texto("❌ Imagem grande demais (máximo 20 MB)"), reply);
        Assert.Single(_arquivos.Downloads);
        Assert.Empty(InboxFiles());
        Assert.Empty(AnexoFiles());
    }
}
