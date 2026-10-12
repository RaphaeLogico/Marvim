using Microsoft.Extensions.Logging;

namespace MarvimAssistant.Tests;

public sealed partial class TelegramUpdateHandlerTests
{
    private string ComprasFolder => Path.Combine(_vault, "Compras");

    private string[] ComprasFiles() =>
        Directory.Exists(ComprasFolder)
            ? Directory.GetFiles(ComprasFolder).Select(f => Path.GetFileName(f)).Order().ToArray()
            : [];

    private string ComprasContent(string fileName) => File.ReadAllText(Path.Combine(ComprasFolder, fileName));

    private string Painel() => ComprasContent("Painel de Compras.md");

    private void WriteCompras(string fileName, string content)
    {
        Directory.CreateDirectory(ComprasFolder);
        File.WriteAllText(Path.Combine(ComprasFolder, fileName), content);
    }

    private Task<Resposta> Compras(string args, int messageId = 2000) =>
        _handler.HandleAsync(TextUpdate($"/compras {args}", messageId: messageId), CancellationToken.None);

    private sealed class LogCapturado : ILogger<TelegramUpdateHandler>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, formatter(state, exception)));
    }

    private TelegramUpdateHandler HandlerComLog(LogCapturado log) =>
        new(AllowedUserId, _vault, log, _lembretes, _arquivos, _clock, TimeSpan.Zero);

    private const string SemanaDeHoje = "Compras da Semana 2026-10-08.md";
    private const string MesDeHoje = "Compras do Mês 2026-10-08.md";

    private const string CabecalhoDaSemana = "---\ntipo: semana\nstatus: ativa\ncriada_em: 2026-10-08T14:32:05+01:00\n---\n\n";
    private const string CabecalhoDoMes = "---\ntipo: mes\nstatus: ativa\ncriada_em: 2026-10-08T14:32:05+01:00\n---\n\n";

    private const string PainelSemanaDeHoje =
        "## Ativas\n\n- Semana: [[Compras/Compras da Semana 2026-10-08|Compras da Semana 2026-10-08]]\n- Mês: nenhuma ativa\n\n## Histórico\n";

    // ----- Criar e acumular -----

    [Fact]
    public async Task Primeira_adicao_cria_a_lista_da_Semana_e_o_Painel()
    {
        var reply = await Compras("arroz, feijão");

        Assert.Equal(Resposta.Texto("🛒 Nova lista da Semana: arroz, feijão"), reply);
        Assert.Equal([SemanaDeHoje, "Painel de Compras.md"], ComprasFiles());
        Assert.Equal(CabecalhoDaSemana + "- [ ] arroz\n- [ ] feijão\n", ComprasContent(SemanaDeHoje));
        Assert.Equal(PainelSemanaDeHoje, Painel());
    }

    [Fact]
    public async Task Segunda_adicao_acrescenta_ao_fim_da_mesma_lista()
    {
        await Compras("arroz");
        SetClock("2026-10-10T09:00:00Z");

        var reply = await Compras("sal, café", messageId: 2001);

        Assert.Equal(Resposta.Texto("🛒 Lista da Semana: sal, café"), reply);
        Assert.Equal([SemanaDeHoje, "Painel de Compras.md"], ComprasFiles());
        Assert.Equal(CabecalhoDaSemana + "- [ ] arroz\n- [ ] sal\n- [ ] café\n", ComprasContent(SemanaDeHoje));
        Assert.Equal(PainelSemanaDeHoje, Painel());
    }

    [Fact]
    public async Task Arquivos_sao_gravados_em_UTF8_sem_BOM()
    {
        await Compras("feijão");

        // Os acentos saem em dois bytes (UTF-8) e nenhum arquivo começa com a marca EF BB BF.
        Assert.Equal(
            System.Text.Encoding.UTF8.GetBytes(CabecalhoDaSemana + "- [ ] feijão\n"),
            File.ReadAllBytes(Path.Combine(ComprasFolder, SemanaDeHoje)));
        Assert.Equal(
            System.Text.Encoding.UTF8.GetBytes(PainelSemanaDeHoje),
            File.ReadAllBytes(Path.Combine(ComprasFolder, "Painel de Compras.md")));
    }

    [Fact]
    public async Task Data_da_lista_e_a_de_Lisboa_na_virada_do_dia()
    {
        SetClock("2026-10-08T23:30:00Z"); // já é 00:30 do dia 9 em Lisboa (horário de verão)

        await Compras("arroz");

        Assert.Equal(
            "---\ntipo: semana\nstatus: ativa\ncriada_em: 2026-10-09T00:30:00+01:00\n---\n\n- [ ] arroz\n",
            ComprasContent("Compras da Semana 2026-10-09.md"));
    }

    [Fact]
    public async Task Lista_sem_Itens_no_arquivo_mantem_a_linha_em_branco_depois_do_frontmatter()
    {
        WriteCompras("Ativa.md", "---\ntipo: semana\nstatus: ativa\ncriada_em: 2026-10-05T10:00:00+01:00\n---\n");

        await Compras("sal");

        Assert.Equal("---\ntipo: semana\nstatus: ativa\ncriada_em: 2026-10-05T10:00:00+01:00\n---\n\n- [ ] sal\n", ComprasContent("Ativa.md"));
    }

    [Fact]
    public async Task Texto_e_quebra_de_linha_do_usuario_no_arquivo_sao_preservados()
    {
        WriteCompras(
            SemanaDeHoje,
            "---\r\ntipo: semana\r\nstatus: ativa\r\ncriada_em: 2026-10-08T14:32:05+01:00\r\nfavorita: sim\r\n---\r\n\r\nLembrar do cupom\r\n- [x] arroz\r\n- \r\n\r\n");

        await Compras("sal");

        Assert.Equal(
            "---\r\ntipo: semana\r\nstatus: ativa\r\ncriada_em: 2026-10-08T14:32:05+01:00\r\nfavorita: sim\r\n---\r\n\r\nLembrar do cupom\r\n- [x] arroz\r\n- \r\n- [ ] sal\r\n",
            ComprasContent(SemanaDeHoje));
    }

    [Fact]
    public async Task Item_com_Hashtag_e_so_texto_a_lista_nao_e_Nota_e_nao_cria_Hub()
    {
        var reply = await Compras("leite #mercado");

        Assert.Equal(Resposta.Texto("🛒 Nova lista da Semana: leite #mercado"), reply);
        Assert.Contains("- [ ] leite #mercado\n", ComprasContent(SemanaDeHoje));
        Assert.Empty(InboxFiles());
        Assert.False(Directory.Exists(Path.Combine(_vault, "Hubs")));
    }

    [Fact]
    public async Task Comando_com_o_nome_do_bot_tambem_anota()
    {
        var reply = await _handler.HandleAsync(TextUpdate("/compras@marvim_bot arroz"), CancellationToken.None);

        Assert.Equal(Resposta.Texto("🛒 Nova lista da Semana: arroz"), reply);
    }

    [Fact]
    public async Task Itens_podem_vir_um_por_linha_logo_depois_do_comando()
    {
        await _handler.HandleAsync(TextUpdate("/compras\narroz\nfeijão"), CancellationToken.None);

        Assert.Equal(CabecalhoDaSemana + "- [ ] arroz\n- [ ] feijão\n", ComprasContent(SemanaDeHoje));
    }

    // ----- Lista do Mês -----

    [Theory]
    [InlineData("/mes sabão em pó")]
    [InlineData("/mês sabão em pó")]
    [InlineData("/MES sabão em pó")]
    [InlineData("/Mês   sabão em pó")]
    public async Task Flag_mes_anota_na_lista_do_Mes(string args)
    {
        var reply = await Compras(args);

        Assert.Equal(Resposta.Texto("🛒 Nova lista do Mês: sabão em pó"), reply);
        Assert.Equal([MesDeHoje, "Painel de Compras.md"], ComprasFiles());
        Assert.Equal(CabecalhoDoMes + "- [ ] sabão em pó\n", ComprasContent(MesDeHoje));
        Assert.Equal(
            "## Ativas\n\n- Semana: nenhuma ativa\n- Mês: [[Compras/Compras do Mês 2026-10-08|Compras do Mês 2026-10-08]]\n\n## Histórico\n",
            Painel());
    }

    [Fact]
    public async Task Semana_e_Mes_sao_listas_independentes_e_o_Painel_aponta_para_as_duas()
    {
        await Compras("arroz");
        await Compras("/mes sabão", messageId: 2001);
        var reply = await Compras("feijão", messageId: 2002);

        Assert.Equal(Resposta.Texto("🛒 Lista da Semana: feijão"), reply);
        Assert.Equal(CabecalhoDaSemana + "- [ ] arroz\n- [ ] feijão\n", ComprasContent(SemanaDeHoje));
        Assert.Equal(CabecalhoDoMes + "- [ ] sabão\n", ComprasContent(MesDeHoje));
        Assert.Equal(
            "## Ativas\n\n- Semana: [[Compras/Compras da Semana 2026-10-08|Compras da Semana 2026-10-08]]\n" +
            "- Mês: [[Compras/Compras do Mês 2026-10-08|Compras do Mês 2026-10-08]]\n\n## Histórico\n",
            Painel());
    }

    // ----- Separar e limpar os Itens -----

    [Theory]
    [InlineData("arroz,feijão\nsal", new[] { "arroz", "feijão", "sal" })]
    [InlineData("  Arroz    integral ,, ,  sal  ", new[] { "Arroz integral", "sal" })]
    [InlineData("- [ ] arroz\n- [x] feijão\n- [X] sal", new[] { "arroz", "feijão", "sal" })]
    [InlineData("* arroz\n• feijão\n- sal\n-", new[] { "arroz", "feijão", "sal" })]
    [InlineData("[ ] arroz, [x] feijão", new[] { "arroz", "feijão" })]
    [InlineData("2kg de batata", new[] { "2kg de batata" })]
    [InlineData("-arroz, 1-2 limões", new[] { "-arroz", "1-2 limões" })]
    [InlineData("arroz\r\nfeijão", new[] { "arroz", "feijão" })]
    public async Task Itens_sao_separados_e_limpos(string args, string[] expected)
    {
        await Compras(args);

        Assert.Equal(CabecalhoDaSemana + string.Concat(expected.Select(item => $"- [ ] {item}\n")), ComprasContent(SemanaDeHoje));
    }

    // ----- Duplicatas -----

    [Fact]
    public async Task Item_ja_pendente_nao_e_duplicado_e_a_resposta_avisa()
    {
        await Compras("arroz, sal");
        var before = ComprasContent(SemanaDeHoje);

        var reply = await Compras("sal", messageId: 2001);

        Assert.Equal(Resposta.Texto("Já estavam na lista: sal"), reply);
        Assert.Equal(before, ComprasContent(SemanaDeHoje));
    }

    [Theory]
    [InlineData("FEIJAO")]
    [InlineData("feijão")]
    [InlineData("  Feijao  ")]
    public async Task Duplicata_ignora_maiusculas_acentos_e_espacos(string again)
    {
        await Compras("Feijão");

        var reply = await Compras(again, messageId: 2001);

        Assert.Equal(Resposta.Texto($"Já estavam na lista: {again.Trim()}"), reply);
        Assert.Equal(CabecalhoDaSemana + "- [ ] Feijão\n", ComprasContent(SemanaDeHoje));
    }

    [Fact]
    public async Task Item_marcado_volta_a_ficar_pendente()
    {
        await Compras("arroz, café");
        var path = Path.Combine(ComprasFolder, SemanaDeHoje);
        File.WriteAllText(path, File.ReadAllText(path).Replace("- [ ] café", "- [x] café"));

        var reply = await Compras("Cafe", messageId: 2001);

        Assert.Equal(Resposta.Texto("Voltaram para a lista: Cafe"), reply);
        Assert.Equal(CabecalhoDaSemana + "- [ ] arroz\n- [ ] café\n", ComprasContent(SemanaDeHoje));
    }

    [Fact]
    public async Task Item_repetido_na_mesma_mensagem_entra_uma_vez()
    {
        var reply = await Compras("arroz, Arroz, ARROZ, sal");

        Assert.Equal(Resposta.Texto("🛒 Nova lista da Semana: arroz, sal"), reply);
        Assert.Equal(CabecalhoDaSemana + "- [ ] arroz\n- [ ] sal\n", ComprasContent(SemanaDeHoje));
    }

    [Fact]
    public async Task Resposta_mistura_novos_repetidos_e_reativados_sem_as_partes_vazias()
    {
        await Compras("arroz, sal, café");
        var path = Path.Combine(ComprasFolder, SemanaDeHoje);
        File.WriteAllText(path, File.ReadAllText(path).Replace("- [ ] café", "- [x] café"));

        var reply = await Compras("ovos, sal, café", messageId: 2001);

        Assert.Equal(Resposta.Texto("🛒 Lista da Semana: ovos\nJá estavam na lista: sal\nVoltaram para a lista: café"), reply);
        Assert.Equal(CabecalhoDaSemana + "- [ ] arroz\n- [ ] sal\n- [ ] café\n- [ ] ovos\n", ComprasContent(SemanaDeHoje));
    }

    [Fact]
    public async Task Quando_todos_os_Itens_ja_estavam_o_arquivo_nem_e_reescrito()
    {
        await Compras("arroz");
        var path = Path.Combine(ComprasFolder, SemanaDeHoje);

        Resposta reply;
        // Aberto para leitura, o arquivo não pode ser trocado: se o bot tentasse reescrevê-lo, a resposta seria de erro.
        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            reply = await Compras("arroz", messageId: 2001);

        Assert.Equal(Resposta.Texto("Já estavam na lista: arroz"), reply);
    }

    [Fact]
    public async Task Comando_reprocessado_nao_duplica_os_Itens()
    {
        await Compras("arroz, feijão");

        var reply = await Compras("arroz, feijão");

        Assert.Equal(Resposta.Texto("Já estavam na lista: arroz, feijão"), reply);
        Assert.Equal(CabecalhoDaSemana + "- [ ] arroz\n- [ ] feijão\n", ComprasContent(SemanaDeHoje));
    }

    // ----- Qual lista está ativa -----

    [Fact]
    public async Task Lista_concluida_nao_recebe_Itens_e_a_nova_ganha_o_sufixo_do_dia()
    {
        WriteCompras(SemanaDeHoje, "---\ntipo: semana\nstatus: concluida\ncriada_em: 2026-10-01T10:00:00+01:00\n---\n\n- [x] arroz\n");

        var reply = await Compras("sal");

        Assert.Equal(Resposta.Texto("🛒 Nova lista da Semana: sal"), reply);
        Assert.Equal("---\ntipo: semana\nstatus: concluida\ncriada_em: 2026-10-01T10:00:00+01:00\n---\n\n- [x] arroz\n", ComprasContent(SemanaDeHoje));
        Assert.Equal(CabecalhoDaSemana + "- [ ] sal\n", ComprasContent("Compras da Semana 2026-10-08 (2).md"));
        Assert.Contains("[[Compras/Compras da Semana 2026-10-08 (2)|Compras da Semana 2026-10-08 (2)]]", Painel());
    }

    [Fact]
    public async Task Com_duas_listas_ativas_do_mesmo_tipo_vale_a_criada_mais_recente()
    {
        WriteCompras("Velha.md", "---\ntipo: semana\nstatus: ativa\ncriada_em: 2026-10-01T10:00:00+01:00\n---\n\n- [ ] velho\n");
        WriteCompras("Nova.md", "---\ntipo: semana\nstatus: ativa\ncriada_em: 2026-10-05T10:00:00+01:00\n---\n\n- [ ] novo\n");

        await Compras("sal");

        Assert.Equal("---\ntipo: semana\nstatus: ativa\ncriada_em: 2026-10-05T10:00:00+01:00\n---\n\n- [ ] novo\n- [ ] sal\n", ComprasContent("Nova.md"));
        Assert.Equal("---\ntipo: semana\nstatus: ativa\ncriada_em: 2026-10-01T10:00:00+01:00\n---\n\n- [ ] velho\n", ComprasContent("Velha.md"));
        Assert.Contains("[[Compras/Nova|Nova]]", Painel());
    }

    [Theory]
    [InlineData("---\ntipo: quinzena\nstatus: ativa\ncriada_em: 2026-10-05T10:00:00+01:00\n---\n\n- [ ] x\n")]
    [InlineData("---\ntipo: semana\nstatus: parada\ncriada_em: 2026-10-05T10:00:00+01:00\n---\n\n- [ ] x\n")]
    [InlineData("---\ntipo: semana\nstatus: ativa\ncriada_em: ontem\n---\n\n- [ ] x\n")]
    [InlineData("---\ntitle: nota do usuário\n---\n\n- [ ] x\n")]
    [InlineData("- [ ] x\n")]
    public async Task Arquivo_sem_lista_valida_e_ignorado_e_a_lista_e_criada(string content)
    {
        WriteCompras("Estranha.md", content);

        var reply = await Compras("sal");

        Assert.Equal(Resposta.Texto("🛒 Nova lista da Semana: sal"), reply);
        Assert.Equal(content, ComprasContent("Estranha.md"));
        Assert.Equal(CabecalhoDaSemana + "- [ ] sal\n", ComprasContent(SemanaDeHoje));
    }

    [Fact]
    public async Task Frontmatter_com_aspas_e_aceito()
    {
        WriteCompras("Lista.md", "---\ntipo: \"semana\"\nstatus: 'ativa'\ncriada_em: \"2026-10-05T10:00:00+01:00\"\n---\n\n- [ ] arroz\n");

        var reply = await Compras("sal");

        Assert.Equal(Resposta.Texto("🛒 Lista da Semana: sal"), reply);
        Assert.Equal([ "Lista.md", "Painel de Compras.md" ], ComprasFiles());
    }

    [Fact]
    public async Task Duas_listas_ativas_do_mesmo_tipo_e_frontmatter_invalido_geram_aviso_no_log()
    {
        WriteCompras("Velha.md", "---\ntipo: semana\nstatus: ativa\ncriada_em: 2026-10-01T10:00:00+01:00\n---\n\n- [ ] velho\n");
        WriteCompras("Nova.md", "---\ntipo: semana\nstatus: ativa\ncriada_em: 2026-10-05T10:00:00+01:00\n---\n\n- [ ] novo\n");
        WriteCompras("Estranha.md", "---\ntipo: quinzena\nstatus: ativa\ncriada_em: 2026-10-05T10:00:00+01:00\n---\n");
        var log = new LogCapturado();

        await HandlerComLog(log).HandleAsync(TextUpdate("/compras sal"), CancellationToken.None);

        Assert.Contains(log.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains("Estranha.md") && e.Message.Contains("inválido"));
        Assert.Contains(log.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains("2 listas ativas") && e.Message.Contains("Nova.md"));
    }

    [Fact]
    public async Task Painel_escrito_pelo_usuario_e_refeito()
    {
        WriteCompras("Painel de Compras.md", "meu painel");

        await Compras("arroz");

        Assert.Equal(PainelSemanaDeHoje, Painel());
    }

    [Fact]
    public async Task Painel_nunca_conta_como_lista_mesmo_com_frontmatter_de_lista()
    {
        WriteCompras("Painel de Compras.md", CabecalhoDaSemana + "- [ ] arroz\n");

        var reply = await Compras("sal");

        Assert.Equal(Resposta.Texto("🛒 Nova lista da Semana: sal"), reply);
        Assert.Equal(CabecalhoDaSemana + "- [ ] sal\n", ComprasContent(SemanaDeHoje));
        Assert.Equal(PainelSemanaDeHoje, Painel());
    }

    // ----- Falhas -----

    [Fact]
    public async Task Arquivo_ilegivel_e_nenhuma_lista_ativa_achada_responde_erro_sem_criar_outra_lista()
    {
        WriteCompras("Presa.md", CabecalhoDaSemana + "- [ ] arroz\n");
        var path = Path.Combine(ComprasFolder, "Presa.md");

        Resposta reply;
        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
            reply = await Compras("sal");

        Assert.Equal(Resposta.Texto("❌ Erro ao salvar lista"), reply);
        Assert.Equal(["Presa.md"], ComprasFiles());
    }

    [Fact]
    public async Task Arquivo_ilegivel_nao_atrapalha_quando_a_lista_ativa_esta_entre_os_legiveis()
    {
        WriteCompras("Velha.md", "---\ntipo: semana\nstatus: concluida\ncriada_em: 2026-10-01T10:00:00+01:00\n---\n\n- [x] arroz\n");
        WriteCompras("Ativa.md", CabecalhoDaSemana + "- [ ] arroz\n");
        var path = Path.Combine(ComprasFolder, "Velha.md");

        Resposta reply;
        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
            reply = await Compras("sal");

        Assert.Equal(Resposta.Texto("🛒 Lista da Semana: sal"), reply);
        Assert.Equal(CabecalhoDaSemana + "- [ ] arroz\n- [ ] sal\n", ComprasContent("Ativa.md"));
        Assert.DoesNotContain("Painel", string.Join(",", ComprasFiles())); // com um arquivo ilegível o Painel não é refeito
    }

    [Fact]
    public async Task Trava_passageira_na_lista_e_tentada_de_novo()
    {
        WriteCompras("Ativa.md", CabecalhoDaSemana + "- [ ] arroz\n");
        var handler = NewHandler(TimeSpan.FromMilliseconds(250));
        var held = new FileStream(Path.Combine(ComprasFolder, "Ativa.md"), FileMode.Open, FileAccess.Read, FileShare.None);
        _ = Task.Run(async () =>
        {
            await Task.Delay(60);
            held.Dispose();
        });

        var reply = await handler.HandleAsync(TextUpdate("/compras sal"), CancellationToken.None);

        Assert.Equal(Resposta.Texto("🛒 Lista da Semana: sal"), reply);
        Assert.Equal(CabecalhoDaSemana + "- [ ] arroz\n- [ ] sal\n", ComprasContent("Ativa.md"));
    }

    [Fact]
    public async Task Pasta_Compras_impossivel_de_criar_responde_erro()
    {
        File.WriteAllText(Path.Combine(_vault, "Compras"), "sou um arquivo");

        var reply = await Compras("arroz");

        Assert.Equal(Resposta.Texto("❌ Erro ao salvar lista"), reply);
    }

    [Fact]
    public async Task Falha_ao_refazer_o_Painel_nao_falha_a_adicao()
    {
        Directory.CreateDirectory(Path.Combine(ComprasFolder, "Painel de Compras.md")); // uma pasta no lugar do Painel

        var reply = await Compras("arroz");

        Assert.Equal(Resposta.Texto("🛒 Nova lista da Semana: arroz"), reply);
        Assert.Equal(CabecalhoDaSemana + "- [ ] arroz\n", ComprasContent(SemanaDeHoje));
    }

    [Fact]
    public async Task Desligamento_durante_a_gravacao_cancela_sem_deixar_arquivo_parcial()
    {
        WriteCompras("Ativa.md", CabecalhoDaSemana + "- [ ] arroz\n");
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _handler.HandleAsync(TextUpdate("/compras sal"), cts.Token));

        Assert.Equal(["Ativa.md"], ComprasFiles());
        Assert.Equal(CabecalhoDaSemana + "- [ ] arroz\n", ComprasContent("Ativa.md"));
    }

    // ----- Uso do comando -----

    [Theory]
    [InlineData("/compras")]
    [InlineData("/compras   ")]
    [InlineData("/compras ,,")]
    [InlineData("/compras - [ ]")]
    [InlineData("/compras /mes")]
    [InlineData("/compras /feito")]
    [InlineData("/compras /feito arroz")]
    [InlineData("/compras /xyz")]
    [InlineData("/compras /mesa arroz")]
    [InlineData("/compras /mes /xyz")]
    public async Task Comando_sem_Itens_ou_com_subcomando_desconhecido_responde_o_uso_e_nao_grava(string text)
    {
        var reply = await _handler.HandleAsync(TextUpdate(text), CancellationToken.None);

        Assert.Equal(Resposta.Texto("Use /compras <itens>, /compras /mes <itens> ou /compras /feito"), reply);
        Assert.Empty(ComprasFiles());
        Assert.Empty(InboxFiles());
    }

    [Fact]
    public async Task Comando_de_usuario_nao_autorizado_e_ignorado()
    {
        var reply = await _handler.HandleAsync(TextUpdate("/compras arroz", fromUserId: 99), CancellationToken.None);

        Assert.Equal(Resposta.Nenhuma, reply);
        Assert.Empty(ComprasFiles());
    }
}
