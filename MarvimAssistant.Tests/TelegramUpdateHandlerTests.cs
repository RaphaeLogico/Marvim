using MarvimAssistant;
using Microsoft.Extensions.Logging.Abstractions;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace MarvimAssistant.Tests;

public sealed class TelegramUpdateHandlerTests : IDisposable
{
    private const long AllowedUserId = 42;

    private readonly string _vault;
    private readonly TelegramUpdateHandler _handler;

    public TelegramUpdateHandlerTests()
    {
        _vault = Path.Combine(Path.GetTempPath(), "marvim-vault-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_vault);
        _handler = new TelegramUpdateHandler(AllowedUserId, _vault, NullLogger<TelegramUpdateHandler>.Instance);
    }

    public void Dispose() => Directory.Delete(_vault, recursive: true);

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

        Assert.Equal("✅ Nota criada", reply);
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

        Assert.Equal("✅ Nota criada", reply);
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

        Assert.Equal("✅ Nota criada", reply);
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

        Assert.Equal("✅ Nota criada", reply);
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

    [Fact]
    public async Task Mensagem_de_outro_usuario_e_ignorada_em_silencio()
    {
        var reply = await _handler.HandleAsync(TextUpdate("Olá bot", fromUserId: 999), CancellationToken.None);

        Assert.Null(reply);
        Assert.Empty(InboxFiles());
    }

    [Fact]
    public async Task Mensagem_em_grupo_e_ignorada_mesmo_do_usuario_autorizado()
    {
        var reply = await _handler.HandleAsync(TextUpdate("Olá grupo", chatType: ChatType.Group), CancellationToken.None);

        Assert.Null(reply);
        Assert.Empty(InboxFiles());
    }

    [Fact]
    public async Task Vault_inexistente_nunca_e_criado()
    {
        Directory.Delete(_vault, recursive: true);

        await Record.ExceptionAsync(() => _handler.HandleAsync(TextUpdate("Texto qualquer"), CancellationToken.None));

        Assert.False(Directory.Exists(_vault));
        Directory.CreateDirectory(_vault);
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
