using Microsoft.Extensions.Logging;
using Telegram.Bot.Types;

namespace MarvimAssistant;

// A voz: uma mensagem de voz é transcrita, interpretada e proposta numa prévia com Confirmar/Descartar; responder à prévia com outro
// áudio ou texto a corrige (ver .scratch/listas-de-compras-com-ia/spec.md, "Voz").
public sealed partial class TelegramUpdateHandler
{
    /// <summary>
    /// Uma mensagem de voz: transcreve, interpreta e mostra a prévia do que será feito, sem gravar nada. Se ela responde à prévia de uma
    /// voz anterior, é a correção dela (ver <see cref="ProposeSpeechAsync"/>).
    /// </summary>
    private async Task<Resposta> HandleVoiceAsync(Message message, Voice voice, CancellationToken ct)
    {
        if (voice.Duration > VozMensagens.MaxSeconds)
            return Resposta.Texto(VozMensagens.LongAudioReply);

        if (voice.FileSize > MaxImageBytes)
            return Resposta.Texto(VozMensagens.TooBigReply);

        var (bytes, downloadError) = await WithDownloadRetriesAsync(message.Id, () => DownloadToMemoryAsync(voice.FileId, ct), ct);
        if (downloadError is ArquivoGrandeDemaisException)
        {
            logger.LogWarning(downloadError, "O Telegram recusou o áudio da mensagem {MessageId} por tamanho", message.Id);
            return Resposta.Texto(VozMensagens.TooBigReply);
        }

        if (bytes is null)
        {
            logger.LogError(downloadError, "Não foi possível baixar o áudio da mensagem {MessageId}", message.Id);
            return Resposta.Texto(VozMensagens.DownloadFailedReply);
        }

        var (texto, error) = await CallAiWithRetriesAsync(
            async () =>
            {
                using var stream = new MemoryStream(bytes);
                return await _transcricao.TranscreverAsync(stream, voice.MimeType ?? "audio/ogg", ct);
            },
            "transcrever o áudio da mensagem " + message.Id,
            ct);
        if (error is IANaoConfiguradaException)
            return Resposta.Texto(VozMensagens.NotConfiguredReply);

        if (FalhaDaIA.Sobrecarregada(error))
            return Resposta.Texto(VozMensagens.OverloadedReply);

        if (FalhaDaIA.Recusada(error))
            return Resposta.Texto(VozMensagens.RefusedReply);

        if (string.IsNullOrWhiteSpace(texto))
            return Resposta.Texto(VozMensagens.UnderstandFailedReply);

        VozMensagens.TryReadPreview(message.ReplyToMessage, out var anterior);
        return await ProposeSpeechAsync(message, texto.Trim(), anterior, ct);
    }

    /// <summary>
    /// A fala (de uma mensagem de voz ou do texto de uma correção) vira uma prévia: a IA a interpreta e o handler mostra o que seria feito,
    /// com Confirmar e Descartar. Se a IA não consegue interpretar, a prévia propõe guardar a transcrição como Nota, para nada se perder.
    /// Numa correção (<paramref name="anterior"/>), a fala anterior vai junto para a IA, a Confirmação anterior é descartada e a prévia
    /// antiga é editada para "Corrigido abaixo".
    /// </summary>
    private async Task<Resposta> ProposeSpeechAsync(Message message, string novaFala, VozRespondida? anterior, CancellationToken ct)
    {
        var fala = anterior is null ? novaFala : VozMensagens.Encadear(anterior.Fala, novaFala);
        var (intencao, _) = await CallAiWithRetriesAsync(
            () => _interpretacao.InterpretarAsync(novaFala, anterior?.Fala, NowInLisbon, ct), "interpretar a fala da mensagem " + message.Id, ct);
        var efetiva = EffectiveIntent(intencao, fala);
        var horario = SpokenTime(efetiva);

        if (anterior?.ConfirmacaoMessageId is { } antiga)
            _confirmacoes.Remover(antiga);

        _confirmacoes.Guardar(message.Id, new ConfirmacaoDeVoz(timeProvider.GetUtcNow(), message.Date, fala, efetiva, horario));
        var visao = SpeechPreview(fala, efetiva, horario, interpretacaoFalhou: intencao is null, message.Id);
        return new Resposta(
            Envio: new EnvioDeTexto(visao.Texto, visao.Teclado),
            EdicaoDeOutra: anterior is null ? null : new EdicaoDeOutraMensagem(anterior.PreviewMessageId, VozMensagens.CorrectedText));
    }

