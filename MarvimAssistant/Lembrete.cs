namespace MarvimAssistant;

/// <summary>Em que ponto da vida o Lembrete está. No arquivo, o estado é escrito pelo <see cref="LembreteStatusText"/>.</summary>
public enum LembreteStatus
{
    AguardandoHorario,
    Pendente,
    Enviado,
    Cancelado,
    Falhou,
}

/// <summary>Um Lembrete como está gravado no Vault: o <paramref name="Path"/> é o arquivo, que é a fonte da verdade.</summary>
public sealed record Lembrete(
    int MessageId, LembreteStatus Status, DateTimeOffset? RemindAt, string Path, string Texto,
    int Tentativas = 0, DateTimeOffset? ProximaTentativa = null)
{
    /// <summary>Está na hora de enviar: pendente, com o horário chegado e fora de um recuo por falha anterior.</summary>
    public bool IsDue(DateTimeOffset now) =>
        Status == LembreteStatus.Pendente
        && RemindAt is { } remindAt && remindAt <= now
        && (ProximaTentativa is not { } next || next <= now);
}

/// <summary>Como cada <see cref="LembreteStatus"/> aparece no <c>status:</c> do frontmatter.</summary>
public static class LembreteStatusText
{
    private static readonly (LembreteStatus Status, string Text)[] Names =
    [
        (LembreteStatus.AguardandoHorario, "aguardando_horario"),
        (LembreteStatus.Pendente, "pendente"),
        (LembreteStatus.Enviado, "enviado"),
        (LembreteStatus.Cancelado, "cancelado"),
        (LembreteStatus.Falhou, "falhou"),
    ];

    public static string ToText(this LembreteStatus status) => Names.Single(n => n.Status == status).Text;

    public static bool TryParse(string? text, out LembreteStatus status)
    {
        foreach (var name in Names)
        {
            if (name.Text == text)
            {
                status = name.Status;
                return true;
            }
        }

        status = default;
        return false;
    }
}
