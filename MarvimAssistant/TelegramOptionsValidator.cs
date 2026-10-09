using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;

namespace MarvimAssistant;

public sealed partial class TelegramOptionsValidator : IValidateOptions<TelegramOptions>
{
    public ValidateOptionsResult Validate(string? name, TelegramOptions options)
    {
        var failures = new List<string>();

        if (string.IsNullOrWhiteSpace(options.BotToken))
            failures.Add("Falta o token do bot. Defina TELEGRAM_BOT_TOKEN no .env (ou Telegram:BotToken nos user-secrets).");
        else if (!BotTokenFormat().IsMatch(options.BotToken))
            failures.Add("TELEGRAM_BOT_TOKEN está fora do formato esperado (números:letras, sem aspas nem espaços, ex.: 123456:ABC-def).");

        if (options.AllowedUserId <= 0)
            failures.Add("Falta o seu user_id do Telegram, ou ele não é um número válido. Defina TELEGRAM_ALLOWED_USER_ID no .env (ou Telegram:AllowedUserId nos user-secrets).");

        if (!string.IsNullOrWhiteSpace(options.MiniAppUrl) && !IsHttpsUrl(options.MiniAppUrl))
            failures.Add($"TELEGRAM_MINIAPP_URL deve ser uma URL https completa, ex.: https://seu-usuario.github.io/marvim-miniapp/ (recebido: {options.MiniAppUrl}). Corrija-a no .env (ou Telegram:MiniAppUrl nos user-secrets), ou deixe em branco para o bot funcionar sem o seletor.");

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    /// <summary>O Telegram só abre Mini App em HTTPS, e o botão precisa de uma URL absoluta.</summary>
    private static bool IsHttpsUrl(string url) =>
        !url.Any(char.IsWhiteSpace) && Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps && uri.Host.Length > 0 && uri.Fragment.Length == 0;

    [GeneratedRegex(@"^\d+:[A-Za-z0-9_-]+$")]
    private static partial Regex BotTokenFormat();
}
