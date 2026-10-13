using Microsoft.Extensions.Logging;

namespace MarvimAssistant.Tests;

public sealed partial class TelegramUpdateHandlerTests
{
    // O relógio dos testes de conclusão: 2026-10-12 10:00 em Lisboa.
    private const string DiaDaConclusao = "2026-10-12T09:00:00Z";

    private const string CabecalhoDaSemanaConcluida =
        "---\ntipo: semana\nstatus: concluida\ncriada_em: 2026-10-08T14:32:05+01:00\nconcluida_em: 2026-10-12T10:00:00+01:00\n---\n\n";

    private const string CabecalhoDoMesConcluido =
        "---\ntipo: mes\nstatus: concluida\ncriada_em: 2026-10-08T14:32:05+01:00\nconcluida_em: 2026-10-12T10:00:00+01:00\n---\n\n";

    // O nome da lista da Semana de hoje depois de concluída: o check no fim do título.
    private const string SemanaConcluida = "Compras da Semana 2026-10-08 ✅.md";
    private const string MesConcluido = "Compras do Mês 2026-10-08 ✅.md";

    private const string PainelSemListasAtivas =
        "## Ativas\n\n- Semana: nenhuma ativa\n- Mês: nenhuma ativa\n\n## Histórico\n\n";

    private Task<Resposta> Feito(string text = "/compras /feito") =>
        _handler.HandleAsync(TextUpdate(text), CancellationToken.None);

    private Task<Resposta> Tocar(string data) =>
        _handler.HandleAsync(CallbackUpdate(data: data), CancellationToken.None);

    // ----- Concluir -----

