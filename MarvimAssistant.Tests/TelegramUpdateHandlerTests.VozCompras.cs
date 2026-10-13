namespace MarvimAssistant.Tests;

public sealed partial class TelegramUpdateHandlerTests
{
    private static Intencao UmaCompra(TipoDeLista lista, params string[] itens) => new(AcaoDaFala.Compras, itens, lista, null);

    // ----- A prévia -----

    [Fact]
    public async Task Compras_faladas_mostram_a_lista_da_Semana_e_os_Itens()
    {
        ElaDiz("compra leite e pão pra semana", UmaCompra(TipoDeLista.Semana, "leite", "pão"));

        var reply = await EnviarVoz();

        Assert.Equal($"🎙️ \"compra leite e pão pra semana\"\n→ 🛒 Lista da Semana: leite, pão\n{AjudaDeCorrecao}", reply.Envio!.Texto);
        Assert.Equal(["✅ Confirmar → voz:c:2000", "❌ Descartar → voz:d:2000"], ButtonsOf(reply.Envio.Teclado));
        Assert.False(Directory.Exists(ComprasFolder)); // a prévia não grava nada
    }

    [Fact]
    public async Task Compras_do_mes_mostram_a_lista_do_Mes()
    {
        ElaDiz("sabão em pó pro mês", UmaCompra(TipoDeLista.Mes, "sabão em pó"));

        var reply = await EnviarVoz();

        Assert.Contains("→ 🛒 Lista do Mês: sabão em pó\n", reply.Envio!.Texto);
    }

    [Fact]
    public async Task A_previa_nao_repete_Item_repetido()
    {
        ElaDiz("leite pão leite", UmaCompra(TipoDeLista.Semana, "leite", "pão", "Leite"));

        var reply = await EnviarVoz();

        Assert.Contains("→ 🛒 Lista da Semana: leite, pão\n", reply.Envio!.Texto);
    }

    [Fact]
    public async Task Compras_sem_nenhum_Item_valido_viram_prévia_de_Nota_com_a_transcricao()
    {
        ElaDiz("comprar umas coisas", UmaCompra(TipoDeLista.Semana, "", "  "));

        var reply = await EnviarVoz();

        Assert.Equal($"🎙️ \"comprar umas coisas\"\n→ 📝 Nota: comprar umas coisas\n{AjudaDeCorrecao}", reply.Envio!.Texto);
        Assert.Equal("✅ Nota criada", (await TocarVoz('c')).Edicao!.Texto);
        Assert.False(Directory.Exists(ComprasFolder));
    }

    // ----- Confirmar -----

    [Fact]
    public async Task Confirmar_cria_a_lista_da_Semana_com_os_Itens_e_responde_como_o_compras()
    {
        ElaDiz("compra leite e pão", UmaCompra(TipoDeLista.Semana, "leite", "pão"));
        await EnviarVoz();

        var reply = await TocarVoz('c');

        Assert.Equal(new Resposta(Edicao: new EdicaoDeMensagem("🛒 Nova lista da Semana: leite, pão"), Callback: new RespostaDeCallback()), reply);
        Assert.Equal(CabecalhoDaSemana + "- [ ] leite\n- [ ] pão\n", ComprasContent(SemanaDeHoje));
        Assert.Contains("- Semana: [[Compras/Compras da Semana 2026-10-08|", Painel());
        Assert.Null(Confirmacoes.Obter<ConfirmacaoDeVoz>(2000));
        Assert.Empty(InboxFiles());
        Assert.False(Directory.Exists(Path.Combine(_vault, "Hubs")));
    }

