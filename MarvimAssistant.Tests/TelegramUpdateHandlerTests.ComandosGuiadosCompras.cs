using Telegram.Bot.Types.ReplyMarkups;

namespace MarvimAssistant.Tests;

public sealed partial class TelegramUpdateHandlerTests
{
    private const string PerguntaDeComprasDaSemana = "🛒 O que anoto na lista da Semana?";
    private const string PerguntaDeComprasDoMes = "🛒 O que anoto na lista do Mês?";

    // ----- O /compras vazio pergunta o que anotar -----

    [Theory]
    [InlineData("/compras", PerguntaDeComprasDaSemana)]
    [InlineData("/compras   ", PerguntaDeComprasDaSemana)]
    [InlineData("/compras@marvim_bot", PerguntaDeComprasDaSemana)]
    [InlineData("/compras /mes", PerguntaDeComprasDoMes)]
    [InlineData("/compras /mês", PerguntaDeComprasDoMes)]
    [InlineData("/compras@marvim_bot /MES  ", PerguntaDeComprasDoMes)]
    public async Task Compras_sem_Itens_pergunta_o_que_anotar_e_nao_grava_nada(string text, string pergunta)
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + "- [ ] arroz\n");

        var reply = await _handler.HandleAsync(TextUpdate(text), CancellationToken.None);

        Assert.Equal(pergunta, reply.Envio!.Texto);
        var force = Assert.IsType<ForceReplyMarkup>(reply.Envio.Teclado);
        Assert.True(force.ForceReply);
        Assert.Equal("arroz, feijão", force.InputFieldPlaceholder);
        Assert.Null(reply.SegundoEnvio);
        Assert.Null(reply.Edicao);
        Assert.Null(reply.Callback);
        Assert.Equal([SemanaDeHoje], ComprasFiles());
        Assert.Equal(CabecalhoDaSemana + "- [ ] arroz\n", ComprasContent(SemanaDeHoje));
    }

    [Fact]
    public async Task Resposta_a_pergunta_do_Compras_vazio_anota_na_lista()
    {
        var pergunta = await _handler.HandleAsync(TextUpdate("/compras /mes"), CancellationToken.None);

        var reply = await _handler.HandleAsync(ReplyUpdate("sabão, detergente", pergunta.Envio!.Texto), CancellationToken.None);

        Assert.Equal(Resposta.Texto("🛒 Nova lista do Mês: sabão, detergente"), reply);
        Assert.Equal(CabecalhoDoMes + "- [ ] sabão\n- [ ] detergente\n", ComprasContent(MesDeHoje));
    }

    // ----- O botão "➕ Adicionar" pergunta o que anotar -----

    [Theory]
    [InlineData("cmp:a:s", PerguntaDeComprasDaSemana)]
    [InlineData("cmp:a:m", PerguntaDeComprasDoMes)]
    public async Task Tocar_em_Adicionar_pergunta_o_que_anotar_na_lista_do_botao(string data, string pergunta)
    {
        var reply = await Tocar(data);

        Assert.Equal(pergunta, reply.Envio!.Texto);
        var force = Assert.IsType<ForceReplyMarkup>(reply.Envio.Teclado);
        Assert.True(force.ForceReply);
        Assert.Equal("arroz, feijão", force.InputFieldPlaceholder);
        Assert.Null(reply.SegundoEnvio);
        Assert.Null(reply.Edicao);
        Assert.Equal(new RespostaDeCallback(), reply.Callback);
        Assert.Empty(ComprasFiles());
    }

    [Theory]
    [InlineData("cmp:a:")]
    [InlineData("cmp:a:x")]
    [InlineData("cmp:a:ss")]
    [InlineData("cmp:a:s:extra")]
    [InlineData("cmp:a")]
    public async Task Botao_Adicionar_mal_formado_so_encerra_o_carregando(string data)
    {
        var reply = await Tocar(data);

        Assert.Equal(Resposta.Nenhuma with { Callback = new RespostaDeCallback() }, reply);
    }

    [Fact]
    public async Task Botao_Adicionar_de_usuario_nao_autorizado_e_ignorado()
    {
        var reply = await _handler.HandleAsync(CallbackUpdate(fromUserId: 999, data: "cmp:a:s"), CancellationToken.None);

        Assert.Equal(Resposta.Nenhuma, reply);
    }

    // ----- A resposta à pergunta é anotada -----

    [Fact]
    public async Task Resposta_a_pergunta_da_Semana_anota_na_lista_da_Semana_criando_a_lista()
    {
        var reply = await _handler.HandleAsync(ReplyUpdate("arroz, feijão", PerguntaDeComprasDaSemana), CancellationToken.None);

        Assert.Equal(Resposta.Texto("🛒 Nova lista da Semana: arroz, feijão"), reply);
        Assert.Equal(CabecalhoDaSemana + "- [ ] arroz\n- [ ] feijão\n", ComprasContent(SemanaDeHoje));
        Assert.Equal(PainelSemanaDeHoje, Painel());
        Assert.Empty(InboxFiles());
    }

    [Fact]
    public async Task Resposta_a_pergunta_do_Mes_anota_na_lista_do_Mes()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + "- [ ] arroz\n");

        var reply = await _handler.HandleAsync(ReplyUpdate("sabão em pó\ndetergente", PerguntaDeComprasDoMes), CancellationToken.None);

        Assert.Equal(Resposta.Texto("🛒 Nova lista do Mês: sabão em pó, detergente"), reply);
        Assert.Equal(CabecalhoDoMes + "- [ ] sabão em pó\n- [ ] detergente\n", ComprasContent(MesDeHoje));
        Assert.Equal(CabecalhoDaSemana + "- [ ] arroz\n", ComprasContent(SemanaDeHoje));
    }

    [Fact]
    public async Task Resposta_acrescenta_a_lista_ativa_com_as_regras_de_duplicata_e_marcadores()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + "- [ ] arroz\n- [x] café\n");

        var reply = await _handler.HandleAsync(ReplyUpdate("- [ ] Arroz\n- sal\ncafé", PerguntaDeComprasDaSemana), CancellationToken.None);

        Assert.Equal(Resposta.Texto("🛒 Lista da Semana: sal\nJá estavam na lista: Arroz\nVoltaram para a lista: café"), reply);
        Assert.Equal(CabecalhoDaSemana + "- [ ] arroz\n- [ ] café\n- [ ] sal\n", ComprasContent(SemanaDeHoje));
    }

    [Fact]
    public async Task Resposta_com_a_lista_da_Semana_ja_concluida_abre_uma_lista_nova()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemanaConcluida + "- [x] velho\n");

        var reply = await _handler.HandleAsync(ReplyUpdate("sal", PerguntaDeComprasDaSemana), CancellationToken.None);

        Assert.Equal(Resposta.Texto("🛒 Nova lista da Semana: sal"), reply);
        Assert.Equal(CabecalhoDaSemana + "- [ ] sal\n", ComprasContent("Compras da Semana 2026-10-08 (2).md"));
        Assert.Equal(CabecalhoDaSemanaConcluida + "- [x] velho\n", ComprasContent(SemanaDeHoje));
    }

    [Fact]
    public async Task Resposta_com_hashtag_no_texto_e_so_texto_do_Item()
    {
        var reply = await _handler.HandleAsync(ReplyUpdate("leite #mercado", PerguntaDeComprasDaSemana), CancellationToken.None);

        Assert.Equal(Resposta.Texto("🛒 Nova lista da Semana: leite #mercado"), reply);
        Assert.Empty(InboxFiles());
        Assert.False(Directory.Exists(Path.Combine(_vault, "Hubs")));
    }

    [Fact]
    public async Task Lista_com_exatamente_99_Itens_tem_100_botoes_e_nao_avisa_de_excedente()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + string.Concat(Enumerable.Range(1, 99).Select(i => $"- [ ] p{i:000}\n")));

        var reply = await VerCompras();

        var buttons = ((InlineKeyboardMarkup)reply.Envio!.Teclado!).InlineKeyboard.SelectMany(row => row).ToArray();
        Assert.Equal(100, buttons.Length);
        Assert.Equal("⬜ p099", buttons[98].Text);
        Assert.Equal("➕ Adicionar", buttons[99].Text);
        Assert.Equal("🛒 Lista da Semana (desde 08/10): 99 pendentes, 0 comprados", reply.Envio.Texto);
    }

    [Fact]
    public async Task Resposta_sem_nenhum_Item_responde_o_uso_e_nao_grava()
    {
        var reply = await _handler.HandleAsync(ReplyUpdate(", ,", PerguntaDeComprasDaSemana), CancellationToken.None);

        Assert.Equal(Resposta.Texto("Use /compras <itens>, /compras /mes <itens> ou /compras /feito"), reply);
        Assert.Empty(ComprasFiles());
    }

    [Fact]
    public async Task Resposta_reprocessada_nao_duplica_os_Itens()
    {
        await _handler.HandleAsync(ReplyUpdate("arroz", PerguntaDeComprasDaSemana), CancellationToken.None);

        var again = await _handler.HandleAsync(ReplyUpdate("arroz", PerguntaDeComprasDaSemana), CancellationToken.None);

        Assert.Equal(Resposta.Texto("Já estavam na lista: arroz"), again);
        Assert.Equal(CabecalhoDaSemana + "- [ ] arroz\n", ComprasContent(SemanaDeHoje));
    }

    [Fact]
    public async Task Resposta_que_e_um_comando_executa_o_comando_e_nao_vira_Item()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + "- [x] arroz\n");
        SetClock(DiaDaConclusao);

        var reply = await _handler.HandleAsync(ReplyUpdate("/feito", PerguntaDeComprasDaSemana), CancellationToken.None);

        Assert.Equal(Resposta.Texto("✅ Lista da Semana concluída (1 comprados)"), reply);
    }

    [Fact]
    public async Task Resposta_a_outra_mensagem_do_bot_ou_do_usuario_continua_virando_Nota()
    {
        var toBot = await _handler.HandleAsync(ReplyUpdate("Comprar leite", "✅ Nota criada", messageId: 3000), CancellationToken.None);
        var toUser = await _handler.HandleAsync(
            ReplyUpdate("Comprar pão", PerguntaDeComprasDaSemana, repliedIsBot: false, messageId: 3001), CancellationToken.None);

        Assert.Equal(Resposta.Texto("✅ Nota criada"), toBot);
        Assert.Equal(Resposta.Texto("✅ Nota criada"), toUser);
        Assert.Equal(2, InboxFiles().Length);
        Assert.Empty(ComprasFiles());
    }

    [Fact]
    public async Task Resposta_que_nao_e_texto_a_pergunta_de_compras_segue_o_fluxo_normal()
    {
        var update = NonTextUpdate(m =>
        {
            m.Sticker = AnySticker();
            m.ReplyToMessage = RepliedMessage(PerguntaDeComprasDaSemana, isBot: true);
        });

        var reply = await _handler.HandleAsync(update, CancellationToken.None);

        Assert.Equal(Resposta.Texto("Por enquanto só aceito texto, imagens e mensagens de voz"), reply);
        Assert.Empty(ComprasFiles());
    }

    [Fact]
    public async Task Resposta_de_compras_de_usuario_nao_autorizado_e_ignorada()
    {
        var reply = await _handler.HandleAsync(ReplyUpdate("arroz", PerguntaDeComprasDaSemana, fromUserId: 99), CancellationToken.None);

        Assert.Equal(Resposta.Nenhuma, reply);
        Assert.Empty(ComprasFiles());
    }
}
