using System.Globalization;
using System.Text.RegularExpressions;

namespace MarvimAssistant;

/// <summary>O fuso oficial do Marvim (<c>Europe/Lisbon</c>, com horário de verão), compartilhado por tudo que formata ou calcula horas.</summary>
public static class FusoLisboa
{
    public static TimeZoneInfo Zone { get; } = TimeZoneInfo.FindSystemTimeZoneById("Europe/Lisbon");

    private static readonly Regex TrailingOffset = new(@"\d{2}:\d{2}(:\d{2}(\.\d+)?)?\s*(Z|[+-]\d{2}(:?\d{2})?)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static DateTimeOffset ToLisbon(DateTimeOffset moment) => TimeZoneInfo.ConvertTime(moment, Zone);

    public static DateTimeOffset ToLisbon(DateTime utc) =>
        ToLisbon(new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)));

    /// <summary>A hora de parede de Lisboa (data e hora do relógio local) como um instante, com o offset daquele dia.</summary>
    public static DateTimeOffset At(DateOnly date, TimeOnly time)
    {
        var wallClock = date.ToDateTime(time, DateTimeKind.Unspecified);
        return new DateTimeOffset(wallClock, Zone.GetUtcOffset(wallClock));
    }

    /// <summary>
    /// Lê uma data e hora escrita num Lembrete. Com offset (<c>...+01:00</c> ou <c>Z</c>) vale o offset; sem ele
    /// (como o Obsidian grava uma propriedade de data e hora: <c>2026-10-08T14:00</c>) é a hora de parede de Lisboa.
    /// </summary>
    public static bool TryParse(string text, out DateTimeOffset moment)
    {
        if (TrailingOffset.IsMatch(text))
            return DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out moment);

        if (DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var wallClock))
        {
            moment = new DateTimeOffset(wallClock, Zone.GetUtcOffset(wallClock));
            return true;
        }

        moment = default;
        return false;
    }

    /// <summary>
    /// A hora de parede de Lisboa (data e hora do relógio local) como um instante. Falha se essa hora não existe (a madrugada
    /// em que o relógio salta para a frente). Se ela acontece duas vezes (o relógio volta), vale a primeira, a do horário de verão.
    /// </summary>
    public static bool TryAtWallClock(DateTime wallClock, out DateTimeOffset moment)
    {
        var unspecified = DateTime.SpecifyKind(wallClock, DateTimeKind.Unspecified);
        if (Zone.IsInvalidTime(unspecified))
        {
            moment = default;
            return false;
        }

        var offset = Zone.IsAmbiguousTime(unspecified) ? Zone.GetAmbiguousTimeOffsets(unspecified).Max() : Zone.GetUtcOffset(unspecified);
        moment = new DateTimeOffset(unspecified, offset);
        return true;
    }

    /// <summary>ISO 8601 com offset, como o Obsidian e o Dataview leem: <c>2026-10-08T14:32:05+01:00</c>.</summary>
    public static string Iso(DateTimeOffset moment) =>
        moment.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture);
}