    [Fact]
    public async Task Feito_sem_pendentes_conclui_a_lista_e_conta_os_comprados()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + "- [x] arroz\n- [X] sal\n");
        SetClock(DiaDaConclusao);

        var reply = await Feito();

        Assert.Equal(Resposta.Texto("✅ Lista da Semana concluída (2 comprados)"), reply);
        Assert.Equal(CabecalhoDaSemanaConcluida + "- [x] arroz\n- [X] sal\n", ComprasContent(SemanaConcluida));
    }

    [Fact]
    public async Task Feito_com_pendentes_conclui_na_hora_e_pergunta_se_eles_passam()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + "- [x] arroz\n- [ ] azeite\n- [ ] sal\n- [ ] café\n");
        SetClock(DiaDaConclusao);

        var reply = await Feito();

        Assert.Equal(
            "✅ Lista da Semana concluída. Ficaram 3 pendentes: azeite, sal, café. Passo para a próxima lista da Semana?",
            reply.Envio!.Texto);
        Assert.Equal([$"Passar → cmp:p:{ListaDaSemana}", $"Deixar → cmp:d:{ListaDaSemana}"], ButtonsOf(reply.Envio.Teclado));
        Assert.Equal(CabecalhoDaSemanaConcluida + "- [x] arroz\n- [ ] azeite\n- [ ] sal\n- [ ] café\n", ComprasContent(SemanaConcluida));
    }

    [Theory]
    [InlineData("/feito")]
    [InlineData("/feito@marvim_bot")]
    [InlineData("/compras /feito")]
    [InlineData("/compras /FEITO")]
    [InlineData("/compras@marvim_bot /feito")]
    public async Task Feito_sozinho_vale_como_compras_feito(string text)
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + "- [x] arroz\n");
        SetClock(DiaDaConclusao);

        var reply = await Feito(text);

        Assert.Equal(Resposta.Texto("✅ Lista da Semana concluída (1 comprados)"), reply);
        Assert.StartsWith(CabecalhoDaSemanaConcluida, ComprasContent(SemanaConcluida));
    }

    [Theory]
    [InlineData("/compras /mes /feito")]
    [InlineData("/compras /mês /feito")]
    [InlineData("/compras /MES   /feito")]
    public async Task Compras_mes_feito_conclui_so_a_lista_do_Mes(string text)
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + "- [ ] arroz\n");
        WriteCompras(MesDeHoje, CabecalhoDoMes + "- [x] sabão\n- [ ] detergente\n");
        SetClock(DiaDaConclusao);

        var reply = await Feito(text);

        Assert.Equal("✅ Lista do Mês concluída. Ficaram 1 pendentes: detergente. Passo para a próxima lista do Mês?", reply.Envio!.Texto);
        Assert.Equal([$"Passar → cmp:p:{ListaDoMes}", $"Deixar → cmp:d:{ListaDoMes}"], ButtonsOf(reply.Envio.Teclado));
        Assert.Equal(CabecalhoDoMesConcluido + "- [x] sabão\n- [ ] detergente\n", ComprasContent(MesConcluido));
        Assert.Equal(CabecalhoDaSemana + "- [ ] arroz\n", ComprasContent(SemanaDeHoje));
    }

    [Theory]
    [InlineData("/feito arroz")]
    [InlineData("/feito /mes")]
    [InlineData("/compras /feito arroz")]
    [InlineData("/compras /feito /mes")]
    [InlineData("/compras /mes /feito arroz")]
    [InlineData("/compras /feito, /feito")]
    public async Task Feito_com_mais_alguma_coisa_responde_o_uso_e_nao_conclui(string text)
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + "- [ ] arroz\n");

        var reply = await Feito(text);

        Assert.Equal(Resposta.Texto("Use /compras <itens>, /compras /mes <itens> ou /compras /feito"), reply);
        Assert.Equal(CabecalhoDaSemana + "- [ ] arroz\n", ComprasContent(SemanaDeHoje));
    }

    [Theory]
    [InlineData("/compras /feito", "Não há lista da Semana ativa")]
    [InlineData("/feito", "Não há lista da Semana ativa")]
    [InlineData("/compras /mes /feito", "Não há lista do Mês ativa")]
    public async Task Feito_sem_lista_ativa_avisa_e_nada_muda(string text, string expected)
    {
        var reply = await Feito(text);

        Assert.Equal(Resposta.Texto(expected), reply);
        Assert.Empty(ComprasFiles());
    }

    [Fact]
    public async Task Lista_ja_concluida_nao_e_concluida_de_novo()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + "- [x] arroz\n");
        SetClock(DiaDaConclusao);
        await Feito();
        var depois = ComprasContent(SemanaConcluida);
        SetClock("2026-10-13T09:00:00Z");

        var reply = await Feito();

        Assert.Equal(Resposta.Texto("Não há lista da Semana ativa"), reply);
        Assert.Equal(depois, ComprasContent(SemanaConcluida));
    }

    [Fact]
    public async Task Conclusao_preserva_o_resto_do_arquivo_o_CRLF_e_troca_um_concluida_em_que_o_usuario_deixou()
    {
        WriteCompras(
            SemanaDeHoje,
            "---\r\ntipo: semana\r\nstatus: ativa\r\ncriada_em: 2026-10-08T14:32:05+01:00\r\nconcluida_em:\r\nfavorita: sim\r\n---\r\n\r\nLembrar do cupom\r\n- [x] arroz\r\n- \r\n");
        SetClock(DiaDaConclusao);

        await Feito();

        Assert.Equal(
            "---\r\ntipo: semana\r\nstatus: concluida\r\ncriada_em: 2026-10-08T14:32:05+01:00\r\nconcluida_em: 2026-10-12T10:00:00+01:00\r\nfavorita: sim\r\n---\r\n\r\nLembrar do cupom\r\n- [x] arroz\r\n- \r\n",
            ComprasContent(SemanaConcluida));
    }

    [Fact]
    public async Task Depois_de_concluir_a_proxima_adicao_abre_uma_lista_nova_com_o_nome_do_dia_livre()
    {
        await Compras("arroz");
        await Feito("/feito");

        var reply = await Compras("sal", messageId: 2001);

        Assert.Equal(Resposta.Texto("🛒 Nova lista da Semana: sal"), reply);
        Assert.Equal([SemanaConcluida, SemanaDeHoje, "Painel de Compras.md"], ComprasFiles());
        Assert.Equal(CabecalhoDaSemana + "- [ ] sal\n", ComprasContent(SemanaDeHoje));
        Assert.StartsWith("---\ntipo: semana\nstatus: concluida\n", ComprasContent(SemanaConcluida));
        Assert.Contains("- Semana: [[Compras/Compras da Semana 2026-10-08|Compras da Semana 2026-10-08]]", Painel());
    }

    [Fact]
    public async Task Pendentes_demais_aparecem_cortados_na_pergunta()
    {
        var pendentes = string.Concat(Enumerable.Range(1, 30).Select(i => $"- [ ] p{i:00}\n"));
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + pendentes);

        var reply = await Feito();

        Assert.Equal(
            "✅ Lista da Semana concluída. Ficaram 30 pendentes: p01, p02, p03, p04, p05, p06, p07, p08, p09, p10, p11, p12, p13, p14, p15, p16, p17, p18, p19, p20 e mais 10. Passo para a próxima lista da Semana?",
            reply.Envio!.Texto);
    }

    [Fact]
    public async Task Falha_ao_gravar_a_conclusao_responde_erro_e_deixa_a_lista_ativa()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + "- [x] arroz\n");

        Resposta reply;
        using (new FileStream(Path.Combine(ComprasFolder, SemanaDeHoje), FileMode.Open, FileAccess.Read, FileShare.Read))
            reply = await Feito();

        Assert.Equal(Resposta.Texto("❌ Erro ao salvar lista"), reply);
        Assert.Equal(CabecalhoDaSemana + "- [x] arroz\n", ComprasContent(SemanaDeHoje));
    }

    [Fact]
    public async Task Frontmatter_sem_fechamento_nao_e_lista_e_nao_e_concluido()
    {
        WriteCompras("Estragada.md", "---\ntipo: semana\nstatus: ativa\ncriada_em: 2026-10-08T14:32:05+01:00\n\n- [x] arroz\n");

        var reply = await Feito();

        Assert.Equal(Resposta.Texto("Não há lista da Semana ativa"), reply);
    }

    // ----- Painel: Histórico -----

    [Fact]
    public async Task Painel_mostra_o_Historico_do_mais_recente_para_o_mais_antigo()
    {
        WriteCompras("Antiga.md", "---\ntipo: semana\nstatus: concluida\ncriada_em: 2026-09-01T10:00:00+01:00\nconcluida_em: 2026-09-07T20:00:00+01:00\n---\n\n- [x] a\n");
        WriteCompras("Recente.md", "---\ntipo: mes\nstatus: concluida\ncriada_em: 2026-09-01T10:00:00+01:00\nconcluida_em: 2026-10-01T09:00:00+01:00\n---\n\n- [x] b\n");
        WriteCompras("Sem data.md", "---\ntipo: semana\nstatus: concluida\ncriada_em: 2026-08-01T10:00:00+01:00\n---\n\n- [x] c\n");
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + "- [ ] arroz\n");

        await Compras("sal");

        Assert.Equal(
            "## Ativas\n\n- Semana: [[Compras/Compras da Semana 2026-10-08|Compras da Semana 2026-10-08]]\n- Mês: nenhuma ativa\n\n## Histórico\n\n" +
            "- [[Compras/Recente|Recente]] (concluída em 01/10/2026)\n" +
            "- [[Compras/Antiga|Antiga]] (concluída em 07/09/2026)\n" +
            "- [[Compras/Sem data|Sem data]]\n",
            Painel());
    }

    [Fact]
    public async Task Painel_usa_o_dia_de_Lisboa_na_data_da_conclusao()
    {
        WriteCompras("Tarde.md", "---\ntipo: semana\nstatus: concluida\ncriada_em: 2026-10-01T10:00:00+01:00\nconcluida_em: 2026-10-07T23:30:00+00:00\n---\n\n- [x] a\n");

        await Compras("sal");

        Assert.Contains("- [[Compras/Tarde|Tarde]] (concluída em 08/10/2026)", Painel());
    }

    [Fact]
    public async Task Conclusao_refaz_o_Painel_com_a_lista_no_Historico()
    {
        await Compras("arroz");
        SetClock(DiaDaConclusao);

        await Feito();

        Assert.Equal(
            PainelSemListasAtivas + "- [[Compras/Compras da Semana 2026-10-08 ✅|Compras da Semana 2026-10-08 ✅]] (concluída em 12/10/2026)\n",
            Painel());
    }

    // ----- Passar e Deixar -----

    [Fact]
    public async Task Passar_leva_os_pendentes_para_a_lista_ativa_sem_duplicar_e_tira_os_botoes()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemanaConcluida + "- [x] arroz\n- [ ] azeite\n- [ ] sal\n");
        WriteCompras("Atual.md", "---\ntipo: semana\nstatus: ativa\ncriada_em: 2026-10-12T09:30:00+01:00\n---\n\n- [ ] SAL\n- [x] café\n");
        SetClock(DiaDaConclusao);

        var reply = await Tocar($"cmp:p:{ListaDaSemana}");

        Assert.Null(reply.Envio);
        Assert.Equal(new EdicaoDeMensagem("✅ Lista da Semana concluída. 2 pendentes passaram para a lista da Semana"), reply.Edicao);
        Assert.Equal(new RespostaDeCallback(), reply.Callback);
        Assert.Equal("---\ntipo: semana\nstatus: ativa\ncriada_em: 2026-10-12T09:30:00+01:00\n---\n\n- [ ] SAL\n- [x] café\n- [ ] azeite\n", ComprasContent("Atual.md"));
        // Os Itens continuam pendentes na lista concluída, como registro.
        Assert.Equal(CabecalhoDaSemanaConcluida + "- [x] arroz\n- [ ] azeite\n- [ ] sal\n", ComprasContent(SemanaDeHoje));
    }

    [Fact]
    public async Task Passar_sem_lista_ativa_cria_a_lista_nova_com_os_pendentes_e_refaz_o_Painel()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemanaConcluida + "- [x] arroz\n- [ ] azeite\n- [ ] sal\n");
        SetClock(DiaDaConclusao);

        var reply = await Tocar($"cmp:p:{ListaDaSemana}");

        Assert.Equal("✅ Lista da Semana concluída. 2 pendentes passaram para a lista da Semana", reply.Edicao!.Texto);
        Assert.Equal(
            "---\ntipo: semana\nstatus: ativa\ncriada_em: 2026-10-12T10:00:00+01:00\n---\n\n- [ ] azeite\n- [ ] sal\n",
            ComprasContent("Compras da Semana 2026-10-12.md"));
        Assert.Contains("- Semana: [[Compras/Compras da Semana 2026-10-12|Compras da Semana 2026-10-12]]", Painel());
    }

    [Fact]
    public async Task Passar_tocado_de_novo_nao_duplica_Itens()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemanaConcluida + "- [ ] azeite\n- [ ] sal\n");
        SetClock(DiaDaConclusao);
        await Tocar($"cmp:p:{ListaDaSemana}");
        var depois = ComprasContent("Compras da Semana 2026-10-12.md");

        var reply = await Tocar($"cmp:p:{ListaDaSemana}");

        Assert.Equal(depois, ComprasContent("Compras da Semana 2026-10-12.md"));
        Assert.Equal("✅ Lista da Semana concluída. 2 pendentes passaram para a lista da Semana", reply.Edicao!.Texto);
        Assert.Equal(["Compras da Semana 2026-10-08.md", "Compras da Semana 2026-10-12.md", "Painel de Compras.md"], ComprasFiles());
    }

    [Fact]
    public async Task Passar_leva_so_o_que_ainda_esta_pendente_na_lista_concluida()
    {
        // Depois da pergunta, o usuário marcou o azeite no Obsidian.
        WriteCompras(SemanaDeHoje, CabecalhoDaSemanaConcluida + "- [x] azeite\n- [ ] sal\n");
        SetClock(DiaDaConclusao);

        var reply = await Tocar($"cmp:p:{ListaDaSemana}");

        Assert.Equal("✅ Lista da Semana concluída. 1 pendentes passaram para a lista da Semana", reply.Edicao!.Texto);
        Assert.Contains("- [ ] sal\n", ComprasContent("Compras da Semana 2026-10-12.md"));
        Assert.DoesNotContain("azeite", ComprasContent("Compras da Semana 2026-10-12.md"));
    }

    [Fact]
    public async Task Passar_sem_nenhum_pendente_nao_cria_lista()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemanaConcluida + "- [x] azeite\n");

        var reply = await Tocar($"cmp:p:{ListaDaSemana}");

        Assert.Equal("✅ Lista da Semana concluída. Nenhum pendente para passar", reply.Edicao!.Texto);
        Assert.Equal([SemanaDeHoje], ComprasFiles());
    }

    [Fact]
    public async Task Passar_na_lista_do_Mes_vai_para_a_lista_do_Mes()
    {
        WriteCompras(MesDeHoje, CabecalhoDoMesConcluido + "- [ ] detergente\n");
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + "- [ ] arroz\n");
        SetClock(DiaDaConclusao);

        var reply = await Tocar($"cmp:p:{ListaDoMes}");

        Assert.Equal("✅ Lista do Mês concluída. 1 pendentes passaram para a lista do Mês", reply.Edicao!.Texto);
        Assert.Equal(
            "---\ntipo: mes\nstatus: ativa\ncriada_em: 2026-10-12T10:00:00+01:00\n---\n\n- [ ] detergente\n",
            ComprasContent("Compras do Mês 2026-10-12.md"));
        Assert.Equal(CabecalhoDaSemana + "- [ ] arroz\n", ComprasContent(SemanaDeHoje));
    }

    [Fact]
    public async Task Passar_le_os_pendentes_da_lista_concluida_mesmo_que_a_lista_nova_tenha_nascido_no_mesmo_segundo()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemanaConcluida + "- [ ] azeite\n");
        WriteCompras("Nova.md", CabecalhoDaSemana + "- [ ] café\n"); // criada_em igual ao da concluída
        SetClock(DiaDaConclusao);

        var reply = await Tocar($"cmp:p:{ListaDaSemana}");

        Assert.Equal("✅ Lista da Semana concluída. 1 pendentes passaram para a lista da Semana", reply.Edicao!.Texto);
        Assert.Equal(CabecalhoDaSemana + "- [ ] café\n- [ ] azeite\n", ComprasContent("Nova.md"));
    }

    [Fact]
    public async Task Com_duas_listas_ativas_do_mesmo_tipo_conclui_a_mais_recente()
    {
        WriteCompras("Velha.md", "---\ntipo: semana\nstatus: ativa\ncriada_em: 2026-10-01T10:00:00+01:00\n---\n\n- [x] velho\n");
        WriteCompras("Nova.md", "---\ntipo: semana\nstatus: ativa\ncriada_em: 2026-10-05T10:00:00+01:00\n---\n\n- [x] novo\n");
        SetClock(DiaDaConclusao);

        await Feito();

        Assert.Equal(
            "---\ntipo: semana\nstatus: concluida\ncriada_em: 2026-10-05T10:00:00+01:00\nconcluida_em: 2026-10-12T10:00:00+01:00\n---\n\n- [x] novo\n",
            ComprasContent("Nova ✅.md"));
        Assert.Equal("---\ntipo: semana\nstatus: ativa\ncriada_em: 2026-10-01T10:00:00+01:00\n---\n\n- [x] velho\n", ComprasContent("Velha.md"));
    }

    [Fact]
    public async Task Falha_ao_refazer_o_Painel_nao_falha_a_conclusao()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + "- [x] arroz\n");
        Directory.CreateDirectory(Path.Combine(ComprasFolder, "Painel de Compras.md")); // uma pasta no lugar do Painel
        SetClock(DiaDaConclusao);

        var reply = await Feito();

        Assert.Equal(Resposta.Texto("✅ Lista da Semana concluída (1 comprados)"), reply);
        Assert.StartsWith(CabecalhoDaSemanaConcluida, ComprasContent(SemanaConcluida));
    }

    [Fact]
    public async Task Passar_de_uma_lista_que_nao_existe_mais_avisa_e_nada_muda()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemanaConcluida + "- [ ] azeite\n");

        var reply = await Tocar("cmp:p:s1791400000");

        Assert.Equal(Resposta.Nenhuma with { Callback = new RespostaDeCallback("Essa lista não existe mais") }, reply);
        Assert.Equal([SemanaDeHoje], ComprasFiles());
    }

    [Fact]
    public async Task Falha_ao_passar_responde_erro_e_deixa_a_mensagem_como_esta()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemanaConcluida + "- [ ] azeite\n");
        WriteCompras("Atual.md", "---\ntipo: semana\nstatus: ativa\ncriada_em: 2026-10-12T09:30:00+01:00\n---\n\n- [ ] sal\n");

        Resposta reply;
        using (new FileStream(Path.Combine(ComprasFolder, "Atual.md"), FileMode.Open, FileAccess.Read, FileShare.Read))
            reply = await Tocar($"cmp:p:{ListaDaSemana}");

        Assert.Equal(Resposta.Nenhuma with { Callback = new RespostaDeCallback("❌ Erro ao salvar lista") }, reply);
        Assert.Equal("---\ntipo: semana\nstatus: ativa\ncriada_em: 2026-10-12T09:30:00+01:00\n---\n\n- [ ] sal\n", ComprasContent("Atual.md"));
    }

    [Fact]
    public async Task Deixar_so_edita_a_mensagem_e_tira_os_botoes()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemanaConcluida + "- [ ] azeite\n");

        var reply = await Tocar($"cmp:d:{ListaDaSemana}");

        Assert.Null(reply.Envio);
        Assert.Equal(new EdicaoDeMensagem("✅ Lista da Semana concluída. Os pendentes ficaram na lista concluída"), reply.Edicao);
        Assert.Equal(new RespostaDeCallback(), reply.Callback);
        Assert.Equal([SemanaDeHoje], ComprasFiles());
        Assert.Equal(CabecalhoDaSemanaConcluida + "- [ ] azeite\n", ComprasContent(SemanaDeHoje));
    }

    [Fact]
    public async Task Deixar_da_lista_do_Mes_diz_Mes()
    {
        var reply = await Tocar($"cmp:d:{ListaDoMes}");

        Assert.Equal("✅ Lista do Mês concluída. Os pendentes ficaram na lista concluída", reply.Edicao!.Texto);
    }

    [Theory]
    [InlineData("cmp:p:")]
    [InlineData("cmp:p:s")]
    [InlineData("cmp:p:x1791466325")]
    [InlineData("cmp:p:s17914sdf")]
    [InlineData("cmp:p:s1791466325:extra")]
    [InlineData("cmp:d:")]
    [InlineData("cmp:d:s1791466325:0")]
    [InlineData("cmp:x:s1791466325")]
    public async Task Botao_de_conclusao_mal_formado_so_encerra_o_carregando(string data)
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemanaConcluida + "- [ ] azeite\n");

        var reply = await Tocar(data);

        Assert.Equal(Resposta.Nenhuma with { Callback = new RespostaDeCallback() }, reply);
        Assert.Equal([SemanaDeHoje], ComprasFiles());
    }

    // ----- O título da lista concluída -----

    [Fact]
    public async Task Concluir_a_lista_poe_o_check_no_fim_do_nome_do_arquivo_e_o_Painel_aponta_para_ele()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + "- [x] arroz\n");
        SetClock(DiaDaConclusao);

        await Feito();

        Assert.Equal([SemanaConcluida, "Painel de Compras.md"], ComprasFiles());
        Assert.Equal(CabecalhoDaSemanaConcluida + "- [x] arroz\n", ComprasContent(SemanaConcluida));
        Assert.Equal(
            PainelSemListasAtivas + "- [[Compras/Compras da Semana 2026-10-08 ✅|Compras da Semana 2026-10-08 ✅]] (concluída em 12/10/2026)\n",
            Painel());
    }

    [Fact]
    public async Task Concluir_a_lista_do_Mes_poe_o_check_no_nome_dela()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + "- [ ] arroz\n");
        WriteCompras(MesDeHoje, CabecalhoDoMes + "- [x] sabão\n");
        SetClock(DiaDaConclusao);

        await Feito("/compras /mes /feito");

        Assert.Equal(["Compras da Semana 2026-10-08.md", MesConcluido, "Painel de Compras.md"], ComprasFiles());
        Assert.Equal(CabecalhoDoMesConcluido + "- [x] sabão\n", ComprasContent(MesConcluido));
    }

    [Fact]
    public async Task Concluir_com_o_nome_com_check_ja_ocupado_nao_sobrescreve_e_numera_depois_do_check()
    {
        WriteCompras(SemanaConcluida, CabecalhoDaSemanaConcluida + "- [x] velho\n");
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana.Replace("14:32:05", "15:00:00") + "- [x] novo\n");
        SetClock(DiaDaConclusao);

        await Feito();

        Assert.Equal(["Compras da Semana 2026-10-08 ✅ (2).md", SemanaConcluida, "Painel de Compras.md"], ComprasFiles());
        Assert.Equal(CabecalhoDaSemanaConcluida + "- [x] velho\n", ComprasContent(SemanaConcluida));
        Assert.Contains("- [x] novo\n", ComprasContent("Compras da Semana 2026-10-08 ✅ (2).md"));
    }

    [Fact]
    public async Task Passar_acha_a_lista_concluida_pelo_nome_novo()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + "- [x] arroz\n- [ ] azeite\n");
        SetClock(DiaDaConclusao);
        await Feito();

        var reply = await Tocar($"cmp:p:{ListaDaSemana}");

        Assert.Equal("✅ Lista da Semana concluída. 1 pendentes passaram para a lista da Semana", reply.Edicao!.Texto);
        Assert.Contains("- [ ] azeite\n", ComprasContent("Compras da Semana 2026-10-12.md"));
        Assert.Contains("- [ ] azeite\n", ComprasContent(SemanaConcluida));
    }

    [Fact]
    public async Task Arquivo_que_ja_termina_em_check_nao_ganha_outro()
    {
        WriteCompras("Compras da Semana 2026-10-08 ✅.md", CabecalhoDaSemana + "- [x] arroz\n");
        SetClock(DiaDaConclusao);

        await Feito();

        Assert.Equal([SemanaConcluida, "Painel de Compras.md"], ComprasFiles());
        Assert.Equal(CabecalhoDaSemanaConcluida + "- [x] arroz\n", ComprasContent(SemanaConcluida));
    }

    [Fact]
    public async Task Arquivo_ativo_com_check_e_numero_no_nome_nao_ganha_outro_check()
    {
        WriteCompras("Compras da Semana 2026-10-08 ✅ (2).md", CabecalhoDaSemana + "- [x] arroz\n");
        SetClock(DiaDaConclusao);

        await Feito();

        Assert.Equal(["Compras da Semana 2026-10-08 ✅ (2).md", "Painel de Compras.md"], ComprasFiles());
    }

    [Fact]
    public async Task Concluir_com_duas_listas_concluidas_do_dia_numera_a_terceira()
    {
        WriteCompras(SemanaConcluida, CabecalhoDaSemanaConcluida + "- [x] a\n");
        WriteCompras("Compras da Semana 2026-10-08 ✅ (2).md", CabecalhoDaSemanaConcluida.Replace("14:32:05", "15:00:00") + "- [x] b\n");
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana.Replace("14:32:05", "16:00:00") + "- [x] c\n");
        SetClock(DiaDaConclusao);

        await Feito();

        Assert.Equal(
            ["Compras da Semana 2026-10-08 ✅ (2).md", "Compras da Semana 2026-10-08 ✅ (3).md", SemanaConcluida, "Painel de Compras.md"],
            ComprasFiles());
        Assert.Contains("- [x] c\n", ComprasContent("Compras da Semana 2026-10-08 ✅ (3).md"));
    }

    [Fact]
    public async Task Deixar_acha_a_lista_concluida_pelo_nome_novo()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + "- [ ] azeite\n");
        SetClock(DiaDaConclusao);
        await Feito();

        var reply = await Tocar($"cmp:d:{ListaDaSemana}");

        Assert.Equal("✅ Lista da Semana concluída. Os pendentes ficaram na lista concluída", reply.Edicao!.Texto);
        Assert.Equal([SemanaConcluida, "Painel de Compras.md"], ComprasFiles());
    }

    [Fact]
    public async Task Se_o_arquivo_nao_puder_ser_renomeado_a_lista_fica_concluida_com_o_nome_antigo_e_o_aviso_vai_para_o_log()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + "- [x] arroz\n");
        Directory.CreateDirectory(Path.Combine(ComprasFolder, SemanaConcluida)); // uma pasta ocupa o nome novo
        SetClock(DiaDaConclusao);
        var log = new LogCapturado();

        var reply = await HandlerComLog(log).HandleAsync(TextUpdate("/feito"), CancellationToken.None);

        Assert.Equal(Resposta.Texto("✅ Lista da Semana concluída (1 comprados)"), reply);
        Assert.Equal(CabecalhoDaSemanaConcluida + "- [x] arroz\n", ComprasContent(SemanaDeHoje));
        Assert.Contains(log.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains(SemanaDeHoje) && e.Message.Contains("renomeada"));
    }

    [Fact]
    public async Task Botao_de_conclusao_de_usuario_nao_autorizado_e_ignorado()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemanaConcluida + "- [ ] azeite\n");

        var reply = await _handler.HandleAsync(CallbackUpdate(fromUserId: 999, data: $"cmp:p:{ListaDaSemana}"), CancellationToken.None);

        Assert.Equal(Resposta.Nenhuma, reply);
        Assert.Equal([SemanaDeHoje], ComprasFiles());
    }
}
