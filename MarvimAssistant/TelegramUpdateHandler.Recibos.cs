using System.Globalization;
using Microsoft.Extensions.Logging;
using Telegram.Bot.Types;

namespace MarvimAssistant;

// O Recibo: uma foto com a legenda /recibo é lida pela IA e conciliada com a Lista de Compras ativa (ver .scratch/listas-de-compras-com-ia/spec.md).
public sealed partial class TelegramUpdateHandler
{
    /// <summary>Quantos álbuns recusados o handler lembra; passando disso, esquece todos (um álbum leva segundos para chegar inteiro).</summary>
    private const int MaxRefusedAlbums = 100;

    /// <summary>Os álbuns cuja legenda era <c>/recibo</c> e que foram recusados: as outras fotos do mesmo álbum não podem virar uma Nota.</summary>
    private readonly HashSet<string> _refusedAlbums = [];

    /// <summary>O <c>/recibo</c> sem foto: pede a foto, dizendo em qual lista o Recibo será conciliado. Qualquer outra coisa responde o uso.</summary>
    private Resposta HandleReceiptCommand(string arguments) =>
        ComprasMensagens.TryParseSemItens(arguments, out var tipo)
            ? new Resposta(Envio: PerguntasGuiadas.EnvioDaPerguntaDeRecibo(tipo ?? TipoDeLista.Semana))
            : Resposta.Texto(ReciboMensagens.UsageReply);

    /// <summary>Diz se a imagem é de um álbum que foi recusado por trazer a legenda <c>/recibo</c>; ela é ignorada em silêncio.</summary>
    private bool IsRefusedAlbumImage(Message message)
    {
        if (message.MediaGroupId is not { } group)
            return false;

        lock (_refusedAlbums)
            return _refusedAlbums.Contains(group);
    }

    /// <summary>
    /// Uma foto de Recibo: lê com a IA os Itens pendentes da lista ativa do tipo e mostra a prévia da Conciliação, sem gravar nada na
    /// lista. A foto só vai para <c>Anexos/</c> depois de lida com sucesso, então qualquer falha antes disso não deixa nada no Vault.
    /// A Confirmação fica em memória (ADR 0003) até o toque em Confirmar ou Descartar.
    /// </summary>
    private async Task<Resposta> HandleReceiptAsync(
        Message message, TipoDeLista tipo, string fileId, long? fileSize, string extension, string mimeType, CancellationToken ct)
    {
        if (message.MediaGroupId is { } group)
        {
            lock (_refusedAlbums)
            {
                if (_refusedAlbums.Count >= MaxRefusedAlbums)
                    _refusedAlbums.Clear();

                if (!_refusedAlbums.Add(group))
                    return Resposta.Nenhuma;
            }

            return Resposta.Texto(ReciboMensagens.AlbumReply);
        }

        if (fileSize > MaxImageBytes)
        {
            logger.LogWarning("Recibo da mensagem {MessageId} recusado: {Size} bytes passam do limite de {Max}", message.Id, fileSize, MaxImageBytes);
            return Resposta.Texto(ImageTooBigReply);
        }

        if (!ExtensaoDeImagem.AceitaPelaIA(mimeType))
            return Resposta.Texto(ReciboMensagens.UnsupportedFormatReply);

        ListaComItens? lista;
        try
        {
            lista = _compras.ReadActive(tipo);
        }
        catch (Exception ex) when (VaultFiles.IsFileSystemError(ex))
        {
            logger.LogError(ex, "Não foi possível ler a lista de compras {Tipo} para o Recibo da mensagem {MessageId}", tipo.ComArtigo(), message.Id);
            return Resposta.Texto(ComprasMensagens.ReadFailedReply);
        }

        if (lista is null)
            return Resposta.Texto(ComprasMensagens.SemListaAtiva(tipo));

        var pendentes = ChecklistDeCompras.PendingTexts(lista.Itens);
        var (bytes, downloadError) = await WithDownloadRetriesAsync(message.Id, () => DownloadToMemoryAsync(fileId, ct), ct);
        if (downloadError is ArquivoGrandeDemaisException)
        {
            logger.LogWarning(downloadError, "O Telegram recusou o Recibo da mensagem {MessageId} por tamanho", message.Id);
            return Resposta.Texto(ImageTooBigReply);
        }

        if (bytes is null)
        {
            logger.LogError(downloadError, "Não foi possível baixar o Recibo da mensagem {MessageId}", message.Id);
            return Resposta.Texto(ReciboMensagens.DownloadFailedReply);
        }

        var (leitura, failure) = await ReadReceiptAsync(bytes, mimeType, pendentes, ct);
        if (leitura is null)
            return Resposta.Texto(failure!);

        string anexo;
        try
        {
            var stem = $"Recibo {FusoLisboa.ToLisbon(message.Date).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}";
            anexo = await _anexos.SaveAsync(stem, extension, stream => stream.WriteAsync(bytes, ct).AsTask(), ct);
        }
        catch (Exception ex) when (VaultFiles.IsFileSystemError(ex))
        {
            logger.LogError(ex, "Não foi possível guardar a foto do Recibo da mensagem {MessageId}", message.Id);
            return Resposta.Texto(ReciboMensagens.SaveFailedReply);
        }

        _confirmacoes.Guardar(message.Id, new ConfirmacaoDeRecibo(timeProvider.GetUtcNow(), tipo, lista.Lista.CriadaEm.ToUnixTimeSeconds(), anexo, pendentes, leitura));
        var visao = ReciboMensagens.Previa(tipo, pendentes, leitura, message.Id);
        return new Resposta(Envio: new EnvioDeTexto(visao.Texto, visao.Teclado));
    }

