using System.Globalization;
using System.Text.Json;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.ReplyMarkups;

namespace MarvimAssistant.Tests;

public sealed partial class TelegramUpdateHandlerTests
{
    private string LembretesFolder => Path.Combine(_vault, "Lembretes");

    private string[] LembreteFiles() =>
        Directory.Exists(LembretesFolder)
            ? Directory.GetFiles(LembretesFolder).Select(f => Path.GetFileName(f)).ToArray()
            : [];

    private string SoleLembretePath() => Path.Combine(LembretesFolder, Assert.Single(LembreteFiles()));

    private string SoleLembreteContent() => File.ReadAllText(SoleLembretePath());

    private static string[] ButtonsOf(ReplyMarkup? keyboard) =>
        ((InlineKeyboardMarkup)keyboard!).InlineKeyboard.SelectMany(row => row).Select(b => $"{b.Text} → {b.CallbackData}").ToArray();

    private Task<Resposta> CreateLembrete(string text = "Ligar pro banco", int messageId = 1234) =>
        _handler.HandleAsync(TextUpdate($"/lembrete {text}", messageId: messageId), CancellationToken.None);

    /// <summary>Toca num botão de Lembrete. Sem <paramref name="keyboardSentAt"/>, o teclado acabou de ser enviado (no relógio atual).</summary>
    private Task<Resposta> Tap(string choice, int messageId = 1234, string? keyboardSentAt = null) =>
        _handler.HandleAsync(
            CallbackUpdate(
                data: $"lem:{messageId}:{choice}",
                message: BotMessageSentAt(keyboardSentAt is null ? _clock.GetUtcNow() : DateTimeOffset.Parse(keyboardSentAt, CultureInfo.InvariantCulture))),
            CancellationToken.None);

    private void SetClock(string utc) => _clock.SetUtcNow(DateTimeOffset.Parse(utc, CultureInfo.InvariantCulture));

    private static readonly Resposta TimeAlreadyPassed = new(Callback: new RespostaDeCallback("Esse horário já passou"));

    /// <summary>Edita o Lembrete à mão como o usuário no Obsidian: troca um trecho do arquivo por outro.</summary>
    private static async Task EditLembrete(string path, string from, string to) =>
        await File.WriteAllTextAsync(path, (await File.ReadAllTextAsync(path)).Replace(from, to));

    [Fact]
    public async Task Lembrete_e_gravado_aguardando_horario_e_oferece_os_horarios()
    {
        var reply = await CreateLembrete();

        Assert.Equal("⏰ Quando devo te lembrar?", reply.Envio!.Texto);
        Assert.Equal(
            [
                "+15m → lem:1234:+15m",
                "+30m → lem:1234:+30m",
                "+1h → lem:1234:+1h",
                "Hoje 20:00 → lem:1234:hoje",
                "Amanhã 09:00 → lem:1234:amanha",
            ],
            ButtonsOf(reply.Envio.Teclado));
        Assert.Equal(["2026-10-08 1432 - Ligar pro banco.md"], LembreteFiles());
        Assert.Equal(
            "---\ncreated: 2026-10-08T14:32:05+01:00\nsource: telegram\ntelegram_message_id: 1234\n" +
            "status: aguardando_horario\nremind_at:\ntentativas: 0\nproxima_tentativa:\n---\n\nLigar pro banco",
            SoleLembreteContent());
    }

    [Fact]
    public async Task Hoje_20h_so_aparece_antes_das_20h_em_Lisboa()
    {
        SetClock("2026-10-08T18:59:59Z"); // 19:59:59 em Lisboa (horário de verão)
        var before = await CreateLembrete();

        SetClock("2026-10-08T19:00:00Z"); // 20:00 em Lisboa
        var atEight = await CreateLembrete(messageId: 1235);

        Assert.Contains("Hoje 20:00 → lem:1234:hoje", ButtonsOf(before.Envio!.Teclado));
        Assert.Equal(
            ["+15m → lem:1235:+15m", "+30m → lem:1235:+30m", "+1h → lem:1235:+1h", "Amanhã 09:00 → lem:1235:amanha"],
            ButtonsOf(atEight.Envio!.Teclado));
    }

