using Microsoft.Extensions.Logging.Abstractions;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;

namespace MarvimAssistant.Tests;

public sealed partial class TelegramUpdateHandlerTests
{
    private const string MiniAppUrl = "https://rapha.github.io/marvim-miniapp/";

    private TelegramUpdateHandler MiniAppHandler(string url = MiniAppUrl) =>
        new(AllowedUserId, _vault, NullLogger<TelegramUpdateHandler>.Instance, _lembretes, _arquivos, _clock, TimeSpan.Zero, url);

    private static Update WebAppUpdate(string data, long fromUserId = AllowedUserId, ChatType chatType = ChatType.Private) =>
        NonTextUpdate(message => message.WebAppData = new WebAppData { Data = data, ButtonText = "📅 Escolher data e hora" }, fromUserId, chatType);

    private static string PickerPayload(string quando, int id = 1234) => $$"""{"id":{{id}},"quando":"{{quando}}"}""";

    private static (string Text, string? Url) SoleKeyboardButton(ReplyMarkup? markup)
    {
        var keyboard = Assert.IsType<ReplyKeyboardMarkup>(markup);
        var button = Assert.Single(keyboard.Keyboard.SelectMany(row => row));
        return (button.Text, button.WebApp?.Url);
    }

    private static void AssertPickerButtonOffered(Resposta reply, string expectedText, string expectedUrl)
    {
        Assert.Equal(expectedText, reply.Envio!.Texto);
        Assert.Equal(("📅 Escolher data e hora", expectedUrl), SoleKeyboardButton(reply.Envio.Teclado));
    }

    private static void AssertKeyboardRemoved(Resposta reply, string expectedText)
    {
        Assert.Equal(expectedText, reply.Envio!.Texto);
        Assert.IsType<ReplyKeyboardRemove>(reply.Envio.Teclado);
    }

    // ----- Oferecer o seletor depois do /lembrete -----

    [Fact]
    public async Task Sem_URL_do_Mini_App_o_lembrete_oferece_so_os_atalhos()
    {
        var reply = await CreateLembrete();

        Assert.NotNull(reply.Envio);
        Assert.Null(reply.SegundoEnvio);
    }

    [Fact]
    public async Task Com_URL_do_Mini_App_o_lembrete_oferece_tambem_o_botao_do_seletor_em_outra_mensagem()
    {
        var reply = await MiniAppHandler().HandleAsync(TextUpdate("/lembrete Ligar pro banco", messageId: 1234), CancellationToken.None);

        Assert.Equal("⏰ Quando devo te lembrar?", reply.Envio!.Texto);
        Assert.Equal(5, ButtonsOf(reply.Envio.Teclado).Length);
        AssertPickerButtonOffered(
            new Resposta(Envio: reply.SegundoEnvio), "📅 Ou escolha outra data e hora", "https://rapha.github.io/marvim-miniapp/?id=1234");
        var keyboard = Assert.IsType<ReplyKeyboardMarkup>(reply.SegundoEnvio!.Teclado);
        Assert.True(keyboard.OneTimeKeyboard);
        Assert.True(keyboard.ResizeKeyboard);
    }

    [Theory]
    [InlineData("https://rapha.github.io/marvim-miniapp/index.html", "https://rapha.github.io/marvim-miniapp/index.html?id=1234")]
    [InlineData("https://rapha.github.io/marvim-miniapp/index.html?tema=escuro", "https://rapha.github.io/marvim-miniapp/index.html?tema=escuro&id=1234")]
    public async Task O_id_do_Lembrete_vai_na_URL_do_botao_com_ou_sem_query_na_URL_configurada(string configured, string expected)
    {
        var reply = await MiniAppHandler(configured).HandleAsync(TextUpdate("/lembrete Ligar pro banco", messageId: 1234), CancellationToken.None);

        Assert.Equal(expected, SoleKeyboardButton(reply.SegundoEnvio!.Teclado).Url);
    }