    /// <summary>
    /// O que de fato será proposto: a Nota com o texto, as compras com ao menos um Item ou o Lembrete (sem texto, vale o que foi dito).
    /// Falhou a interpretação, ou a ação não tem o que precisa (compras sem Itens, uma Nota sem texto), a fala vira uma Nota com o que foi dito.
    /// </summary>
    private static Intencao EffectiveIntent(Intencao? intencao, string fala)
    {
        if (intencao is { Acao: AcaoDaFala.Nota, Texto: not null })
            return intencao;

        if (intencao is { Acao: AcaoDaFala.Lembrete })
            return intencao with { Texto = string.IsNullOrWhiteSpace(intencao.Texto) ? VozMensagens.SemSeparadores(fala) : intencao.Texto };

        // Os Itens passam de novo pela limpeza do /compras: a porta promete uma Intenção válida, mas uma lista em branco não pode virar uma prévia vazia.
        if (intencao is { Acao: AcaoDaFala.Compras } && ChecklistDeCompras.Split(string.Join('\n', intencao.Itens)) is { Count: > 0 } itens)
            return intencao with { Itens = itens };

        return new Intencao(AcaoDaFala.Nota, [], TipoDeLista.Semana, VozMensagens.SemSeparadores(fala));
    }

    /// <summary>O horário de um Lembrete falado, resolvido agora (uma vez só, na prévia); null para as outras ações.</summary>
    private HorarioResolvido? SpokenTime(Intencao intencao) =>
        intencao.Acao == AcaoDaFala.Lembrete ? HorarioFalado.Resolver(intencao.Quando, intencao.Periodo, NowInLisbon) : null;

    private VisaoDaVoz SpeechPreview(string fala, Intencao intencao, HorarioResolvido? horario, bool interpretacaoFalhou, int messageId) =>
        VozMensagens.Previa(fala, DescribeAction(intencao, horario), interpretacaoFalhou, messageId, semHorario: horario is { Ok: false });

    private IReadOnlyList<string> DescribeAction(Intencao intencao, HorarioResolvido? horario)
    {
        if (intencao.Acao == AcaoDaFala.Lembrete)
            return VozMensagens.AcaoDeLembrete(intencao.Texto ?? "", horario!);

        if (intencao.Acao == AcaoDaFala.Compras)
            return VozMensagens.AcaoDeCompras(intencao.Lista, intencao.Itens);

        var texto = intencao.Texto ?? "";
        return VozMensagens.AcaoDeNota(texto, NotaComposer.CategoriasDe(texto, _apelidos.Read).HubNames);
    }

    /// <summary>O toque em Confirmar ou Descartar na prévia de uma voz. Sem Confirmação (já usada, expirada ou perdida num reinício), nada é gravado.</summary>
    private async Task<Resposta> HandleVoiceButtonAsync(BotaoDeVoz botao, CancellationToken ct)
    {
        if (_confirmacoes.Obter<ConfirmacaoDeVoz>(botao.MessageId) is not { } confirmacao)
            return Toast(ReciboMensagens.ExpiredToast);

        if (!botao.Confirmar)
        {
            _confirmacoes.Remover(botao.MessageId);
            if (confirmacao.Intencao.Acao == AcaoDaFala.Lembrete)
                await DropOrphanReminderAsync(botao.MessageId, ct);

            return new Resposta(Edicao: new EdicaoDeMensagem(ReciboMensagens.DiscardedText), Callback: new RespostaDeCallback());
        }

        return confirmacao.Intencao.Acao switch
        {
            AcaoDaFala.Compras => await AddSpokenShoppingAsync(botao.MessageId, confirmacao.Intencao, ct),
            AcaoDaFala.Lembrete => await ScheduleSpokenReminderAsync(botao.MessageId, confirmacao, ct),
            _ => await SaveSpeechNoteAsync(botao.MessageId, confirmacao, ct),
        };
    }