    [Theory]
    [InlineData("2026-10-08T13:32:05Z", "+15m", "2026-10-08T14:47:05+01:00", "qui 08/10 às 14:47")]
    [InlineData("2026-10-08T13:32:05Z", "+30m", "2026-10-08T15:02:05+01:00", "qui 08/10 às 15:02")]
    [InlineData("2026-10-08T13:32:05Z", "+1h", "2026-10-08T15:32:05+01:00", "qui 08/10 às 15:32")]
    [InlineData("2026-10-08T13:32:05Z", "hoje", "2026-10-08T20:00:00+01:00", "qui 08/10 às 20:00")]
    [InlineData("2026-10-08T13:32:05Z", "amanha", "2026-10-09T09:00:00+01:00", "sex 09/10 às 09:00")]
    // O horário de verão acaba na madrugada seguinte: 09:00 de amanhã já é +00:00.
    [InlineData("2026-10-24T12:00:00Z", "amanha", "2026-10-25T09:00:00+00:00", "dom 25/10 às 09:00")]
    // O horário de verão começa na madrugada seguinte: 09:00 de amanhã já é +01:00.
    [InlineData("2027-03-27T12:00:00Z", "amanha", "2027-03-28T09:00:00+01:00", "dom 28/03 às 09:00")]
    // +1h atravessa a virada para o horário de inverno (01:30 de verão + 1h = 01:30 de inverno).
    [InlineData("2026-10-25T00:30:00Z", "+1h", "2026-10-25T01:30:00+00:00", "dom 25/10 às 01:30")]
    public async Task Botao_de_horario_agenda_o_Lembrete_e_confirma_na_mensagem_dos_botoes(
        string nowUtc, string choice, string expectedRemindAt, string expectedWhen)
    {
        SetClock(nowUtc);
        await CreateLembrete();

        var reply = await Tap(choice);

        Assert.Null(reply.Envio);
        Assert.Equal($"⏰ Lembrete agendado para {expectedWhen}", reply.Edicao!.Texto);
        Assert.Equal(["Cancelar → lem:1234:cancelar"], ButtonsOf(reply.Edicao.Teclado));
        Assert.Equal(new RespostaDeCallback(), reply.Callback);
        var content = SoleLembreteContent();
        Assert.Contains("\nstatus: pendente\n", content);
        Assert.Contains($"\nremind_at: {expectedRemindAt}\n", content);
        Assert.EndsWith("\n\nLigar pro banco", content);
    }

    [Fact]
    public async Task Agendar_preserva_propriedades_acrescentadas_pelo_usuario_e_as_quebras_de_linha()
    {
        await CreateLembrete();
        var path = SoleLembretePath();
        var edited = (await File.ReadAllTextAsync(path)).Replace("tentativas: 0\n", "tentativas: 0\nprioridade: alta\n").Replace("\n", "\r\n");
        await File.WriteAllTextAsync(path, edited);

        await Tap("+15m");

        Assert.Equal(
            "---\r\ncreated: 2026-10-08T14:32:05+01:00\r\nsource: telegram\r\ntelegram_message_id: 1234\r\n" +
            "status: pendente\r\nremind_at: 2026-10-08T14:47:05+01:00\r\ntentativas: 0\r\nprioridade: alta\r\nproxima_tentativa:\r\n---\r\n\r\nLigar pro banco",
            await File.ReadAllTextAsync(path));
    }

    [Fact]
    public async Task Hoje_20h_num_teclado_velho_depois_das_20h_avisa_e_nao_agenda()
    {
        await CreateLembrete();
        SetClock("2026-10-08T19:30:00Z"); // 20:30 em Lisboa

        var reply = await Tap("hoje");

        Assert.Equal(TimeAlreadyPassed, reply);
        Assert.Contains("\nstatus: aguardando_horario\n", SoleLembreteContent());
    }

    [Fact]
    public async Task Hoje_20h_de_um_teclado_de_ontem_avisa_e_nao_agenda_para_hoje()
    {
        await CreateLembrete();
        SetClock("2026-10-09T09:00:00Z"); // sex 10:00 em Lisboa; o teclado é de qui 14:32

        var reply = await Tap("hoje", keyboardSentAt: "2026-10-08T13:32:05Z");

        Assert.Equal(TimeAlreadyPassed, reply);
        Assert.Contains("\nstatus: aguardando_horario\n", SoleLembreteContent());
    }