    [Fact]
    public async Task Lembrete_reprocessado_ainda_aguardando_horario_reoferece_o_seletor()
    {
        var handler = MiniAppHandler();
        await handler.HandleAsync(TextUpdate("/lembrete Ligar pro banco", messageId: 1234), CancellationToken.None);

        var again = await handler.HandleAsync(TextUpdate("/lembrete Ligar pro banco", messageId: 1234), CancellationToken.None);

        Assert.Single(LembreteFiles());
        Assert.NotNull(again.SegundoEnvio);
    }

    [Fact]
    public async Task Lembrete_reprocessado_depois_de_agendado_so_reenvia_a_confirmacao()
    {
        var handler = MiniAppHandler();
        await handler.HandleAsync(TextUpdate("/lembrete Ligar pro banco", messageId: 1234), CancellationToken.None);
        await handler.HandleAsync(CallbackUpdate(data: "lem:1234:+15m"), CancellationToken.None);

        var again = await handler.HandleAsync(TextUpdate("/lembrete Ligar pro banco", messageId: 1234), CancellationToken.None);

        Assert.Equal("⏰ Lembrete agendado para qui 08/10 às 14:47", again.Envio!.Texto);
        Assert.Null(again.SegundoEnvio);
    }

    // ----- Receber o horário do seletor -----

    [Fact]
    public async Task Horario_do_seletor_agenda_o_Lembrete_confirma_e_remove_o_teclado_de_resposta()
    {
        var handler = MiniAppHandler();
        await handler.HandleAsync(TextUpdate("/lembrete Ligar pro banco", messageId: 1234), CancellationToken.None);

        var reply = await handler.HandleAsync(WebAppUpdate(PickerPayload("2026-10-09T09:00")), CancellationToken.None);

        AssertKeyboardRemoved(reply, "⏰ Lembrete agendado para sex 09/10 às 09:00");
        Assert.Null(reply.SegundoEnvio);
        Assert.Equal(
            "---\ncreated: 2026-10-08T14:32:05+01:00\nsource: telegram\ntelegram_message_id: 1234\n" +
            "status: pendente\nremind_at: 2026-10-09T09:00:00+01:00\ntentativas: 0\nproxima_tentativa:\n---\n\nLigar pro banco",
            SoleLembreteContent());
    }

    [Fact]
    public async Task Horario_do_seletor_com_segundos_tambem_vale()
    {
        await CreateLembrete();

        var reply = await _handler.HandleAsync(WebAppUpdate(PickerPayload("2026-10-09T09:00:30")), CancellationToken.None);

        AssertKeyboardRemoved(reply, "⏰ Lembrete agendado para sex 09/10 às 09:00");
        Assert.Contains("\nremind_at: 2026-10-09T09:00:30+01:00\n", SoleLembreteContent());
    }

    [Fact]
    public async Task Horario_de_uma_hora_que_se_repete_na_mudanca_de_hora_vale_a_primeira_ocorrencia()
    {
        SetClock("2026-10-24T12:00:00Z");
        await CreateLembrete();

        // Na madrugada de 25/10/2026 o relógio volta de 02:00 para 01:00: 01:30 acontece duas vezes.
        var reply = await _handler.HandleAsync(WebAppUpdate(PickerPayload("2026-10-25T01:30")), CancellationToken.None);

        AssertKeyboardRemoved(reply, "⏰ Lembrete agendado para dom 25/10 às 01:30");
        Assert.Contains("\nremind_at: 2026-10-25T01:30:00+01:00\n", SoleLembreteContent());
    }

    [Fact]
    public async Task Horario_no_passado_avisa_reoferece_o_seletor_e_nao_muda_o_Lembrete()
    {
        var handler = MiniAppHandler();
        await handler.HandleAsync(TextUpdate("/lembrete Ligar pro banco", messageId: 1234), CancellationToken.None);
        var before = SoleLembreteContent();

        var reply = await handler.HandleAsync(WebAppUpdate(PickerPayload("2026-10-08T14:32")), CancellationToken.None); // 14:32:00, e agora são 14:32:05

        AssertPickerButtonOffered(reply, "Esse horário já passou", "https://rapha.github.io/marvim-miniapp/?id=1234");
        Assert.Equal(before, SoleLembreteContent());
    }

