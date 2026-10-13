using System.Globalization;
using System.Text.Json;
using Telegram.Bot.Types;
using Telegram.Bot.Types.ReplyMarkups;

namespace MarvimAssistant;

/// <summary>
/// O que o usuário vê e toca num Lembrete: os botões de horário, o botão de cancelar e os textos de confirmação.
/// Os botões levam só o <c>telegram_message_id</c> e a escolha (<c>lem:1234:+15m</c>), porque o <c>callback_data</c>
/// do Telegram tem no máximo 64 bytes e o texto do Lembrete não cabe nele.
/// </summary>
public static class LembreteMensagens
{
    public const string In15Minutes = "+15m";
    public const string In30Minutes = "+30m";
    public const string In1Hour = "+1h";
    public const string TodayAtEight = "hoje";
    public const string TomorrowAtNine = "amanha";
    public const string Cancel = "cancelar";

    /// <summary>O nome do comando que agenda um Lembrete, sem a barra: <c>/lembrete</c>.</summary>
    public const string CommandName = "lembrete";

    public static readonly TimeOnly EightPm = new(20, 0);
    public static readonly TimeOnly NineAm = new(9, 0);

    private const int MaxPickerDataLength = 1024;
    private static readonly string[] PickerTimeFormats = ["yyyy-MM-dd'T'HH:mm", "yyyy-MM-dd'T'HH:mm:ss"];

    private const string CallbackPrefix = "lem";
    private static readonly string[] WeekdayNames = ["dom", "seg", "ter", "qua", "qui", "sex", "sáb"];

    /// <summary>Os botões de horário. <c>Hoje 20:00</c> só aparece se ainda não são 20:00 em Lisboa.</summary>
    public static InlineKeyboardMarkup Horarios(int messageId, DateTimeOffset nowInLisbon)
    {
        var quick = new[]
        {
            Button("+15m", messageId, In15Minutes),
            Button("+30m", messageId, In30Minutes),
            Button("+1h", messageId, In1Hour),
        };

        var tonightStillAhead = nowInLisbon < FusoLisboa.At(DateOnly.FromDateTime(nowInLisbon.DateTime), EightPm);
        var fixedTimes = tonightStillAhead
            ? new[] { Button("Hoje 20:00", messageId, TodayAtEight), Button("Amanhã 09:00", messageId, TomorrowAtNine) }
            : [Button("Amanhã 09:00", messageId, TomorrowAtNine)];

        return new InlineKeyboardMarkup([quick, fixedTimes]);
    }

    /// <summary>
    /// O botão que abre o seletor de data e hora (Mini App). Tem de ser um botão de teclado de resposta: só assim a página
    /// devolve o horário ao bot (<c>sendData</c>). O id do Lembrete vai na URL, e o teclado some depois de usado.
    /// </summary>
    public static ReplyKeyboardMarkup SeletorDeData(string miniAppUrl, int messageId)
    {
        var separator = miniAppUrl.Contains('?') ? '&' : '?';
        var button = KeyboardButton.WithWebApp("📅 Escolher data e hora", new WebAppInfo { Url = $"{miniAppUrl}{separator}id={messageId}" });
        return new ReplyKeyboardMarkup(button) { ResizeKeyboard = true, OneTimeKeyboard = true };
    }

    public static InlineKeyboardMarkup CancelarButton(int messageId) =>
        new([[Button("Cancelar", messageId, Cancel)]]);

    /// <summary>"qui 08/10 às 14:47", no relógio de Lisboa.</summary>
    public static string Quando(DateTimeOffset moment)
    {
        var local = FusoLisboa.ToLisbon(moment);
        var day = local.ToString("dd'/'MM", CultureInfo.InvariantCulture);
        var time = local.ToString("HH':'mm", CultureInfo.InvariantCulture);
        return $"{WeekdayNames[(int)local.DayOfWeek]} {day} às {time}";
    }

    /// <summary>
    /// O horário que o botão escolhe; null se a escolha não é um horário. Os de "+15m" contam a partir do toque; "Hoje 20:00"
    /// e "Amanhã 09:00" contam a partir do dia em que o teclado foi enviado, para um teclado velho não escolher outro dia
    /// (tocado tarde demais, o horário fica no passado e o usuário ouve que ele já passou).
    /// </summary>
    public static DateTimeOffset? HorarioDoBotao(string choice, DateTimeOffset nowInLisbon, DateTimeOffset keyboardSentInLisbon)
    {
        var keyboardDay = DateOnly.FromDateTime(keyboardSentInLisbon.DateTime);
        return choice switch
        {
            In15Minutes => FusoLisboa.ToLisbon(nowInLisbon.AddMinutes(15)),
            In30Minutes => FusoLisboa.ToLisbon(nowInLisbon.AddMinutes(30)),
            In1Hour => FusoLisboa.ToLisbon(nowInLisbon.AddHours(1)),
            TodayAtEight => FusoLisboa.At(keyboardDay, EightPm),
            TomorrowAtNine => FusoLisboa.At(keyboardDay.AddDays(1), NineAm),
            _ => null,
        };
    }

    public static string Agendado(DateTimeOffset remindAt) => $"⏰ Lembrete agendado para {Quando(remindAt)}";

    /// <summary>Lê o <c>callback_data</c> de um botão de Lembrete; false para qualquer outro botão.</summary>
    public static bool TryParseCallback(string? data, out int messageId, out string choice)
    {
        messageId = 0;
        choice = "";
        var parts = data?.Split(':', 3);
        if (parts is not [CallbackPrefix, var rawId, var rawChoice] || !int.TryParse(rawId, out messageId))
            return false;

        choice = rawChoice;
        return true;
    }

    /// <summary>
    /// Lê o que o Mini App devolveu, <c>{"id":1234,"quando":"2026-10-10T09:00"}</c>, e nada além disso: nem offset, nem só data,
    /// nem outro tipo, nem um ano que ninguém escolheria (o JSON pode ter sido editado à mão).
    /// </summary>
    public static bool TryParseHorarioDoSeletor(string? data, out int messageId, out DateTime wallClock)
    {
        messageId = 0;
        wallClock = default;
        if (string.IsNullOrEmpty(data) || data.Length > MaxPickerDataLength)
            return false;

        try
        {
            using var document = JsonDocument.Parse(data);
            return document.RootElement is { ValueKind: JsonValueKind.Object } root
                && root.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.Number && id.TryGetInt32(out messageId)
                && root.TryGetProperty("quando", out var when) && when.ValueKind == JsonValueKind.String
                && DateTime.TryParseExact(when.GetString(), PickerTimeFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out wallClock)
                && wallClock.Year is >= 2000 and <= 2100;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static InlineKeyboardButton Button(string text, int messageId, string choice) =>
        InlineKeyboardButton.WithCallbackData(text, $"{CallbackPrefix}:{messageId}:{choice}");
}
