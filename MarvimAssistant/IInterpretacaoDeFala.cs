namespace MarvimAssistant;

/// <summary>O que o usuário quis dizer numa fala: anotar compras, agendar um Lembrete ou guardar uma Nota.</summary>
public enum AcaoDaFala
{
    Compras,
    Lembrete,
    Nota,
}

/// <summary>Quando, dentro do dia, o usuário disse que quer ser lembrado, se não disse a hora.</summary>
public enum PeriodoDoDia
{
    Manha,
    Tarde,
    Noite,
}

/// <summary>
/// A fala já interpretada, validada e sem JSON: a ação e só os campos dela. Para <see cref="AcaoDaFala.Compras"/>, os
/// <see cref="Itens"/> e a <see cref="Lista"/>; para <see cref="AcaoDaFala.Nota"/>, o <see cref="Texto"/>; para
/// <see cref="AcaoDaFala.Lembrete"/>, o <see cref="Texto"/> e o horário falado (<see cref="Quando"/> e <see cref="Periodo"/>), que o
/// <c>HorarioFalado</c> resolve.
/// </summary>
/// <param name="Quando">A data e/ou hora falada, de parede e sem fuso, como a IA a entendeu: <c>2026-10-14T10:00</c>, <c>2026-10-14</c> ou <c>10:00</c>.</param>
public sealed record Intencao(
    AcaoDaFala Acao,
    IReadOnlyList<string> Itens,
    TipoDeLista Lista,
    string? Texto,
    string? Quando = null,
    PeriodoDoDia? Periodo = null);

/// <summary>
/// Como o bot entende o que foi falado (já transcrito). A porta esconde a IA de texto: nos testes é uma Intenção pronta. Lança exceção
/// se não conseguiu (rede, timeout, <see cref="RespostaDaIAInvalidaException"/>, <see cref="IANaoConfiguradaException"/>).
/// </summary>
public interface IInterpretacaoDeFala
{
    /// <param name="fala">A transcrição (ou o texto da correção do usuário).</param>
    /// <param name="falaAnterior">A transcrição que a prévia anterior interpretou, quando esta fala a corrige; senão null.</param>
    /// <param name="agoraEmLisboa">O instante de agora no fuso do usuário, para a IA resolver "amanhã" e "daqui a 2 horas".</param>
    Task<Intencao> InterpretarAsync(string fala, string? falaAnterior, DateTimeOffset agoraEmLisboa, CancellationToken ct);
}
