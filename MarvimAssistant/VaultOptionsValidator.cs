using Microsoft.Extensions.Options;

namespace MarvimAssistant;

public sealed class VaultOptionsValidator : IValidateOptions<VaultOptions>
{
    public ValidateOptionsResult Validate(string? name, VaultOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.Path))
            return ValidateOptionsResult.Fail("Falta o caminho do Vault. Defina OBSIDIAN_VAULT_PATH no .env (ou Vault:Path no appsettings).");

        if (!Directory.Exists(options.Path))
            return ValidateOptionsResult.Fail($"O Vault não existe: {options.Path}. Confira OBSIDIAN_VAULT_PATH; o Marvim não cria a pasta do Vault, só a inbox dentro dela.");

        return ValidateOptionsResult.Success;
    }
}
