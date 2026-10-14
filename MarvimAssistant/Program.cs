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
    // LLM_API_KEY é a chave do provedor; OPENAI_API_KEY continua valendo (e, sem LLM_PROVEDOR, escolhe a OpenAI). O padrão é o Gemini.
    [$"{LlmOptions.Section}:{nameof(LlmOptions.ApiKey)}"] = Environment.GetEnvironmentVariable("LLM_API_KEY") is { Length: > 0 } llmKey
        ? llmKey
        : Environment.GetEnvironmentVariable("OPENAI_API_KEY"),
    [$"{LlmOptions.Section}:{nameof(LlmOptions.Provedor)}"] = Environment.GetEnvironmentVariable("LLM_PROVEDOR") is { Length: > 0 } provedor
        ? provedor
        : Environment.GetEnvironmentVariable("LLM_API_KEY") is { Length: > 0 } ? LlmOptions.Gemini
        : Environment.GetEnvironmentVariable("OPENAI_API_KEY") is { Length: > 0 } ? LlmOptions.OpenAI : null,
    [$"{LlmOptions.Section}:{nameof(LlmOptions.ModeloVisao)}"] = Environment.GetEnvironmentVariable("LLM_MODELO_VISAO"),
    [$"{LlmOptions.Section}:{nameof(LlmOptions.ModeloTexto)}"] = Environment.GetEnvironmentVariable("LLM_MODELO_TEXTO"),
    [$"{LlmOptions.Section}:{nameof(LlmOptions.ModeloTranscricao)}"] = Environment.GetEnvironmentVariable("LLM_MODELO_TRANSCRICAO"),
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

// A IA (leitura de Recibos, transcrição de voz) é opcional: sem LLM_API_KEY o Marvim sobe e esses recursos avisam que não estão configurados.
builder.Services.AddIA((builder.Configuration.GetSection(LlmOptions.Section).Get<LlmOptions>() ?? new()).ComPadroes());

builder.Services.AddSingleton<IIndicadorDeDigitacao>(sp => new TelegramIndicadorDeDigitacao(
    sp.GetRequiredService<ITelegramBotClient>(),
    sp.GetRequiredService<IOptions<TelegramOptions>>().Value.AllowedUserId,
    sp.GetRequiredService<ILogger<TelegramIndicadorDeDigitacao>>()));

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
    miniAppUrl: sp.GetRequiredService<IOptions<TelegramOptions>>().Value.MiniAppUrl,
    leitor: sp.GetRequiredService<ILeitorDeRecibos>(),
    digitacao: sp.GetRequiredService<IIndicadorDeDigitacao>(),
    transcricao: sp.GetRequiredService<ITranscricaoDeAudio>(),
    interpretacao: sp.GetRequiredService<IInterpretacaoDeFala>()));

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