    [Fact]
    public async Task Amanha_9h_de_um_teclado_de_ontem_a_noite_agenda_para_o_dia_seguinte_ao_teclado()
    {
        SetClock("2026-10-08T21:00:00Z"); // qui 22:00 em Lisboa
        await CreateLembrete();
        SetClock("2026-10-09T07:00:00Z"); // sex 08:00 em Lisboa

        var reply = await Tap("amanha", keyboardSentAt: "2026-10-08T21:00:00Z");

        Assert.Equal("⏰ Lembrete agendado para sex 09/10 às 09:00", reply.Edicao!.Texto);
        Assert.Contains("\nremind_at: 2026-10-09T09:00:00+01:00\n", SoleLembreteContent());
    }

    [Fact]
    public async Task Amanha_9h_de_um_teclado_de_ontem_tocado_depois_das_9h_avisa_e_nao_agenda()
    {
        await CreateLembrete();
        SetClock("2026-10-09T09:00:00Z"); // sex 10:00 em Lisboa; o teclado é de qui 14:32

        var reply = await Tap("amanha", keyboardSentAt: "2026-10-08T13:32:05Z");

        Assert.Equal(TimeAlreadyPassed, reply);
        Assert.Contains("\nstatus: aguardando_horario\n", SoleLembreteContent());
    }

    [Fact]
    public async Task Mais_15_minutos_de_um_teclado_velho_conta_a_partir_do_toque()
    {
        await CreateLembrete();
        SetClock("2026-10-09T09:00:00Z"); // sex 10:00 em Lisboa; o teclado é de qui 14:32

        var reply = await Tap("+15m", keyboardSentAt: "2026-10-08T13:32:05Z");

        Assert.Equal("⏰ Lembrete agendado para sex 09/10 às 10:15", reply.Edicao!.Texto);
    }

    [Theory]
    [InlineData("hoje")]
    [InlineData("amanha")]
    public async Task Hoje_ou_amanha_numa_mensagem_que_o_Telegram_nao_mostra_mais_avisa_e_nao_agenda(string choice)
    {
        await CreateLembrete();
        // O JSON que a Bot API manda para uma mensagem antiga demais (InaccessibleMessage): sem conteúdo e com "date": 0.
        var update = JsonSerializer.Deserialize<Update>(
            $$"""
            {"update_id": 2, "callback_query": {"id": "cb-1", "from": {"id": {{AllowedUserId}}, "is_bot": false, "first_name": "Rapha"},
             "message": {"chat": {"id": {{AllowedUserId}}, "type": "private"}, "message_id": 77, "date": 0},
             "chat_instance": "ci", "data": "lem:1234:{{choice}}"
            }
            }
            """,
            JsonBotAPI.Options)!;

        var reply = await _handler.HandleAsync(update, CancellationToken.None);

        Assert.Equal(TimeAlreadyPassed, reply);
        Assert.Contains("\nstatus: aguardando_horario\n", SoleLembreteContent());
    }

    [Theory]
    [InlineData("hoje")]
    [InlineData("amanha")]
    public async Task Hoje_ou_amanha_num_toque_sem_a_mensagem_dos_botoes_avisa_e_nao_agenda(string choice)
    {
        await CreateLembrete();

        var reply = await _handler.HandleAsync(CallbackUpdate(data: $"lem:1234:{choice}", message: null), CancellationToken.None);

        Assert.Equal(TimeAlreadyPassed, reply);
        Assert.Contains("\nstatus: aguardando_horario\n", SoleLembreteContent());
    }

    [Fact]
    public async Task Segundo_toque_num_Lembrete_ja_agendado_so_avisa()
    {
        await CreateLembrete();
        await Tap("+15m");
        SetClock("2026-10-08T14:00:00Z");

        var reply = await Tap("+1h");

        Assert.Equal(new Resposta(Callback: new RespostaDeCallback("Esse Lembrete já foi agendado")), reply);
        Assert.Contains("\nremind_at: 2026-10-08T14:47:05+01:00\n", SoleLembreteContent());
    }

    [Fact]
    public async Task Toque_num_Lembrete_que_nao_existe_avisa()
    {
        var reply = await Tap("+15m", messageId: 999);

        Assert.Equal(new Resposta(Callback: new RespostaDeCallback("Esse Lembrete não existe mais")), reply);
        Assert.Empty(LembreteFiles());
    }

