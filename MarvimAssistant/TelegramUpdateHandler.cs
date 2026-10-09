using Microsoft.Extensions.Logging;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace MarvimAssistant;

/// <summary>
/// Decide o que fazer com uma atualização do Telegram: filtra quem e o que é aceito, responde aos
/// comandos e entrega o texto para virar Nota. Devolve a <see cref="Resposta"/> que o adaptador do Telegram
/// deve executar, ou <see cref="Resposta.Nenhuma"/> quando não há o que fazer.
/// </summary>
/// <param name="lembretes">O armazém de Lembretes, compartilhado com quem mais mexer neles (o lock é dele).</param>
/// <param name="timeProvider">O relógio: os horários dos Lembretes saem da hora de agora (as Notas usam a data da mensagem).</param>
public sealed class TelegramUpdateHandler(
    long allowedUserId, string vaultPath, ILogger<TelegramUpdateHandler> logger, LembreteStore lembretes, TimeProvider timeProvider, TimeSpan? retryDelay = null)
{
    private const string StartCommand = "/start";
    private const string ReminderCommand = "/" + LembreteMensagens.CommandName;
    private const string NoteCreatedReply = "✅ Nota criada";
    private const string TextOnlyReply = "Por enquanto só aceito texto";
    private const string WelcomeReply = "Marvim pronto. Mande um texto para criar uma nota ou use /lembrete <texto> para agendar um lembrete";
    private const string UnknownCommandReply = "Comando desconhecido";
    private const string SaveFailedReply = "❌ Erro ao salvar nota";
    private const string ReminderUsageReply = "Use /lembrete <texto>";
    private const string ReminderAskTimeReply = "⏰ Quando devo te lembrar?";
    private const string ReminderSaveFailedReply = "❌ Erro ao salvar lembrete";
    private const string ReminderNotFoundToast = "Esse Lembrete não existe mais";
    private const string ReminderAlreadyScheduledToast = "Esse Lembrete já foi agendado";
    private const string TimeAlreadyPassedToast = "Esse horário já passou";
    private const string ReminderCancelledText = "❌ Lembrete cancelado";
    private const string ReminderAlreadySentToast = "Esse Lembrete já foi enviado";
    private const string ReminderAlreadyCancelledToast = "Esse Lembrete já foi cancelado";
    private const string ReminderFailedToast = "Esse Lembrete não pode mais ser cancelado";

    private readonly InboxStore _inbox = new(vaultPath, logger, retryDelay);
    private readonly HubStore _hubs = new(vaultPath, logger);
    private readonly ApelidoStore _apelidos = new(vaultPath, logger);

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

        if (message.Text is not { } text)
            return Resposta.Texto(TextOnlyReply);

        if (text.StartsWith('/'))
            return await HandleCommandAsync(message, text, ct);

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

            var remindAt = LembreteMensagens.HorarioDoBotao(choice, NowInLisbon);
            if (remindAt is not null)
                return await ScheduleReminderAsync(messageId, remindAt.Value, ct);
        }

        return new Resposta(Callback: new RespostaDeCallback());
    }

    private static Resposta Toast(string text) => new(Callback: new RespostaDeCallback(text));

    private DateTimeOffset NowInLisbon => FusoLisboa.ToLisbon(timeProvider.GetUtcNow());

    private async Task<Resposta> ScheduleReminderAsync(int messageId, DateTimeOffset remindAt, CancellationToken ct)
    {
        ResultadoDoAgendamento result;
        try
        {
            result = await lembretes.ScheduleAsync(messageId, remindAt, NowInLisbon, ct);
        }
        catch (Exception ex) when (VaultFiles.IsFileSystemError(ex))
        {
            logger.LogError(ex, "Não foi possível agendar o Lembrete da mensagem {MessageId}", messageId);
            return Toast(ReminderSaveFailedReply);
        }

        return result switch
        {
            ResultadoDoAgendamento.NaoEncontrado => Toast(ReminderNotFoundToast),
            ResultadoDoAgendamento.JaAgendado => Toast(ReminderAlreadyScheduledToast),
            ResultadoDoAgendamento.HorarioPassou => Toast(TimeAlreadyPassedToast),
            _ => new Resposta(
                Edicao: new EdicaoDeMensagem(LembreteMensagens.Agendado(remindAt), LembreteMensagens.CancelarButton(messageId)),
                Callback: new RespostaDeCallback()),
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
            _ => Toast(ReminderNotFoundToast),
        };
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
        return command switch
        {
            StartCommand => Resposta.Texto(WelcomeReply),
            ReminderCommand => await CreateReminderAsync(message, parts.Length > 1 ? parts[1].Trim() : "", ct),
            _ => Resposta.Texto(UnknownCommandReply),
        };
    }

    /// <summary>
    /// Grava o Lembrete e oferece os horários. Uma mensagem reprocessada depois de uma queda não cria outro
    /// Lembrete: reenvia o teclado (se ainda aguarda o horário) ou a confirmação (se já foi agendado).
    /// </summary>
    private async Task<Resposta> CreateReminderAsync(Message message, string text, CancellationToken ct)
    {
        if (text.Length == 0)
            return Resposta.Texto(ReminderUsageReply);

        Lembrete lembrete;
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
                new Resposta(Envio: new EnvioDeTexto(ReminderAskTimeReply, LembreteMensagens.Horarios(lembrete.MessageId, NowInLisbon))),
            { Status: LembreteStatus.Pendente, RemindAt: { } remindAt } =>
                new Resposta(Envio: new EnvioDeTexto(LembreteMensagens.Agendado(remindAt), LembreteMensagens.CancelarButton(lembrete.MessageId))),
            _ => Resposta.Nenhuma,
        };
    }
}
