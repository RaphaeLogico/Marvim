namespace MarvimAssistant.Tests;

public sealed partial class TelegramUpdateHandlerTests
{
    private const string SemHorarioHint = "Responda a esta mensagem com outro áudio ou texto dizendo o dia e a hora.";

    // O relógio dos testes é quinta, 08/10/2026, 14:32:05 em Lisboa.
    private static Intencao UmLembrete(string? quando, PeriodoDoDia? periodo = null, string? texto = "ligar pro banco") =>
        new(AcaoDaFala.Lembrete, [], TipoDeLista.Semana, texto, quando, periodo);

    private static readonly string[] ConfirmarEDescartar = ["✅ Confirmar → voz:c:2000", "❌ Descartar → voz:d:2000"];

    // ----- A prévia resolve o horário falado -----

    [Theory]
    [InlineData("2026-10-09", PeriodoDoDia.Manha, "sex 09/10 às 09:00")]
    [InlineData("2026-10-09", PeriodoDoDia.Tarde, "sex 09/10 às 15:00")]
    [InlineData("2026-10-09", PeriodoDoDia.Noite, "sex 09/10 às 20:00")]
    [InlineData("2026-10-09T10:00", null, "sex 09/10 às 10:00")]
    [InlineData("2026-10-09T10:00", PeriodoDoDia.Noite, "sex 09/10 às 10:00")] // a hora vale mais que o período
    [InlineData("15:00", null, "qui 08/10 às 15:00")] // ainda não passou hoje
    [InlineData("10:00", null, "sex 09/10 às 10:00")] // já passou hoje: amanhã
    [InlineData(null, PeriodoDoDia.Noite, "qui 08/10 às 20:00")]
    [InlineData(null, PeriodoDoDia.Tarde, "qui 08/10 às 15:00")]
    [InlineData(null, PeriodoDoDia.Manha, "sex 09/10 às 09:00")]
    public async Task Previa_do_Lembrete_mostra_o_que_lembrar_e_quando(string? quando, PeriodoDoDia? periodo, string esperado)
    {
        ElaDiz("me lembra de ligar pro banco", UmLembrete(quando, periodo));

        var reply = await EnviarVoz();

        Assert.Equal($"🎙️ \"me lembra de ligar pro banco\"\n→ ⏰ ligar pro banco · {esperado}\n{AjudaDeCorrecao}", reply.Envio!.Texto);
        Assert.Equal(ConfirmarEDescartar, ButtonsOf(reply.Envio.Teclado));
        Assert.False(Directory.Exists(LembretesFolder)); // a prévia não grava nada
    }

    [Theory]
    [InlineData(null, "não identifiquei quando te lembrar")]
    [InlineData("", "não identifiquei quando te lembrar")]
    [InlineData("2026-10-09", "não identifiquei quando te lembrar")] // só o dia
    [InlineData("amanhã", "não identifiquei quando te lembrar")]
    [InlineData("2026-10-07T10:00", "esse horário já passou")]
    [InlineData("2026-10-08T14:32", "esse horário já passou")]
    public async Task Lembrete_sem_horario_nao_tem_Confirmar_e_pede_o_dia_e_a_hora(string? quando, string motivo)
    {
        ElaDiz("me lembra de ligar pro banco", UmLembrete(quando));

        var reply = await EnviarVoz();

        Assert.Equal($"🎙️ \"me lembra de ligar pro banco\"\n→ ⏰ ligar pro banco · {motivo}\n{SemHorarioHint}", reply.Envio!.Texto);
        Assert.Equal(["❌ Descartar → voz:d:2000"], ButtonsOf(reply.Envio.Teclado));
        Assert.False(Directory.Exists(LembretesFolder));
    }

    [Fact]
    public async Task Hora_que_nao_existe_na_mudanca_de_hora_nao_tem_horario()
    {
        SetClock("2027-03-27T12:00:00Z"); // a próxima mudança de hora: em 28/03/2027 o relógio de Lisboa salta da 01:00 para as 02:00
        ElaDiz("me lembra de ligar pro banco", UmLembrete("2027-03-28T01:30"));

        var reply = await EnviarVoz();

        Assert.Contains("→ ⏰ ligar pro banco · esse horário não existe por causa da mudança de hora\n", reply.Envio!.Texto);
        Assert.Equal(["❌ Descartar → voz:d:2000"], ButtonsOf(reply.Envio.Teclado));
    }