    [Fact]
    public async Task Comando_com_o_nome_do_bot_e_texto_em_varias_linhas_vira_um_Lembrete()
    {
        await _handler.HandleAsync(TextUpdate("/lembrete@marvim_bot Tirar roupa\nda máquina", messageId: 7), CancellationToken.None);

        Assert.Equal(["2026-10-08 1432 - Tirar roupa da.md"], LembreteFiles());
        Assert.EndsWith("\n\nTirar roupa\nda máquina", SoleLembreteContent());
    }

    [Fact]
    public async Task Lembrete_reprocessado_nao_cria_outro_e_reenvia_o_teclado()
    {
        await CreateLembrete();

        var again = await CreateLembrete();

        Assert.Single(LembreteFiles());
        Assert.Equal("⏰ Quando devo te lembrar?", again.Envio!.Texto);
        Assert.Equal(5, ButtonsOf(again.Envio.Teclado).Length);
    }

    [Fact]
    public async Task Lembrete_reprocessado_depois_de_agendado_reenvia_a_confirmacao()
    {
        await CreateLembrete();
        await Tap("+15m");

        var again = await CreateLembrete();

        Assert.Single(LembreteFiles());
        Assert.Equal("⏰ Lembrete agendado para qui 08/10 às 14:47", again.Envio!.Texto);
        Assert.Equal(["Cancelar → lem:1234:cancelar"], ButtonsOf(again.Envio.Teclado));
    }

    [Fact]
    public async Task Mensagens_diferentes_com_o_mesmo_titulo_nao_se_sobrescrevem()
    {
        await CreateLembrete(messageId: 1);
        await CreateLembrete(messageId: 2);

        Assert.Equal(
            ["2026-10-08 1432 - Ligar pro banco (2).md", "2026-10-08 1432 - Ligar pro banco.md"],
            LembreteFiles().Order(StringComparer.Ordinal).ToArray());
    }

    [Fact]
    public async Task Lembrete_nao_vira_Nota_nem_cria_Hub()
    {
        await CreateLembrete("Pagar luz #financas");

        Assert.Empty(InboxFiles());
        Assert.False(Directory.Exists(HubsFolder));
        Assert.EndsWith("\n\nPagar luz #financas", SoleLembreteContent());
        Assert.DoesNotContain("tags:", SoleLembreteContent());
    }

    [Fact]
    public async Task Falha_ao_gravar_o_Lembrete_vira_resposta_de_erro_sem_lancar()
    {
        await File.WriteAllTextAsync(LembretesFolder, "um arquivo no lugar da pasta");

        var reply = await CreateLembrete();

        Assert.Equal(Resposta.Texto("❌ Erro ao salvar lembrete"), reply);
    }

    [Fact]
    public async Task Lembrete_agendado_tem_exatamente_o_frontmatter_da_spec()
    {
        await CreateLembrete();

        await Tap("amanha");

        Assert.Equal(
            "---\ncreated: 2026-10-08T14:32:05+01:00\nsource: telegram\ntelegram_message_id: 1234\n" +
            "status: pendente\nremind_at: 2026-10-09T09:00:00+01:00\ntentativas: 0\nproxima_tentativa:\n---\n\nLigar pro banco",
            SoleLembreteContent());
    }

    [Fact]
    public async Task Callback_data_dos_botoes_cabe_nos_64_bytes_do_Telegram_mesmo_com_o_maior_id()
    {
        var reply = await CreateLembrete(messageId: int.MaxValue);

        var data = ((InlineKeyboardMarkup)reply.Envio!.Teclado!).InlineKeyboard.SelectMany(row => row).Select(b => b.CallbackData!).ToArray();
        Assert.All(data, d => Assert.True(System.Text.Encoding.UTF8.GetByteCount(d) <= 64, d));
        Assert.Equal(5, data.Length);
    }

    [Fact]
    public async Task Hoje_20h_clicado_as_20h_exatas_ja_passou()
    {
        await CreateLembrete();
        SetClock("2026-10-08T19:00:00Z"); // 20:00:00 em Lisboa

        var reply = await Tap("hoje");

        Assert.Equal(TimeAlreadyPassed, reply);
    }

