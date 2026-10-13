using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;

namespace MarvimAssistant.Tests;

public sealed partial class TelegramUpdateHandlerTests
{
    private const string PerguntaDoLembrete = "⏰ O que devo lembrar?";

    /// <summary>Uma mensagem de texto do usuário respondendo a uma mensagem anterior do chat (por padrão, uma do bot).</summary>
    private static Update ReplyUpdate(
        string text, string repliedText, bool repliedIsBot = true, int messageId = 3000, long fromUserId = AllowedUserId)
    {
        var update = TextUpdate(text, fromUserId: fromUserId, messageId: messageId);
        update.Message!.ReplyToMessage = RepliedMessage(repliedText, repliedIsBot);
        return update;
    }

    private static Message RepliedMessage(string text, bool isBot) => new()
    {
        Id = 2999,
        Date = new DateTime(2026, 10, 8, 13, 31, 0, DateTimeKind.Utc),
        Text = text,
        From = new User { Id = isBot ? 777 : AllowedUserId, IsBot = isBot, FirstName = isBot ? "Marvim" : "Rapha" },
        Chat = new Chat { Id = AllowedUserId, Type = ChatType.Private },
    };

    // ----- /lembrete vazio -----

    [Theory]
    [InlineData("/lembrete")]
    [InlineData("/lembrete   ")]
    [InlineData("/lembrete@marvim_bot")]
    public async Task Lembrete_sem_texto_pergunta_o_que_lembrar_com_resposta_forcada_e_nao_grava_nada(string text)
    {
        var reply = await _handler.HandleAsync(TextUpdate(text), CancellationToken.None);

        Assert.Equal(PerguntaDoLembrete, reply.Envio!.Texto);
        var force = Assert.IsType<ForceReplyMarkup>(reply.Envio.Teclado);
        Assert.True(force.ForceReply);
        Assert.Equal("Ligar pro banco", force.InputFieldPlaceholder);
        Assert.Null(reply.SegundoEnvio);
        Assert.Null(reply.Edicao);
        Assert.False(Directory.Exists(LembretesFolder));
        Assert.Empty(InboxFiles());
    }

    [Fact]
    public async Task Resposta_a_pergunta_do_lembrete_cria_o_Lembrete_e_oferece_os_horarios()
    {
        var reply = await _handler.HandleAsync(ReplyUpdate("Ligar pro banco", PerguntaDoLembrete), CancellationToken.None);

        Assert.Equal("⏰ Quando devo te lembrar?", reply.Envio!.Texto);
        Assert.Equal(
            [
                "+15m → lem:3000:+15m",
                "+30m → lem:3000:+30m",
                "+1h → lem:3000:+1h",
                "Hoje 20:00 → lem:3000:hoje",
                "Amanhã 09:00 → lem:3000:amanha",
            ],
            ButtonsOf(reply.Envio.Teclado));
        Assert.Equal(["2026-10-08 1432 - Ligar pro banco.md"], LembreteFiles());
        Assert.Equal(
            "---\ncreated: 2026-10-08T14:32:05+01:00\nsource: telegram\ntelegram_message_id: 3000\n" +
            "status: aguardando_horario\nremind_at:\ntentativas: 0\nproxima_tentativa:\n---\n\nLigar pro banco",
            SoleLembreteContent());
        Assert.Empty(InboxFiles());
    }

    [Fact]
    public async Task Resposta_com_Mini_App_configurado_oferece_tambem_o_seletor_de_data()
    {
        var reply = await MiniAppHandler().HandleAsync(ReplyUpdate("Ligar pro banco", PerguntaDoLembrete), CancellationToken.None);

        Assert.Equal("⏰ Quando devo te lembrar?", reply.Envio!.Texto);
        AssertPickerButtonOffered(
            new Resposta(Envio: reply.SegundoEnvio), "📅 Ou escolha outra data e hora", $"{MiniAppUrl}?id=3000");
    }

    [Fact]
    public async Task Resposta_com_varias_linhas_vira_o_texto_inteiro_do_Lembrete()
    {
        await _handler.HandleAsync(ReplyUpdate("Tirar roupa\nda máquina", PerguntaDoLembrete), CancellationToken.None);

        Assert.EndsWith("\n\nTirar roupa\nda máquina", SoleLembreteContent());
    }

    [Fact]
    public async Task Resposta_com_espacos_nas_pontas_vira_o_texto_sem_eles()
    {
        await _handler.HandleAsync(ReplyUpdate("  Ligar pro banco \n", PerguntaDoLembrete), CancellationToken.None);

        Assert.EndsWith("\n\nLigar pro banco", SoleLembreteContent());
    }

    [Fact]
    public async Task Resposta_reprocessada_nao_cria_outro_Lembrete_e_reenvia_o_teclado()
    {
        await _handler.HandleAsync(ReplyUpdate("Ligar pro banco", PerguntaDoLembrete), CancellationToken.None);

        var again = await _handler.HandleAsync(ReplyUpdate("Ligar pro banco", PerguntaDoLembrete), CancellationToken.None);

        Assert.Single(LembreteFiles());
        Assert.Equal("⏰ Quando devo te lembrar?", again.Envio!.Texto);
    }

    [Fact]
    public async Task Resposta_a_outra_mensagem_do_bot_continua_virando_Nota()
    {
        var reply = await _handler.HandleAsync(ReplyUpdate("Comprar leite", "✅ Nota criada"), CancellationToken.None);

        Assert.Equal(Resposta.Texto("✅ Nota criada"), reply);
        Assert.Single(InboxFiles());
        Assert.False(Directory.Exists(LembretesFolder));
    }

    [Fact]
    public async Task Resposta_a_uma_mensagem_do_usuario_com_o_mesmo_texto_da_pergunta_continua_virando_Nota()
    {
        var reply = await _handler.HandleAsync(ReplyUpdate("Comprar leite", PerguntaDoLembrete, repliedIsBot: false), CancellationToken.None);

        Assert.Equal(Resposta.Texto("✅ Nota criada"), reply);
        Assert.False(Directory.Exists(LembretesFolder));
    }

    [Fact]
    public async Task Resposta_que_e_um_comando_executa_o_comando_e_nao_vira_Lembrete()
    {
        var reply = await _handler.HandleAsync(ReplyUpdate("/feito", PerguntaDoLembrete), CancellationToken.None);

        Assert.Equal(Resposta.Texto("Não há lista da Semana ativa"), reply);
        Assert.False(Directory.Exists(LembretesFolder));
    }

    [Fact]
    public async Task Resposta_que_nao_e_texto_segue_o_fluxo_normal()
    {
        var update = NonTextUpdate(m =>
        {
            m.Sticker = AnySticker();
            m.ReplyToMessage = RepliedMessage(PerguntaDoLembrete, isBot: true);
        });

        var reply = await _handler.HandleAsync(update, CancellationToken.None);

        Assert.Equal(Resposta.Texto("Por enquanto só aceito texto, imagens e mensagens de voz"), reply);
        Assert.False(Directory.Exists(LembretesFolder));
    }

    [Fact]
    public async Task Resposta_de_usuario_nao_autorizado_e_ignorada()
    {
        var reply = await _handler.HandleAsync(ReplyUpdate("Ligar pro banco", PerguntaDoLembrete, fromUserId: 99), CancellationToken.None);

        Assert.Equal(Resposta.Nenhuma, reply);
        Assert.False(Directory.Exists(LembretesFolder));
    }
}
