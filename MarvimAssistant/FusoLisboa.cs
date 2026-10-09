using System.Globalization;

namespace MarvimAssistant;

/// <summary>O fuso oficial do Marvim (<c>Europe/Lisbon</c>, com horário de verão), compartilhado por tudo que formata ou calcula horas.</summary>
public static class FusoLisboa
{
    public static TimeZoneInfo Zone { get; } = TimeZoneInfo.FindSystemTimeZoneById("Europe/Lisbon");

    public static DateTimeOffset ToLisbon(DateTimeOffset moment) => TimeZoneInfo.ConvertTime(moment, Zone);

    public static DateTimeOffset ToLisbon(DateTime utc) =>
        ToLisbon(new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)));

    /// <summary>A hora de parede de Lisboa (data e hora do relógio local) como um instante, com o offset daquele dia.</summary>
    public static DateTimeOffset At(DateOnly date, TimeOnly time)
    {
        var wallClock = date.ToDateTime(time, DateTimeKind.Unspecified);
        return new DateTimeOffset(wallClock, Zone.GetUtcOffset(wallClock));
    }

    /// <summary>ISO 8601 com offset, como o Obsidian e o Dataview leem: <c>2026-10-08T14:32:05+01:00</c>.</summary>
    public static string Iso(DateTimeOffset moment) =>
        moment.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture);
}