    [Fact]
    public async Task Hoje_20h_velho_num_Lembrete_ja_agendado_diz_que_ja_foi_agendado()
    {
        await CreateLembrete();
        await Tap("+15m");
        SetClock("2026-10-08T19:30:00Z"); // 20:30 em Lisboa

        var reply = await Tap("hoje");

        Assert.Equal(new Resposta(Callback: new RespostaDeCallback("Esse Lembrete já foi agendado")), reply);
    }

    [Theory]
    [InlineData("enviado")]
    [InlineData("cancelado")]
    [InlineData("falhou")]
    public async Task Lembrete_reprocessado_que_ja_nao_aguarda_nem_esta_pendente_nao_responde(string status)
    {
        await CreateLembrete();
        var path = SoleLembretePath();
        await File.WriteAllTextAsync(path, (await File.ReadAllTextAsync(path)).Replace("status: aguardando_horario", $"status: {status}"));

        var again = await CreateLembrete();

        Assert.Equal(Resposta.Nenhuma, again);
        Assert.Single(LembreteFiles());
    }

    [Theory]
    [InlineData("status: aguardando_horario", "status: xyz")]
    [InlineData("status: aguardando_horario", "status:")]
    [InlineData("remind_at:\n", "remind_at: amanhã cedo\n")]
    public async Task Lembrete_reprocessado_com_frontmatter_invalido_nao_cria_outro_e_nao_responde(string from, string to)
    {
        await CreateLembrete();
        var path = SoleLembretePath();
        await EditLembrete(path, from, to);
        var edited = await File.ReadAllTextAsync(path);

        var again = await CreateLembrete();

        Assert.Equal(Resposta.Nenhuma, again);
        Assert.Single(LembreteFiles());
        Assert.Equal(edited, await File.ReadAllTextAsync(path));
    }

    [Fact]
    public async Task Lembrete_invalido_de_outra_mensagem_nao_impede_criar_um_novo()
    {
        await CreateLembrete(messageId: 1);
        await EditLembrete(SoleLembretePath(), "status: aguardando_horario", "status: xyz");

        var reply = await CreateLembrete("Pagar a luz", messageId: 2);

        Assert.Equal("⏰ Quando devo te lembrar?", reply.Envio!.Texto);
        Assert.Equal(2, LembreteFiles().Length);
    }

    [Fact]
    public async Task Agendar_acrescenta_o_remind_at_que_o_usuario_apagou()
    {
        await CreateLembrete();
        var path = SoleLembretePath();
        await File.WriteAllTextAsync(path, (await File.ReadAllTextAsync(path)).Replace("remind_at:\n", ""));

        await Tap("+15m");

        var content = await File.ReadAllTextAsync(path);
        Assert.Contains("\nstatus: pendente\n", content);
        Assert.Contains("\nremind_at: 2026-10-08T14:47:05+01:00\n", content);
    }

    [Fact]
    public async Task Delimitador_do_frontmatter_com_espacos_no_fim_ainda_agenda()
    {
        await CreateLembrete();
        var path = SoleLembretePath();
        await File.WriteAllTextAsync(path, (await File.ReadAllTextAsync(path)).Replace("---\n", "--- \n"));

        var reply = await Tap("+15m");

        Assert.NotNull(reply.Edicao);
        Assert.Contains("\nstatus: pendente\n", await File.ReadAllTextAsync(path));
    }

    [Fact]
    public async Task Lembrete_ilegivel_no_momento_nao_gera_duplicata_nem_diz_que_nao_existe()
    {
        await CreateLembrete();
        var path = SoleLembretePath();

        string created;
        string tapped;
        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            created = (await CreateLembrete()).Envio!.Texto;
            tapped = (await Tap("+15m")).Callback!.Toast!;
        }

        Assert.Equal("❌ Erro ao salvar lembrete", created);
        Assert.Equal("❌ Erro ao salvar lembrete", tapped);
        Assert.Single(LembreteFiles());
        Assert.Contains("\nstatus: aguardando_horario\n", SoleLembreteContent());
    }

    [Fact]
    public async Task Callback_de_Lembrete_de_outro_usuario_e_ignorado()
    {
        await CreateLembrete();

        var reply = await _handler.HandleAsync(CallbackUpdate(fromUserId: 999, data: "lem:1234:+15m"), CancellationToken.None);

        Assert.Equal(Resposta.Nenhuma, reply);
        Assert.Contains("\nstatus: aguardando_horario\n", SoleLembreteContent());
    }
}
