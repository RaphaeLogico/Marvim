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
    [$"{TelegramOptions.Section}:{nameof(TelegramOptions.MiniAppUrl)}"] = Environment.GetEnvironmentVariable("TELEGRAM_MINIAPP_URL"),
    [$"{VaultOptions.Section}:{nameof(VaultOptions.Path)}"] = Environment.GetEnvironmentVariable("OBSIDIAN_VAULT_PATH"),
};
builder.Configuration.AddInMemoryCollection(envMapping.Where(kv => !string.IsNullOrWhiteSpace(kv.Value)));

var failures = StartupConfigurationCheck.Validate(builder.Configuration);
if (failures.Count > 0)
{
    Console.OutputEncoding = System.Text.Encoding.UTF8;
    Console.Error.WriteLine("Configuração inválida, o Marvim não vai iniciar:");
    foreach (var failure in failures)
        Console.Error.WriteLine($"  - {failure}");
    return 1;
}

builder.Services.Configure<TelegramOptions>(builder.Configuration.GetSection(TelegramOptions.Section));
builder.Services.Configure<VaultOptions>(builder.Configuration.GetSection(VaultOptions.Section));

// O Long Polling segura cada busca até 30s; se o Telegram não responder 15s depois disso a conexão morreu (rede caiu, PC voltou
// do repouso) e é melhor desistir e abrir outra do que esperar os 100s do padrão do HttpClient.
builder.Services.AddSingleton<ITelegramBotClient>(sp =>
    new TelegramBotClient(
        sp.GetRequiredService<IOptions<TelegramOptions>>().Value.BotToken,
        new HttpClient(new SocketsHttpHandler { ConnectTimeout = TimeSpan.FromSeconds(10) })
        {
            Timeout = TelegramPollingWorker.LongPollingTimeout + TimeSpan.FromSeconds(15),
        }));

builder.Services.AddSingleton(TimeProvider.System);

builder.Services.AddSingleton(sp => new LembreteStore(
    sp.GetRequiredService<IOptions<VaultOptions>>().Value.Path,
    sp.GetRequiredService<ILogger<LembreteStore>>()));

builder.Services.AddSingleton(sp => new TelegramUpdateHandler(
    sp.GetRequiredService<IOptions<TelegramOptions>>().Value.AllowedUserId,
    sp.GetRequiredService<IOptions<VaultOptions>>().Value.Path,
    sp.GetRequiredService<ILogger<TelegramUpdateHandler>>(),
    sp.GetRequiredService<LembreteStore>(),
    sp.GetRequiredService<IArquivosDoTelegram>(),
    sp.GetRequiredService<TimeProvider>(),
    miniAppUrl: sp.GetRequiredService<IOptions<TelegramOptions>>().Value.MiniAppUrl));

builder.Services.AddSingleton<IArquivosDoTelegram>(sp => new TelegramArquivos(sp.GetRequiredService<ITelegramBotClient>()));

builder.Services.AddSingleton<IEnvioDeLembrete>(sp => new TelegramEnvioDeLembrete(
    sp.GetRequiredService<ITelegramBotClient>(),
    sp.GetRequiredService<IOptions<TelegramOptions>>().Value.AllowedUserId));

builder.Services.AddSingleton<DisparoDeLembretes>();

builder.Services.AddHostedService<MenuDeComandosWorker>();
builder.Services.AddHostedService<TelegramPollingWorker>();
builder.Services.AddHostedService<LembretesWorker>();

builder.Build().Run();
return 0;