    [Fact]
    public async Task Horario_no_futuro_imediato_ja_vale()
    {
        await CreateLembrete();

        var reply = await _handler.HandleAsync(WebAppUpdate(PickerPayload("2026-10-08T14:33")), CancellationToken.None);

        AssertKeyboardRemoved(reply, "⏰ Lembrete agendado para qui 08/10 às 14:33");
    }

    [Fact]
    public async Task Horario_que_nao_existe_na_mudanca_de_hora_avisa_e_reoferece_o_seletor()
    {
        SetClock("2027-03-27T12:00:00Z");
        var handler = MiniAppHandler();
        await handler.HandleAsync(TextUpdate("/lembrete Ligar pro banco", messageId: 1234), CancellationToken.None);

        // Na madrugada de 28/03/2027 o relógio salta de 01:00 para 02:00: 01:30 não existe.
        var reply = await handler.HandleAsync(WebAppUpdate(PickerPayload("2027-03-28T01:30")), CancellationToken.None);

        AssertPickerButtonOffered(
            reply, "Esse horário não existe por causa da mudança de hora. Escolha outro", "https://rapha.github.io/marvim-miniapp/?id=1234");
        Assert.Contains("\nstatus: aguardando_horario\n", SoleLembreteContent());
    }

    [Fact]
    public async Task Hora_que_nao_existe_para_um_Lembrete_que_nao_existe_diz_que_nao_existe_mais_em_vez_de_reoferecer_o_seletor()
    {
        SetClock("2027-03-27T12:00:00Z");

        var reply = await MiniAppHandler().HandleAsync(WebAppUpdate(PickerPayload("2027-03-28T01:30", id: 999)), CancellationToken.None);

        AssertKeyboardRemoved(reply, "Esse Lembrete não existe mais");
    }

    [Fact]
    public async Task Hora_que_nao_existe_para_um_Lembrete_ja_agendado_diz_que_ja_foi_agendado_em_vez_de_reoferecer_o_seletor()
    {
        SetClock("2027-03-27T12:00:00Z");
        await CreateLembrete();
        await Tap("+15m");

        var reply = await MiniAppHandler().HandleAsync(WebAppUpdate(PickerPayload("2027-03-28T01:30")), CancellationToken.None);

        AssertKeyboardRemoved(reply, "Esse Lembrete já foi agendado");
    }

    [Fact]
    public async Task Sem_URL_configurada_o_aviso_de_horario_passado_nao_reoferece_botao_e_remove_o_teclado()
    {
        await CreateLembrete();

        var reply = await _handler.HandleAsync(WebAppUpdate(PickerPayload("2026-10-08T14:00")), CancellationToken.None);

        AssertKeyboardRemoved(reply, "Esse horário já passou");
    }

    [Fact]
    public async Task Horario_para_um_Lembrete_que_nao_existe_avisa_e_remove_o_teclado()
    {
        var reply = await _handler.HandleAsync(WebAppUpdate(PickerPayload("2026-10-09T09:00", id: 999)), CancellationToken.None);

        AssertKeyboardRemoved(reply, "Esse Lembrete não existe mais");
        Assert.Empty(LembreteFiles());
    }

    [Fact]
    public async Task Horario_para_um_Lembrete_ja_agendado_avisa_e_nao_muda_o_arquivo()
    {
        await CreateLembrete();
        await Tap("+15m");
        var before = SoleLembreteContent();

        var reply = await _handler.HandleAsync(WebAppUpdate(PickerPayload("2026-10-09T09:00")), CancellationToken.None);

        AssertKeyboardRemoved(reply, "Esse Lembrete já foi agendado");
        Assert.Equal(before, SoleLembreteContent());
    }

