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
    private readonly FakeInterpretacaoDeFala _interpretacao = new();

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
    private async Task<IReadOnlyList<object>> RunAsync(Func<object, Exception?>? failure, params Update[] updates) =>
        (await RunWithLogAsync(failure, updatesFailures: [], updates)).Requests;

    /// <summary>
    /// Roda o worker até ele entregar os updates dados, com as buscas de updates lançando antes as falhas dadas (uma por busca),
    /// e devolve o que ele registrou no log e o que pediu ao Telegram.
    /// </summary>
    private async Task<(IReadOnlyList<(LogLevel Level, Exception? Exception, string Message)> Log, IReadOnlyList<object> Requests)> RunWithLogAsync(
        Func<object, Exception?>? failure, Exception[] updatesFailures, params Update[] updates)
    {
        var (client, fake) = FakeTelegramBot.Create(updates);
        fake.Failure = failure;
        foreach (var updatesFailure in updatesFailures)
            fake.UpdatesFailures.Enqueue(updatesFailure);
        var handler = new TelegramUpdateHandler(
            UserId, _vault, NullLogger<TelegramUpdateHandler>.Instance, new LembreteStore(_vault, NullLogger.Instance), new FakeArquivos(),
            new FakeTimeProvider(new DateTimeOffset(2026, 10, 8, 13, 32, 5, TimeSpan.Zero)), TimeSpan.Zero, interpretacao: _interpretacao);
        var logger = new CapturingLogger<TelegramPollingWorker>();
        var worker = new TelegramPollingWorker(client, handler, logger, retryDelay: TimeSpan.Zero);

        await worker.StartAsync(CancellationToken.None);
        Assert.True(await Task.Run(() => fake.Shutdown.Token.WaitHandle.WaitOne(TimeSpan.FromSeconds(10))), "O worker não terminou de entregar os updates");
        await worker.StopAsync(CancellationToken.None);
        return (logger.Entries, fake.Requests);
    }

    /// <summary>O que o Telegram.Bot lança quando o HttpClient desiste de esperar a resposta (a conexão morreu).</summary>
    private static RequestException Timeout() =>
        new("Bot API Request timed out", new TaskCanceledException("The request was canceled due to the configured HttpClient.Timeout of 45 seconds elapsing."));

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

    [Fact]
    public async Task Sem_resposta_do_Telegram_o_worker_tenta_de_novo_e_entrega_o_update()
    {
        var (_, requests) = await RunWithLogAsync(null, [Timeout(), Timeout()], Text("/lembrete"));

        Assert.Equal("⏰ O que devo lembrar?", Assert.IsType<SendMessageRequest>(Assert.Single(requests)).Text);
    }

    [Fact]
    public async Task Sem_resposta_do_Telegram_cada_tentativa_vira_um_aviso_de_uma_linha_com_o_motivo()
    {
        var (log, _) = await RunWithLogAsync(null, [Timeout(), Timeout()], Text("/lembrete"));

        Assert.Equal(2, log.Count);
        Assert.All(log, entry =>
        {
            Assert.Equal(LogLevel.Warning, entry.Level);
            Assert.Null(entry.Exception);
            Assert.Contains("HttpClient.Timeout of 45 seconds", entry.Message);
        });
    }

    [Fact]
    public async Task Rede_que_recusa_a_conexao_tambem_vira_aviso_com_o_motivo()
    {
        var dns = new RequestException("Bot API Service Failure", new HttpRequestException("No such host is known. (api.telegram.org:443)"));

        var (log, _) = await RunWithLogAsync(null, [dns], Text("/lembrete"));

        var entry = Assert.Single(log);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Contains("No such host is known", entry.Message);
    }

    [Fact]
    public async Task Resposta_recusada_pelo_Telegram_na_busca_continua_sendo_erro_com_a_excecao()
    {
        var (log, _) = await RunWithLogAsync(null, [new ApiRequestException("Unauthorized", 401)], Text("/lembrete"));

        var entry = Assert.Single(log);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.IsType<ApiRequestException>(entry.Exception);
    }

    [Fact]
    public async Task Resposta_ilegivel_do_Telegram_na_busca_continua_sendo_erro_com_a_excecao()
    {
        var invalid = new RequestException("Required properties are missing", new System.Text.Json.JsonException("JSON inválido"));

        var (log, _) = await RunWithLogAsync(null, [invalid], Text("/lembrete"));

        var entry = Assert.Single(log);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Same(invalid, entry.Exception);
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

    // ----- Correção de uma prévia de voz: o bot edita a mensagem antiga -----

    private static Update CorrectionOfVoicePreview()
    {
        var preview = VozMensagens.Previa("tenho uma ideia", VozMensagens.AcaoDeNota("Ideia", []), interpretacaoFalhou: false, 3);
        var update = Text("e acrescenta a data");
        update.Message!.ReplyToMessage = new Message
        {
            Id = 99,
            Date = new DateTime(2026, 10, 8, 13, 31, 0, DateTimeKind.Utc),
            Text = preview.Texto,
            ReplyMarkup = preview.Teclado,
            From = new User { Id = 777, IsBot = true, FirstName = "Marvim" },
            Chat = new Chat { Id = UserId, Type = ChatType.Private },
        };
        return update;
    }

    [Fact]
    public async Task Corrigir_uma_previa_de_voz_edita_a_previa_antiga_antes_de_enviar_a_nova()
    {
        _interpretacao.Intencao = new Intencao(AcaoDaFala.Nota, [], TipoDeLista.Semana, "Ideia com data");

        var requests = await RunAsync(null, CorrectionOfVoicePreview());

        Assert.Collection(
            requests,
            first =>
            {
                var edit = Assert.IsType<EditMessageTextRequest>(first);
                Assert.Equal(UserId, edit.ChatId.Identifier);
                Assert.Equal(99, edit.MessageId);
                Assert.Equal("↩️ Corrigido abaixo", edit.Text);
                Assert.Null(edit.ReplyMarkup);
            },
            second =>
            {
                var send = Assert.IsType<SendMessageRequest>(second);
                Assert.Equal(7, send.ReplyParameters!.MessageId);
                Assert.StartsWith("🎙️ \"tenho uma ideia ➜ e acrescenta a data\"", send.Text);
                Assert.IsType<InlineKeyboardMarkup>(send.ReplyMarkup);
            });
    }

    [Fact]
    public async Task Falha_ao_editar_a_previa_antiga_nao_impede_a_nova_previa_e_vai_para_o_log()
    {
        _interpretacao.Intencao = new Intencao(AcaoDaFala.Nota, [], TipoDeLista.Semana, "Ideia com data");

        var (log, requests) = await RunWithLogAsync(
            request => request is EditMessageTextRequest ? new ApiRequestException("Bad Request: message can't be edited", 400) : null,
            updatesFailures: [],
            CorrectionOfVoicePreview());

        Assert.Collection(
            requests,
            first => Assert.IsType<EditMessageTextRequest>(first),
            second => Assert.IsType<SendMessageRequest>(second));
        Assert.Contains(log, entry => entry.Level == LogLevel.Warning && entry.Message.Contains("99"));
    }
}
