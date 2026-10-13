namespace MarvimAssistant.Tests;

public sealed class HorarioFaladoTests
{
    // Terça, 13/10/2026, 10:00 em Lisboa (horário de verão, +01:00).
    private static readonly DateTimeOffset Agora = new(2026, 10, 13, 10, 0, 0, TimeSpan.FromHours(1));

    private static HorarioResolvido Resolver(string? quando, PeriodoDoDia? periodo = null, DateTimeOffset? agora = null) =>
        HorarioFalado.Resolver(quando, periodo, agora ?? Agora);

    private static void AssertHorario(string esperado, HorarioResolvido resultado)
    {
        Assert.True(resultado.Ok, resultado.Motivo);
        Assert.Null(resultado.Motivo);
        Assert.Equal(DateTimeOffset.Parse(esperado, System.Globalization.CultureInfo.InvariantCulture), resultado.Horario);
        Assert.Equal(DateTimeOffset.Parse(esperado, System.Globalization.CultureInfo.InvariantCulture).Offset, resultado.Horario!.Value.Offset);
    }

    private static void AssertSem(string motivo, HorarioResolvido resultado)
    {
        Assert.False(resultado.Ok);
        Assert.Null(resultado.Horario);
        Assert.Equal(motivo, resultado.Motivo);
    }

    // ----- Data e hora -----

    [Theory]
    [InlineData("2026-10-14T10:00", "2026-10-14T10:00:00+01:00")]
    [InlineData("2026-10-14T10:00:00", "2026-10-14T10:00:00+01:00")]
    [InlineData("2026-10-14 10:00", "2026-10-14T10:00:00+01:00")]
    [InlineData("2026-10-14T9:05", "2026-10-14T09:05:00+01:00")]
    [InlineData("2026-10-14T10:00:00Z", "2026-10-14T10:00:00+01:00")] // sem fuso: um sufixo que a IA ponha é ignorado
    [InlineData("2026-10-14T10:00:00+02:00", "2026-10-14T10:00:00+01:00")]
    [InlineData("  2026-10-14T10:00  ", "2026-10-14T10:00:00+01:00")]
    [InlineData("2026-12-01T10:00", "2026-12-01T10:00:00+00:00")] // inverno: UTC+0
    [InlineData("2027-07-01T10:00", "2027-07-01T10:00:00+01:00")] // verão: UTC+1
    [InlineData("2026-10-13T10:01", "2026-10-13T10:01:00+01:00")] // hoje, um minuto depois de agora
    public void Data_e_hora_valem_como_hora_de_parede_de_Lisboa(string quando, string esperado)
    {
        AssertHorario(esperado, Resolver(quando));
    }

    [Fact]
    public void A_hora_explicita_vale_mais_que_o_periodo()
    {
        AssertHorario("2026-10-14T22:00:00+01:00", Resolver("2026-10-14T22:00", PeriodoDoDia.Noite));
        AssertHorario("2026-10-14T11:30:00+01:00", Resolver("2026-10-14T11:30", PeriodoDoDia.Tarde));
    }

    // ----- Data e período -----

    [Theory]
    [InlineData(PeriodoDoDia.Manha, "2026-10-14T09:00:00+01:00")]
    [InlineData(PeriodoDoDia.Tarde, "2026-10-14T15:00:00+01:00")]
    [InlineData(PeriodoDoDia.Noite, "2026-10-14T20:00:00+01:00")]
    public void Data_e_periodo_usam_9_15_e_20_horas(PeriodoDoDia periodo, string esperado)
    {
        AssertHorario(esperado, Resolver("2026-10-14", periodo));
    }

    [Fact]
    public void Data_com_a_hora_do_dia_zerada_e_um_horario_de_meia_noite_nao_um_periodo()
    {
        AssertHorario("2026-10-14T00:00:00+01:00", Resolver("2026-10-14T00:00"));
    }

    // ----- Só a hora ou só o período: hoje se ainda não passou, senão amanhã -----

    [Theory]
    [InlineData("15:00", "2026-10-13T15:00:00+01:00")]
    [InlineData("10:01", "2026-10-13T10:01:00+01:00")]
    [InlineData("9:00", "2026-10-14T09:00:00+01:00")] // já passou hoje
    [InlineData("10:00", "2026-10-14T10:00:00+01:00")] // agora mesmo conta como passado
    [InlineData("00:00", "2026-10-14T00:00:00+01:00")]
    [InlineData("15:00:00", "2026-10-13T15:00:00+01:00")]
    public void So_a_hora_e_hoje_se_ainda_nao_passou_senao_amanha(string quando, string esperado)
    {
        AssertHorario(esperado, Resolver(quando));
    }

    [Theory]
    [InlineData(PeriodoDoDia.Manha, "2026-10-14T09:00:00+01:00")] // 9h já passou
    [InlineData(PeriodoDoDia.Tarde, "2026-10-13T15:00:00+01:00")]
    [InlineData(PeriodoDoDia.Noite, "2026-10-13T20:00:00+01:00")]
    public void So_o_periodo_e_hoje_se_ainda_nao_passou_senao_amanha(PeriodoDoDia periodo, string esperado)
    {
        AssertHorario(esperado, Resolver(null, periodo));
    }

    [Fact]
    public void Quando_vazio_ou_so_com_periodo_usa_o_periodo()
    {
        AssertHorario("2026-10-13T20:00:00+01:00", Resolver("", PeriodoDoDia.Noite));
        AssertHorario("2026-10-13T20:00:00+01:00", Resolver("   ", PeriodoDoDia.Noite));
    }

