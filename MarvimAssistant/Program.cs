using MarvimAssistant;
using Microsoft.Extensions.Options;
using Telegram.Bot;

// Lê o .env (procurando a partir da pasta atual para cima) e traduz as variáveis para a configuração.
DotNetEnv.Env.TraversePath().NoClobber().Load();

var builder = Host.CreateApplicationBuilder(args);

var envMapping = new Dictionary<string, string?>
{
    [$"{TelegramOptions.Section}:{nameof(TelegramOptions.BotToken)}"] = Environment.GetEnvironmentVariable("TELEGRAM_BOT_TOKEN"),
    [$"{TelegramOptions.Section}:{nameof(TelegramOptions.AllowedUserId)}"] = Environment.GetEnvironmentVariable("TELEGRAM_ALLOWED_USER_ID"),
    [$"{VaultOptions.Section}:{nameof(VaultOptions.Path)}"] = Environment.GetEnvironmentVariable("OBSIDIAN_VAULT_PATH"),
};
builder.Configuration.AddInMemoryCollection(envMapping.Where(kv => !string.IsNullOrWhiteSpace(kv.Value)));

builder.Services.Configure<TelegramOptions>(builder.Configuration.GetSection(TelegramOptions.Section));
builder.Services.Configure<VaultOptions>(builder.Configuration.GetSection(VaultOptions.Section));

builder.Services.AddSingleton<ITelegramBotClient>(sp =>
    new TelegramBotClient(sp.GetRequiredService<IOptions<TelegramOptions>>().Value.BotToken));

builder.Services.AddSingleton(sp => new TelegramUpdateHandler(
    sp.GetRequiredService<IOptions<TelegramOptions>>().Value.AllowedUserId,
    sp.GetRequiredService<IOptions<VaultOptions>>().Value.Path,
    sp.GetRequiredService<ILogger<TelegramUpdateHandler>>()));

builder.Services.AddHostedService<TelegramPollingWorker>();

builder.Build().Run();
