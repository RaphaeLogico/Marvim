using Microsoft.Extensions.Configuration;

namespace MarvimAssistant;

/// <summary>
/// Valida a configuração inteira antes de o host subir e devolve todas as falhas de uma vez,
/// para que o usuário corrija tudo numa só rodada.
/// </summary>
public static class StartupConfigurationCheck
{
    public static IReadOnlyList<string> Validate(IConfiguration configuration)
    {
        TelegramOptions telegram;
        VaultOptions vault;
        LlmOptions llm;
        try
        {
            telegram = configuration.GetSection(TelegramOptions.Section).Get<TelegramOptions>() ?? new();
            vault = configuration.GetSection(VaultOptions.Section).Get<VaultOptions>() ?? new();
            llm = (configuration.GetSection(LlmOptions.Section).Get<LlmOptions>() ?? new()).ComPadroes();
        }
        catch (InvalidOperationException ex)
        {
            // Valor que nem converte para o tipo esperado, como um user_id que não é número.
            return [$"TELEGRAM_ALLOWED_USER_ID (ou outro valor) é inválido: {ex.Message}"];
        }

        return
        [
            .. new TelegramOptionsValidator().Validate(null, telegram).Failures ?? [],
            .. new VaultOptionsValidator().Validate(null, vault).Failures ?? [],
            .. new LlmOptionsValidator().Validate(null, llm).Failures ?? [],
        ];
    }
}
