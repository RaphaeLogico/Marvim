using System.Text;

namespace MarvimAssistant.Tests;

public sealed partial class TelegramUpdateHandlerTests
{
    // O criada_em do CabecalhoDaSemana (2026-10-08T14:32:05+01:00) em segundos Unix, e o hash de cada Item (SHA-256 do texto normalizado).
    private const string ListaDaSemana = "s1791466325";
    private const string ListaDoMes = "m1791466325";
    private const string HashArroz = "b4441a9b";
    private const string HashFeijao = "f6b02492";
    private const string HashSal = "ffe2d77f";
    private const string HashCafe = "a860b858";

    private Task<Resposta> VerCompras(string args = "") =>
        _handler.HandleAsync(TextUpdate($"/lista {args}".TrimEnd()), CancellationToken.None);

    private Task<Resposta> TocarItem(string lista, int index, string hash) =>
        _handler.HandleAsync(CallbackUpdate(data: $"cmp:t:{lista}:{index}:{hash}"), CancellationToken.None);

    // ----- Ver a lista -----

    [Fact]
    public async Task Lista_mostra_a_Semana_e_o_Mes_com_um_botao_por_Item()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + "- [ ] arroz\n- [x] café\n- [ ] sal\n");
        WriteCompras(MesDeHoje, CabecalhoDoMes + "- [ ] feijão\n");

        var reply = await VerCompras();

        Assert.Equal("🛒 Lista da Semana (desde 08/10): 2 pendentes, 1 comprados", reply.Envio!.Texto);
        Assert.Equal(
            [
                $"⬜ arroz → cmp:t:{ListaDaSemana}:0:{HashArroz}",
                $"⬜ sal → cmp:t:{ListaDaSemana}:2:{HashSal}",
                $"✅ café → cmp:t:{ListaDaSemana}:1:{HashCafe}",
                "➕ Adicionar → cmp:a:s",
            ],
            ButtonsOf(reply.Envio.Teclado));
        Assert.Equal("🛒 Lista do Mês (desde 08/10): 1 pendentes, 0 comprados", reply.SegundoEnvio!.Texto);
        Assert.Equal([$"⬜ feijão → cmp:t:{ListaDoMes}:0:{HashFeijao}", "➕ Adicionar → cmp:a:m"], ButtonsOf(reply.SegundoEnvio.Teclado));
        Assert.Null(reply.Edicao);
        Assert.Null(reply.Callback);
    }

    [Theory]
    [InlineData("/mes")]
    [InlineData("/mês")]
    [InlineData("  /MES  ")]
    public async Task Lista_mes_mostra_so_a_lista_do_Mes(string args)
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + "- [ ] arroz\n");
        WriteCompras(MesDeHoje, CabecalhoDoMes + "- [ ] feijão\n");

        var reply = await VerCompras(args);

        Assert.Equal("🛒 Lista do Mês (desde 08/10): 1 pendentes, 0 comprados", reply.Envio!.Texto);
        Assert.Equal([$"⬜ feijão → cmp:t:{ListaDoMes}:0:{HashFeijao}", "➕ Adicionar → cmp:a:m"], ButtonsOf(reply.Envio.Teclado));
        Assert.Null(reply.SegundoEnvio);
    }

    [Fact]
    public async Task Lista_com_o_nome_do_bot_tambem_mostra()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + "- [ ] arroz\n");

        var reply = await _handler.HandleAsync(TextUpdate("/lista@marvim_bot"), CancellationToken.None);

        Assert.Equal("🛒 Lista da Semana (desde 08/10): 1 pendentes, 0 comprados", reply.Envio!.Texto);
    }

    [Theory]
    [InlineData("/lista arroz")]
    [InlineData("/lista /feito")]
    [InlineData("/lista /xyz")]
    [InlineData("/lista /mesa")]
    [InlineData("/lista /mes arroz")]
    public async Task Lista_com_outro_argumento_responde_o_uso_e_nao_grava(string text)
    {
        var reply = await _handler.HandleAsync(TextUpdate(text), CancellationToken.None);

        Assert.Equal(Resposta.Texto("Use /lista ou /lista /mes"), reply);
        Assert.Empty(ComprasFiles());
        Assert.Empty(InboxFiles());
    }

    [Fact]
    public async Task Lista_de_usuario_nao_autorizado_e_ignorada()
    {
        var reply = await _handler.HandleAsync(TextUpdate("/lista", fromUserId: 99), CancellationToken.None);

        Assert.Equal(Resposta.Nenhuma, reply);
    }

    [Fact]
    public async Task Sem_lista_ativa_avisa_e_so_tem_o_botao_de_adicionar()
    {
        var reply = await VerCompras();

        Assert.Equal("Não há lista da Semana ativa. Use /compras <itens> para começar", reply.Envio!.Texto);
        Assert.Equal(["➕ Adicionar → cmp:a:s"], ButtonsOf(reply.Envio.Teclado));
        Assert.Equal("Não há lista do Mês ativa. Use /compras /mes <itens> para começar", reply.SegundoEnvio!.Texto);
        Assert.Equal(["➕ Adicionar → cmp:a:m"], ButtonsOf(reply.SegundoEnvio.Teclado));
        Assert.False(Directory.Exists(ComprasFolder));
    }

    [Fact]
    public async Task Lista_concluida_nao_e_mostrada()
    {
        WriteCompras(SemanaDeHoje, "---\ntipo: semana\nstatus: concluida\ncriada_em: 2026-10-08T14:32:05+01:00\n---\n\n- [x] arroz\n");

        var reply = await VerCompras();

        Assert.Equal("Não há lista da Semana ativa. Use /compras <itens> para começar", reply.Envio!.Texto);
    }

    [Fact]
    public async Task Lista_ativa_sem_Itens_mostra_zeros_e_nenhum_botao()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana);

        var reply = await VerCompras();

        Assert.Equal("🛒 Lista da Semana (desde 08/10): 0 pendentes, 0 comprados", reply.Envio!.Texto);
        Assert.Equal(["➕ Adicionar → cmp:a:s"], ButtonsOf(reply.Envio.Teclado));
    }

    [Fact]
    public async Task Desde_mostra_o_dia_de_Lisboa_e_nao_o_do_offset_gravado()
    {
        // 23:30 UTC do dia 1 já é 00:30 do dia 2 em Lisboa (horário de verão).
        WriteCompras(SemanaDeHoje, "---\ntipo: semana\nstatus: ativa\ncriada_em: 2026-10-01T23:30:00+00:00\n---\n\n- [ ] arroz\n");

        var reply = await VerCompras();

        Assert.StartsWith("🛒 Lista da Semana (desde 02/10):", reply.Envio!.Texto);
    }

    [Fact]
    public async Task Mais_de_99_Itens_mostra_so_99_botoes_pendentes_primeiro_e_avisa_o_resto()
    {
        var pendentes = string.Concat(Enumerable.Range(1, 60).Select(i => $"- [ ] p{i:000}\n"));
        var marcados = string.Concat(Enumerable.Range(1, 50).Select(i => $"- [x] m{i:000}\n"));
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + marcados + pendentes);

        var reply = await VerCompras();

        Assert.Equal("🛒 Lista da Semana (desde 08/10): 60 pendentes, 50 comprados (+11 no Obsidian)", reply.Envio!.Texto);
        var buttons = ((Telegram.Bot.Types.ReplyMarkups.InlineKeyboardMarkup)reply.Envio.Teclado!).InlineKeyboard.SelectMany(row => row).ToArray();
        Assert.Equal(100, buttons.Length); // 99 Itens e o "➕ Adicionar"
        Assert.Equal("⬜ p001", buttons[0].Text);
        Assert.Equal("⬜ p060", buttons[59].Text);
        Assert.Equal("✅ m001", buttons[60].Text);
        Assert.Equal("✅ m039", buttons[98].Text);
        Assert.Equal("➕ Adicionar", buttons[99].Text);
    }

    [Fact]
    public async Task Cada_botao_fica_numa_linha_e_o_callback_cabe_em_64_bytes_com_Item_longo_e_acentuado()
    {
        var longo = new string('ç', 300);
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + $"- [ ] {longo}\n");
        WriteCompras(MesDeHoje, CabecalhoDoMes + string.Concat(Enumerable.Range(1, 99).Select(i => $"- [ ] {longo}{i}\n")));

        var reply = await VerCompras();

        foreach (var envio in new[] { reply.Envio!, reply.SegundoEnvio! })
        {
            var rows = ((Telegram.Bot.Types.ReplyMarkups.InlineKeyboardMarkup)envio.Teclado!).InlineKeyboard.ToArray();
            Assert.All(rows, row => Assert.Single(row));
            Assert.All(rows.SelectMany(row => row), b => Assert.InRange(Encoding.UTF8.GetByteCount(b.CallbackData!), 1, 64));
        }
    }

    [Fact]
    public async Task Item_muito_longo_aparece_cortado_no_botao_mas_o_arquivo_fica_inteiro()
    {
        var longo = new string('a', 200);
        var cortadoNoEmoji = new string('b', 58) + "😀😀😀";
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + $"- [ ] {longo}\n- [x] {cortadoNoEmoji}\n- [ ] {new string('c', 60)}\n");

        var reply = await VerCompras();

        var buttons = ((Telegram.Bot.Types.ReplyMarkups.InlineKeyboardMarkup)reply.Envio!.Teclado!).InlineKeyboard.SelectMany(row => row).Select(b => b.Text).ToArray();
        Assert.Equal(["⬜ " + new string('a', 59) + "…", "⬜ " + new string('c', 60), "✅ " + new string('b', 58) + "…", "➕ Adicionar"], buttons);
        Assert.Contains(longo, ComprasContent(SemanaDeHoje));
    }

    [Fact]
    public async Task Arquivo_ilegivel_sem_lista_ativa_achada_responde_erro_de_leitura()
    {
        WriteCompras("Presa.md", CabecalhoDaSemana + "- [ ] arroz\n");

        Resposta reply;
        using (new FileStream(Path.Combine(ComprasFolder, "Presa.md"), FileMode.Open, FileAccess.Read, FileShare.None))
            reply = await VerCompras();

        Assert.Equal(Resposta.Texto("❌ Erro ao ler lista"), reply);
    }

    [Fact]
    public async Task Ver_a_lista_nao_cria_nada_no_Vault()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + "- [ ] arroz\n");
        var before = ComprasContent(SemanaDeHoje);

        await VerCompras();

        Assert.Equal([SemanaDeHoje], ComprasFiles());
        Assert.Equal(before, ComprasContent(SemanaDeHoje));
    }

    // ----- Marcar pelo botão -----

    [Fact]
    public async Task Tocar_num_Item_pendente_marca_so_aquela_linha_e_edita_a_mensagem()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + "- [ ] arroz\n- [ ] sal\n");

        var reply = await TocarItem(ListaDaSemana, 0, HashArroz);

        Assert.Equal(CabecalhoDaSemana + "- [x] arroz\n- [ ] sal\n", ComprasContent(SemanaDeHoje));
        Assert.Null(reply.Envio);
        Assert.Equal("🛒 Lista da Semana (desde 08/10): 1 pendentes, 1 comprados", reply.Edicao!.Texto);
        Assert.Equal(
            [$"⬜ sal → cmp:t:{ListaDaSemana}:1:{HashSal}", $"✅ arroz → cmp:t:{ListaDaSemana}:0:{HashArroz}", "➕ Adicionar → cmp:a:s"],
            ButtonsOf(reply.Edicao.Teclado));
        Assert.Equal(new RespostaDeCallback(), reply.Callback);
    }

    [Fact]
    public async Task Tocar_num_Item_marcado_desmarca()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + "- [x] arroz\n- [X] sal\n");

        var reply = await TocarItem(ListaDaSemana, 1, HashSal);

        Assert.Equal(CabecalhoDaSemana + "- [x] arroz\n- [ ] sal\n", ComprasContent(SemanaDeHoje));
        Assert.Equal("🛒 Lista da Semana (desde 08/10): 1 pendentes, 1 comprados", reply.Edicao!.Texto);
    }

    [Fact]
    public async Task Tocar_preserva_o_resto_do_arquivo_e_o_CRLF()
    {
        WriteCompras(
            SemanaDeHoje,
            "---\r\ntipo: semana\r\nstatus: ativa\r\ncriada_em: 2026-10-08T14:32:05+01:00\r\nfavorita: sim\r\n---\r\n\r\nLembrar do cupom\r\n- [ ] arroz\r\n- \r\n- [ ] sal\r\n");

        await TocarItem(ListaDaSemana, 1, HashSal);

        Assert.Equal(
            "---\r\ntipo: semana\r\nstatus: ativa\r\ncriada_em: 2026-10-08T14:32:05+01:00\r\nfavorita: sim\r\n---\r\n\r\nLembrar do cupom\r\n- [ ] arroz\r\n- \r\n- [x] sal\r\n",
            ComprasContent(SemanaDeHoje));
    }

    [Fact]
    public async Task Tocar_na_lista_do_Mes_nao_mexe_na_da_Semana_criada_no_mesmo_segundo()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + "- [ ] arroz\n");
        WriteCompras(MesDeHoje, CabecalhoDoMes + "- [ ] arroz\n");

        var reply = await TocarItem(ListaDoMes, 0, HashArroz);

        Assert.Equal(CabecalhoDaSemana + "- [ ] arroz\n", ComprasContent(SemanaDeHoje));
        Assert.Equal(CabecalhoDoMes + "- [x] arroz\n", ComprasContent(MesDeHoje));
        Assert.StartsWith("🛒 Lista do Mês", reply.Edicao!.Texto);
    }

    [Fact]
    public async Task Tocar_num_Item_vale_para_a_lista_ativa_quando_a_concluida_nasceu_no_mesmo_segundo()
    {
        var concluida = CabecalhoDaSemanaConcluida + "- [ ] arroz\n";
        WriteCompras("Concluida.md", concluida);
        WriteCompras("Ativa.md", CabecalhoDaSemana + "- [ ] arroz\n");

        await TocarItem(ListaDaSemana, 0, HashArroz);

        Assert.Equal(CabecalhoDaSemana + "- [x] arroz\n", ComprasContent("Ativa.md"));
        Assert.Equal(concluida, ComprasContent("Concluida.md"));
    }

    [Fact]
    public async Task Item_que_mudou_de_posicao_no_Obsidian_e_achado_pelo_hash()
    {
        // O botão foi montado quando "sal" era o Item 1; depois o usuário pôs "ovos" no topo.
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + "- [ ] ovos\n- [ ] arroz\n- [ ] sal\n");

        var reply = await TocarItem(ListaDaSemana, 1, HashSal);

        Assert.Equal(CabecalhoDaSemana + "- [ ] ovos\n- [ ] arroz\n- [x] sal\n", ComprasContent(SemanaDeHoje));
        Assert.Equal(new RespostaDeCallback(), reply.Callback);
        Assert.NotNull(reply.Edicao);
    }

    [Fact]
    public async Task Item_que_sumiu_no_Obsidian_avisa_e_refaz_a_mensagem_sem_mexer_no_arquivo()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + "- [ ] arroz\n");
        var before = ComprasContent(SemanaDeHoje);

        var reply = await TocarItem(ListaDaSemana, 1, HashSal);

        Assert.Equal(before, ComprasContent(SemanaDeHoje));
        Assert.Equal("🛒 Lista da Semana (desde 08/10): 1 pendentes, 0 comprados", reply.Edicao!.Texto);
        Assert.Equal([$"⬜ arroz → cmp:t:{ListaDaSemana}:0:{HashArroz}", "➕ Adicionar → cmp:a:s"], ButtonsOf(reply.Edicao.Teclado));
        Assert.Equal(new RespostaDeCallback("A lista mudou"), reply.Callback);
    }

    [Fact]
    public async Task Lista_concluida_nao_e_alterada_pelo_botao_velho()
    {
        var concluida = "---\ntipo: semana\nstatus: concluida\ncriada_em: 2026-10-08T14:32:05+01:00\n---\n\n- [ ] arroz\n";
        WriteCompras(SemanaDeHoje, concluida);

        var reply = await TocarItem(ListaDaSemana, 0, HashArroz);

        Assert.Equal(Resposta.Nenhuma with { Callback = new RespostaDeCallback("Essa lista já foi concluída") }, reply);
        Assert.Equal(concluida, ComprasContent(SemanaDeHoje));
    }

    [Fact]
    public async Task Lista_que_nao_existe_mais_avisa_e_nada_muda()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + "- [ ] arroz\n");

        var reply = await TocarItem("s1791400000", 0, HashArroz);

        Assert.Equal(Resposta.Nenhuma with { Callback = new RespostaDeCallback("Essa lista não existe mais") }, reply);
        Assert.Equal(CabecalhoDaSemana + "- [ ] arroz\n", ComprasContent(SemanaDeHoje));
    }

    [Fact]
    public async Task Sem_pasta_Compras_o_botao_avisa_que_a_lista_nao_existe_mais()
    {
        var reply = await TocarItem(ListaDaSemana, 0, HashArroz);

        Assert.Equal(new RespostaDeCallback("Essa lista não existe mais"), reply.Callback);
        Assert.False(Directory.Exists(ComprasFolder));
    }

    [Fact]
    public async Task Falha_ao_gravar_responde_com_aviso_e_deixa_a_mensagem_como_esta()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + "- [ ] arroz\n");

        Resposta reply;
        // Aberto para leitura, o arquivo não pode ser trocado.
        using (new FileStream(Path.Combine(ComprasFolder, SemanaDeHoje), FileMode.Open, FileAccess.Read, FileShare.Read))
            reply = await TocarItem(ListaDaSemana, 0, HashArroz);

        Assert.Equal(Resposta.Nenhuma with { Callback = new RespostaDeCallback("❌ Erro ao salvar lista") }, reply);
        Assert.Equal(CabecalhoDaSemana + "- [ ] arroz\n", ComprasContent(SemanaDeHoje));
    }

    [Fact]
    public async Task Arquivo_da_lista_preso_nao_vira_lista_inexistente()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + "- [ ] arroz\n");

        Resposta reply;
        using (new FileStream(Path.Combine(ComprasFolder, SemanaDeHoje), FileMode.Open, FileAccess.Read, FileShare.None))
            reply = await TocarItem(ListaDaSemana, 0, HashArroz);

        Assert.Equal(Resposta.Nenhuma with { Callback = new RespostaDeCallback("❌ Erro ao salvar lista") }, reply);
    }

    [Fact]
    public async Task Item_reescrito_so_com_outras_maiusculas_ainda_e_o_mesmo_Item_do_botao()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + "- [ ] ovos\n- [ ] ARROZ  \n");

        await TocarItem(ListaDaSemana, 0, HashArroz); // a posição 0 já não é o arroz; a assinatura o acha na posição 1

        Assert.Equal(CabecalhoDaSemana + "- [ ] ovos\n- [x] ARROZ  \n", ComprasContent(SemanaDeHoje));
    }

    [Theory]
    [InlineData("cmp:t:s1791466325:0")]
    [InlineData("cmp:t:x1791466325:0:b4441a9b")]
    [InlineData("cmp:t:s17914:0:b4441a9b:extra")]
    [InlineData("cmp:t:sabc:0:b4441a9b")]
    [InlineData("cmp:t:s1791466325:-1:b4441a9b")]
    [InlineData("cmp:t:s1791466325:0:")]
    [InlineData("cmp:z:s1791466325:0:b4441a9b")]
    public async Task Botao_mal_formado_so_encerra_o_carregando_e_nao_mexe_na_lista(string data)
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + "- [ ] arroz\n");

        var reply = await _handler.HandleAsync(CallbackUpdate(data: data), CancellationToken.None);

        Assert.Equal(Resposta.Nenhuma with { Callback = new RespostaDeCallback() }, reply);
        Assert.Equal(CabecalhoDaSemana + "- [ ] arroz\n", ComprasContent(SemanaDeHoje));
    }

    [Fact]
    public async Task Botao_de_usuario_nao_autorizado_e_ignorado()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + "- [ ] arroz\n");

        var reply = await _handler.HandleAsync(CallbackUpdate(fromUserId: 999, data: $"cmp:t:{ListaDaSemana}:0:{HashArroz}"), CancellationToken.None);

        Assert.Equal(Resposta.Nenhuma, reply);
        Assert.Equal(CabecalhoDaSemana + "- [ ] arroz\n", ComprasContent(SemanaDeHoje));
    }

    [Fact]
    public async Task Tocar_refaz_o_Painel()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + "- [ ] arroz\n");
        WriteCompras("Painel de Compras.md", "desatualizado");

        await TocarItem(ListaDaSemana, 0, HashArroz);

        Assert.Equal(PainelSemanaDeHoje, Painel());
    }
}
