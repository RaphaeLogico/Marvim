namespace MarvimAssistant;

public sealed class TelegramOptions
{
    public const string Section = "Telegram";

    public string BotToken { get; set; } = "";
    public long AllowedUserId { get; set; }

    /// <summary>
    /// Onde está publicada a página do seletor de data e hora (Mini App), em HTTPS. Opcional: sem ela o bot não oferece
    /// o seletor e funciona só com os atalhos de horário.
    /// </summary>
    public string? MiniAppUrl { get; set; }
}
