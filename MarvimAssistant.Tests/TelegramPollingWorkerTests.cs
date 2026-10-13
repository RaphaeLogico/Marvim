using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Requests;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;

namespace MarvimAssistant.Tests;

/// <summary>
/// O worker de ponta a ponta, com o handler de verdade, um Vault temporário e um cliente falso do Telegram: o que ele envia,
/// edita e responde, e em que ordem, a cada update.
/// </summary>
public sealed class TelegramPollingWorkerTests : IDisposable
{
    private const long UserId = 42;

    private readonly string _vault = Path.Combine(Path.GetTempPath(), "marvim-worker-" + Guid.NewGuid().ToString("N"));

    public TelegramPollingWorkerTests() => Directory.CreateDirectory(_vault);

    public void Dispose()
    {
        if (Directory.Exists(_vault))
            Directory.Delete(_vault, recursive: true);
    }

    private static Message ListMessage() => new()
    {
        Id = 55,
        Date = new DateTime(2026, 10, 8, 13, 30, 0, DateTimeKind.Utc),
        Text = "🛒 Lista da Semana",
        From = new User { Id = 777, IsBot = true, FirstName = "Marvim" },
        Chat = new Chat { Id = UserId, Type = ChatType.Private },
    };

    private static Update Tap(string data, Message? message) => new()
    {
        Id = 5,
        CallbackQuery = new CallbackQuery
        {
            Id = "cb-1",
            Data = data,
            From = new User { Id = UserId, FirstName = "Rapha" },
            ChatInstance = "ci",
            Message = message,
        },
    };

    private static Update Text(string text) => new()
    {
        Id = 6,
        Message = new Message
        {
            Id = 7,
            Date = new DateTime(2026, 10, 8, 13, 32, 5, DateTimeKind.Utc),
            Text = text,
            From = new User { Id = UserId, FirstName = "Rapha" },
            Chat = new Chat { Id = UserId, Type = ChatType.Private },
        },
    };

    /// <summary>Roda o worker até ele entregar os updates dados, e devolve o que ele pediu ao Telegram, na ordem.</summary>
    private async Task<IReadOnlyList<object>> RunAsync(Func<object, Exception?>? failure, params Update[] updates)
    {
        var (client, fake) = FakeTelegramBot.Create(updates);
        fake.Failure = failure;
        var handler = new TelegramUpdateHandler(
            UserId, _vault, NullLogger<TelegramUpdateHandler>.Instance, new LembreteStore(_vault, NullLogger.Instance), new FakeArquivos(),
            new FakeTimeProvider(new DateTimeOffset(2026, 10, 8, 13, 32, 5, TimeSpan.Zero)), TimeSpan.Zero);
        var worker = new TelegramPollingWorker(client, handler, NullLogger<TelegramPollingWorker>.Instance);

        await worker.StartAsync(CancellationToken.None);
        Assert.True(await Task.Run(() => fake.Shutdown.Token.WaitHandle.WaitOne(TimeSpan.FromSeconds(10))), "O worker não terminou de entregar os updates");
        await worker.StopAsync(CancellationToken.None);
        return fake.Requests;
    }

    private void WriteList(string content)
    {
        var folder = Directory.CreateDirectory(Path.Combine(_vault, "Compras")).FullName;
        File.WriteAllText(Path.Combine(folder, "Compras da Semana 2026-10-08.md"), content);
    }

    private const string OneItemList = "---\ntipo: semana\nstatus: ativa\ncriada_em: 2026-10-08T14:32:05+01:00\n---\n\n- [ ] arroz\n";
    private const string ArrozButton = "cmp:t:s1791466325:0:b4441a9b";

    [Fact]
    public async Task Tocar_em_Adicionar_envia_a_pergunta_como_resposta_a_mensagem_da_lista_e_depois_responde_ao_toque()
    {
        var requests = await RunAsync(null, Tap("cmp:a:s", ListMessage()));

        Assert.Collection(
            requests,
            first =>
            {
                var send = Assert.IsType<SendMessageRequest>(first);
                Assert.Equal(UserId, send.ChatId.Identifier);
                Assert.Equal("🛒 O que anoto na lista da Semana?", send.Text);
                Assert.Equal(55, send.ReplyParameters!.MessageId);
                var force = Assert.IsType<ForceReplyMarkup>(send.ReplyMarkup);
                Assert.Equal("arroz, feijão", force.InputFieldPlaceholder);
            },
            second => Assert.Equal("cb-1", Assert.IsType<AnswerCallbackQueryRequest>(second).CallbackQueryId));
    }

    [Fact]
    public async Task Toque_numa_mensagem_que_nao_existe_mais_descarta_o_envio_mas_responde_ao_toque()
    {
        var requests = await RunAsync(null, Tap("cmp:a:s", message: null));

        Assert.Equal("cb-1", Assert.IsType<AnswerCallbackQueryRequest>(Assert.Single(requests)).CallbackQueryId);
    }

