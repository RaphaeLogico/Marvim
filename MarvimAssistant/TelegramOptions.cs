namespace MarvimAssistant;

public sealed class TelegramOptions
{
    public const string Section = "Telegram";

    public string BotToken { get; set; } = "";
    public long AllowedUserId { get; set; }
}
