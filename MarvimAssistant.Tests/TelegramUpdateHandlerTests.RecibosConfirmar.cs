namespace MarvimAssistant.Tests;

public sealed partial class TelegramUpdateHandlerTests
{
    private const string BlocoDoRecibo1234 = "\n## Recibos\n\n### 08/10/2026 14:32 · 4,67 €\n![[Anexos/Recibo 2026-10-08.jpg]]\n";

    private static readonly RespostaDeCallback SoEncerra = new();

    private static Resposta Aviso(string toast) => new(Callback: new RespostaDeCallback(toast));

    // ----- Confirmar grava a Conciliação -----

    [Fact]
    public async Task Confirmar_marca_os_casados_acrescenta_os_extras_marcados_e_o_bloco_de_Recibos()
    {
        ListasComPendentes();
        await EnviarRecibo();

        var reply = await TocarRecibo('c');

        Assert.Equal(
            CabecalhoDaSemana + "- [x] arroz · 2,49 €\n- [x] leite · 0,89 €\n- [ ] café\n- [ ] sal\n- [x] chocolate · 1,29 €\n" + BlocoDoRecibo1234,
            ComprasContent(SemanaDeHoje));
        Assert.Equal(
            new Resposta(Edicao: new EdicaoDeMensagem("✅ Recibo conciliado: 2 comprados, 1 fora da lista, faltaram café e sal · 4,67 €"), Callback: SoEncerra),
            reply);
        Assert.Null(Confirmacoes.Obter<ConfirmacaoDeRecibo>(1234));
        Assert.Equal(["Recibo 2026-10-08.jpg"], AnexoFiles());
    }

    [Fact]
    public async Task Os_botoes_da_lista_mostram_o_valor_e_o_texto_de_cada_Item_continua_o_mesmo()
    {
        ListasComPendentes();
        await EnviarRecibo();
        await TocarRecibo('c');

        var reply = await VerCompras();

        Assert.Equal("🛒 Lista da Semana (desde 08/10): 2 pendentes, 3 comprados", reply.Envio!.Texto);
        Assert.Equal(
            [
                $"⬜ café → cmp:t:{ListaDaSemana}:2:{HashCafe}",
                $"⬜ sal → cmp:t:{ListaDaSemana}:3:{HashSal}",
                $"✅ arroz · 2,49 € → cmp:t:{ListaDaSemana}:0:{HashArroz}",
                $"✅ leite · 0,89 € → cmp:t:{ListaDaSemana}:1:{HashLeite}",
                $"✅ chocolate · 1,29 € → cmp:t:{ListaDaSemana}:4:{HashChocolate}",
                "➕ Adicionar → cmp:a:s",
            ],
            ButtonsOf(reply.Envio.Teclado));
    }

    private static readonly string HashLeite = ChecklistDeCompras.HashOf("leite");
    private static readonly string HashChocolate = ChecklistDeCompras.HashOf("chocolate");

    [Fact]
    public async Task Confirmar_refaz_o_Painel()
    {
        ListasComPendentes();
        await EnviarRecibo();

        await TocarRecibo('c');

        Assert.Contains("- Semana: [[Compras/Compras da Semana 2026-10-08|Compras da Semana 2026-10-08]]", Painel());
    }