    /// <summary>
    /// Cria o Lembrete da voz já <see cref="LembreteStatus.Pendente"/> no horário que a prévia mostrou, e fecha a prévia com a confirmação
    /// de sempre e o botão Cancelar. O Lembrete nunca fica aguardando horário: se o horário passou entre a prévia e o toque, nada é
    /// gravado e a prévia vira a de "sem horário", para o usuário corrigir. Se a gravação falhar, a Confirmação continua.
    /// </summary>
    private async Task<Resposta> ScheduleSpokenReminderAsync(int messageId, ConfirmacaoDeVoz confirmacao, CancellationToken ct)
    {
        if (confirmacao.Horario is not { Horario: { } remindAt })
            return Toast(confirmacao.Horario?.Motivo ?? HorarioFalado.SemHorario);

        if (remindAt <= NowInLisbon)
            return TimePassed(messageId, confirmacao);

        Lembrete? lembrete;
        try
        {
            lembrete = await lembretes.CreateOrGetAsync(messageId, confirmacao.MessageDateUtc, confirmacao.Intencao.Texto ?? "", ct);
        }
        catch (Exception ex) when (VaultFiles.IsFileSystemError(ex))
        {
            logger.LogError(ex, "Não foi possível salvar o Lembrete da mensagem de voz {MessageId}", messageId);
            return Toast(ReminderSaveFailedReply);
        }

        switch (lembrete)
        {
            case null:
                return Toast(ReminderSaveFailedReply);
            case { Status: LembreteStatus.Pendente, RemindAt: { } already }:
                // Uma tentativa anterior já agendou e a resposta se perdeu: vale o que está no arquivo.
                remindAt = already;
                break;
            case { Status: not LembreteStatus.AguardandoHorario }:
                return Toast(ReminderAlreadyScheduledReply);
            default:
                switch (await TryScheduleAsync(messageId, remindAt, ct))
                {
                    case null:
                        return Toast(ReminderSaveFailedReply);
                    case ResultadoDoAgendamento.HorarioPassou:
                        return TimePassed(messageId, confirmacao);
                    case ResultadoDoAgendamento.NaoEncontrado:
                        return Toast(ReminderNotFoundReply);
                }

                break;
        }

        _confirmacoes.Remover(messageId);
        return new Resposta(
            Edicao: new EdicaoDeMensagem(LembreteMensagens.Agendado(remindAt), LembreteMensagens.CancelarButton(messageId)),
            Callback: new RespostaDeCallback());
    }

    /// <summary>O horário da prévia passou antes do Confirmar: a prévia é refeita sem o Confirmar (só Descartar, ou responder com outro horário).</summary>
    private Resposta TimePassed(int messageId, ConfirmacaoDeVoz confirmacao)
    {
        var passou = new HorarioResolvido(null, HorarioFalado.JaPassou);
        _confirmacoes.Guardar(messageId, confirmacao with { Horario = passou });
        var visao = SpeechPreview(confirmacao.Fala, confirmacao.Intencao, passou, interpretacaoFalhou: false, messageId);
        return new Resposta(Edicao: new EdicaoDeMensagem(visao.Texto, visao.Teclado), Callback: new RespostaDeCallback(TimeAlreadyPassedReply));
    }

    /// <summary>
    /// Descartar um Lembrete falado cancela o que uma tentativa de Confirmar que falhou possa ter deixado aguardando horário no Vault.
    /// De melhor esforço: o normal é não haver nada.
    /// </summary>
    private async Task DropOrphanReminderAsync(int messageId, CancellationToken ct)
    {
        try
        {
            await lembretes.CancelAsync(messageId, ct);
        }
        catch (Exception ex) when (VaultFiles.IsFileSystemError(ex))
        {
            logger.LogWarning(ex, "Não foi possível cancelar o Lembrete descartado da mensagem de voz {MessageId}", messageId);
        }
    }

