namespace MarvimAssistant.Tests;

/// <summary>
/// Um teste que chama a API de IA de verdade (paga). Fica pulado em qualquer rodada normal; só roda com <c>MARVIM_TESTES_COM_IA=1</c>
/// e <c>LLM_API_KEY</c> no ambiente. Ter só a chave não basta, de propósito: a suite nunca gasta API por acidente.
/// </summary>
public sealed class FactComIAAttribute : FactAttribute
{
    public const string OptIn = "MARVIM_TESTES_COM_IA";

    public FactComIAAttribute()
    {
        if (Environment.GetEnvironmentVariable(OptIn) != "1")
            Skip = $"Chama a IA de verdade (paga). Defina {OptIn}=1 e LLM_API_KEY para rodar.";
        else if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("LLM_API_KEY")) && string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("OPENAI_API_KEY")))
            Skip = "Falta LLM_API_KEY no ambiente.";
    }
}