    [Theory]
    [InlineData("isto não é json")]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[1234,\"2026-10-09T09:00\"]")]
    [InlineData("{}")]
    [InlineData("""{"quando":"2026-10-09T09:00"}""")]
    [InlineData("""{"id":"1234","quando":"2026-10-09T09:00"}""")]
    [InlineData("""{"id":12.5,"quando":"2026-10-09T09:00"}""")]
    [InlineData("""{"id":99999999999,"quando":"2026-10-09T09:00"}""")]
    [InlineData("""{"id":1234}""")]
    [InlineData("""{"id":1234,"quando":42}""")]
    [InlineData("""{"id":1234,"quando":"amanhã"}""")]
    [InlineData("""{"id":1234,"quando":"2026-10-09"}""")]
    [InlineData("""{"id":1234,"quando":"2026-10-09T09:00:00+01:00"}""")]
    [InlineData("""{"id":1234,"quando":"2026-10-09T09:00Z"}""")]
    [InlineData("""{"id":1234,"quando":"2026-10-09 09:00"}""")]
    [InlineData("""{"id":1234,"quando":"1900-01-01T00:00"}""")] // antes de 2000 ou depois de 2100 não é um horário que alguém escolha
    [InlineData("""{"id":1234,"quando":"9999-12-31T23:59"}""")]
    public async Task Dados_invalidos_do_seletor_sao_recusados_sem_tocar_no_Vault(string data)
    {
        await CreateLembrete();
        var before = SoleLembreteContent();

        var reply = await _handler.HandleAsync(WebAppUpdate(data), CancellationToken.None);

        AssertKeyboardRemoved(reply, "Não consegui ler o horário do seletor");
        Assert.Equal(before, SoleLembreteContent());
    }

    [Fact]
    public async Task Dados_enormes_do_seletor_sao_recusados()
    {
        await CreateLembrete();

        var reply = await _handler.HandleAsync(WebAppUpdate(PickerPayload(new string('9', 5000))), CancellationToken.None);

        AssertKeyboardRemoved(reply, "Não consegui ler o horário do seletor");
        Assert.Contains("\nstatus: aguardando_horario\n", SoleLembreteContent());
    }

    [Fact]
    public async Task Horario_do_seletor_de_outro_usuario_e_ignorado()
    {
        await CreateLembrete();

        var reply = await _handler.HandleAsync(WebAppUpdate(PickerPayload("2026-10-09T09:00"), fromUserId: 999), CancellationToken.None);

        Assert.Equal(Resposta.Nenhuma, reply);
        Assert.Contains("\nstatus: aguardando_horario\n", SoleLembreteContent());
    }

    [Fact]
    public async Task Horario_do_seletor_fora_de_chat_privado_e_ignorado()
    {
        await CreateLembrete();

        var reply = await _handler.HandleAsync(WebAppUpdate(PickerPayload("2026-10-09T09:00"), chatType: ChatType.Group), CancellationToken.None);

        Assert.Equal(Resposta.Nenhuma, reply);
        Assert.Contains("\nstatus: aguardando_horario\n", SoleLembreteContent());
    }

    [Fact]
    public async Task Falha_ao_gravar_o_horario_do_seletor_vira_resposta_de_erro_sem_lancar()
    {
        await CreateLembrete();
        var path = SoleLembretePath();

        Resposta reply;
        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
            reply = await _handler.HandleAsync(WebAppUpdate(PickerPayload("2026-10-09T09:00")), CancellationToken.None);

        AssertKeyboardRemoved(reply, "❌ Erro ao salvar lembrete");
    }

    [Fact]
    public async Task Mensagem_que_nao_e_texto_nem_dados_do_seletor_continua_recusada()
    {
        var reply = await _handler.HandleAsync(NonTextUpdate(m => m.Sticker = AnySticker()), CancellationToken.None);

        Assert.Equal(Resposta.Texto("Por enquanto só aceito texto, imagens e mensagens de voz"), reply);
    }
}
