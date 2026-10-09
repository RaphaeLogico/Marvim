using System.Globalization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace MarvimAssistant.Tests;

public sealed class DisparoDeLembretesTests : IDisposable
{
    private readonly string _vault;
    private readonly FakeTimeProvider _clock = new(DateTimeOffset.Parse("2026-10-08T13:00:00Z", CultureInfo.InvariantCulture)); // 14:00 em Lisboa
    private readonly FakeEnvio _envio = new();
    private readonly CapturingLogger _log = new();
    private readonly DisparoDeLembretes _disparo;

    public DisparoDeLembretesTests()
    {
        _vault = Path.Combine(Path.GetTempPath(), "marvim-vault-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_vault);
        _disparo = new DisparoDeLembretes(
            new LembreteStore(_vault, NullLogger.Instance), _envio, _clock, _log);
    }

    public void Dispose()
    {
        if (Directory.Exists(_vault))
            Directory.Delete(_vault, recursive: true);
    }

    private sealed class FakeEnvio : IEnvioDeLembrete
    {
        /// <summary>Cada tentativa de envio que chegou ao Telegram (inclusive as que ele recusou).</summary>
        public List<(int ReplyTo, string Text)> Sent { get; } = [];

        /// <summary>Roda antes de cada envio: pode lançar (falha inesperada) ou mexer no Vault (o usuário no Obsidian).</summary>
        public Action<int>? BeforeSend { get; set; }

        /// <summary>O que o Telegram respondeu; sem isto, o envio dá certo.</summary>
        public Func<int, ResultadoDoEnvio>? Result { get; set; }

        public Task<ResultadoDoEnvio> EnviarAsync(int replyToMessageId, string texto, CancellationToken ct)
        {
            BeforeSend?.Invoke(replyToMessageId);
            Sent.Add((replyToMessageId, texto));
            return Task.FromResult(Result?.Invoke(replyToMessageId) ?? new ResultadoDoEnvio.Enviado());
        }
    }

    private sealed class CapturingLogger : ILogger<DisparoDeLembretes>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, formatter(state, exception)));
    }

    private string LembretesFolder => Path.Combine(_vault, "Lembretes");

    /// <summary>Grava um Lembrete à mão, no formato do Marvim, como se o Obsidian o tivesse editado.</summary>
    private string WriteLembrete(
        int messageId, string status, string remindAt, string text = "Ligar pro banco", string? fileName = null,
        int tentativas = 0, string proximaTentativa = "")
    {
        Directory.CreateDirectory(LembretesFolder);
        var path = Path.Combine(LembretesFolder, (fileName ?? $"2026-10-08 1000 - lembrete {messageId}") + ".md");
        File.WriteAllText(path,
            $"---\ncreated: 2026-10-08T10:00:00+01:00\nsource: telegram\ntelegram_message_id: {messageId}\n" +
            $"status: {status}\nremind_at: {remindAt}\ntentativas: {tentativas}\nproxima_tentativa:{(proximaTentativa.Length > 0 ? " " : "")}{proximaTentativa}\n---\n\n{text}");
        return path;
    }

    private static string Property(string content, string name) =>
        content.Split('\n').Single(line => line.StartsWith(name + ":")).Split(':', 2)[1].Trim();

    private Task Tick() => _disparo.ExecutarAsync(CancellationToken.None);

    [Fact]
    public async Task Lembrete_vencido_e_enviado_como_resposta_a_mensagem_original_e_marcado_enviado()
    {
        var path = WriteLembrete(1234, "pendente", "2026-10-08T14:00:00+01:00");

        await Tick();

        Assert.Equal([(1234, "⏰ Ligar pro banco")], _envio.Sent);
        Assert.Equal(
            "---\ncreated: 2026-10-08T10:00:00+01:00\nsource: telegram\ntelegram_message_id: 1234\n" +
            "status: enviado\nremind_at: 2026-10-08T14:00:00+01:00\ntentativas: 0\nproxima_tentativa:\n---\n\nLigar pro banco",
            await File.ReadAllTextAsync(path));
    }

    [Fact]
    public async Task Lembrete_que_ainda_nao_venceu_nao_e_enviado()
    {
        var path = WriteLembrete(1234, "pendente", "2026-10-08T14:00:01+01:00");

        await Tick();

        Assert.Empty(_envio.Sent);
        Assert.Contains("\nstatus: pendente\n", await File.ReadAllTextAsync(path));
    }

    [Fact]
    public async Task Lembrete_enviado_nao_e_enviado_de_novo_no_tick_seguinte()
    {
        WriteLembrete(1234, "pendente", "2026-10-08T14:00:00+01:00");
        await Tick();

        _clock.Advance(TimeSpan.FromSeconds(30));
        await Tick();

        Assert.Single(_envio.Sent);
    }

    [Theory]
    [InlineData("aguardando_horario")]
    [InlineData("enviado")]
    [InlineData("cancelado")]
    [InlineData("falhou")]
    public async Task So_Lembrete_pendente_dispara(string status)
    {
        var path = WriteLembrete(1234, status, "2026-10-08T13:00:00+01:00");

        await Tick();

        Assert.Empty(_envio.Sent);
        Assert.Contains($"\nstatus: {status}\n", await File.ReadAllTextAsync(path));
    }

    [Theory]
    [InlineData("2026-10-08T13:59:00+01:00", "⏰ Ligar pro banco")] // 60 s de atraso: ainda é pontual
    [InlineData("2026-10-08T13:58:59+01:00", "⏰ Ligar pro banco · era para qui 08/10 às 13:58")] // 61 s de atraso
    [InlineData("2026-10-07T09:30:00+01:00", "⏰ Ligar pro banco · era para qua 07/10 às 09:30")] // venceu com o bot desligado
    public async Task Lembrete_atrasado_mais_de_um_minuto_diz_para_quando_era(string remindAt, string expectedText)
    {
        WriteLembrete(1234, "pendente", remindAt);

        await Tick();

        Assert.Equal([(1234, expectedText)], _envio.Sent);
    }

    [Fact]
    public async Task Lembretes_vencidos_saem_em_ordem_de_horario_e_nao_de_nome_de_arquivo()
    {
        WriteLembrete(1, "pendente", "2026-10-08T13:30:00+01:00", fileName: "a primeiro no alfabeto");
        WriteLembrete(2, "pendente", "2026-10-08T12:00:00+01:00", fileName: "b");
        WriteLembrete(3, "pendente", "2026-10-07T20:00:00+01:00", fileName: "c");

        await Tick();

        Assert.Equal([3, 2, 1], _envio.Sent.Select(s => s.ReplyTo));
    }

    [Fact]
    public async Task Horario_editado_no_Obsidian_vale_no_tick_seguinte()
    {
        var path = WriteLembrete(1234, "pendente", "2026-10-09T09:00:00+01:00");
        await Tick();
        Assert.Empty(_envio.Sent);

        await File.WriteAllTextAsync(path, (await File.ReadAllTextAsync(path)).Replace("2026-10-09T09:00:00", "2026-10-08T14:00:00"));
        await Tick();

        Assert.Single(_envio.Sent);
    }

    [Fact]
    public async Task Lembrete_cancelado_no_Obsidian_antes_do_horario_nao_dispara()
    {
        var path = WriteLembrete(1234, "pendente", "2026-10-08T14:30:00+01:00");
        await File.WriteAllTextAsync(path, (await File.ReadAllTextAsync(path)).Replace("status: pendente", "status: cancelado"));
        _clock.Advance(TimeSpan.FromHours(1));

        await Tick();

        Assert.Empty(_envio.Sent);
    }

    [Theory]
    [InlineData("2026-10-08T14:30", "2026-10-08T13:29:59Z")] // sem offset é hora de Lisboa (+01:00 em outubro), como o Obsidian grava
    [InlineData("2026-12-10T09:30", "2026-12-10T09:29:59Z")] // no inverno Lisboa é UTC
    public async Task Horario_sem_offset_editado_a_mao_e_hora_de_Lisboa(string remindAt, string justBeforeUtc)
    {
        _clock.SetUtcNow(DateTimeOffset.Parse(justBeforeUtc, CultureInfo.InvariantCulture));
        WriteLembrete(1234, "pendente", remindAt);
        await Tick();
        Assert.Empty(_envio.Sent);

        _clock.Advance(TimeSpan.FromSeconds(1));
        await Tick();

        Assert.Single(_envio.Sent);
    }

    [Fact]
    public async Task Arquivo_com_frontmatter_invalido_e_ignorado_e_os_outros_seguem()
    {
        WriteLembrete(1, "pendente", "amanhã de manhã", fileName: "a data ruim");
        WriteLembrete(2, "talvez", "2026-10-08T13:00:00+01:00", fileName: "b status ruim");
        WriteLembrete(3, "pendente", "2026-10-08T13:00:00+01:00", fileName: "c ok");
        File.WriteAllText(Path.Combine(LembretesFolder, "d nota qualquer.md"), "só texto, sem frontmatter");
        File.WriteAllText(Path.Combine(LembretesFolder, "e outra.md"), "---\ntitle: nota do usuário\n---\n\ncorpo");

        await Tick();

        Assert.Equal([3], _envio.Sent.Select(s => s.ReplyTo));
    }

    [Fact]
    public async Task Pendente_sem_horario_nao_dispara()
    {
        WriteLembrete(1234, "pendente", "");

        await Tick();

        Assert.Empty(_envio.Sent);
    }

    [Fact]
    public async Task Falha_no_envio_de_um_Lembrete_nao_impede_os_outros_e_ele_continua_pendente()
    {
        var failing = WriteLembrete(1, "pendente", "2026-10-08T12:00:00+01:00");
        WriteLembrete(2, "pendente", "2026-10-08T13:00:00+01:00");
        _envio.BeforeSend = id => { if (id == 1) throw new HttpRequestException("Telegram fora do ar"); };

        await Tick();

        Assert.Equal([2], _envio.Sent.Select(s => s.ReplyTo));
        Assert.Contains("\nstatus: pendente\n", await File.ReadAllTextAsync(failing));
    }

    [Fact]
    public async Task Lembrete_que_falhou_e_reenviado_no_tick_seguinte()
    {
        WriteLembrete(1234, "pendente", "2026-10-08T13:00:00+01:00");
        _envio.BeforeSend = _ => throw new HttpRequestException("Telegram fora do ar");
        await Tick();

        _envio.BeforeSend = null;
        _clock.Advance(TimeSpan.FromMinutes(1)); // o primeiro recuo é de 1 minuto
        await Tick();

        Assert.Single(_envio.Sent);
    }

    [Fact]
    public async Task Lembrete_cancelado_enquanto_era_enviado_continua_cancelado()
    {
        var path = WriteLembrete(1234, "pendente", "2026-10-08T13:00:00+01:00");
        _envio.BeforeSend = _ => File.WriteAllText(path, File.ReadAllText(path).Replace("status: pendente", "status: cancelado"));

        await Tick();

        Assert.Contains("\nstatus: cancelado\n", await File.ReadAllTextAsync(path));
    }

    [Fact]
    public async Task Timeout_do_Telegram_nao_e_confundido_com_desligamento_e_nao_impede_os_outros()
    {
        WriteLembrete(1, "pendente", "2026-10-08T12:00:00+01:00");
        WriteLembrete(2, "pendente", "2026-10-08T13:00:00+01:00");
        // O HttpClient lança TaskCanceledException (uma OperationCanceledException) quando a requisição estoura o tempo.
        _envio.BeforeSend = id => { if (id == 1) throw new TaskCanceledException("A requisição estourou o tempo"); };

        await Tick();

        Assert.Equal([2], _envio.Sent.Select(s => s.ReplyTo));
    }

    [Fact]
    public async Task Lembrete_cancelado_no_Obsidian_enquanto_esperava_na_fila_nao_e_enviado()
    {
        WriteLembrete(1, "pendente", "2026-10-08T12:00:00+01:00");
        var queued = WriteLembrete(2, "pendente", "2026-10-08T13:00:00+01:00");
        _envio.BeforeSend = id =>
        {
            if (id == 1)
                File.WriteAllText(queued, File.ReadAllText(queued).Replace("status: pendente", "status: cancelado"));
        };

        await Tick();

        Assert.Equal([1], _envio.Sent.Select(s => s.ReplyTo));
        Assert.Contains("\nstatus: cancelado\n", await File.ReadAllTextAsync(queued));
    }

    [Fact]
    public async Task Lembrete_adiado_no_Obsidian_enquanto_esperava_na_fila_nao_e_enviado()
    {
        WriteLembrete(1, "pendente", "2026-10-08T12:00:00+01:00");
        var queued = WriteLembrete(2, "pendente", "2026-10-08T13:00:00+01:00");
        _envio.BeforeSend = id =>
        {
            if (id == 1)
                File.WriteAllText(queued, File.ReadAllText(queued).Replace("2026-10-08T13:00:00+01:00", "2026-10-09T09:00:00+01:00"));
        };

        await Tick();

        Assert.Equal([1], _envio.Sent.Select(s => s.ReplyTo));
        Assert.Contains("\nstatus: pendente\n", await File.ReadAllTextAsync(queued));
    }

    [Fact]
    public async Task Desligar_depois_de_enviar_ainda_grava_enviado_para_nao_duplicar()
    {
        var sent = WriteLembrete(1, "pendente", "2026-10-08T12:00:00+01:00");
        var queued = WriteLembrete(2, "pendente", "2026-10-08T13:00:00+01:00");
        using var shutdown = new CancellationTokenSource();
        _envio.BeforeSend = _ => shutdown.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _disparo.ExecutarAsync(shutdown.Token));

        Assert.Equal([1], _envio.Sent.Select(s => s.ReplyTo));
        Assert.Contains("\nstatus: enviado\n", await File.ReadAllTextAsync(sent));
        Assert.Contains("\nstatus: pendente\n", await File.ReadAllTextAsync(queued));
    }

    [Fact]
    public async Task Falha_ao_gravar_enviado_depois_de_enviar_nao_para_o_ciclo_e_o_aviso_chega_de_novo()
    {
        var path = WriteLembrete(1, "pendente", "2026-10-08T12:00:00+01:00");
        WriteLembrete(2, "pendente", "2026-10-08T13:00:00+01:00");
        FileStream? held = null;
        _envio.BeforeSend = id => { if (id == 1) held = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None); };

        await Tick();
        held!.Dispose();

        Assert.Equal([1, 2], _envio.Sent.Select(s => s.ReplyTo));
        Assert.Contains("\nstatus: pendente\n", await File.ReadAllTextAsync(path));

        _envio.BeforeSend = null;
        await Tick();

        Assert.Equal([1, 2, 1], _envio.Sent.Select(s => s.ReplyTo)); // entrega pelo menos uma vez: duplicou, mas não perdeu
    }

    [Fact]
    public async Task Atraso_e_medido_na_hora_do_envio_e_nao_na_do_inicio_do_ciclo()
    {
        WriteLembrete(1, "pendente", "2026-10-08T12:00:00+01:00");
        WriteLembrete(2, "pendente", "2026-10-08T13:59:30+01:00"); // 30 s de atraso quando o ciclo começa
        _envio.BeforeSend = id => { if (id == 1) _clock.Advance(TimeSpan.FromMinutes(2)); };

        await Tick();

        Assert.Equal("⏰ Ligar pro banco · era para qui 08/10 às 13:59", _envio.Sent[1].Text);
    }

    [Fact]
    public async Task Offset_so_com_horas_no_remind_at_vale_como_offset()
    {
        WriteLembrete(1234, "pendente", "2026-10-08T11:00:00-03"); // 14:00 UTC, e não 11:00 em Lisboa

        await Tick();
        Assert.Empty(_envio.Sent);

        _clock.Advance(TimeSpan.FromHours(1));
        await Tick();

        Assert.Single(_envio.Sent);
    }

    private static ResultadoDoEnvio Transient(TimeSpan? retryAfter = null) => new ResultadoDoEnvio.FalhaTransitoria("rede caiu", retryAfter);

    [Fact]
    public async Task Falha_transitoria_mantem_pendente_conta_a_tentativa_e_agenda_a_proxima_em_1_minuto()
    {
        var path = WriteLembrete(1234, "pendente", "2026-10-08T14:00:00+01:00");
        _envio.Result = _ => Transient();

        await Tick();

        Assert.Equal(
            "---\ncreated: 2026-10-08T10:00:00+01:00\nsource: telegram\ntelegram_message_id: 1234\n" +
            "status: pendente\nremind_at: 2026-10-08T14:00:00+01:00\ntentativas: 1\nproxima_tentativa: 2026-10-08T14:01:00+01:00\n---\n\nLigar pro banco",
            await File.ReadAllTextAsync(path));
    }

    [Fact]
    public async Task Recuo_dobra_a_cada_falha_ate_o_teto_de_30_minutos_e_nunca_desiste()
    {
        var path = WriteLembrete(1234, "pendente", "2026-10-08T14:00:00+01:00");
        _envio.Result = _ => Transient();
        // O relógio começa às 14:00 em Lisboa. Cada tentativa acontece na hora da anterior marcada: +1, +2, +4, +8, +16, +30, +30.
        string[] expectedNext =
        [
            "2026-10-08T14:01:00+01:00", "2026-10-08T14:03:00+01:00", "2026-10-08T14:07:00+01:00", "2026-10-08T14:15:00+01:00",
            "2026-10-08T14:31:00+01:00", "2026-10-08T15:01:00+01:00", "2026-10-08T15:31:00+01:00",
        ];
        int[] backoffMinutes = [1, 2, 4, 8, 16, 30, 30];

        for (var i = 0; i < expectedNext.Length; i++)
        {
            await Tick();

            var content = await File.ReadAllTextAsync(path);
            Assert.Equal((i + 1).ToString(), Property(content, "tentativas"));
            Assert.Equal(expectedNext[i], Property(content, "proxima_tentativa"));
            Assert.Equal("pendente", Property(content, "status"));
            _clock.Advance(TimeSpan.FromMinutes(backoffMinutes[i]));
        }

        Assert.Equal(7, _envio.Sent.Count);
    }

    [Fact]
    public async Task Lembrete_em_recuo_e_pulado_ate_a_proxima_tentativa()
    {
        WriteLembrete(1234, "pendente", "2026-10-08T14:00:00+01:00");
        _envio.Result = _ => Transient();
        await Tick();

        _clock.Advance(TimeSpan.FromSeconds(59));
        await Tick();
        Assert.Single(_envio.Sent);

        _clock.Advance(TimeSpan.FromSeconds(1));
        await Tick();
        Assert.Equal(2, _envio.Sent.Count);
    }

    [Theory]
    [InlineData(300, "2026-10-08T14:05:00+01:00")] // o Telegram pediu 5 minutos: maior que o recuo de 1 minuto
    [InlineData(10, "2026-10-08T14:01:00+01:00")] // pediu 10 segundos: vale o recuo
    public async Task Retry_after_do_Telegram_vale_quando_maior_que_o_recuo(int retryAfterSeconds, string expectedNext)
    {
        var path = WriteLembrete(1234, "pendente", "2026-10-08T14:00:00+01:00");
        _envio.Result = _ => Transient(TimeSpan.FromSeconds(retryAfterSeconds));

        await Tick();

        Assert.Equal(expectedNext, Property(await File.ReadAllTextAsync(path), "proxima_tentativa"));
    }

    [Fact]
    public async Task Falha_permanente_marca_falhou_registra_erro_e_nao_tenta_de_novo()
    {
        var path = WriteLembrete(1234, "pendente", "2026-10-08T14:00:00+01:00");
        _envio.Result = _ => new ResultadoDoEnvio.FalhaPermanente("403 bot bloqueado pelo usuário");

        await Tick();
        _clock.Advance(TimeSpan.FromHours(2));
        await Tick();

        var content = await File.ReadAllTextAsync(path);
        Assert.Equal("falhou", Property(content, "status"));
        Assert.Equal("0", Property(content, "tentativas"));
        Assert.Single(_envio.Sent);
        Assert.Contains(_log.Entries, e => e.Level == LogLevel.Error && e.Message.Contains("1234") && e.Message.Contains("403 bot bloqueado pelo usuário"));
    }

    [Fact]
    public async Task Envio_que_da_certo_depois_de_falhas_grava_enviado_e_mantem_o_historico()
    {
        var path = WriteLembrete(1234, "pendente", "2026-10-08T14:00:00+01:00");
        _envio.Result = _ => Transient();
        await Tick(); // 14:00 falha; próxima 14:01
        _clock.Advance(TimeSpan.FromMinutes(1));
        await Tick(); // 14:01 falha; próxima 14:03
        _clock.Advance(TimeSpan.FromMinutes(2));
        _envio.Result = null;

        await Tick(); // 14:03 dá certo

        Assert.Equal(
            "---\ncreated: 2026-10-08T10:00:00+01:00\nsource: telegram\ntelegram_message_id: 1234\n" +
            "status: enviado\nremind_at: 2026-10-08T14:00:00+01:00\ntentativas: 2\nproxima_tentativa: 2026-10-08T14:03:00+01:00\n---\n\nLigar pro banco",
            await File.ReadAllTextAsync(path));
        Assert.Equal("⏰ Ligar pro banco · era para qui 08/10 às 14:00", _envio.Sent[2].Text);
    }

    [Theory]
    [InlineData("excecao")]
    [InlineData("timeout")]
    public async Task Excecao_inesperada_no_envio_conta_como_falha_transitoria(string kind)
    {
        var path = WriteLembrete(1234, "pendente", "2026-10-08T14:00:00+01:00");
        _envio.BeforeSend = _ => throw (kind == "timeout" ? new TaskCanceledException("estourou o tempo") : new InvalidOperationException("inesperado"));

        await Tick();

        var content = await File.ReadAllTextAsync(path);
        Assert.Equal("pendente", Property(content, "status"));
        Assert.Equal("1", Property(content, "tentativas"));
        Assert.Equal("2026-10-08T14:01:00+01:00", Property(content, "proxima_tentativa"));
    }

    [Fact]
    public async Task Lembrete_cancelado_enquanto_o_envio_falhava_continua_cancelado_sem_contar_tentativa()
    {
        var path = WriteLembrete(1234, "pendente", "2026-10-08T14:00:00+01:00");
        _envio.Result = _ =>
        {
            File.WriteAllText(path, File.ReadAllText(path).Replace("status: pendente", "status: cancelado"));
            return Transient();
        };

        await Tick();

        var content = await File.ReadAllTextAsync(path);
        Assert.Equal("cancelado", Property(content, "status"));
        Assert.Equal("0", Property(content, "tentativas"));
    }

    [Theory]
    [InlineData("2026-10-08T14:30:00+01:00", false)] // adiado à mão para o futuro
    [InlineData("2026-10-08T13:59:00+01:00", true)] // já passou
    [InlineData("2026-10-08T14:30", false)] // sem offset é hora de Lisboa, e 14:30 em Lisboa ainda está no futuro
    [InlineData("na semana que vem", true)] // ilegível: não pode esconder o Lembrete
    public async Task Proxima_tentativa_editada_a_mao_vale_e_uma_ilegivel_e_ignorada(string proximaTentativa, bool shouldSend)
    {
        WriteLembrete(1234, "pendente", "2026-10-08T13:00:00+01:00", tentativas: 3, proximaTentativa: proximaTentativa);

        await Tick();

        Assert.Equal(shouldSend ? 1 : 0, _envio.Sent.Count);
    }

    [Fact]
    public async Task Texto_com_varias_linhas_e_enviado_inteiro()
    {
        WriteLembrete(1234, "pendente", "2026-10-08T14:00:00+01:00", text: "Comprar:\n- leite\n- pão\n");

        await Tick();

        Assert.Equal("⏰ Comprar:\n- leite\n- pão", Assert.Single(_envio.Sent).Text);
    }

    [Fact]
    public async Task Sem_pasta_de_Lembretes_nao_faz_nada()
    {
        await Tick();

        Assert.Empty(_envio.Sent);
        Assert.False(Directory.Exists(LembretesFolder));
    }

    [Fact]
    public async Task Arquivo_ilegivel_no_momento_nao_impede_os_outros()
    {
        var locked = WriteLembrete(1, "pendente", "2026-10-08T13:00:00+01:00");
        WriteLembrete(2, "pendente", "2026-10-08T13:00:00+01:00");

        using (new FileStream(locked, FileMode.Open, FileAccess.Read, FileShare.None))
            await Tick();

        Assert.Equal([2], _envio.Sent.Select(s => s.ReplyTo));

        await Tick();

        Assert.Equal([2, 1], _envio.Sent.Select(s => s.ReplyTo));
    }

    [Fact]
    public async Task Cancelamento_do_desligamento_nao_e_engolido()
    {
        WriteLembrete(1234, "pendente", "2026-10-08T13:00:00+01:00");
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _disparo.ExecutarAsync(cts.Token));
    }
}