    [Fact]
    public async Task A_IA_recebe_a_hora_de_Lisboa_para_resolver_amanha_e_sexta()
    {
        ElaDiz("me lembra amanhã", UmLembrete("2026-10-09T10:00"));

        await EnviarVoz();

        Assert.Equal(new DateTimeOffset(2026, 10, 8, 14, 32, 5, TimeSpan.FromHours(1)), Assert.Single(_interpretacao.Calls).AgoraEmLisboa);
    }

    [Fact]
    public async Task Lembrete_sem_texto_da_IA_usa_a_transcricao()
    {
        ElaDiz("me lembra amanhã às 10", UmLembrete("2026-10-09T10:00", texto: null));

        var reply = await EnviarVoz();

        Assert.Contains("→ ⏰ me lembra amanhã às 10 · sex 09/10 às 10:00\n", reply.Envio!.Texto);
    }

    // ----- Confirmar -----

    [Fact]
    public async Task Confirmar_cria_o_Lembrete_ja_pendente_e_mostra_o_agendado_com_o_botao_Cancelar()
    {
        ElaDiz("me lembra amanhã de manhã de ligar pro banco", UmLembrete("2026-10-09", PeriodoDoDia.Manha));
        await EnviarVoz();

        var reply = await TocarVoz('c');

        Assert.Equal("⏰ Lembrete agendado para sex 09/10 às 09:00", reply.Edicao!.Texto);
        Assert.Equal(["Cancelar → lem:2000:cancelar"], ButtonsOf(reply.Edicao.Teclado));
        Assert.Equal(new RespostaDeCallback(), reply.Callback);
        Assert.Equal(["2026-10-08 1432 - ligar pro banco.md"], LembreteFiles());
        Assert.Equal(
            "---\ncreated: 2026-10-08T14:32:05+01:00\nsource: telegram\ntelegram_message_id: 2000\n" +
            "status: pendente\nremind_at: 2026-10-09T09:00:00+01:00\ntentativas: 0\nproxima_tentativa:\n---\n\nligar pro banco",
            SoleLembreteContent());
        Assert.Null(Confirmacoes.Obter<ConfirmacaoDeVoz>(2000));
        Assert.Empty(InboxFiles());
    }

    [Fact]
    public async Task O_Lembrete_da_voz_nunca_oferece_os_horarios_nem_o_Mini_App()
    {
        ElaDiz("x", UmLembrete("2026-10-09T10:00"));
        var previa = await EnviarVoz();

        var confirmado = await TocarVoz('c');

        Assert.DoesNotContain(ButtonsOf(previa.Envio!.Teclado), b => b.Contains("lem:"));
        Assert.Null(previa.SegundoEnvio);
        Assert.Null(confirmado.Envio);
        Assert.Null(confirmado.SegundoEnvio);
    }

    [Fact]
    public async Task O_botao_Cancelar_do_Lembrete_da_voz_funciona_como_o_dos_outros()
    {
        ElaDiz("x", UmLembrete("2026-10-09T10:00"));
        await EnviarVoz();
        await TocarVoz('c');

        var cancel = await _handler.HandleAsync(CallbackUpdate(data: "lem:2000:cancelar"), CancellationToken.None);

        Assert.Equal("❌ Lembrete cancelado", cancel.Edicao!.Texto);
        Assert.Contains("status: cancelado", SoleLembreteContent());
    }

    [Fact]
    public async Task O_disparo_enxerga_o_Lembrete_da_voz_como_qualquer_outro()
    {
        ElaDiz("x", UmLembrete("2026-10-09T10:00"));
        await EnviarVoz();
        await TocarVoz('c');

        var antes = await _lembretes.ListDueAsync(new DateTimeOffset(2026, 10, 9, 9, 59, 0, TimeSpan.FromHours(1)), CancellationToken.None);
        var depois = await _lembretes.ListDueAsync(new DateTimeOffset(2026, 10, 9, 10, 0, 0, TimeSpan.FromHours(1)), CancellationToken.None);

        Assert.Empty(antes);
        var due = Assert.Single(depois);
        Assert.Equal(("ligar pro banco", 2000), (due.Texto, due.MessageId));
    }

