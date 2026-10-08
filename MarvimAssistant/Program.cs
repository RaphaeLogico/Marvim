using MarvimAssistant;
using Microsoft.Extensions.Options;
using Telegram.Bot;

var builder = Host.CreateApplicationBuilder(args);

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