    private async Task<byte[]> DownloadToMemoryAsync(string fileId, CancellationToken ct)
    {
        using var memory = new MemoryStream();
        await arquivos.DownloadAsync(fileId, memory, ct);
        return memory.ToArray();
    }

    /// <summary>
    /// Pede à IA a leitura do Recibo, em até <see cref="Retentativa.MaxAttempts"/> tentativas: rede, timeout e resposta fora do contrato
    /// são falhas passageiras e a leitura é repetida. Devolve a leitura, ou, quando não há leitura a mostrar, a mensagem para o usuário
    /// (a IA não está configurada, o Recibo é ilegível ou as tentativas acabaram). Se o bot está sendo desligado, qualquer falha vira
    /// cancelamento: o worker não avança o offset e a mensagem volta na próxima partida.
    /// </summary>
    private async Task<(LeituraDoRecibo? Leitura, string? Falha)> ReadReceiptAsync(
        byte[] imagem, string mimeType, IReadOnlyList<string> pendentes, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            await _digitacao.DigitandoAsync(ct);
            try
            {
                using var stream = new MemoryStream(imagem);
                var leitura = await _leitor.LerAsync(stream, mimeType, pendentes, ct);
                return leitura.Legivel ? (leitura, null) : (null, ReciboMensagens.Ilegivel(leitura.Motivo));
            }
            catch (IANaoConfiguradaException)
            {
                return (null, ReciboMensagens.NotConfiguredReply);
            }
            catch (Exception ex)
            {
                ct.ThrowIfCancellationRequested();
                if (attempt == Retentativa.MaxAttempts)
                {
                    logger.LogError(ex, "Não foi possível ler o Recibo depois de {Attempts} tentativas", attempt);
                    return (null, ReciboMensagens.ReadFailedReply);
                }

                logger.LogWarning(ex, "Falha ao ler o Recibo (tentativa {Attempt} de {Max})", attempt, Retentativa.MaxAttempts);
                await Task.Delay(retryDelay ?? Retentativa.DefaultDelay, ct);
            }
        }
    }

    /// <summary>O toque num botão da prévia do Recibo. Sem Confirmação (já usada, expirada ou perdida num reinício), nada é gravado.</summary>
    private async Task<Resposta> HandleReceiptButtonAsync(BotaoDeRecibo botao, CancellationToken ct)
    {
        if (_confirmacoes.Obter<ConfirmacaoDeRecibo>(botao.MessageId) is not { } confirmacao)
            return Toast(ReciboMensagens.ExpiredToast);

        return botao.Acao switch
        {
            AcaoDoRecibo.Descartar => DiscardReceipt(botao.MessageId, confirmacao),
            AcaoDoRecibo.TrocarLista => await SwitchReceiptListAsync(botao.MessageId, confirmacao, ct),
            _ => await ConfirmReceiptAsync(botao.MessageId, confirmacao, ct),
        };
    }

    /// <summary>
    /// Grava a Conciliação na lista (ver <see cref="ListaDeComprasStore.ReconcileAsync"/>) e fecha a prévia com o resumo. Se a lista do
    /// Recibo já foi concluída, ou outra tomou o lugar dela, nada é gravado e a prévia continua (o usuário ainda pode descartá-la). Se a
    /// gravação falhar, a Confirmação continua e o Confirmar pode ser tocado de novo.
    /// </summary>
    private async Task<Resposta> ConfirmReceiptAsync(int messageId, ConfirmacaoDeRecibo confirmacao, CancellationToken ct)
    {
        var resultado = await _compras.ReconcileAsync(
            confirmacao.Tipo, confirmacao.ListaCriadaEm, confirmacao.Pendentes, confirmacao.Leitura, confirmacao.Anexo, NowInLisbon, ct);
        if (resultado is null)
            return Toast(ComprasMensagens.SaveFailedReply);

        if (!resultado.ListaDisponivel)
            return Toast(ComprasMensagens.ListConcludedToast);

        _confirmacoes.Remover(messageId);
        return new Resposta(
            Edicao: new EdicaoDeMensagem(ReciboMensagens.Conciliado(confirmacao.Tipo, resultado, confirmacao.Leitura.TotalCentimos)),
            Callback: new RespostaDeCallback());
    }

    /// <summary>Descarta a Conciliação: a Confirmação sai da memória e a foto, que só serviria a ela, é apagada.</summary>
    private Resposta DiscardReceipt(int messageId, ConfirmacaoDeRecibo confirmacao)
    {
        _confirmacoes.Remover(messageId);
        _anexos.DeleteQuietly(confirmacao.Anexo);
        return new Resposta(Edicao: new EdicaoDeMensagem(ReciboMensagens.DiscardedText), Callback: new RespostaDeCallback());
    }

    /// <summary>
    /// Lê o mesmo Recibo de novo contra a outra lista (Semana ↔ Mês) e refaz a prévia. Se não puder (a outra lista não existe, a foto
    /// sumiu, a IA falhou), a prévia atual continua valendo e o motivo vem num aviso.
    /// </summary>
    private async Task<Resposta> SwitchReceiptListAsync(int messageId, ConfirmacaoDeRecibo confirmacao, CancellationToken ct)
    {
        var outro = confirmacao.Tipo == TipoDeLista.Semana ? TipoDeLista.Mes : TipoDeLista.Semana;
        ListaComItens? lista;
        try
        {
            lista = _compras.ReadActive(outro);
        }
        catch (Exception ex) when (VaultFiles.IsFileSystemError(ex))
        {
            logger.LogError(ex, "Não foi possível ler a lista de compras {Tipo} para trocar a lista do Recibo", outro.ComArtigo());
            return Toast(ComprasMensagens.ReadFailedReply);
        }

        if (lista is null)
            return Toast(ComprasMensagens.SemListaAtiva(outro));

        byte[] bytes;
        try
        {
            bytes = await File.ReadAllBytesAsync(Path.Combine(vaultPath, confirmacao.Anexo), ct);
        }
        catch (Exception ex) when (VaultFiles.IsFileSystemError(ex))
        {
            logger.LogWarning(ex, "A foto do Recibo {Anexo} não pôde ser lida para trocar a lista", confirmacao.Anexo);
            return Toast(ReciboMensagens.PhotoGoneToast);
        }

        var pendentes = ChecklistDeCompras.PendingTexts(lista.Itens);
        var mimeType = ExtensaoDeImagem.MimeTypeFor(Path.GetExtension(confirmacao.Anexo)) ?? "image/jpeg";
        var (leitura, failure) = await ReadReceiptAsync(bytes, mimeType, pendentes, ct);
        if (leitura is null)
            return Toast(failure!);

        _confirmacoes.Guardar(
            messageId,
            confirmacao with { Tipo = outro, ListaCriadaEm = lista.Lista.CriadaEm.ToUnixTimeSeconds(), Pendentes = pendentes, Leitura = leitura, CriadaEm = timeProvider.GetUtcNow() });
        var visao = ReciboMensagens.Previa(outro, pendentes, leitura, messageId);
        return new Resposta(Edicao: new EdicaoDeMensagem(visao.Texto, visao.Teclado), Callback: new RespostaDeCallback());
    }
}