    [Fact]
    public async Task Confirmar_uma_previa_sem_horario_forjando_o_toque_nao_grava_nada()
    {
        ElaDiz("x", UmLembrete(null));
        await EnviarVoz();

        var reply = await TocarVoz('c');

        Assert.Equal(Aviso("não identifiquei quando te lembrar"), reply);
        Assert.False(Directory.Exists(LembretesFolder));
        Assert.NotNull(Confirmacoes.Obter<ConfirmacaoDeVoz>(2000));
    }

    [Fact]
    public async Task Horario_que_passou_entre_a_previa_e_o_toque_nao_vira_amanha_e_a_previa_perde_o_Confirmar()
    {
        ElaDiz("me lembra às 14:40", UmLembrete("14:40"));
        var previa = await EnviarVoz();
        Assert.Contains("· qui 08/10 às 14:40\n", previa.Envio!.Texto);
        _clock.Advance(TimeSpan.FromMinutes(15));

        var reply = await TocarVoz('c');

        Assert.Equal("Esse horário já passou", reply.Callback!.Toast);
        Assert.Equal($"🎙️ \"me lembra às 14:40\"\n→ ⏰ ligar pro banco · esse horário já passou\n{SemHorarioHint}", reply.Edicao!.Texto);
        Assert.Equal(["❌ Descartar → voz:d:2000"], ButtonsOf(reply.Edicao.Teclado));
        Assert.False(Directory.Exists(LembretesFolder));
        // Um segundo toque (num Confirmar que já não existe na prévia nova) também não grava nada.
        Assert.Equal(Aviso("esse horário já passou"), await TocarVoz('c'));
    }

    [Fact]
    public async Task Falha_do_Vault_avisa_e_a_Confirmacao_continua_para_tentar_de_novo()
    {
        ElaDiz("x", UmLembrete("2026-10-09T10:00"));
        await EnviarVoz();
        Directory.Delete(_vault, recursive: true);

        var failed = await TocarVoz('c');
        Directory.CreateDirectory(_vault);
        var again = await TocarVoz('c');

        Assert.Equal(Aviso("❌ Erro ao salvar lembrete"), failed);
        Assert.StartsWith("⏰ Lembrete agendado", again.Edicao!.Texto);
        Assert.Single(LembreteFiles());
    }

    [Fact]
    public async Task Confirmar_reaproveita_o_Lembrete_que_uma_tentativa_anterior_deixou_aguardando_horario()
    {
        ElaDiz("x", UmLembrete("2026-10-09T10:00"));
        await EnviarVoz();
        await _lembretes.CreateOrGetAsync(2000, new DateTime(2026, 10, 8, 13, 32, 5, DateTimeKind.Utc), "ligar pro banco", CancellationToken.None);

        var reply = await TocarVoz('c');

        Assert.Equal("⏰ Lembrete agendado para sex 09/10 às 10:00", reply.Edicao!.Texto);
        Assert.Single(LembreteFiles());
        Assert.Contains("status: pendente", SoleLembreteContent());
    }

    [Fact]
    public async Task Confirmar_depois_de_um_agendamento_cuja_resposta_se_perdeu_mostra_o_horario_do_arquivo()
    {
        ElaDiz("x", UmLembrete("2026-10-09T10:00"));
        await EnviarVoz();
        await _lembretes.CreateOrGetAsync(2000, new DateTime(2026, 10, 8, 13, 32, 5, DateTimeKind.Utc), "ligar pro banco", CancellationToken.None);
        await _lembretes.ScheduleAsync(2000, new DateTimeOffset(2026, 10, 10, 8, 0, 0, TimeSpan.FromHours(1)), _clock.GetUtcNow(), CancellationToken.None);

        var reply = await TocarVoz('c');

        Assert.Equal("⏰ Lembrete agendado para sáb 10/10 às 08:00", reply.Edicao!.Texto);
        Assert.Contains("\nremind_at: 2026-10-10T08:00:00+01:00\n", SoleLembreteContent());
    }

