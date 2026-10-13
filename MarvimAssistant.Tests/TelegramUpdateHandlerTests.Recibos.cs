using Telegram.Bot.Types.ReplyMarkups;

namespace MarvimAssistant.Tests;

public sealed partial class TelegramUpdateHandlerTests
{
    private const string PerguntaDaFotoDaSemana = "🧾 Manda a foto do recibo para a lista da Semana";
    private const string PerguntaDaFotoDoMes = "🧾 Manda a foto do recibo para a lista do Mês";
    private const string ListaPendente = "- [ ] arroz\n- [ ] leite\n- [ ] café\n- [ ] sal\n";

    /// <summary>A leitura de um Recibo da lista de <see cref="ListaPendente"/>: arroz e leite casaram, e o chocolate não estava na lista.</summary>
    private static LeituraDoRecibo ArrozLeiteEChocolate() =>
        new(true, null, [new CompraCasada(0, 249), new CompraCasada(1, 89)], [new CompraExtra("chocolate", 129)], 0, 467, 467, false);

    private void ListasComPendentes()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + ListaPendente);
        _leitor.Leitura = ArrozLeiteEChocolate();
    }

    private Task<Resposta> EnviarRecibo(string caption = "/recibo", int messageId = 1234) =>
        _handler.HandleAsync(PhotoUpdate(caption, messageId), CancellationToken.None);

    private Task<Resposta> TocarRecibo(char acao, int messageId = 1234) =>
        _handler.HandleAsync(CallbackUpdate(data: $"rec:{acao}:{messageId}"), CancellationToken.None);

    // ----- A foto com a legenda /recibo vira a prévia da Conciliação -----

    [Fact]
    public async Task Foto_com_legenda_recibo_le_a_IA_e_mostra_a_previa_sem_gravar_na_lista()
    {
        ListasComPendentes();

        var reply = await EnviarRecibo();

        Assert.Equal(
            "🧾 Recibo · Lista da Semana\n" +
            "Comprados: arroz 2,49 €, leite 0,89 €\n" +
            "Fora da lista: chocolate 1,29 €\n" +
            "Faltaram: café, sal\n" +
            "Total: 4,67 €",
            reply.Envio!.Texto);
        Assert.Equal(
            ["✅ Confirmar → rec:c:1234", "❌ Descartar → rec:d:1234", "🔄 Lista do Mês → rec:t:1234"],
            ButtonsOf(reply.Envio.Teclado));
        Assert.Null(reply.SegundoEnvio);
        Assert.Null(reply.Edicao);
        Assert.Equal(CabecalhoDaSemana + ListaPendente, ComprasContent(SemanaDeHoje));
    }

    [Fact]
    public async Task A_IA_recebe_a_foto_o_tipo_e_so_os_pendentes()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + "- [x] pão\n- [ ] arroz\n- [ ] leite\n");
        _leitor.Leitura = ArrozLeiteEChocolate();

        await EnviarRecibo();

        var call = Assert.Single(_leitor.Calls);
        Assert.Equal(BigPhoto, call.Imagem);
        Assert.Equal("image/jpeg", call.MimeType);
        Assert.Equal(["arroz", "leite"], call.Pendentes);
        Assert.Equal(["photo-big"], _arquivos.Downloads);
    }

    [Fact]
    public async Task A_foto_vai_para_Anexos_com_a_data_de_Lisboa_e_a_Confirmacao_fica_guardada()
    {
        ListasComPendentes();

        await EnviarRecibo();

        Assert.Equal(["Recibo 2026-10-08.jpg"], AnexoFiles());
        Assert.Equal(BigPhoto, await File.ReadAllBytesAsync(Path.Combine(AnexosFolder, "Recibo 2026-10-08.jpg")));
        var confirmacao = Confirmacoes.Obter<ConfirmacaoDeRecibo>(1234)!;
        Assert.Equal(TipoDeLista.Semana, confirmacao.Tipo);
        Assert.Equal("Anexos/Recibo 2026-10-08.jpg", confirmacao.Anexo);
        Assert.Equal(["arroz", "leite", "café", "sal"], confirmacao.Pendentes);
        Assert.Equal(ArrozLeiteEChocolate(), confirmacao.Leitura, new LeituraComparer());
    }

    [Fact]
    public async Task Dois_Recibos_no_mesmo_dia_nao_se_sobrescrevem()
    {
        ListasComPendentes();

        await EnviarRecibo(messageId: 1);
        await EnviarRecibo(messageId: 2);

        Assert.Equal(["Recibo 2026-10-08 (2).jpg", "Recibo 2026-10-08.jpg"], AnexoFiles());
    }

    [Fact]
    public async Task O_indicador_de_digitando_aparece_antes_de_chamar_a_IA()
    {
        ListasComPendentes();

        await EnviarRecibo();

        Assert.Equal(1, _digitacao.Vezes);
    }

    [Theory]
    [InlineData("/recibo /mes")]
    [InlineData("/recibo /mês")]
    [InlineData("/recibo@marvim_bot /MES")]
    public async Task Recibo_mes_concilia_com_a_lista_do_Mes(string caption)
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + "- [ ] outra coisa\n");
        WriteCompras(MesDeHoje, CabecalhoDoMes + ListaPendente);
        _leitor.Leitura = ArrozLeiteEChocolate();

        var reply = await EnviarRecibo(caption);

        Assert.StartsWith("🧾 Recibo · Lista do Mês\n", reply.Envio!.Texto);
        Assert.Equal(["arroz", "leite", "café", "sal"], Assert.Single(_leitor.Calls).Pendentes);
        Assert.Contains("🔄 Lista da Semana → rec:t:1234", ButtonsOf(reply.Envio.Teclado));
        Assert.Equal(TipoDeLista.Mes, Confirmacoes.Obter<ConfirmacaoDeRecibo>(1234)!.Tipo);
    }

    [Theory]
    [InlineData("/RECIBO")]
    [InlineData("  /recibo  ")]
    [InlineData("/recibo@marvim_bot")]
    public async Task A_legenda_aceita_maiusculas_espacos_e_o_nome_do_bot(string caption)
    {
        ListasComPendentes();

        var reply = await EnviarRecibo(caption);

        Assert.StartsWith("🧾 Recibo", reply.Envio!.Texto);
    }

    [Fact]
    public async Task Imagem_como_arquivo_png_tambem_e_um_Recibo()
    {
        ListasComPendentes();

        var reply = await _handler.HandleAsync(DocumentUpdate("cupom.PNG", "image/png", "/recibo"), CancellationToken.None);

        Assert.StartsWith("🧾 Recibo", reply.Envio!.Texto);
        Assert.Equal(["Recibo 2026-10-08.png"], AnexoFiles());
        var call = Assert.Single(_leitor.Calls);
        Assert.Equal("image/png", call.MimeType);
        Assert.Equal(OriginalPng, call.Imagem);
    }

    [Fact]
    public async Task Formato_que_a_IA_nao_le_pede_outro_formato_e_nao_baixa_nada()
    {
        ListasComPendentes();

        var reply = await _handler.HandleAsync(DocumentUpdate("cupom.heic", "image/heic", "/recibo"), CancellationToken.None);

        Assert.Equal(Resposta.Texto("📷 Não consigo ler esse formato de imagem. Manda o recibo como foto, JPG ou PNG"), reply);
        Assert.Empty(_arquivos.Downloads);
        Assert.Empty(_leitor.Calls);
        Assert.Empty(AnexoFiles());
    }

    [Fact]
    public async Task Recibo_nao_cria_Nota_nem_Hub()
    {
        ListasComPendentes();

        await EnviarRecibo();

        Assert.Empty(InboxFiles());
        Assert.False(Directory.Exists(Path.Combine(_vault, "Hubs")));
    }

    [Theory]
    [InlineData("/recibo arroz")]
    [InlineData("/recibo /mesa")]
    [InlineData("/recibo /mes extra")]
    [InlineData("Recibo do mercado")]
    public async Task Outra_legenda_continua_virando_Nota_e_nao_chama_a_IA(string caption)
    {
        ListasComPendentes();

        var reply = await EnviarRecibo(caption);

        Assert.Equal(Resposta.Texto("✅ Nota criada"), reply);
        Assert.Single(InboxFiles());
        Assert.Empty(_leitor.Calls);
        Assert.Null(Confirmacoes.Obter<ConfirmacaoDeRecibo>(1234));
    }

    [Fact]
    public async Task Recibo_de_usuario_nao_autorizado_e_ignorado()
    {
        ListasComPendentes();

        var reply = await _handler.HandleAsync(PhotoUpdate("/recibo", fromUserId: 99), CancellationToken.None);

        Assert.Equal(Resposta.Nenhuma, reply);
        Assert.Empty(_leitor.Calls);
        Assert.Empty(AnexoFiles());
    }

    // ----- Sem lista ativa -----

    [Fact]
    public async Task Sem_lista_ativa_avisa_sem_chamar_a_IA_nem_guardar_a_foto()
    {
        _leitor.Leitura = ArrozLeiteEChocolate();

        var reply = await EnviarRecibo();

        Assert.Equal(Resposta.Texto("Não há lista da Semana ativa"), reply);
        Assert.Empty(_leitor.Calls);
        Assert.Empty(_arquivos.Downloads);
        Assert.Empty(AnexoFiles());
        Assert.Equal(0, _digitacao.Vezes);
    }

    [Fact]
    public async Task Sem_lista_do_Mes_ativa_avisa_com_o_nome_da_lista()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + ListaPendente);

        var reply = await EnviarRecibo("/recibo /mes");

        Assert.Equal(Resposta.Texto("Não há lista do Mês ativa"), reply);
        Assert.Empty(_leitor.Calls);
    }

    [Fact]
    public async Task Lista_concluida_nao_recebe_Recibo()
    {
        WriteCompras(SemanaDeHoje, "---\ntipo: semana\nstatus: concluida\ncriada_em: 2026-10-08T14:32:05+01:00\n---\n\n- [x] arroz\n");

        var reply = await EnviarRecibo();

        Assert.Equal(Resposta.Texto("Não há lista da Semana ativa"), reply);
    }

    [Fact]
    public async Task Lista_presa_pelo_Obsidian_responde_erro_de_leitura_e_nao_chama_a_IA()
    {
        ListasComPendentes();
        using var held = new FileStream(Path.Combine(ComprasFolder, SemanaDeHoje), FileMode.Open, FileAccess.Read, FileShare.None);

        var reply = await EnviarRecibo();

        Assert.Equal(Resposta.Texto("❌ Erro ao ler lista"), reply);
        Assert.Empty(_leitor.Calls);
        Assert.Empty(AnexoFiles());
    }

    [Fact]
    public async Task Lista_sem_pendentes_ainda_le_o_Recibo_e_tudo_vira_extra()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + "- [x] arroz\n");
        _leitor.Leitura = new LeituraDoRecibo(true, null, [], [new CompraExtra("leite", 89)], 0, 89, 89, false);

        var reply = await EnviarRecibo();

        Assert.Equal("🧾 Recibo · Lista da Semana\nFora da lista: leite 0,89 €\nTotal: 0,89 €", reply.Envio!.Texto);
        Assert.Empty(Assert.Single(_leitor.Calls).Pendentes);
    }

    // ----- Falhas que não deixam rastro no Vault -----

    [Fact]
    public async Task Sem_chave_configurada_avisa_e_nao_guarda_a_foto()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + ListaPendente); // _leitor sem leitura = IA não configurada

        var reply = await EnviarRecibo();

        Assert.Equal(Resposta.Texto("Leitura de recibos não configurada"), reply);
        Assert.Empty(AnexoFiles());
        Assert.Null(Confirmacoes.Obter<ConfirmacaoDeRecibo>(1234));
    }

    [Fact]
    public async Task Recibo_ilegivel_diz_o_motivo_e_nao_guarda_a_foto()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + ListaPendente);
        _leitor.Leitura = LeituraDoRecibo.Ilegivel("foto desfocada");

        var reply = await EnviarRecibo();

        Assert.Equal(Resposta.Texto("📷 Não consegui ler o recibo (foto desfocada). Manda outra foto"), reply);
        Assert.Empty(AnexoFiles());
        Assert.Null(Confirmacoes.Obter<ConfirmacaoDeRecibo>(1234));
    }

    [Fact]
    public async Task Foto_grande_demais_e_recusada_antes_de_baixar()
    {
        ListasComPendentes();

        var reply = await _handler.HandleAsync(PhotoUpdate("/recibo", bigFileSize: 21L * 1024 * 1024), CancellationToken.None);

        Assert.Equal(Resposta.Texto("❌ Imagem grande demais (máximo 20 MB)"), reply);
        Assert.Empty(_arquivos.Downloads);
        Assert.Empty(_leitor.Calls);
    }

    [Fact]
    public async Task Download_que_falha_tenta_3_vezes_e_avisa_sem_chamar_a_IA()
    {
        ListasComPendentes();
        _arquivos.Failure = (_, _) => new IOException("rede caiu");

        var reply = await EnviarRecibo();

        Assert.Equal(Resposta.Texto("❌ Não consegui baixar a foto do recibo, tenta de novo"), reply);
        Assert.Equal(3, _arquivos.Downloads.Count);
        Assert.Empty(_leitor.Calls);
        Assert.Empty(AnexoFiles());
    }

    [Fact]
    public async Task Download_que_falha_uma_vez_se_recupera()
    {
        ListasComPendentes();
        _arquivos.Failure = (_, attempt) => attempt == 1 ? new IOException("rede caiu") : null;

        var reply = await EnviarRecibo();

        Assert.StartsWith("🧾 Recibo", reply.Envio!.Texto);
        Assert.Equal(2, _arquivos.Downloads.Count);
    }

    // ----- /recibo sem foto -----

    [Theory]
    [InlineData("/recibo", PerguntaDaFotoDaSemana)]
    [InlineData("/recibo   ", PerguntaDaFotoDaSemana)]
    [InlineData("/recibo@marvim_bot", PerguntaDaFotoDaSemana)]
    [InlineData("/recibo /mes", PerguntaDaFotoDoMes)]
    [InlineData("/recibo /mês", PerguntaDaFotoDoMes)]
    public async Task Recibo_sem_foto_pergunta_pela_foto(string text, string pergunta)
    {
        var reply = await _handler.HandleAsync(TextUpdate(text), CancellationToken.None);

        Assert.Equal(pergunta, reply.Envio!.Texto);
        var force = Assert.IsType<ForceReplyMarkup>(reply.Envio.Teclado);
        Assert.True(force.ForceReply);
        Assert.Equal("foto do recibo", force.InputFieldPlaceholder);
        Assert.Empty(_leitor.Calls);
    }

    [Theory]
    [InlineData("/recibo arroz")]
    [InlineData("/recibo /feito")]
    [InlineData("/recibo /mes arroz")]
    public async Task Recibo_com_outro_argumento_responde_o_uso(string text)
    {
        var reply = await _handler.HandleAsync(TextUpdate(text), CancellationToken.None);

        Assert.Equal(Resposta.Texto("Mande a foto do recibo com a legenda /recibo (ou /recibo /mes para a lista do Mês)"), reply);
    }

    [Theory]
    [InlineData(PerguntaDaFotoDaSemana, "Semana")]
    [InlineData(PerguntaDaFotoDoMes, "Mês")]
    public async Task Foto_em_resposta_a_pergunta_e_um_Recibo_daquela_lista(string pergunta, string lista)
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + ListaPendente);
        WriteCompras(MesDeHoje, CabecalhoDoMes + ListaPendente);
        _leitor.Leitura = ArrozLeiteEChocolate();
        var update = PhotoUpdate();
        update.Message!.ReplyToMessage = RepliedMessage(pergunta, isBot: true);

        var reply = await _handler.HandleAsync(update, CancellationToken.None);

        Assert.StartsWith($"🧾 Recibo · Lista {(lista == "Semana" ? "da" : "do")} {lista}\n", reply.Envio!.Texto);
        Assert.Empty(InboxFiles());
    }

    [Fact]
    public async Task A_legenda_vale_mais_que_a_pergunta()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + ListaPendente);
        WriteCompras(MesDeHoje, CabecalhoDoMes + ListaPendente);
        _leitor.Leitura = ArrozLeiteEChocolate();
        var update = PhotoUpdate("/recibo /mes");
        update.Message!.ReplyToMessage = RepliedMessage(PerguntaDaFotoDaSemana, isBot: true);

        var reply = await _handler.HandleAsync(update, CancellationToken.None);

        Assert.StartsWith("🧾 Recibo · Lista do Mês\n", reply.Envio!.Texto);
    }

    [Theory]
    [InlineData(PerguntaDaFotoDaSemana, false)]
    [InlineData("🧾 Outra pergunta qualquer", true)]
    public async Task Foto_em_resposta_a_outra_coisa_continua_virando_Nota(string respondida, bool deBot)
    {
        ListasComPendentes();
        var update = PhotoUpdate();
        update.Message!.ReplyToMessage = RepliedMessage(respondida, isBot: deBot);

        var reply = await _handler.HandleAsync(update, CancellationToken.None);

        Assert.Equal(Resposta.Texto("✅ Nota criada"), reply);
        Assert.Empty(_leitor.Calls);
    }

    // ----- Álbum -----

    [Fact]
    public async Task Album_com_recibo_e_recusado_uma_vez_e_as_outras_fotos_dele_somem_em_silencio()
    {
        ListasComPendentes();

        var first = await _handler.HandleAsync(PhotoUpdate("/recibo", messageId: 10, mediaGroupId: "g1"), CancellationToken.None);
        var second = await _handler.HandleAsync(PhotoUpdate(null, messageId: 11, mediaGroupId: "g1"), CancellationToken.None);
        var third = await _handler.HandleAsync(PhotoUpdate(null, messageId: 12, mediaGroupId: "g1"), CancellationToken.None);

        Assert.Equal(Resposta.Texto("Manda um Recibo por vez"), first);
        Assert.Equal(Resposta.Nenhuma, second);
        Assert.Equal(Resposta.Nenhuma, third);
        Assert.Empty(InboxFiles());
        Assert.Empty(AnexoFiles());
        Assert.Empty(_leitor.Calls);
    }

    [Fact]
    public async Task Outro_album_sem_recibo_continua_virando_uma_Nota()
    {
        ListasComPendentes();
        await _handler.HandleAsync(PhotoUpdate("/recibo", messageId: 10, mediaGroupId: "g1"), CancellationToken.None);

        var reply = await _handler.HandleAsync(PhotoUpdate("Fotos da viagem", messageId: 20, mediaGroupId: "g2"), CancellationToken.None);

        Assert.Equal(Resposta.Texto("✅ Nota criada"), reply);
        Assert.Single(InboxFiles());
    }

    // ----- Trocar de lista -----

    [Fact]
    public async Task Trocar_lista_le_de_novo_contra_a_outra_lista_e_edita_a_previa()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + ListaPendente);
        WriteCompras(MesDeHoje, CabecalhoDoMes + "- [ ] sabão\n- [ ] detergente\n");
        _leitor.Leitura = ArrozLeiteEChocolate();
        await EnviarRecibo();
        _leitor.Leitura = new LeituraDoRecibo(true, null, [new CompraCasada(1, 399)], [], 0, 399, 399, false);

        var reply = await TocarRecibo('t');

        Assert.Equal("🧾 Recibo · Lista do Mês\nComprados: detergente 3,99 €\nFaltaram: sabão\nTotal: 3,99 €", reply.Edicao!.Texto);
        Assert.Equal(
            ["✅ Confirmar → rec:c:1234", "❌ Descartar → rec:d:1234", "🔄 Lista da Semana → rec:t:1234"],
            ButtonsOf(reply.Edicao.Teclado));
        Assert.Equal(new RespostaDeCallback(), reply.Callback);
        Assert.Equal(2, _leitor.Calls.Count);
        Assert.Equal(["sabão", "detergente"], _leitor.Calls[1].Pendentes);
        Assert.Equal(BigPhoto, _leitor.Calls[1].Imagem);
        Assert.Equal(2, _digitacao.Vezes);
        var confirmacao = Confirmacoes.Obter<ConfirmacaoDeRecibo>(1234)!;
        Assert.Equal(TipoDeLista.Mes, confirmacao.Tipo);
        Assert.Equal(["sabão", "detergente"], confirmacao.Pendentes);
        Assert.Equal(["Recibo 2026-10-08.jpg"], AnexoFiles());
        Assert.Equal(CabecalhoDoMes + "- [ ] sabão\n- [ ] detergente\n", ComprasContent(MesDeHoje));
    }

    [Fact]
    public async Task Trocar_duas_vezes_volta_para_a_lista_original()
    {
        WriteCompras(SemanaDeHoje, CabecalhoDaSemana + ListaPendente);
        WriteCompras(MesDeHoje, CabecalhoDoMes + "- [ ] sabão\n");
        _leitor.Leitura = ArrozLeiteEChocolate();
        await EnviarRecibo();

        await TocarRecibo('t');
        var back = await TocarRecibo('t');

        Assert.StartsWith("🧾 Recibo · Lista da Semana\n", back.Edicao!.Texto);
        Assert.Equal(TipoDeLista.Semana, Confirmacoes.Obter<ConfirmacaoDeRecibo>(1234)!.Tipo);
    }

    [Fact]
    public async Task Trocar_para_uma_lista_que_nao_existe_avisa_e_mantem_a_previa()
    {
        ListasComPendentes();
        await EnviarRecibo();

        var reply = await TocarRecibo('t');

        Assert.Equal(new Resposta(Callback: new RespostaDeCallback("Não há lista do Mês ativa")), reply);
        Assert.Single(_leitor.Calls);
        Assert.Equal(TipoDeLista.Semana, Confirmacoes.Obter<ConfirmacaoDeRecibo>(1234)!.Tipo);
    }

    [Fact]
    public async Task Trocar_com_a_foto_apagada_avisa()
    {
        WriteCompras(MesDeHoje, CabecalhoDoMes + "- [ ] sabão\n");
        ListasComPendentes();
        await EnviarRecibo();
        File.Delete(Path.Combine(AnexosFolder, "Recibo 2026-10-08.jpg"));

        var reply = await TocarRecibo('t');

        Assert.Equal(new Resposta(Callback: new RespostaDeCallback("A foto do recibo não existe mais")), reply);
    }

    [Fact]
    public async Task Trocar_com_a_IA_sem_configuracao_avisa_e_mantem_a_previa()
    {
        WriteCompras(MesDeHoje, CabecalhoDoMes + "- [ ] sabão\n");
        ListasComPendentes();
        await EnviarRecibo();
        _leitor.Leitura = null;

        var reply = await TocarRecibo('t');

        Assert.Equal(new Resposta(Callback: new RespostaDeCallback("Leitura de recibos não configurada")), reply);
        Assert.Equal(TipoDeLista.Semana, Confirmacoes.Obter<ConfirmacaoDeRecibo>(1234)!.Tipo);
    }

    [Fact]
    public async Task Trocar_para_uma_leitura_ilegivel_avisa_e_mantem_a_previa()
    {
        WriteCompras(MesDeHoje, CabecalhoDoMes + "- [ ] sabão\n");
        ListasComPendentes();
        await EnviarRecibo();
        _leitor.Leitura = LeituraDoRecibo.Ilegivel("cortada");

        var reply = await TocarRecibo('t');

        Assert.Equal(new Resposta(Callback: new RespostaDeCallback("📷 Não consegui ler o recibo (cortada). Manda outra foto")), reply);
        Assert.Equal(TipoDeLista.Semana, Confirmacoes.Obter<ConfirmacaoDeRecibo>(1234)!.Tipo);
    }

    // ----- Descartar -----

    [Fact]
    public async Task Descartar_apaga_a_foto_tira_a_Confirmacao_e_edita_a_mensagem()
    {
        ListasComPendentes();
        await EnviarRecibo();

        var reply = await TocarRecibo('d');

        Assert.Equal(new Resposta(Edicao: new EdicaoDeMensagem("🗑️ Descartado"), Callback: new RespostaDeCallback()), reply);
        Assert.Empty(AnexoFiles());
        Assert.Null(Confirmacoes.Obter<ConfirmacaoDeRecibo>(1234));
        Assert.Equal(CabecalhoDaSemana + ListaPendente, ComprasContent(SemanaDeHoje));
    }

    [Fact]
    public async Task Descartar_duas_vezes_responde_que_expirou_e_nao_mexe_em_nada()
    {
        ListasComPendentes();
        await EnviarRecibo();
        await TocarRecibo('d');

        var again = await TocarRecibo('d');

        Assert.Equal(new Resposta(Callback: new RespostaDeCallback("Essa confirmação expirou")), again);
    }

    // ----- Confirmação perdida ou expirada -----

    [Theory]
    [InlineData('c')]
    [InlineData('t')]
    [InlineData('d')]
    public async Task Botao_sem_Confirmacao_responde_que_expirou(char acao)
    {
        ListasComPendentes();

        var reply = await TocarRecibo(acao, messageId: 999);

        Assert.Equal(new Resposta(Callback: new RespostaDeCallback("Essa confirmação expirou")), reply);
        Assert.Empty(_leitor.Calls);
    }

    [Theory]
    [InlineData('c')]
    [InlineData('t')]
    [InlineData('d')]
    public async Task Confirmacao_com_mais_de_24_horas_expirou(char acao)
    {
        WriteCompras(MesDeHoje, CabecalhoDoMes + "- [ ] sabão\n");
        ListasComPendentes();
        await EnviarRecibo();
        _clock.Advance(TimeSpan.FromHours(24));

        var reply = await TocarRecibo(acao);

        Assert.Equal(new Resposta(Callback: new RespostaDeCallback("Essa confirmação expirou")), reply);
        Assert.Single(_leitor.Calls);
        Assert.Equal(["Recibo 2026-10-08.jpg"], AnexoFiles()); // a foto fica órfã (ADR 0003)
    }

    [Fact]
    public async Task Botao_de_outro_usuario_e_ignorado()
    {
        ListasComPendentes();
        await EnviarRecibo();

        var reply = await _handler.HandleAsync(CallbackUpdate(fromUserId: 99, data: "rec:d:1234"), CancellationToken.None);

        Assert.Equal(Resposta.Nenhuma, reply);
        Assert.NotNull(Confirmacoes.Obter<ConfirmacaoDeRecibo>(1234));
        Assert.Equal(["Recibo 2026-10-08.jpg"], AnexoFiles());
    }

    /// <summary>Compara duas leituras pelo conteúdo (o record tem listas, que não se comparam por valor).</summary>
    private sealed class LeituraComparer : IEqualityComparer<LeituraDoRecibo>
    {
        public bool Equals(LeituraDoRecibo? x, LeituraDoRecibo? y) =>
            x is not null && y is not null
            && x.Legivel == y.Legivel && x.Motivo == y.Motivo
            && x.Casadas.SequenceEqual(y.Casadas) && x.Extras.SequenceEqual(y.Extras)
            && x.DescontosCentimos == y.DescontosCentimos && x.SomaCentimos == y.SomaCentimos
            && x.TotalCentimos == y.TotalCentimos && x.TotalCalculado == y.TotalCalculado;

        public int GetHashCode(LeituraDoRecibo obj) => obj.TotalCentimos.GetHashCode();
    }
}