    [Fact]
    public void Depois_das_20h_ate_a_noite_vai_para_amanha()
    {
        var tarde = new DateTimeOffset(2026, 10, 13, 23, 59, 0, TimeSpan.FromHours(1));

        AssertHorario("2026-10-14T20:00:00+01:00", Resolver(null, PeriodoDoDia.Noite, tarde));
        AssertHorario("2026-10-14T00:00:00+01:00", Resolver("00:00", null, tarde));
    }

    [Fact]
    public void Agora_em_outro_offset_e_convertido_para_Lisboa()
    {
        var utc = new DateTimeOffset(2026, 10, 13, 9, 0, 0, TimeSpan.Zero); // 10:00 em Lisboa

        AssertHorario("2026-10-13T15:00:00+01:00", Resolver("15:00", null, utc));
        AssertHorario("2026-10-14T09:00:00+01:00", Resolver("09:00", null, utc));
    }

    [Fact]
    public void Passando_da_meia_noite_em_Lisboa_a_data_de_hoje_e_a_de_Lisboa()
    {
        var utc = new DateTimeOffset(2026, 10, 13, 23, 30, 0, TimeSpan.Zero); // 00:30 do dia 14 em Lisboa

        AssertHorario("2026-10-14T09:00:00+01:00", Resolver(null, PeriodoDoDia.Manha, utc));
    }

    // ----- Sem horário -----

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("2026-10-14")] // só o dia
    [InlineData("amanhã")]
    [InlineData("daqui a 2 horas")]
    [InlineData("2026-13-40")]
    [InlineData("2026-10-14T25:00")]
    [InlineData("2026-10-14T10:61")]
    [InlineData("24:00")]
    [InlineData("10h")]
    [InlineData("10:5")]
    [InlineData("14/10/2026 10:00")]
    public void Sem_hora_nem_periodo_ou_em_formato_invalido_nao_ha_horario(string? quando)
    {
        AssertSem("não identifiquei quando te lembrar", Resolver(quando));
    }

    [Fact]
    public void Resolver_nunca_lanca_com_lixo()
    {
        foreach (var quando in new[] { "\0", "9999-99-99T99:99", new string('9', 500), "2026-10-14T10:00\n2026-10-15", "T10:00", "💥" })
            Assert.False(Resolver(quando).Ok);
    }

    // ----- Passado e hora inexistente -----

    [Theory]
    [InlineData("2026-10-12T10:00")]
    [InlineData("2026-10-13T09:59")]
    [InlineData("2026-10-13T10:00")]
    [InlineData("2020-01-01T10:00")]
    public void Data_e_hora_no_passado_nao_gravam(string quando)
    {
        AssertSem("esse horário já passou", Resolver(quando));
    }

    [Fact]
    public void Data_de_hoje_com_o_periodo_que_ja_passou_nao_grava()
    {
        AssertSem("esse horário já passou", Resolver("2026-10-13", PeriodoDoDia.Manha));
        AssertHorario("2026-10-13T20:00:00+01:00", Resolver("2026-10-13", PeriodoDoDia.Noite));
    }

    [Fact]
    public void Data_no_passado_com_periodo_nao_grava()
    {
        AssertSem("esse horário já passou", Resolver("2026-10-12", PeriodoDoDia.Tarde));
    }

    [Fact]
    public void Hora_que_nao_existe_por_causa_da_mudanca_de_hora_nao_grava()
    {
        // Em 29/03/2026 o relógio de Lisboa salta da 01:00 para as 02:00.
        var vespera = new DateTimeOffset(2026, 3, 28, 23, 0, 0, TimeSpan.Zero);

        AssertSem("esse horário não existe por causa da mudança de hora", Resolver("2026-03-29T01:30", null, vespera));
        AssertSem("esse horário não existe por causa da mudança de hora", Resolver("01:30", null, vespera)); // amanhã é o dia que salta
        AssertHorario("2026-03-29T02:00:00+01:00", Resolver("2026-03-29T02:00", null, vespera));
    }

    [Fact]
    public void So_a_hora_inexistente_hoje_nao_grava()
    {
        var madrugada = new DateTimeOffset(2026, 3, 29, 0, 10, 0, TimeSpan.Zero); // 00:10, ainda sem o salto

        AssertSem("esse horário não existe por causa da mudança de hora", Resolver("01:30", null, madrugada));
    }

    [Fact]
    public void Hora_que_se_repete_na_volta_do_relogio_vale_a_primeira()
    {
        // Em 25/10/2026 a 01:30 acontece duas vezes; vale a do horário de verão (+01:00).
        var vespera = new DateTimeOffset(2026, 10, 24, 12, 0, 0, TimeSpan.FromHours(1));

        AssertHorario("2026-10-25T01:30:00+01:00", Resolver("2026-10-25T01:30", null, vespera));
    }

    [Fact]
    public void Periodo_depois_da_mudanca_de_hora_usa_o_offset_do_dia()
    {
        var vespera = new DateTimeOffset(2026, 10, 24, 12, 0, 0, TimeSpan.FromHours(1));

        AssertHorario("2026-10-25T09:00:00+00:00", Resolver("2026-10-25", PeriodoDoDia.Manha, vespera));
    }

    [Fact]
    public void Os_horarios_dos_periodos_sao_os_que_o_usuario_escolheu()
    {
        Assert.Equal(9, HorarioFalado.HoraDaManha);
        Assert.Equal(15, HorarioFalado.HoraDaTarde);
        Assert.Equal(20, HorarioFalado.HoraDaNoite);
    }
}