    [Fact]
    public async Task Compras_faladas_do_mes_gravam_so_na_lista_do_Mes()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + "- [ ] arroz\n");
        ElaDiz("sabão pro mês", UmaCompra(TipoDeLista.Mes, "sabão"));
        await EnviarVoz();

        var reply = await TocarVoz('c');

        Assert.Equal("🛒 Nova lista do Mês: sabão", reply.Edicao!.Texto);
        Assert.Equal(CabecalhoDoMes + "- [ ] sabão\n", ComprasContent(MesDeHoje));
        Assert.Equal(CabecalhoDaSemana + "- [ ] arroz\n", ComprasContent(SemanaDeHoje));
    }

    [Fact]
    public async Task Confirmar_aplica_as_regras_de_duplicata_da_lista()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + "- [ ] leite\n- [x] café\n");
        ElaDiz("leite café pão", UmaCompra(TipoDeLista.Semana, "Leite", "café", "pão"));
        await EnviarVoz();

        var reply = await TocarVoz('c');

        Assert.Equal("🛒 Lista da Semana: pão\nJá estavam na lista: Leite\nVoltaram para a lista: café", reply.Edicao!.Texto);
        Assert.Equal(CabecalhoDaSemana + "- [ ] leite\n- [ ] café\n- [ ] pão\n", ComprasContent(SemanaDeHoje));
    }

    [Fact]
    public async Task Confirmar_duas_vezes_nao_anota_em_dobro()
    {
        ElaDiz("leite", UmaCompra(TipoDeLista.Semana, "leite"));
        await EnviarVoz();
        await TocarVoz('c');

        var again = await TocarVoz('c');

        Assert.Equal(new Resposta(Callback: new RespostaDeCallback("Essa confirmação expirou")), again);
        Assert.Equal(CabecalhoDaSemana + "- [ ] leite\n", ComprasContent(SemanaDeHoje));
    }

    [Fact]
    public async Task Descartar_compras_nao_cria_lista()
    {
        ElaDiz("leite", UmaCompra(TipoDeLista.Semana, "leite"));
        await EnviarVoz();

        await TocarVoz('d');

        Assert.False(Directory.Exists(ComprasFolder));
    }

    [Fact]
    public async Task Falha_ao_gravar_a_lista_avisa_e_a_Confirmacao_continua_para_tentar_de_novo()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + "- [ ] arroz\n");
        ElaDiz("leite", UmaCompra(TipoDeLista.Semana, "leite"));
        await EnviarVoz();
        Resposta failed;
        using (new FileStream(Path.Combine(ComprasFolder, SemanaDeHoje), FileMode.Open, FileAccess.Read, FileShare.None))
            failed = await TocarVoz('c');

        var again = await TocarVoz('c');

        Assert.Equal(new Resposta(Callback: new RespostaDeCallback("❌ Erro ao salvar lista")), failed);
        Assert.Equal("🛒 Lista da Semana: leite", again.Edicao!.Texto);
        Assert.Equal(CabecalhoDaSemana + "- [ ] arroz\n- [ ] leite\n", ComprasContent(SemanaDeHoje));
    }

    // ----- Correção -----

    [Fact]
    public async Task Corrigir_para_o_mes_troca_a_lista_na_nova_previa()
    {
        ElaDiz("compra sabão", UmaCompra(TipoDeLista.Semana, "sabão"));
        var primeira = await EnviarVoz();
        _interpretacao.PorFala["não, é pro mês"] = UmaCompra(TipoDeLista.Mes, "sabão");

        var correcao = await Corrigir(primeira, "não, é pro mês");

        Assert.Equal("compra sabão", _interpretacao.Calls[^1].FalaAnterior);
        Assert.Equal(
            $"🎙️ \"compra sabão ➜ não, é pro mês\"\n→ 🛒 Lista do Mês: sabão\n{AjudaDeCorrecao}",
            correcao.Envio!.Texto);
        Assert.Equal("🛒 Nova lista do Mês: sabão", (await TocarVoz('c', 2001)).Edicao!.Texto);
        Assert.Equal(CabecalhoDoMes + "- [ ] sabão\n", ComprasContent(MesDeHoje));
        Assert.False(File.Exists(Path.Combine(ComprasFolder, SemanaDeHoje)));
    }

    [Fact]
    public async Task Corrigir_de_compras_para_nota_muda_o_destino()
    {
        ElaDiz("leite", UmaCompra(TipoDeLista.Semana, "leite"));
        var primeira = await EnviarVoz();
        _interpretacao.PorFala["na verdade é uma ideia: leite sem lactose"] = UmaNota("leite sem lactose");

        var correcao = await Corrigir(primeira, "na verdade é uma ideia: leite sem lactose");

        Assert.Contains("→ 📝 Nota: leite sem lactose\n", correcao.Envio!.Texto);
        Assert.Equal("✅ Nota criada", (await TocarVoz('c', 2001)).Edicao!.Texto);
        Assert.False(Directory.Exists(ComprasFolder));
    }
}