    /// <summary>
    /// Anota os Itens falados na lista do tipo, pelo mesmo caminho do <c>/compras</c> (cria a lista se não houver, não repete o que já
    /// está pendente, refaz o Painel) e edita a prévia com a mesma resposta. Se a gravação falhar, a Confirmação continua.
    /// </summary>
    private async Task<Resposta> AddSpokenShoppingAsync(int messageId, Intencao intencao, CancellationToken ct)
    {
        var result = await _compras.AddAsync(intencao.Lista, intencao.Itens, NowInLisbon, ct);
        if (result is null)
            return Toast(ComprasMensagens.SaveFailedReply);

        _confirmacoes.Remover(messageId);
        return new Resposta(Edicao: new EdicaoDeMensagem(ComprasMensagens.Adicao(intencao.Lista, result)), Callback: new RespostaDeCallback());
    }

    /// <summary>
    /// Grava a fala como Nota na Inbox, com o id e a data da mensagem de voz (uma voz reprocessada depois de uma queda não duplica a Nota).
    /// Se a gravação falhar, a Confirmação continua e o Confirmar pode ser tocado de novo.
    /// </summary>
    private async Task<Resposta> SaveSpeechNoteAsync(int messageId, ConfirmacaoDeVoz confirmacao, CancellationToken ct)
    {
        var nota = NotaComposer.Compose(messageId, confirmacao.MessageDateUtc, confirmacao.Intencao.Texto ?? "", _apelidos.Read);
        if (!await _inbox.SaveAsync(nota, ct))
            return Toast(SaveFailedReply);

        _confirmacoes.Remover(messageId);
        var newHubs = _hubs.EnsureExist(nota.Categorias);
        return new Resposta(Edicao: new EdicaoDeMensagem(ReplyForSavedNota(nota, newHubs)), Callback: new RespostaDeCallback());
    }

    /// <summary>
    /// Chama uma porta de IA em até <see cref="Retentativa.MaxAttempts"/> tentativas, com o "digitando…" a cada uma e uma pausa que
    /// cresce (2 s, 4 s: um pico de demanda da IA dura mais que meio segundo). Rede, timeout, sobrecarga e resposta fora do contrato são
    /// falhas passageiras e a chamada é repetida; a IA sem chave e a IA que recusa o pedido (<see cref="FalhaDaIA.Recusada"/>) não. Devolve o resultado ou o último
    /// erro (que já foi para o log). Se o bot está sendo desligado, qualquer falha vira cancelamento: o worker não avança o offset e a
    /// mensagem volta na próxima partida.
    /// </summary>
    /// <param name="description">O que a chamada faz, no infinitivo, para o log.</param>
    private async Task<(T? Value, Exception? Error)> CallAiWithRetriesAsync<T>(Func<Task<T>> call, string description, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            await _digitacao.DigitandoAsync(ct);
            try
            {
                return (await call(), null);
            }
            catch (IANaoConfiguradaException ex)
            {
                return (default, ex);
            }
            catch (Exception ex)
            {
                ct.ThrowIfCancellationRequested();
                if (attempt == Retentativa.MaxAttempts || FalhaDaIA.Recusada(ex))
                {
                    logger.LogError(ex, "Não foi possível {Description} depois de {Attempts} tentativas", description, attempt);
                    return (default, ex);
                }

                logger.LogWarning(ex, "Falha ao {Description} (tentativa {Attempt} de {Max})", description, attempt, Retentativa.MaxAttempts);
                await Task.Delay((retryDelay ?? AiRetryDelay) * attempt, ct);
            }
        }
    }

    /// <summary>A pausa base entre as tentativas de uma chamada à IA; multiplicada pelo número da tentativa.</summary>
    private static readonly TimeSpan AiRetryDelay = TimeSpan.FromSeconds(2);
}
