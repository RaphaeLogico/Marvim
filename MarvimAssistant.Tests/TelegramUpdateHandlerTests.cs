using MarvimAssistant;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace MarvimAssistant.Tests;

public sealed partial class TelegramUpdateHandlerTests : IDisposable
{
    private const long AllowedUserId = 42;

    private readonly string _vault;
    private readonly TelegramUpdateHandler _handler;
    private readonly LembreteStore _lembretes;
    private readonly FakeArquivos _arquivos = new();

    public TelegramUpdateHandlerTests()
    {
        _vault = Path.Combine(Path.GetTempPath(), "marvim-vault-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_vault);
        _lembretes = new LembreteStore(_vault, NullLogger.Instance);
        _handler = NewHandler(TimeSpan.Zero);
    }

    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 10, 8, 13, 32, 5, TimeSpan.Zero));

    private readonly FakeLeitorDeRecibos _leitor = new();
    private readonly FakeIndicadorDeDigitacao _digitacao = new();
    private readonly FakeTranscricaoDeAudio _transcricao = new();
    private readonly FakeInterpretacaoDeFala _interpretacao = new();
    private ConfirmacoesStore? _confirmacoesStore;

    private ConfirmacoesStore Confirmacoes => _confirmacoesStore ??= new ConfirmacoesStore(_clock);

    private TelegramUpdateHandler NewHandler(TimeSpan retryDelay) =>
        new(AllowedUserId, _vault, NullLogger<TelegramUpdateHandler>.Instance, _lembretes, _arquivos, _clock, retryDelay,
            leitor: _leitor, digitacao: _digitacao, confirmacoes: Confirmacoes, transcricao: _transcricao, interpretacao: _interpretacao);

    public void Dispose()
    {
        if (Directory.Exists(_vault))
            Directory.Delete(_vault, recursive: true);
    }

    private string Inbox => Path.Combine(_vault, "inbox");

    private static Update TextUpdate(
        string text,
        long fromUserId = AllowedUserId,
        ChatType chatType = ChatType.Private,
        int messageId = 1234,
        DateTime? dateUtc = null) => new()
        {
            Id = 1,
            Message = new Message
            {
                Id = messageId,
                Date = dateUtc ?? new DateTime(2026, 10, 8, 13, 32, 5, DateTimeKind.Utc),
                Text = text,
                From = new User { Id = fromUserId, FirstName = "Rapha" },
                Chat = new Chat { Id = fromUserId, Type = chatType },
            },
        };

    private static Sticker AnySticker() => new() { FileId = "f", FileUniqueId = "u", Width = 1, Height = 1 };

    private static Update NonTextUpdate(Action<Message> configure, long fromUserId = AllowedUserId, ChatType chatType = ChatType.Private)
    {
        var update = TextUpdate("", fromUserId, chatType);
        update.Message!.Text = null;
        configure(update.Message);
        return update;
    }

    private string[] InboxFiles() =>
        Directory.Exists(Inbox)
            ? Directory.GetFiles(Inbox).Select(f => Path.GetFileName(f)).ToArray()
            : [];

    private string AssertNoteExists(string fileName)
    {
        var path = Path.Combine(Inbox, fileName);
        Assert.True(File.Exists(path), $"Inbox contém: {string.Join(", ", InboxFiles())}");
        return path;
    }

    [Fact]
    public async Task Texto_do_usuario_autorizado_vira_Nota_na_Inbox()
    {
        var reply = await _handler.HandleAsync(TextUpdate("Comprar leite e pão"), CancellationToken.None);

        Assert.Equal(Resposta.Texto("✅ Nota criada"), reply);
        var path = AssertNoteExists("2026-10-08 1432 - Comprar leite e.md");
        Assert.Equal(
            "---\ncreated: 2026-10-08T14:32:05+01:00\nsource: telegram\ntelegram_message_id: 1234\n---\n\nComprar leite e pão",
            await File.ReadAllTextAsync(path));
    }

    [Theory]
    [InlineData('\\')]
    [InlineData('/')]
    [InlineData(':')]
    [InlineData('*')]
    [InlineData('?')]
    [InlineData('"')]
    [InlineData('<')]
    [InlineData('>')]
    [InlineData('|')]
    [InlineData('#')]
    [InlineData('^')]
    [InlineData('[')]
    [InlineData(']')]
    public async Task Caractere_proibido_no_titulo_e_removido_e_a_Nota_e_gravada(char forbidden)
    {
        var reply = await _handler.HandleAsync(TextUpdate($"ab{forbidden}cd resto"), CancellationToken.None);

        Assert.Equal(Resposta.Texto("✅ Nota criada"), reply);
        AssertNoteExists("2026-10-08 1432 - abcd resto.md");
    }

    [Fact]
    public async Task Caractere_de_controle_no_titulo_e_removido()
    {
        await _handler.HandleAsync(TextUpdate("ab\u0007cd resto"), CancellationToken.None);

        AssertNoteExists("2026-10-08 1432 - abcd resto.md");
    }

    [Fact]
    public async Task Titulo_e_limitado_a_60_caracteres()
    {
        var url = "https://exemplo.com/" + new string('x', 100);

        await _handler.HandleAsync(TextUpdate($"{url} segunda terceira"), CancellationToken.None);

        var expectedTitle = ("httpsexemplo.com" + new string('x', 100))[..60];
        AssertNoteExists($"2026-10-08 1432 - {expectedTitle}.md");
    }

    [Fact]
    public async Task Corte_em_60_caracteres_nao_deixa_espaco_no_fim_do_titulo()
    {
        var firstWord = new string('a', 59);

        await _handler.HandleAsync(TextUpdate($"{firstWord} segunda terceira"), CancellationToken.None);

        AssertNoteExists($"2026-10-08 1432 - {firstWord}.md");
    }

    [Fact]
    public async Task Corte_em_60_caracteres_nao_parte_um_emoji_ao_meio()
    {
        var firstWord = new string('a', 59) + "😀";

        var reply = await _handler.HandleAsync(TextUpdate($"{firstWord} segunda"), CancellationToken.None);

        Assert.Equal(Resposta.Texto("✅ Nota criada"), reply);
        AssertNoteExists($"2026-10-08 1432 - {new string('a', 59)}.md");
    }

    [Theory]
    [InlineData("ok", "ok")]
    [InlineData("ok  combinado", "ok combinado")]
    public async Task Mensagem_com_menos_de_tres_palavras_usa_as_que_tiver(string text, string expectedTitle)
    {
        await _handler.HandleAsync(TextUpdate(text), CancellationToken.None);

        AssertNoteExists($"2026-10-08 1432 - {expectedTitle}.md");
    }

    [Fact]
    public async Task Mensagem_so_com_espacos_e_quebras_de_linha_gera_nome_so_com_data_e_hora()
    {
        await _handler.HandleAsync(TextUpdate("  \n \t "), CancellationToken.None);

        AssertNoteExists("2026-10-08 1432.md");
    }

    [Theory]
    [InlineData("???")]
    [InlineData("? <> |")]
    public async Task Titulo_vazio_depois_da_sanitizacao_gera_nome_so_com_data_e_hora(string text)
    {
        var reply = await _handler.HandleAsync(TextUpdate(text), CancellationToken.None);

        Assert.Equal(Resposta.Texto("✅ Nota criada"), reply);
        AssertNoteExists("2026-10-08 1432.md");
    }

    [Fact]
    public async Task Palavra_removida_pela_sanitizacao_nao_deixa_espacos_sobrando_no_titulo()
    {
        await _handler.HandleAsync(TextUpdate("? comprar ? pão"), CancellationToken.None);

        AssertNoteExists("2026-10-08 1432 - comprar.md");
    }

    [Fact]
    public async Task Nome_repetido_recebe_sufixo_numerico_sem_sobrescrever_a_Nota_anterior()
    {
        await _handler.HandleAsync(TextUpdate("Comprar leite e pão", messageId: 1), CancellationToken.None);
        await _handler.HandleAsync(TextUpdate("Comprar leite e ovos", messageId: 2), CancellationToken.None);
        await _handler.HandleAsync(TextUpdate("Comprar leite e café", messageId: 3), CancellationToken.None);

        Assert.EndsWith("\n\nComprar leite e pão", await File.ReadAllTextAsync(AssertNoteExists("2026-10-08 1432 - Comprar leite e.md")));
        Assert.EndsWith("\n\nComprar leite e ovos", await File.ReadAllTextAsync(AssertNoteExists("2026-10-08 1432 - Comprar leite e (2).md")));
        Assert.EndsWith("\n\nComprar leite e café", await File.ReadAllTextAsync(AssertNoteExists("2026-10-08 1432 - Comprar leite e (3).md")));
    }

    [Fact]
    public async Task Nome_sem_titulo_repetido_tambem_recebe_sufixo()
    {
        await _handler.HandleAsync(TextUpdate("???", messageId: 1), CancellationToken.None);
        await _handler.HandleAsync(TextUpdate("???", messageId: 2), CancellationToken.None);

        AssertNoteExists("2026-10-08 1432.md");
        AssertNoteExists("2026-10-08 1432 (2).md");
    }

    public static TheoryData<string, Action<Message>> MensagensSemTexto => new()
    {
        { "áudio como arquivo", m => m.Audio = new Audio { FileId = "f", FileUniqueId = "u", Duration = 1 } },
        { "vídeo-nota", m => m.VideoNote = new VideoNote { FileId = "f", FileUniqueId = "u", Length = 240, Duration = 1 } },
        { "sticker", m => m.Sticker = AnySticker() },
        { "arquivo", m => m.Document = new Document { FileId = "f", FileUniqueId = "u" } },
    };

    [Theory]
    [MemberData(nameof(MensagensSemTexto))]
    public async Task Mensagem_sem_texto_responde_que_so_aceita_texto_e_nao_cria_Nota(string _, Action<Message> configure)
    {
        var reply = await _handler.HandleAsync(NonTextUpdate(configure), CancellationToken.None);

        Assert.Equal(Resposta.Texto("Por enquanto só aceito texto, imagens e mensagens de voz"), reply);
        Assert.Empty(InboxFiles());
    }

    [Fact]
    public async Task Mensagem_sem_texto_de_outro_usuario_e_ignorada_em_silencio()
    {
        var update = NonTextUpdate(m => m.Sticker = AnySticker(), fromUserId: 999);

        var reply = await _handler.HandleAsync(update, CancellationToken.None);

        Assert.Equal(Resposta.Nenhuma, reply);
    }

    [Fact]
    public async Task Mensagem_sem_texto_em_grupo_e_ignorada_em_silencio()
    {
        var update = NonTextUpdate(m => m.Sticker = AnySticker(), chatType: ChatType.Group);

        var reply = await _handler.HandleAsync(update, CancellationToken.None);

        Assert.Equal(Resposta.Nenhuma, reply);
    }

    [Fact]
    public async Task Mensagem_editada_e_ignorada_sem_resposta_e_sem_mudar_a_Inbox()
    {
        var original = TextUpdate("Comprar leite e pão", messageId: 10);
        await _handler.HandleAsync(original, CancellationToken.None);
        var edited = new Update { Id = 2, EditedMessage = TextUpdate("Comprar leite e ovos", messageId: 10).Message };

        var reply = await _handler.HandleAsync(edited, CancellationToken.None);

        Assert.Equal(Resposta.Nenhuma, reply);
        var path = AssertNoteExists("2026-10-08 1432 - Comprar leite e.md");
        Assert.EndsWith("\n\nComprar leite e pão", await File.ReadAllTextAsync(path));
        Assert.Single(InboxFiles());
    }

    [Fact]
    public async Task Texto_encaminhado_de_outra_conversa_vira_Nota()
    {
        var update = TextUpdate("Mensagem encaminhada importante");
        update.Message!.ForwardOrigin = new MessageOriginUser
        {
            Date = new DateTime(2026, 10, 7, 9, 0, 0, DateTimeKind.Utc),
            SenderUser = new User { Id = 777, FirstName = "Outra Pessoa" },
        };

        var reply = await _handler.HandleAsync(update, CancellationToken.None);

        Assert.Equal(Resposta.Texto("✅ Nota criada"), reply);
        AssertNoteExists("2026-10-08 1432 - Mensagem encaminhada importante.md");
    }

    [Theory]
    [InlineData("/start")]
    [InlineData("/start@marvim_bot")]
    public async Task Start_responde_boas_vindas_e_nao_cria_Nota(string text)
    {
        var reply = await _handler.HandleAsync(TextUpdate(text), CancellationToken.None);

        Assert.Equal(
            Resposta.Texto(
                "Marvim pronto. Mande um texto para criar uma nota, use /lembrete <texto> para agendar um lembrete, /compras <itens> para anotar na lista de compras, /lista para ver as listas (e /feito quando terminar a compra) e a foto de um recibo com a legenda /recibo para conciliar a compra"),
            reply);
        Assert.Empty(InboxFiles());
    }

    [Theory]
    [InlineData("/ajuda")]
    [InlineData("/lembretes")] // no plural não é o comando; a v1 não tem listagem
    [InlineData("/lembretes Ligar pro banco")]
    [InlineData("/lembretes@marvim_bot")]
    [InlineData("/")]
    [InlineData("/start123")]
    [InlineData("/ajuda com argumentos")]
    public async Task Outro_comando_responde_comando_desconhecido_e_nao_cria_Nota(string text)
    {
        var reply = await _handler.HandleAsync(TextUpdate(text), CancellationToken.None);

        Assert.Equal(Resposta.Texto("Comando desconhecido"), reply);
        Assert.Empty(InboxFiles());
    }

    [Fact]
    public async Task Barra_no_meio_do_texto_nao_e_comando()
    {
        var reply = await _handler.HandleAsync(TextUpdate("ver arquivo /etc/hosts"), CancellationToken.None);

        Assert.Equal(Resposta.Texto("✅ Nota criada"), reply);
        AssertNoteExists("2026-10-08 1432 - ver arquivo etchosts.md");
    }

    [Fact]
    public async Task Comando_de_outro_usuario_e_ignorado_em_silencio()
    {
        var reply = await _handler.HandleAsync(TextUpdate("/start", fromUserId: 999), CancellationToken.None);

        Assert.Equal(Resposta.Nenhuma, reply);
    }

    [Fact]
    public async Task Mensagem_de_outro_usuario_e_ignorada_em_silencio()
    {
        var reply = await _handler.HandleAsync(TextUpdate("Olá bot", fromUserId: 999), CancellationToken.None);

        Assert.Equal(Resposta.Nenhuma, reply);
        Assert.Empty(InboxFiles());
    }

    [Fact]
    public async Task Mensagem_em_grupo_e_ignorada_mesmo_do_usuario_autorizado()
    {
        var reply = await _handler.HandleAsync(TextUpdate("Olá grupo", chatType: ChatType.Group), CancellationToken.None);

        Assert.Equal(Resposta.Nenhuma, reply);
        Assert.Empty(InboxFiles());
    }

    [Fact]
    public async Task Vault_inexistente_nunca_e_criado_e_responde_erro()
    {
        Directory.Delete(_vault, recursive: true);

        var reply = await _handler.HandleAsync(TextUpdate("Texto qualquer"), CancellationToken.None);

        Assert.Equal(Resposta.Texto("❌ Erro ao salvar nota"), reply);
        Assert.False(Directory.Exists(_vault));
    }

    [Fact]
    public async Task Mensagem_ja_gravada_nao_gera_Nota_duplicada_e_confirma_de_novo()
    {
        var update = TextUpdate("Comprar leite e pão", messageId: 55);
        await _handler.HandleAsync(update, CancellationToken.None);

        var reply = await _handler.HandleAsync(update, CancellationToken.None);

        Assert.Equal(Resposta.Texto("✅ Nota criada"), reply);
        Assert.Single(InboxFiles());
    }

    [Fact]
    public async Task Duplicata_e_detectada_mesmo_depois_de_reiniciar_o_bot()
    {
        await _handler.HandleAsync(TextUpdate("Comprar leite e pão", messageId: 55), CancellationToken.None);
        var restarted = NewHandler(TimeSpan.Zero);

        var reply = await restarted.HandleAsync(TextUpdate("Comprar leite e pão", messageId: 55), CancellationToken.None);

        Assert.Equal(Resposta.Texto("✅ Nota criada"), reply);
        Assert.Single(InboxFiles());
    }

    [Fact]
    public async Task Mensagens_diferentes_com_o_mesmo_texto_continuam_sendo_duas_Notas()
    {
        await _handler.HandleAsync(TextUpdate("teste", messageId: 1), CancellationToken.None);
        await _handler.HandleAsync(TextUpdate("teste", messageId: 2), CancellationToken.None);

        Assert.Equal(2, InboxFiles().Length);
    }

    [Fact]
    public async Task Id_que_apenas_contem_o_id_da_mensagem_nao_e_duplicata()
    {
        await _handler.HandleAsync(TextUpdate("primeira", messageId: 12), CancellationToken.None);

        var reply = await _handler.HandleAsync(TextUpdate("segunda", messageId: 123), CancellationToken.None);

        Assert.Equal(Resposta.Texto("✅ Nota criada"), reply);
        Assert.Equal(2, InboxFiles().Length);
    }

    [Fact]
    public async Task Arquivo_travado_na_Inbox_nao_impede_a_captura()
    {
        Directory.CreateDirectory(Inbox);
        await using var locked = new FileStream(Path.Combine(Inbox, "outra nota.md"), FileMode.Create, FileAccess.Write, FileShare.None);

        var reply = await _handler.HandleAsync(TextUpdate("Comprar leite e pão"), CancellationToken.None);

        Assert.Equal(Resposta.Texto("✅ Nota criada"), reply);
        AssertNoteExists("2026-10-08 1432 - Comprar leite e.md");
    }

    [Fact]
    public async Task Falha_definitiva_de_gravacao_responde_erro_sem_lancar_excecao()
    {
        // Um arquivo ocupando o lugar da pasta inbox/ impede a gravação de verdade.
        await File.WriteAllTextAsync(Inbox, "não sou uma pasta");

        var reply = await _handler.HandleAsync(TextUpdate("Comprar leite e pão"), CancellationToken.None);

        Assert.Equal(Resposta.Texto("❌ Erro ao salvar nota"), reply);
    }

    [Fact]
    public async Task Falha_passageira_de_gravacao_e_superada_pelas_tentativas()
    {
        var handler = NewHandler(TimeSpan.FromMilliseconds(400));
        await File.WriteAllTextAsync(Inbox, "não sou uma pasta");
        _ = Task.Run(async () =>
        {
            await Task.Delay(150);
            File.Delete(Inbox);
        });

        var reply = await handler.HandleAsync(TextUpdate("Comprar leite e pão"), CancellationToken.None);

        Assert.Equal(Resposta.Texto("✅ Nota criada"), reply);
        AssertNoteExists("2026-10-08 1432 - Comprar leite e.md");
    }

    [Fact]
    public async Task Gravacao_interrompida_nao_deixa_arquivo_parcial_na_Inbox()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _handler.HandleAsync(TextUpdate("Comprar leite e pão"), cancelled.Token));

        Assert.Empty(InboxFiles());
    }

    [Fact]
    public async Task Nota_criada_no_inverno_usa_offset_de_Lisboa_sem_horario_de_verao()
    {
        var winter = new DateTime(2026, 1, 15, 9, 5, 0, DateTimeKind.Utc);

        await _handler.HandleAsync(TextUpdate("Ideia de inverno", dateUtc: winter, messageId: 7), CancellationToken.None);

        var path = AssertNoteExists("2026-01-15 0905 - Ideia de inverno.md");
        Assert.StartsWith(
            "---\ncreated: 2026-01-15T09:05:00+00:00\nsource: telegram\ntelegram_message_id: 7\n---\n\n",
            await File.ReadAllTextAsync(path));
    }

    [Fact]
    public async Task Titulo_usa_tres_primeiras_palavras_atravessando_quebras_de_linha()
    {
        const string text = "Comprar\nleite   e pão\nna padaria";

        await _handler.HandleAsync(TextUpdate(text), CancellationToken.None);

        var path = AssertNoteExists("2026-10-08 1432 - Comprar leite e.md");
        Assert.EndsWith("---\n\n" + text, await File.ReadAllTextAsync(path));
    }
}