    [Fact]
    public async Task Confirmar_na_lista_do_Mes_grava_so_nela()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + ListaPendente);
        WriteCompras(MesDeHoje, CabecalhoDoMes + ListaPendente);
        _leitor.Leitura = ArrozLeiteEChocolate();
        await EnviarRecibo("/recibo /mes");

        var reply = await TocarRecibo('c');

        Assert.StartsWith("✅ Recibo conciliado:", reply.Edicao!.Texto);
        Assert.Equal(CabecalhoDaSemana + ListaPendente, ComprasContent(SemanaDeHoje));
        Assert.Contains("- [x] arroz · 2,49 €", ComprasContent(MesDeHoje));
    }

    // ----- A lista conclui sozinha quando nada sobra -----

    [Fact]
    public async Task Sem_pendentes_depois_do_Recibo_a_lista_e_concluida_como_no_feito()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + "- [ ] arroz\n- [ ] leite\n- [x] pão\n");
        _leitor.Leitura = new LeituraDoRecibo(true, null, [new CompraCasada(0, 249), new CompraCasada(1, 89)], [], 0, 338, 338, false);
        await EnviarRecibo();

        var reply = await TocarRecibo('c');

        Assert.Equal(
            "✅ Recibo conciliado: 2 comprados · 3,38 € · Lista da Semana concluída",
            reply.Edicao!.Texto);
        Assert.Equal(["Compras da Semana 2026-10-08 ✅.md", "Painel de Compras.md"], ComprasFiles().Order(StringComparer.Ordinal).ToArray());
        Assert.Equal(
            "---\ntipo: semana\nstatus: concluida\ncriada_em: 2026-10-08T14:32:05+01:00\nconcluida_em: 2026-10-08T14:32:05+01:00\n---\n\n" +
            "- [x] arroz · 2,49 €\n- [x] leite · 0,89 €\n- [x] pão\n\n## Recibos\n\n### 08/10/2026 14:32 · 3,38 €\n![[Anexos/Recibo 2026-10-08.jpg]]\n",
            ComprasContent("Compras da Semana 2026-10-08 ✅.md"));
        Assert.Contains("[[Compras/Compras da Semana 2026-10-08 ✅|", Painel());
        Assert.Contains("- Semana: nenhuma ativa", Painel());
    }

    [Fact]
    public async Task Depois_de_concluir_a_proxima_adicao_abre_uma_lista_nova()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + "- [ ] arroz\n");
        _leitor.Leitura = new LeituraDoRecibo(true, null, [new CompraCasada(0, 249)], [], 0, 249, 249, false);
        await EnviarRecibo();
        await TocarRecibo('c');

        var reply = await Compras("sal");

        Assert.Equal(Resposta.Texto("🛒 Nova lista da Semana: sal"), reply);
        Assert.Contains("Compras da Semana 2026-10-08.md", ComprasFiles());
    }

    [Fact]
    public async Task Recibo_com_pendentes_que_sobram_nao_conclui_a_lista()
    {
        ListasComPendentes();
        await EnviarRecibo();

        await TocarRecibo('c');

        Assert.Contains("status: ativa", ComprasContent(SemanaDeHoje));
        Assert.DoesNotContain("concluida_em", ComprasContent(SemanaDeHoje));
    }

    [Fact]
    public async Task Marcar_o_ultimo_Item_pelo_botao_nao_conclui_a_lista()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + "- [x] arroz · 2,49 €\n- [ ] sal\n");

        await TocarItem(ListaDaSemana, 1, HashSal);

        Assert.Contains("status: ativa", ComprasContent(SemanaDeHoje));
    }

    // ----- Mais de um Recibo -----

    [Fact]
    public async Task Dois_Recibos_na_mesma_lista_acumulam_no_bloco_e_os_extras_ficam_antes_dele()
    {
        ListasComPendentes();
        await EnviarRecibo(messageId: 1234);
        await TocarRecibo('c', 1234);
        _leitor.Leitura = new LeituraDoRecibo(true, null, [new CompraCasada(0, 410)], [new CompraExtra("pão", 150)], 0, 560, 560, false);
        _clock.Advance(TimeSpan.FromMinutes(30));
        await EnviarRecibo(messageId: 1300);

        var reply = await TocarRecibo('c', 1300);

        Assert.Equal(["Recibo 2026-10-08 (2).jpg", "Recibo 2026-10-08.jpg"], AnexoFiles());
        Assert.Equal(
            CabecalhoDaSemana +
            "- [x] arroz · 2,49 €\n- [x] leite · 0,89 €\n- [x] café · 4,10 €\n- [ ] sal\n- [x] chocolate · 1,29 €\n- [x] pão · 1,50 €\n" +
            BlocoDoRecibo1234 +
            "\n### 08/10/2026 15:02 · 5,60 €\n![[Anexos/Recibo 2026-10-08 (2).jpg]]\n",
            ComprasContent(SemanaDeHoje));
        Assert.StartsWith("✅ Recibo conciliado: 1 comprados, 1 fora da lista, faltaram sal ·", reply.Edicao!.Texto);
    }

    // ----- A lista mudou entre a prévia e o toque -----

    [Fact]
    public async Task Lista_editada_no_Obsidian_e_conciliada_pelo_texto_dos_Itens()
    {
        ListasComPendentes();
        await EnviarRecibo();
        // O usuário reordenou, apagou o leite e acrescentou ovos antes de confirmar.
        File.WriteAllText(Path.Combine(ComprasFolder, SemanaDeHoje), CabecalhoDaSemana + "- [ ] sal\n- [ ] café\n- [ ] arroz\n- [ ] ovos\n");

        var reply = await TocarRecibo('c');

        Assert.Equal(
            CabecalhoDaSemana + "- [ ] sal\n- [ ] café\n- [x] arroz · 2,49 €\n- [ ] ovos\n- [x] chocolate · 1,29 €\n- [x] leite · 0,89 €\n" + BlocoDoRecibo1234,
            ComprasContent(SemanaDeHoje));
        Assert.Equal("✅ Recibo conciliado: 1 comprados, 2 fora da lista, faltaram sal, café e ovos · 4,67 €", reply.Edicao!.Texto);
    }

    [Fact]
    public async Task Item_marcado_pelo_celular_antes_de_confirmar_so_ganha_o_valor()
    {
        ListasComPendentes();
        await EnviarRecibo();
        await TocarItem(ListaDaSemana, 0, HashArroz);

        await TocarRecibo('c');

        Assert.StartsWith(CabecalhoDaSemana + "- [x] arroz · 2,49 €\n- [x] leite · 0,89 €\n", ComprasContent(SemanaDeHoje));
    }

    [Fact]
    public async Task Lista_concluida_entre_a_previa_e_o_toque_nao_recebe_o_Recibo()
    {
        ListasComPendentes();
        await EnviarRecibo();
        await _handler.HandleAsync(TextUpdate("/feito"), CancellationToken.None);
        var concluida = ComprasContent("Compras da Semana 2026-10-08 ✅.md");

        var reply = await TocarRecibo('c');

        Assert.Equal(Aviso("Essa lista já foi concluída"), reply);
        Assert.Equal(concluida, ComprasContent("Compras da Semana 2026-10-08 ✅.md"));
        Assert.NotNull(Confirmacoes.Obter<ConfirmacaoDeRecibo>(1234));
    }

    [Fact]
    public async Task Lista_nova_no_lugar_da_concluida_tambem_nao_recebe_o_Recibo()
    {
        ListasComPendentes();
        await EnviarRecibo();
        await _handler.HandleAsync(TextUpdate("/feito"), CancellationToken.None);
        _clock.Advance(TimeSpan.FromMinutes(5));
        await Compras("arroz, leite");

        var reply = await TocarRecibo('c');

        Assert.Equal(Aviso("Essa lista já foi concluída"), reply);
        Assert.DoesNotContain("## Recibos", ComprasContent(SemanaDeHoje));
        Assert.Contains("- [ ] arroz\n- [ ] leite\n", ComprasContent(SemanaDeHoje));
    }

    [Fact]
    public async Task Lista_apagada_entre_a_previa_e_o_toque_responde_o_mesmo_aviso()
    {
        ListasComPendentes();
        await EnviarRecibo();
        File.Delete(Path.Combine(ComprasFolder, SemanaDeHoje));

        var reply = await TocarRecibo('c');

        Assert.Equal(Aviso("Essa lista já foi concluída"), reply);
    }

    // ----- Falha de gravação e toque repetido -----

    [Fact]
    public async Task Falha_de_gravacao_avisa_e_a_Confirmacao_continua_para_tentar_de_novo()
    {
        ListasComPendentes();
        await EnviarRecibo();
        FileStream? held = new(Path.Combine(ComprasFolder, SemanaDeHoje), FileMode.Open, FileAccess.Read, FileShare.None);

        Resposta failed;
        try
        {
            failed = await TocarRecibo('c');
        }
        finally
        {
            held.Dispose();
        }

        Assert.Equal(Aviso("❌ Erro ao salvar lista"), failed);
        Assert.Equal(CabecalhoDaSemana + ListaPendente, ComprasContent(SemanaDeHoje));
        Assert.NotNull(Confirmacoes.Obter<ConfirmacaoDeRecibo>(1234));
        Assert.Empty(Directory.GetFiles(ComprasFolder, "*.tmp"));

        var again = await TocarRecibo('c');

        Assert.StartsWith("✅ Recibo conciliado:", again.Edicao!.Texto);
        Assert.Contains("## Recibos", ComprasContent(SemanaDeHoje));
    }

    [Fact]
    public async Task Confirmar_duas_vezes_nao_grava_o_Recibo_em_dobro()
    {
        ListasComPendentes();
        await EnviarRecibo();
        await TocarRecibo('c');
        var depois = ComprasContent(SemanaDeHoje);

        var again = await TocarRecibo('c');

        Assert.Equal(Aviso("Essa confirmação expirou"), again);
        Assert.Equal(depois, ComprasContent(SemanaDeHoje));
    }

    [Fact]
    public async Task Descartar_depois_de_confirmar_nao_apaga_a_foto_da_lista()
    {
        ListasComPendentes();
        await EnviarRecibo();
        await TocarRecibo('c');

        var reply = await TocarRecibo('d');

        Assert.Equal(Aviso("Essa confirmação expirou"), reply);
        Assert.Equal(["Recibo 2026-10-08.jpg"], AnexoFiles());
    }

    [Fact]
    public async Task Trocar_de_lista_e_confirmar_grava_na_lista_nova()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + ListaPendente);
        WriteCompras(MesDeHoje, CabecalhoDoMes + "- [ ] sabão\n- [ ] detergente\n");
        _leitor.Leitura = ArrozLeiteEChocolate();
        await EnviarRecibo();
        _leitor.Leitura = new LeituraDoRecibo(true, null, [new CompraCasada(1, 399)], [], 0, 399, 399, false);
        await TocarRecibo('t');

        await TocarRecibo('c');

        Assert.Equal(CabecalhoDaSemana + ListaPendente, ComprasContent(SemanaDeHoje));
        Assert.StartsWith(CabecalhoDoMes + "- [ ] sabão\n- [x] detergente · 3,99 €\n", ComprasContent(MesDeHoje));
    }

    [Fact]
    public async Task Confirmar_preserva_CRLF_e_o_que_o_usuario_escreveu_na_lista()
    {
        WriteCompras(
            SemanaDeHoje,
            "---\r\ntipo: semana\r\nstatus: ativa\r\ncriada_em: 2026-10-08T14:32:05+01:00\r\nfavorita: sim\r\n---\r\n\r\nLembrar do cupom\r\n- [ ] arroz\r\n- [ ] leite\r\n");
        _leitor.Leitura = new LeituraDoRecibo(true, null, [new CompraCasada(0, 249)], [], 0, 249, 249, false);
        await EnviarRecibo();

        await TocarRecibo('c');

        Assert.Equal(
            "---\r\ntipo: semana\r\nstatus: ativa\r\ncriada_em: 2026-10-08T14:32:05+01:00\r\nfavorita: sim\r\n---\r\n\r\nLembrar do cupom\r\n- [x] arroz · 2,49 €\r\n- [ ] leite\r\n" +
            "\r\n## Recibos\r\n\r\n### 08/10/2026 14:32 · 2,49 €\r\n![[Anexos/Recibo 2026-10-08.jpg]]\r\n",
            ComprasContent(SemanaDeHoje));
    }
}
