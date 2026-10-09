namespace MarvimAssistant;

/// <summary>O fuso oficial do Marvim (<c>Europe/Lisbon</c>, com horário de verão), compartilhado por tudo que formata ou calcula horas.</summary>
public static class FusoLisboa
{
    public static TimeZoneInfo Zone { get; } = TimeZoneInfo.FindSystemTimeZoneById("Europe/Lisbon");
}
