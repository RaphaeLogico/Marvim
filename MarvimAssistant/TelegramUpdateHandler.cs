using Microsoft.Extensions.Logging;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;

namespace MarvimAssistant;

/// <summary>
/// Decide o que fazer com uma atualização do Telegram: filtra quem e o que é aceito, responde aos
/// comandos e entrega o texto para virar Nota. Devolve a <see cref="Resposta"/> que o adaptador do Telegram
/// deve executar, ou <see cref="Resposta.Nenhuma"/> quando não há o que fazer.
/// </summary>
/// <param name="lembretes">O armazém de Lembretes, compartilhado com quem mais mexer neles (o lock é dele).</param>
/// <param name="arquivos">O download dos arquivos que o usuário manda (as imagens das Notas).</param>
/// <param name="timeProvider">O relógio: os horários dos Lembretes saem da hora de agora (as Notas usam a data da mensagem).</param>
/// <param name="miniAppUrl">A página do seletor de data e hora (Mini App), em HTTPS. Sem ela o bot oferece só os atalhos de horário.</param>
/// <param name="leitor">A IA que lê a foto de um Recibo. Sem ela (ou sem chave configurada) o <c>/recibo</c> avisa que não está configurado.</param>
/// <param name="digitacao">O "digitando…" mostrado enquanto a IA trabalha; sem ele, nada é mostrado.</param>
/// <param name="confirmacoes">O armazém das Confirmações em memória; sem ele, o handler cria o seu.</param>
/// <param name="transcricao">A IA que transcreve as mensagens de voz. Sem ela (ou sem chave configurada) a voz avisa que não está configurada.</param>
/// <param name="interpretacao">A IA que entende o que foi falado. Sem ela, a fala vira uma Nota.</param>
public sealed partial class TelegramUpdateHandler(
    long allowedUserId, string vaultPath, ILogger<TelegramUpdateHandler> logger, LembreteStore lembretes, IArquivosDoTelegram arquivos, TimeProvider timeProvider, TimeSpan? retryDelay = null,
    string? miniAppUrl = null, ILeitorDeRecibos? leitor = null, IIndicadorDeDigitacao? digitacao = null, ConfirmacoesStore? confirmacoes = null,
    ITranscricaoDeAudio? transcricao = null, IInterpretacaoDeFala? interpretacao = null)
{
    private const string StartCommand = "/start";
    private const string ReminderCommand = "/" + LembreteMensagens.CommandName;
    private const string ShoppingCommand = "/" + ComprasMensagens.CommandName;
    private const string ShoppingListCommand = "/" + ComprasMensagens.ListCommandName;
    private const string ShoppingDoneCommand = "/" + ComprasMensagens.FinishCommandName;
    private const string ReceiptCommand = "/" + ReciboMensagens.CommandName;
    private const string NoteCreatedReply = "✅ Nota criada";
    private const string UnsupportedContentReply = "Por enquanto só aceito texto, imagens e mensagens de voz";
    private const string ImageTitle = "Imagem";
    private const string ImageTooBigReply = "❌ Imagem grande demais (máximo 20 MB)";
    private const long MaxImageBytes = 20L * 1024 * 1024; // o limite de download dos bots do Telegram
    private const string WelcomeReply =
        "Marvim pronto. Mande um texto para criar uma nota, use /lembrete <texto> para agendar um lembrete, /compras <itens> para anotar na lista de compras, /lista para ver as listas (e /feito quando terminar a compra) e a foto de um recibo com a legenda /recibo para conciliar a compra";
    private const string UnknownCommandReply = "Comando desconhecido";
    private const string SaveFailedReply = "❌ Erro ao salvar nota";
    private const string ReminderAskTimeReply = "⏰ Quando devo te lembrar?";
    private const string ReminderSaveFailedReply = "❌ Erro ao salvar lembrete";
    private const string ReminderNotFoundReply = "Esse Lembrete não existe mais";
    private const string ReminderAlreadyScheduledReply = "Esse Lembrete já foi agendado";
    private const string TimeAlreadyPassedReply = "Esse horário já passou";
    private const string ReminderCancelledText = "❌ Lembrete cancelado";
    private const string ReminderAlreadySentToast = "Esse Lembrete já foi enviado";
    private const string ReminderAlreadyCancelledToast = "Esse Lembrete já foi cancelado";
    private const string ReminderFailedToast = "Esse Lembrete não pode mais ser cancelado";
    private const string PickerOfferText = "📅 Ou escolha outra data e hora";
    private const string PickerUnreadableReply = "Não consegui ler o horário do seletor";
    private const string PickerNonexistentTimeReply = "Esse horário não existe por causa da mudança de hora. Escolha outro";

    private readonly string? _miniAppUrl = string.IsNullOrWhiteSpace(miniAppUrl) ? null : miniAppUrl.Trim();

    private readonly InboxStore _inbox = new(vaultPath, logger, retryDelay);
    private readonly HubStore _hubs = new(vaultPath, logger);
    private readonly ApelidoStore _apelidos = new(vaultPath, logger);
    private readonly AnexoStore _anexos = new(vaultPath);
    private readonly ListaDeComprasStore _compras = new(vaultPath, logger, retryDelay);
    private readonly ILeitorDeRecibos _leitor = leitor ?? new IASemConfiguracao();
    private readonly IIndicadorDeDigitacao _digitacao = digitacao ?? new SemIndicadorDeDigitacao();
    private readonly ConfirmacoesStore _confirmacoes = confirmacoes ?? new ConfirmacoesStore(timeProvider);
    private readonly ITranscricaoDeAudio _transcricao = transcricao ?? new IASemConfiguracao();
    private readonly IInterpretacaoDeFala _interpretacao = interpretacao ?? new IASemConfiguracao();

    /// <remarks>
    /// Não lança por falhas de gravação: elas viram a resposta de erro. A única exceção deliberada é
    /// <see cref="OperationCanceledException"/> (o bot está sendo desligado): o worker não avança o offset,
    /// a mensagem é reprocessada na próxima partida e a detecção de duplicata evita uma segunda Nota.
    /// </remarks>
    public async Task<Resposta> HandleAsync(Update update, CancellationToken ct)
    {
        if (update.CallbackQuery is { } callback)
            return await HandleCallbackAsync(callback, ct);

        if (update.Message is not { } message)
            return Resposta.Nenhuma;

        if (message.From?.Id != allowedUserId)
        {
            logger.LogWarning("Mensagem ignorada de usuário não autorizado {UserId}", message.From?.Id);
            return Resposta.Nenhuma;
        }

        if (message.Chat.Type != ChatType.Private)
            return Resposta.Nenhuma;

        if (message.WebAppData is { } picked)
            return await HandlePickedTimeAsync(picked.Data, ct);

        if (message.Photo is { Length: > 0 } photos)
        {
            var photo = LargestPhoto(photos);
            return ReciboMensagens.TryTipoDoRecibo(message, out var photoReceiptTipo)
                ? await HandleReceiptAsync(message, photoReceiptTipo, photo.FileId, photo.FileSize, ExtensaoDeImagem.Photo, "image/jpeg", ct)
                : await SaveImageAsync(message, photo.FileId, photo.FileSize, ExtensaoDeImagem.Photo, ct);
        }

        // Uma imagem enviada "como arquivo" (sem recompressão) chega como documento.
        if (message.Document is { } document && ExtensaoDeImagem.IsImage(document.MimeType))
        {
            var extension = ExtensaoDeImagem.For(document.FileName, document.MimeType!);
            return ReciboMensagens.TryTipoDoRecibo(message, out var documentReceiptTipo)
                ? await HandleReceiptAsync(message, documentReceiptTipo, document.FileId, document.FileSize, extension, document.MimeType!, ct)
                : await SaveImageAsync(message, document.FileId, document.FileSize, extension, ct);
        }

        // Um cupom digital em PDF só é lido como Recibo; sem a legenda /recibo o bot não sabe o que fazer com ele.
        if (message.Document is { } pdf && ExtensaoDeImagem.IsPdf(pdf.MimeType))
        {
            return ReciboMensagens.TryTipoDoRecibo(message, out var pdfReceiptTipo)
                ? await HandleReceiptAsync(message, pdfReceiptTipo, pdf.FileId, pdf.FileSize, ExtensaoDeImagem.Pdf, ExtensaoDeImagem.PdfMimeType, ct)
                : Resposta.Texto(ReciboMensagens.PdfSemLegendaReply);
        }

        if (message.Voice is { } voice)
            return await HandleVoiceAsync(message, voice, ct);

        if (message.Text is not { } text)
            return Resposta.Texto(UnsupportedContentReply);

        if (text.StartsWith('/'))
            return await HandleCommandAsync(message, text, ct);

        // Responder à prévia de uma mensagem de voz com texto é a correção dela.
        if (VozMensagens.TryReadPreview(message.ReplyToMessage, out var previewedSpeech))
            return await ProposeSpeechAsync(message, text.Trim(), previewedSpeech, ct);

        // A resposta à pergunta de um comando que chegou vazio (ver PerguntasGuiadas) é o texto que faltava nele.
        if (PerguntasGuiadas.Respondida(message, PerguntasGuiadas.Lembrete))
            return await CreateReminderAsync(message, text.Trim(), ct);

        if (PerguntasGuiadas.RespondidaDeCompras(message, out var comprasTipo))
        {
            var itens = ChecklistDeCompras.Split(text);
            return itens.Count == 0 ? Resposta.Texto(ComprasMensagens.UsageReply) : await AddShoppingItemsAsync(comprasTipo, itens, ct);
        }

        var nota = NotaComposer.Compose(message.Id, message.Date, text, _apelidos.Read);
        if (!await _inbox.SaveAsync(nota, ct))
            return Resposta.Texto(SaveFailedReply);

        var newHubs = _hubs.EnsureExist(nota.Categorias);
        return Resposta.Texto(ReplyForSavedNota(nota, newHubs));
    }

    /// <summary>
    /// Toque num botão inline. Só os botões de Lembrete têm ação; para qualquer outro, o usuário autorizado
    /// só tem o "carregando" encerrado, e quem não é autorizado é ignorado.
    /// </summary>
    private async Task<Resposta> HandleCallbackAsync(CallbackQuery callback, CancellationToken ct)
    {
        if (callback.From.Id != allowedUserId)
        {
            logger.LogWarning("Callback ignorado de usuário não autorizado {UserId}", callback.From.Id);
            return Resposta.Nenhuma;
        }

        if (LembreteMensagens.TryParseCallback(callback.Data, out var messageId, out var choice))
        {
            if (choice == LembreteMensagens.Cancel)
                return await CancelReminderAsync(messageId, ct);

            // A data da mensagem dos botões é quando o teclado foi enviado. Uma mensagem antiga demais chega com a data zero
            // (1970), e sem mensagem o dia é desconhecido: nos dois casos "Hoje" e "Amanhã" ficam no passado.
            var keyboardSentAt = FusoLisboa.ToLisbon(callback.Message?.Date ?? DateTime.UnixEpoch);
            var remindAt = LembreteMensagens.HorarioDoBotao(choice, NowInLisbon, keyboardSentAt);
            if (remindAt is not null)
                return await ScheduleReminderAsync(messageId, remindAt.Value, ct);
        }

        if (ReciboMensagens.TryParseCallback(callback.Data, out var receiptButton))
            return await HandleReceiptButtonAsync(receiptButton, ct);

        if (VozMensagens.TryParseCallback(callback.Data, out var speechButton))
            return await HandleVoiceButtonAsync(speechButton, ct);

        if (ComprasMensagens.TryParseToque(callback.Data, out var itemButton))
            return await ToggleShoppingItemAsync(itemButton, ct);

        if (ComprasMensagens.TryParseConclusao(callback.Data, out var pendingButton))
            return await ResolvePendingItemsAsync(pendingButton, ct);

        // O "➕ Adicionar" da lista: pergunta o que anotar; a resposta chega como mensagem (ver PerguntasGuiadas).
        if (ComprasMensagens.TryParseAdicionar(callback.Data, out var addTipo))
            return new Resposta(Envio: PerguntasGuiadas.EnvioDaPerguntaDeCompras(addTipo), Callback: new RespostaDeCallback());

        return new Resposta(Callback: new RespostaDeCallback());
    }

    private static Resposta Toast(string text) => new(Callback: new RespostaDeCallback(text));

    private DateTimeOffset NowInLisbon => FusoLisboa.ToLisbon(timeProvider.GetUtcNow());

    /// <summary>Agenda o Lembrete; devolve null (e registra o erro) se o Vault falhou.</summary>
    private async Task<ResultadoDoAgendamento?> TryScheduleAsync(int messageId, DateTimeOffset remindAt, CancellationToken ct)
    {
        try
        {
            return await lembretes.ScheduleAsync(messageId, remindAt, NowInLisbon, ct);
        }
        catch (Exception ex) when (VaultFiles.IsFileSystemError(ex))
        {
            logger.LogError(ex, "Não foi possível agendar o Lembrete da mensagem {MessageId}", messageId);
            return null;
        }
    }

    private async Task<Resposta> ScheduleReminderAsync(int messageId, DateTimeOffset remindAt, CancellationToken ct)
    {
        return await TryScheduleAsync(messageId, remindAt, ct) switch
        {
            null => Toast(ReminderSaveFailedReply),
            ResultadoDoAgendamento.NaoEncontrado => Toast(ReminderNotFoundReply),
            ResultadoDoAgendamento.JaAgendado => Toast(ReminderAlreadyScheduledReply),
            ResultadoDoAgendamento.HorarioPassou => Toast(TimeAlreadyPassedReply),
            _ => new Resposta(
                Edicao: new EdicaoDeMensagem(LembreteMensagens.Agendado(remindAt), LembreteMensagens.CancelarButton(messageId)),
                Callback: new RespostaDeCallback()),
        };
    }

    /// <summary>A segunda mensagem do <c>/lembrete</c>, com o botão do seletor de data e hora; null se não há Mini App configurado.</summary>
    private EnvioDeTexto? PickerOffer(int messageId) =>
        _miniAppUrl is null ? null : new EnvioDeTexto(PickerOfferText, LembreteMensagens.SeletorDeData(_miniAppUrl, messageId));

    /// <summary>Um aviso que também tira da tela o teclado de resposta do seletor (de uso único, já gasto).</summary>
    private static Resposta TextWithKeyboardRemoved(string text) =>
        new(Envio: new EnvioDeTexto(text, new ReplyKeyboardRemove()));

    /// <summary>Um aviso que devolve o botão do seletor para o usuário tentar de novo; sem Mini App configurado, só tira o teclado.</summary>
    private Resposta TextWithPickerAgain(string text, int messageId) =>
        _miniAppUrl is null
            ? TextWithKeyboardRemoved(text)
            : new Resposta(Envio: new EnvioDeTexto(text, LembreteMensagens.SeletorDeData(_miniAppUrl, messageId)));

    /// <summary>
    /// O horário que o usuário escolheu no Mini App, de volta como mensagem <c>web_app_data</c>. A página não é de
    /// confiança (qualquer um pode abrir a URL e editá-la), então o JSON é validado por inteiro antes de qualquer coisa.
    /// O horário é a hora de parede de Lisboa, como nos atalhos.
    /// </summary>
    private async Task<Resposta> HandlePickedTimeAsync(string? data, CancellationToken ct)
    {
        if (!LembreteMensagens.TryParseHorarioDoSeletor(data, out var messageId, out var wallClock))
            return TextWithKeyboardRemoved(PickerUnreadableReply);

        // Uma hora que não existe (o relógio salta) não vira instante nenhum. Mesmo assim o Lembrete é consultado primeiro, com
        // o instante mais antigo possível: a resposta "HorarioPassou" só diz que ele existe e ainda aguarda um horário, e
        // aí sim o aviso é o da hora inexistente. Um Lembrete que não existe ou já foi agendado merece a resposta dele.
        var exists = FusoLisboa.TryAtWallClock(wallClock, out var remindAt);

        return await TryScheduleAsync(messageId, exists ? remindAt : DateTimeOffset.MinValue, ct) switch
        {
            null => TextWithKeyboardRemoved(ReminderSaveFailedReply),
            ResultadoDoAgendamento.NaoEncontrado => TextWithKeyboardRemoved(ReminderNotFoundReply),
            ResultadoDoAgendamento.JaAgendado => TextWithKeyboardRemoved(ReminderAlreadyScheduledReply),
            ResultadoDoAgendamento.HorarioPassou => TextWithPickerAgain(exists ? TimeAlreadyPassedReply : PickerNonexistentTimeReply, messageId),
            _ => TextWithKeyboardRemoved(LembreteMensagens.Agendado(remindAt)),
        };
    }

    private async Task<Resposta> CancelReminderAsync(int messageId, CancellationToken ct)
    {
        ResultadoDoCancelamento result;
        try
        {
            result = await lembretes.CancelAsync(messageId, ct);
        }
        catch (Exception ex) when (VaultFiles.IsFileSystemError(ex))
        {
            logger.LogError(ex, "Não foi possível cancelar o Lembrete da mensagem {MessageId}", messageId);
            return Toast(ReminderSaveFailedReply);
        }

        return result switch
        {
            ResultadoDoCancelamento.Cancelado => new Resposta(
                Edicao: new EdicaoDeMensagem(ReminderCancelledText),
                Callback: new RespostaDeCallback()),
            ResultadoDoCancelamento.JaEnviado => Toast(ReminderAlreadySentToast),
            ResultadoDoCancelamento.JaCancelado => Toast(ReminderAlreadyCancelledToast),
            ResultadoDoCancelamento.JaFalhou => Toast(ReminderFailedToast),
            _ => Toast(ReminderNotFoundReply),
        };
    }

    /// <summary>
    /// Uma imagem vira uma Nota: a legenda faz o papel do texto e a imagem é guardada como Anexo, mostrado no fim da Nota.
    /// Várias imagens enviadas de uma vez (um álbum) viram uma Nota só: a primeira a cria, e as seguintes são acrescentadas a ela.
    /// O Anexo é gravado antes da Nota (o link precisa do nome final dele) e é apagado se a Nota não puder ser gravada.
    /// </summary>
    private async Task<Resposta> SaveImageAsync(Message message, string fileId, long? fileSize, string extension, CancellationToken ct)
    {
        var caption = message.Caption ?? "";
        var mediaGroupId = message.MediaGroupId;

        // Uma imagem de um álbum que foi recusado por trazer a legenda /recibo: não vira uma Nota solta.
        if (IsRefusedAlbumImage(message))
            return Resposta.Nenhuma;

        // Uma mensagem reprocessada depois de uma queda: a Nota já existe, então não baixa nem grava de novo.
        if (_inbox.Exists(message.Id))
        {
            var existing = NotaComposer.Compose(message.Id, message.Date, caption, _apelidos.Read, ImageTitle);
            return Resposta.Texto(ReplyForSavedNota(existing, _hubs.EnsureExist(existing.Categorias)));
        }

        // Uma imagem do meio de um álbum, reprocessada: já está na Nota e, como as de um álbum, não responde.
        if (mediaGroupId is not null && _inbox.HasAlbumMessage(message.Id))
            return Resposta.Nenhuma;

        // O Telegram só deixa o bot baixar arquivos de até 20 MB: nem tenta.
        if (fileSize > MaxImageBytes)
        {
            logger.LogWarning("Imagem da mensagem {MessageId} recusada: {Size} bytes passam do limite de {Max}", message.Id, fileSize, MaxImageBytes);
            return Resposta.Texto(ImageTooBigReply);
        }

        // Uma imagem posterior do álbum usa o nome-base da Nota que já existe; a primeira, o que a Nota vai ter.
        string? album = null;
        try
        {
            album = mediaGroupId is null ? null : _inbox.FindAlbum(mediaGroupId);
        }
        catch (Exception ex) when (VaultFiles.IsFileSystemError(ex))
        {
            logger.LogError(ex, "Não foi possível procurar a Nota do álbum da mensagem {MessageId}", message.Id);
            return Resposta.Texto(SaveFailedReply);
        }

        var stem = album is null
            ? NotaComposer.FileStemFor(message.Date, caption, ImageTitle)
            : NotaDeAlbum.BaseStem(Path.GetFileNameWithoutExtension(album));
        var (anexo, error) = await SaveAttachmentWithRetriesAsync(message.Id, stem, fileId, extension, ct);
        if (error is ArquivoGrandeDemaisException)
        {
            logger.LogWarning(error, "O Telegram recusou a imagem da mensagem {MessageId} por tamanho", message.Id);
            return Resposta.Texto(ImageTooBigReply);
        }

        if (anexo is null)
        {
            logger.LogError(error, "Não foi possível baixar a imagem da mensagem {MessageId}", message.Id);
            return Resposta.Texto(SaveFailedReply);
        }

        return album is null
            ? await CreateImageNoteAsync(message, caption, anexo, ct)
            : await AddToAlbumAsync(message, album, caption, anexo, ct);
    }

    private async Task<Resposta> CreateImageNoteAsync(Message message, string caption, string anexo, CancellationToken ct)
    {
        var nota = NotaComposer.Compose(message.Id, message.Date, caption, _apelidos.Read, ImageTitle, [anexo], message.MediaGroupId);
        bool saved;
        try
        {
            saved = await _inbox.SaveAsync(nota, ct);
        }
        catch (OperationCanceledException)
        {
            _anexos.DeleteQuietly(anexo); // O bot está sendo desligado; a mensagem volta na próxima partida.
            throw;
        }

        if (!saved)
        {
            _anexos.DeleteQuietly(anexo);
            return Resposta.Texto(SaveFailedReply);
        }

        return Resposta.Texto(ReplyForSavedNota(nota, _hubs.EnsureExist(nota.Categorias)));
    }

    /// <summary>
    /// Acrescenta uma imagem à Nota do álbum: o link, o id da mensagem e, se esta imagem trouxe a legenda, a legenda e as
    /// Categorias dela. Não responde: o álbum todo tem uma resposta só, na primeira imagem. A atualização é tentada até
    /// <see cref="Retentativa.MaxAttempts"/> vezes (o Obsidian ou um antivírus podem segurar o arquivo por um instante); se a Nota
    /// não pôde ser atualizada, o Anexo é apagado e o usuário é avisado.
    /// </summary>
    private async Task<Resposta> AddToAlbumAsync(Message message, string notaPath, string caption, string anexo, CancellationToken ct)
    {
        var (hashtags, hubNames) = NotaComposer.CategoriasDe(caption, _apelidos.Read);
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await _inbox.UpdateAlbumAsync(notaPath, text => NotaDeAlbum.AddImage(text, message.Id, anexo, caption, hashtags, hubNames), ct);
                break;
            }
            catch (Exception ex) when (ct.IsCancellationRequested)
            {
                _anexos.DeleteQuietly(anexo); // O bot está sendo desligado; a mensagem volta na próxima partida.
                throw ex as OperationCanceledException ?? new OperationCanceledException(ct);
            }
            catch (Exception ex) when (VaultFiles.IsFileSystemError(ex) || ex is InvalidDataException)
            {
                // Um frontmatter estragado não se conserta tentando de novo; uma trava passageira (o Obsidian, um antivírus) sim.
                if (ex is InvalidDataException || attempt == Retentativa.MaxAttempts)
                {
                    logger.LogError(ex, "Não foi possível acrescentar a imagem da mensagem {MessageId} à Nota {Nota}", message.Id, notaPath);
                    _anexos.DeleteQuietly(anexo);
                    return Resposta.Texto(SaveFailedReply);
                }

                logger.LogWarning(ex, "Falha ao atualizar a Nota {Nota} (tentativa {Attempt} de {Max})", notaPath, attempt, Retentativa.MaxAttempts);
                try
                {
                    await Task.Delay(retryDelay ?? Retentativa.DefaultDelay, ct);
                }
                catch (OperationCanceledException)
                {
                    _anexos.DeleteQuietly(anexo);
                    throw;
                }
            }
        }

        _hubs.EnsureExist(hubNames);
        return Resposta.Nenhuma;
    }

    /// <summary>O maior tamanho que o Telegram mandou da foto (as versões menores são miniaturas); em empate de pixels, o maior arquivo.</summary>
    private static PhotoSize LargestPhoto(PhotoSize[] photos) =>
        photos.OrderByDescending(photo => (long)photo.Width * photo.Height).ThenByDescending(photo => photo.FileSize ?? 0).First();

    /// <summary>
    /// Baixa e grava o Anexo em até <see cref="Retentativa.MaxAttempts"/> tentativas, com o intervalo da Nota. Devolve o caminho,
    /// ou o último erro se todas falharem. Um arquivo grande demais não é tentado de novo. Se o bot está sendo desligado, qualquer
    /// falha vira cancelamento: o worker não avança o offset e a mensagem volta na próxima partida.
    /// </summary>
    private Task<(string? Value, Exception? Error)> SaveAttachmentWithRetriesAsync(
        int messageId, string stem, string fileId, string extension, CancellationToken ct) =>
        WithDownloadRetriesAsync(messageId, () => _anexos.SaveAsync(stem, extension, stream => arquivos.DownloadAsync(fileId, stream, ct), ct), ct);

    /// <summary>
    /// Roda um download (que grava o Anexo ou só traz os bytes) em até <see cref="Retentativa.MaxAttempts"/> tentativas, com o
    /// intervalo da Nota. Devolve o resultado, ou o último erro se todas falharem. Um arquivo grande demais não é tentado de novo.
    /// Se o bot está sendo desligado, qualquer falha vira cancelamento.
    /// </summary>
    private async Task<(T? Value, Exception? Error)> WithDownloadRetriesAsync<T>(int messageId, Func<Task<T>> download, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return (await download(), null);
            }
            catch (ArquivoGrandeDemaisException ex)
            {
                return (default, ex);
            }
            catch (Exception ex)
            {
                ct.ThrowIfCancellationRequested();
                if (attempt == Retentativa.MaxAttempts)
                    return (default, ex);

                logger.LogWarning(ex, "Falha ao baixar a imagem da mensagem {MessageId} (tentativa {Attempt} de {Max})", messageId, attempt, Retentativa.MaxAttempts);
                await Task.Delay(retryDelay ?? Retentativa.DefaultDelay, ct);
            }
        }
    }

    private static string ReplyForSavedNota(Nota nota, IReadOnlyList<string> newHubs)
    {
        var reply = nota.Categorias.Count == 0 ? NoteCreatedReply : $"{NoteCreatedReply} · {string.Join(", ", nota.Categorias)}";
        return newHubs.Count == 0 ? reply : $"{reply} · novo Hub: {string.Join(", ", newHubs)}";
    }

    /// <summary>Resposta a um comando do Telegram ("/start", "/start@bot"…); comandos nunca viram Nota.</summary>
    private async Task<Resposta> HandleCommandAsync(Message message, string text, CancellationToken ct)
    {
        var parts = text.Split((char[]?)null, 2, StringSplitOptions.RemoveEmptyEntries);
        var command = parts[0].Split('@')[0];
        var arguments = parts.Length > 1 ? parts[1] : "";
        return command switch
        {
            StartCommand => Resposta.Texto(WelcomeReply),
            ReminderCommand => await CreateReminderAsync(message, arguments.Trim(), ct),
            ShoppingCommand => await HandleShoppingAsync(arguments, ct),
            ShoppingListCommand => HandleShoppingList(arguments),
            ReceiptCommand => HandleReceiptCommand(arguments),
            // O /feito sozinho é o /compras /feito; com mais alguma coisa, cai nas regras de uso do /compras.
            ShoppingDoneCommand => await HandleShoppingAsync($"{ShoppingDoneCommand} {arguments}", ct),
            _ => Resposta.Texto(UnknownCommandReply),
        };
    }

    /// <summary>O <c>/lista</c>: mostra as duas listas ativas, ou só a do Mês com <c>/mes</c>; qualquer outra coisa responde o uso.</summary>
    private Resposta HandleShoppingList(string arguments) =>
        ComprasMensagens.TryParseSemItens(arguments, out var soTipo)
            ? ShowShoppingLists(soTipo)
            : Resposta.Texto(ComprasMensagens.ListUsageReply);

    /// <summary>
    /// O <c>/compras</c>: com Itens, anota-os na Lista de Compras da Semana ou do Mês; sem nada (ou só com <c>/mes</c>), pergunta o
    /// que anotar. Uma lista não é uma Nota: o texto não ganha Categorias nem Hub.
    /// </summary>
    private async Task<Resposta> HandleShoppingAsync(string arguments, CancellationToken ct)
    {
        if (ComprasMensagens.TryParseAdicao(arguments, out var tipo, out var itens))
            return await AddShoppingItemsAsync(tipo, itens, ct);

        if (ComprasMensagens.TryParseConcluir(arguments, out var concluirTipo))
            return await ConcludeShoppingListAsync(concluirTipo, ct);

        return ComprasMensagens.TryParseSemItens(arguments, out var perguntaTipo)
            ? new Resposta(Envio: PerguntasGuiadas.EnvioDaPerguntaDeCompras(perguntaTipo ?? TipoDeLista.Semana))
            : Resposta.Texto(ComprasMensagens.UsageReply);
    }

    /// <summary>
    /// Conclui a lista ativa do tipo (o usuário fez a compra). Se sobraram Itens pendentes, a lista já fica concluída e a pergunta
    /// <c>Passar</c>/<c>Deixar</c> só decide para onde eles vão.
    /// </summary>
    private async Task<Resposta> ConcludeShoppingListAsync(TipoDeLista tipo, CancellationToken ct)
    {
        var conclusao = await _compras.ConcludeAsync(tipo, NowInLisbon, ct);
        if (conclusao is null)
            return Resposta.Texto(ComprasMensagens.SaveFailedReply);

        if (conclusao.Lista is null)
            return Resposta.Texto(ComprasMensagens.SemListaAtiva(tipo));

        var visao = ComprasMensagens.Conclusao(tipo, conclusao);
        return new Resposta(Envio: new EnvioDeTexto(visao.Texto, visao.Teclado));
    }

    /// <summary>
    /// O toque em <c>Passar</c> ou <c>Deixar</c> na pergunta de <c>/feito</c>. <c>Deixar</c> só edita a mensagem (os Itens já estão na
    /// lista concluída); <c>Passar</c> leva os que ainda estão pendentes para a lista ativa do tipo.
    /// </summary>
    private async Task<Resposta> ResolvePendingItemsAsync(BotaoDeConclusao botao, CancellationToken ct)
    {
        if (!botao.Passar)
            return new Resposta(Edicao: new EdicaoDeMensagem(ComprasMensagens.PendentesFicaram(botao.Tipo)), Callback: new RespostaDeCallback());

        var passagem = await _compras.PassPendingAsync(botao, NowInLisbon, ct);
        if (passagem is null)
            return Toast(ComprasMensagens.SaveFailedReply);

        return passagem.ListaInexistente
            ? Toast(ComprasMensagens.ListNotFoundToast)
            : new Resposta(Edicao: new EdicaoDeMensagem(ComprasMensagens.PendentesPassaram(botao.Tipo, passagem.Passaram)), Callback: new RespostaDeCallback());
    }

    private async Task<Resposta> AddShoppingItemsAsync(TipoDeLista tipo, IReadOnlyList<string> itens, CancellationToken ct)
    {
        var result = await _compras.AddAsync(tipo, itens, NowInLisbon, ct);
        return result is null
            ? Resposta.Texto(ComprasMensagens.SaveFailedReply)
            : Resposta.Texto(ComprasMensagens.Adicao(tipo, result));
    }

    /// <summary>Mostra a lista ativa da Semana e a do Mês (ou só a do Mês), cada uma numa mensagem.</summary>
    private Resposta ShowShoppingLists(TipoDeLista? soTipo)
    {
        var tipos = soTipo is { } one ? [one] : new[] { TipoDeLista.Semana, TipoDeLista.Mes };
        var envios = new List<EnvioDeTexto>();
        foreach (var tipo in tipos)
        {
            try
            {
                var visao = ComprasMensagens.Lista(tipo, _compras.ReadActive(tipo));
                envios.Add(new EnvioDeTexto(visao.Texto, visao.Teclado));
            }
            catch (Exception ex) when (VaultFiles.IsFileSystemError(ex))
            {
                logger.LogError(ex, "Não foi possível ler a lista de compras {Tipo}", tipo.ComArtigo());
                return Resposta.Texto(ComprasMensagens.ReadFailedReply);
            }
        }

        return new Resposta(Envio: envios[0], SegundoEnvio: envios.Count > 1 ? envios[1] : null);
    }

    /// <summary>
    /// O toque num botão de Item: marca ou desmarca o Item e edita a mensagem com a lista como ficou. Se o Item sumiu da lista
    /// (o usuário a editou no Obsidian), a mensagem é refeita com a lista de agora e o aviso diz que ela mudou.
    /// </summary>
    private async Task<Resposta> ToggleShoppingItemAsync(BotaoDeItem botao, CancellationToken ct)
    {
        var toque = await _compras.ToggleAsync(botao, ct);
        if (toque is null)
            return Toast(ComprasMensagens.SaveFailedReply);

        switch (toque.Resultado)
        {
            case ResultadoDoToque.Alternado or ResultadoDoToque.ItemMudou:
                var visao = ComprasMensagens.Lista(botao.Tipo, toque.Lista);
                return new Resposta(
                    Edicao: new EdicaoDeMensagem(visao.Texto, visao.Teclado),
                    Callback: new RespostaDeCallback(toque.Resultado == ResultadoDoToque.ItemMudou ? ComprasMensagens.ListChangedToast : null));
            case ResultadoDoToque.ListaConcluida:
                return Toast(ComprasMensagens.ListConcludedToast);
            default:
                return Toast(ComprasMensagens.ListNotFoundToast);
        }
    }

    /// <summary>
    /// Grava o Lembrete e oferece os horários. Uma mensagem reprocessada depois de uma queda não cria outro
    /// Lembrete: reenvia o teclado (se ainda aguarda o horário) ou a confirmação (se já foi agendado).
    /// Sem texto (o comando chegou vazio), pergunta o que lembrar; a resposta volta aqui como o texto.
    /// </summary>
    private async Task<Resposta> CreateReminderAsync(Message message, string text, CancellationToken ct)
    {
        if (text.Length == 0)
            return new Resposta(Envio: PerguntasGuiadas.DoLembrete());

        Lembrete? lembrete;
        try
        {
            lembrete = await lembretes.CreateOrGetAsync(message.Id, message.Date, text, ct);
        }
        catch (Exception ex) when (VaultFiles.IsFileSystemError(ex))
        {
            logger.LogError(ex, "Não foi possível salvar o Lembrete da mensagem {MessageId}", message.Id);
            return Resposta.Texto(ReminderSaveFailedReply);
        }

        return lembrete switch
        {
            { Status: LembreteStatus.AguardandoHorario } =>
                new Resposta(
                    Envio: new EnvioDeTexto(ReminderAskTimeReply, LembreteMensagens.Horarios(lembrete.MessageId, NowInLisbon)),
                    SegundoEnvio: PickerOffer(lembrete.MessageId)),
            { Status: LembreteStatus.Pendente, RemindAt: { } remindAt } =>
                new Resposta(Envio: new EnvioDeTexto(LembreteMensagens.Agendado(remindAt), LembreteMensagens.CancelarButton(lembrete.MessageId))),
            // Já enviado, cancelado ou falhou, ou o arquivo foi editado à mão para um frontmatter inválido (null): nada a dizer.
            _ => Resposta.Nenhuma,
        };
    }
}