    [Fact]
    public async Task Lembrete_ja_cancelado_ou_enviado_nao_e_reagendado()
    {
        ElaDiz("x", UmLembrete("2026-10-09T10:00"));
        await EnviarVoz();
        await _lembretes.CreateOrGetAsync(2000, new DateTime(2026, 10, 8, 13, 32, 5, DateTimeKind.Utc), "ligar pro banco", CancellationToken.None);
        await _lembretes.CancelAsync(2000, CancellationToken.None);

        var reply = await TocarVoz('c');

        Assert.Equal(Aviso("Esse Lembrete já foi agendado"), reply);
        Assert.Contains("status: cancelado", SoleLembreteContent());
    }

    // ----- Descartar -----

    [Fact]
    public async Task Descartar_nao_cria_Lembrete()
    {
        ElaDiz("x", UmLembrete("2026-10-09T10:00"));
        await EnviarVoz();

        var reply = await TocarVoz('d');

        Assert.Equal("🗑️ Descartado", reply.Edicao!.Texto);
        Assert.False(Directory.Exists(LembretesFolder));
    }

    [Fact]
    public async Task Descartar_cancela_o_Lembrete_que_uma_tentativa_de_Confirmar_que_falhou_deixou_para_tras()
    {
        ElaDiz("x", UmLembrete("2026-10-09T10:00"));
        await EnviarVoz();
        await _lembretes.CreateOrGetAsync(2000, new DateTime(2026, 10, 8, 13, 32, 5, DateTimeKind.Utc), "ligar pro banco", CancellationToken.None);

        await TocarVoz('d');

        Assert.Contains("status: cancelado", SoleLembreteContent());
    }

    // ----- Correção -----

    [Fact]
    public async Task Corrigir_um_Lembrete_sem_horario_com_o_dia_e_a_hora_libera_o_Confirmar()
    {
        ElaDiz("me lembra de ligar pro banco", UmLembrete(null));
        var primeira = await EnviarVoz();
        _interpretacao.PorFala["amanhã às 10"] = UmLembrete("2026-10-09T10:00");

        var correcao = await Corrigir(primeira, "amanhã às 10");

        Assert.Equal("me lembra de ligar pro banco", _interpretacao.Calls[^1].FalaAnterior);
        Assert.Equal(
            $"🎙️ \"me lembra de ligar pro banco ➜ amanhã às 10\"\n→ ⏰ ligar pro banco · sex 09/10 às 10:00\n{AjudaDeCorrecao}",
            correcao.Envio!.Texto);
        Assert.Equal(["✅ Confirmar → voz:c:2001", "❌ Descartar → voz:d:2001"], ButtonsOf(correcao.Envio.Teclado));
        Assert.Equal(new EdicaoDeOutraMensagem(3001, "↩️ Corrigido abaixo"), correcao.EdicaoDeOutra);

        var confirmado = await TocarVoz('c', 2001);

        Assert.Equal("⏰ Lembrete agendado para sex 09/10 às 10:00", confirmado.Edicao!.Texto);
        Assert.Equal(["Cancelar → lem:2001:cancelar"], ButtonsOf(confirmado.Edicao.Teclado));
        Assert.Contains("telegram_message_id: 2001", SoleLembreteContent());
    }

    [Fact]
    public async Task A_previa_sem_horario_tambem_pode_ser_corrigida_por_resposta()
    {
        ElaDiz("me lembra de ligar pro banco", UmLembrete(null));
        var primeira = await EnviarVoz();
        Assert.Contains(SemHorarioHint, primeira.Envio!.Texto);
        _interpretacao.PorFala["às 15h"] = UmLembrete("15:00");

        var correcao = await Corrigir(primeira, "às 15h");

        Assert.Contains("→ ⏰ ligar pro banco · qui 08/10 às 15:00\n", correcao.Envio!.Texto);
    }

    [Fact]
    public async Task Corrigir_um_Lembrete_para_compras_muda_o_destino()
    {
        ElaDiz("me lembra de comprar leite", UmLembrete("2026-10-09T10:00", texto: "comprar leite"));
        var primeira = await EnviarVoz();
        _interpretacao.PorFala["não, anota na lista"] = UmaCompra(TipoDeLista.Semana, "leite");

        var correcao = await Corrigir(primeira, "não, anota na lista");

        Assert.Contains("→ 🛒 Lista da Semana: leite\n", correcao.Envio!.Texto);
        Assert.False(Directory.Exists(LembretesFolder));
    }
}