    [Fact]
    public async Task Comando_em_mensagem_continua_respondendo_a_mensagem_que_chegou()
    {
        var requests = await RunAsync(null, Text("/lembrete"));

        var send = Assert.IsType<SendMessageRequest>(Assert.Single(requests));
        Assert.Equal(UserId, send.ChatId.Identifier);
        Assert.Equal("⏰ O que devo lembrar?", send.Text);
        Assert.Equal(7, send.ReplyParameters!.MessageId);
    }

    [Fact]
    public async Task Edicao_que_nao_muda_nada_nao_impede_a_resposta_ao_toque()
    {
        WriteList(OneItemList);

        var requests = await RunAsync(
            request => request is EditMessageTextRequest ? new ApiRequestException("Bad Request: message is not modified", 400) : null,
            Tap(ArrozButton, ListMessage()));

        Assert.Collection(
            requests,
            first => Assert.IsType<EditMessageTextRequest>(first),
            second => Assert.Equal("cb-1", Assert.IsType<AnswerCallbackQueryRequest>(second).CallbackQueryId));
    }

    [Fact]
    public async Task Outra_falha_na_edicao_nao_e_engolida()
    {
        WriteList(OneItemList);

        var requests = await RunAsync(
            request => request is EditMessageTextRequest ? new ApiRequestException("Bad Request: chat not found", 400) : null,
            Tap(ArrozButton, ListMessage()));

        Assert.IsType<EditMessageTextRequest>(Assert.Single(requests));
    }

    /// <summary>Roda o worker com falhas na busca de updates e devolve o que ele registrou no log e o que enviou ao Telegram.</summary>
    private async Task<(IReadOnlyList<(LogLevel Level, Exception? Exception, string Message)> Log, IReadOnlyList<object> Requests)> RunComFalhasNaBuscaAsync(
        Exception[] failures, params Update[] updates)
    {
        var (client, fake) = FakeTelegramBot.Create(updates);
        foreach (var failure in failures)
            fake.UpdatesFailures.Enqueue(failure);
        var handler = new TelegramUpdateHandler(
            UserId, _vault, NullLogger<TelegramUpdateHandler>.Instance, new LembreteStore(_vault, NullLogger.Instance), new FakeArquivos(),
            new FakeTimeProvider(new DateTimeOffset(2026, 10, 8, 13, 32, 5, TimeSpan.Zero)), TimeSpan.Zero);
        var logger = new CapturingLogger();
        var worker = new TelegramPollingWorker(client, handler, logger, retryDelay: TimeSpan.Zero);

        await worker.StartAsync(CancellationToken.None);
        Assert.True(await Task.Run(() => fake.Shutdown.Token.WaitHandle.WaitOne(TimeSpan.FromSeconds(10))), "O worker não terminou de entregar os updates");
        await worker.StopAsync(CancellationToken.None);
        return (logger.Entries, fake.Requests);
    }

    [Fact]
    public async Task Sem_resposta_do_Telegram_o_worker_avisa_em_uma_linha_e_tenta_de_novo()
    {
        var timeout = new RequestException("Bot API Request timed out", new TaskCanceledException("HttpClient.Timeout"));

        var (log, requests) = await RunComFalhasNaBuscaAsync([timeout, timeout], Text("/lembrete"));

        // Voltou a buscar e entregou o update depois das duas falhas.
        Assert.IsType<SendMessageRequest>(Assert.Single(requests));
        Assert.All(log, entry =>
        {
            Assert.Equal(LogLevel.Warning, entry.Level);
            Assert.Null(entry.Exception);
            Assert.Contains("Bot API Request timed out", entry.Message);
        });
        Assert.Equal(2, log.Count);
    }

    [Fact]
    public async Task Falha_que_nao_e_de_rede_na_busca_continua_sendo_erro_com_a_excecao()
    {
        var (log, requests) = await RunComFalhasNaBuscaAsync([new ApiRequestException("Unauthorized", 401)], Text("/lembrete"));

        Assert.IsType<SendMessageRequest>(Assert.Single(requests));
        var entry = Assert.Single(log);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.IsType<ApiRequestException>(entry.Exception);
    }

    private sealed class CapturingLogger : ILogger<TelegramPollingWorker>
    {
        public List<(LogLevel Level, Exception? Exception, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, exception, formatter(state, exception)));
    }

    [Fact]
    public async Task Edicao_sai_antes_da_resposta_ao_toque()
    {
        WriteList(OneItemList);

        var requests = await RunAsync(null, Tap(ArrozButton, ListMessage()));

        Assert.Collection(
            requests,
            first => Assert.IsType<EditMessageTextRequest>(first),
            second => Assert.IsType<AnswerCallbackQueryRequest>(second));
    }
}
