using System.Globalization;
using System.Text.RegularExpressions;

namespace MarvimAssistant;

/// <summary>O horário que uma fala resolveu: o instante do Lembrete, ou o motivo de não haver um.</summary>
public sealed record HorarioResolvido(DateTimeOffset? Horario, string? Motivo)
{
    public bool Ok => Horario is not null;
}

/// <summary>
/// Transforma o horário que a IA entendeu de uma fala (<c>quando</c> e <c>periodo</c> da <see cref="Intencao"/>) no instante do Lembrete.
/// A IA só devolve a hora de parede, sem fuso; toda a regra mora aqui, onde dá para testar sem IA: manhã, tarde e noite valem 9h, 15h e
/// 20h; só a hora (ou só o período) é hoje se ainda não passou, senão amanhã; só o dia, ou nada, não é um horário. Um Lembrete por voz
/// nunca fica sem horário: sem um, nada é gravado.
/// </summary>
public static partial class HorarioFalado
{
    public const int HoraDaManha = 9;
    public const int HoraDaTarde = 15;
    public const int HoraDaNoite = 20;

    public const string SemHorario = "não identifiquei quando te lembrar";
    public const string JaPassou = "esse horário já passou";
    public const string NaoExiste = "esse horário não existe por causa da mudança de hora";

    /// <param name="quando">Data e hora (<c>2026-10-14T10:00</c>), só a data (<c>2026-10-14</c>) ou só a hora (<c>10:00</c>), sem fuso.</param>
    /// <param name="periodo">Manhã, tarde ou noite, quando a fala não disse a hora.</param>
    /// <param name="agoraEmLisboa">Agora. Em qualquer offset: é convertido para Lisboa.</param>
    public static HorarioResolvido Resolver(string? quando, PeriodoDoDia? periodo, DateTimeOffset agoraEmLisboa)
    {
        var now = FusoLisboa.ToLisbon(agoraEmLisboa);
        ParseQuando(quando, out var date, out var time);
        var hora = time ?? (periodo is { } p ? HoraDoPeriodo(p) : (TimeOnly?)null);
        if (hora is null)
            return new HorarioResolvido(null, SemHorario);

        if (date is { } day)
        {
            if (!FusoLisboa.TryAtWallClock(day.ToDateTime(hora.Value), out var explicito))
                return new HorarioResolvido(null, NaoExiste);

            return explicito > now ? new HorarioResolvido(explicito, null) : new HorarioResolvido(null, JaPassou);
        }

        // Sem o dia: hoje, se a hora ainda vem; senão amanhã.
        var today = DateOnly.FromDateTime(now.DateTime);
        if (!FusoLisboa.TryAtWallClock(today.ToDateTime(hora.Value), out var hoje))
            return new HorarioResolvido(null, NaoExiste);

        if (hoje > now)
            return new HorarioResolvido(hoje, null);

        return FusoLisboa.TryAtWallClock(today.AddDays(1).ToDateTime(hora.Value), out var amanha)
            ? new HorarioResolvido(amanha, null)
            : new HorarioResolvido(null, NaoExiste);
    }

    private static TimeOnly HoraDoPeriodo(PeriodoDoDia periodo) => periodo switch
    {
        PeriodoDoDia.Manha => new TimeOnly(HoraDaManha, 0),
        PeriodoDoDia.Tarde => new TimeOnly(HoraDaTarde, 0),
        _ => new TimeOnly(HoraDaNoite, 0),
    };

    /// <summary>Lê o <c>quando</c> da IA. Um formato que não é nenhum dos três (ou com números impossíveis) não vira nada; um sufixo de fuso que a IA ponha é ignorado.</summary>
    private static void ParseQuando(string? quando, out DateOnly? date, out TimeOnly? time)
    {
        date = null;
        time = null;
        if (quando is null || Quando().Match(quando.Trim()) is not { Success: true } match)
            return;

        var datePart = match.Groups["data"];
        var hour = match.Groups["hora"];
        if (datePart.Success)
        {
            if (!DateOnly.TryParseExact(datePart.Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate))
                return; // uma data impossível invalida tudo, nem a hora é aproveitada

            date = parsedDate;
        }

        if (hour.Success)
        {
            if (!int.TryParse(hour.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var h)
                || !int.TryParse(match.Groups["minuto"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var m)
                || h > 23 || m > 59)
            {
                date = null; // uma hora impossível invalida tudo
                return;
            }

            time = new TimeOnly(h, m);
        }
    }

    [GeneratedRegex(@"^(?:(?<data>\d{4}-\d{2}-\d{2})(?:[T ](?<hora>\d{1,2}):(?<minuto>\d{2})(?::\d{2})?)?|(?<hora>\d{1,2}):(?<minuto>\d{2})(?::\d{2})?)\s*(?:Z|[+-]\d{2}(?::?\d{2})?)?$", RegexOptions.IgnoreCase)]
    private static partial Regex Quando();
}
