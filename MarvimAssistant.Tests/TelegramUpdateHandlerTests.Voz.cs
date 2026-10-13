using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;

namespace MarvimAssistant.Tests;

public sealed partial class TelegramUpdateHandlerTests
{
    private static readonly byte[] VozOgg = [(byte)'O', (byte)'g', (byte)'g', (byte)'S', 0x01, 0x02, 0x03];
    private const string AjudaDeCorrecao = "Responda a esta mensagem com outro áudio ou texto para corrigir.";

    private Update VoiceUpdate(
        int messageId = 2000, int duration = 5, long? fileSize = 20_000, long fromUserId = AllowedUserId, ChatType chatType = ChatType.Private, Message? replyTo = null)
    {
        _arquivos.With("voice-1", VozOgg);
        var update = NonTextUpdate(
            m =>
            {
                m.Voice = new Voice { FileId = "voice-1", FileUniqueId = "uv", Duration = duration, MimeType = "audio/ogg", FileSize = fileSize };
                m.ReplyToMessage = replyTo;
            },
            fromUserId, chatType);
        update.Message!.Id = messageId;
        return update;
    }

    private Task<Resposta> EnviarVoz(int messageId = 2000, int duration = 5, Message? replyTo = null) =>
        _handler.HandleAsync(VoiceUpdate(messageId, duration, replyTo: replyTo), CancellationToken.None);

    private Task<Resposta> TocarVoz(char acao, int messageId = 2000) =>
        _handler.HandleAsync(CallbackUpdate(data: $"voz:{acao}:{messageId}"), CancellationToken.None);

    private static Intencao UmaNota(string texto) => new(AcaoDaFala.Nota, [], TipoDeLista.Semana, texto);

    private void ElaDiz(string transcricao, Intencao intencao)
    {
        _transcricao.Texto = transcricao;
        _interpretacao.Intencao = intencao;
    }

    /// <summary>A prévia como o Telegram a entrega de volta quando o usuário responde a ela: uma mensagem do bot, com os botões.</summary>
    private static Message PreviaDoBot(Resposta previa, int id = 3001) => new()
    {
        Id = id,
        Date = new DateTime(2026, 10, 8, 13, 32, 10, DateTimeKind.Utc),
        Text = previa.Envio!.Texto,
        ReplyMarkup = (InlineKeyboardMarkup?)previa.Envio.Teclado,
        From = new User { Id = 777, IsBot = true, FirstName = "Marvim" },
        Chat = new Chat { Id = AllowedUserId, Type = ChatType.Private },
    };

    private Task<Resposta> Corrigir(Resposta previa, string texto, int messageId = 2001, bool comBotoes = true)
    {
        var update = TextUpdate(texto, messageId: messageId);
        var replied = PreviaDoBot(previa);
        if (!comBotoes)
            replied.ReplyMarkup = null;

        update.Message!.ReplyToMessage = replied;
        return _handler.HandleAsync(update, CancellationToken.None);
    }

    // ----- Uma mensagem de voz vira a prévia -----

    [Fact]
    public async Task Voz_e_transcrita_interpretada_e_mostrada_numa_previa_sem_gravar_nada()
    {
        ElaDiz("tenho uma ideia sobre o projeto", UmaNota("Ideia sobre o projeto"));

        var reply = await EnviarVoz();

        Assert.Equal($"🎙️ \"tenho uma ideia sobre o projeto\"\n→ 📝 Nota: Ideia sobre o projeto\n{AjudaDeCorrecao}", reply.Envio!.Texto);
        Assert.Equal(["✅ Confirmar → voz:c:2000", "❌ Descartar → voz:d:2000"], ButtonsOf(reply.Envio.Teclado));
        Assert.Null(reply.Edicao);
        Assert.Null(reply.EdicaoDeOutra);
        Assert.Empty(InboxFiles());
        Assert.Empty(AnexoFiles());
    }

    [Fact]
    public async Task A_transcricao_recebe_o_audio_e_a_interpretacao_recebe_a_fala_e_a_hora_de_Lisboa()
    {
        ElaDiz("  tenho uma ideia  ", UmaNota("Ideia"));

        await EnviarVoz();

        var transcricao = Assert.Single(_transcricao.Calls);
        Assert.Equal(VozOgg, transcricao.Audio);
        Assert.Equal("audio/ogg", transcricao.MimeType);
        Assert.Equal(["voice-1"], _arquivos.Downloads);
        var interpretacao = Assert.Single(_interpretacao.Calls);
        Assert.Equal("tenho uma ideia", interpretacao.Fala);
        Assert.Null(interpretacao.FalaAnterior);
        Assert.Equal(new DateTimeOffset(2026, 10, 8, 14, 32, 5, TimeSpan.FromHours(1)), interpretacao.AgoraEmLisboa);
        Assert.Equal(2, _digitacao.Vezes); // uma para transcrever, outra para interpretar
    }

    [Fact]
    public async Task A_previa_de_Nota_mostra_as_Categorias()
    {
        ElaDiz("gastos do mês hashtag trabalho", UmaNota("gastos do mês #trabalho"));

        var reply = await EnviarVoz();

        Assert.Contains("→ 📝 Nota: gastos do mês #trabalho\nCategorias: Trabalho\n", reply.Envio!.Texto);
    }

    [Fact]
    public async Task Audio_de_exatamente_3_minutos_passa_e_acima_disso_e_recusado_sem_baixar()
    {
        ElaDiz("oi", UmaNota("oi"));

        var limite = await EnviarVoz(duration: 180);
        var longo = await EnviarVoz(messageId: 2001, duration: 181);

        Assert.StartsWith("🎙️", limite.Envio!.Texto);
        Assert.Equal(Resposta.Texto("🎙️ Áudio longo demais (máx. 3 min)"), longo);
        Assert.Single(_arquivos.Downloads);
        Assert.Single(_transcricao.Calls);
    }

    [Fact]
    public async Task Audio_grande_demais_e_recusado_sem_baixar()
    {
        var reply = await _handler.HandleAsync(VoiceUpdate(fileSize: 21L * 1024 * 1024), CancellationToken.None);

        Assert.Equal(Resposta.Texto("❌ Áudio grande demais (máximo 20 MB)"), reply);
        Assert.Empty(_arquivos.Downloads);
    }

    [Fact]
    public async Task Voz_de_usuario_nao_autorizado_ou_de_grupo_e_ignorada()
    {
        ElaDiz("oi", UmaNota("oi"));

        var outro = await _handler.HandleAsync(VoiceUpdate(fromUserId: 99), CancellationToken.None);
        var grupo = await _handler.HandleAsync(VoiceUpdate(chatType: ChatType.Group), CancellationToken.None);

        Assert.Equal(Resposta.Nenhuma, outro);
        Assert.Equal(Resposta.Nenhuma, grupo);
        Assert.Empty(_transcricao.Calls);
    }

    // ----- Confirmar e Descartar -----

    [Fact]
    public async Task Confirmar_grava_a_Nota_com_o_id_e_a_data_da_voz_e_edita_a_previa()
    {
        ElaDiz("tenho uma ideia sobre o projeto", UmaNota("Ideia sobre o projeto"));
        await EnviarVoz();

        var reply = await TocarVoz('c');

        Assert.Equal(new Resposta(Edicao: new EdicaoDeMensagem("✅ Nota criada"), Callback: new RespostaDeCallback()), reply);
        Assert.Equal(
            "---\ncreated: 2026-10-08T14:32:05+01:00\nsource: telegram\ntelegram_message_id: 2000\n---\n\nIdeia sobre o projeto",
            await File.ReadAllTextAsync(AssertNoteExists("2026-10-08 1432 - Ideia sobre o.md")));
        Assert.Null(Confirmacoes.Obter<ConfirmacaoDeVoz>(2000));
    }

    [Fact]
    public async Task Confirmar_uma_Nota_com_Categoria_cria_o_Hub()
    {
        ElaDiz("x", UmaNota("gastos #trabalho"));
        await EnviarVoz();

        var reply = await TocarVoz('c');

        Assert.Equal("✅ Nota criada · Trabalho · novo Hub: Trabalho", reply.Edicao!.Texto);
        Assert.True(File.Exists(Path.Combine(_vault, "Hubs", "Trabalho.md")));
    }

    [Fact]
    public async Task Confirmar_duas_vezes_nao_duplica_a_Nota()
    {
        ElaDiz("x", UmaNota("Ideia"));
        await EnviarVoz();
        await TocarVoz('c');

        var again = await TocarVoz('c');

        Assert.Equal(new Resposta(Callback: new RespostaDeCallback("Essa confirmação expirou")), again);
        Assert.Single(InboxFiles());
    }

    [Fact]
    public async Task Descartar_edita_a_previa_e_nao_grava_nada()
    {
        ElaDiz("x", UmaNota("Ideia"));
        await EnviarVoz();

        var reply = await TocarVoz('d');

        Assert.Equal(new Resposta(Edicao: new EdicaoDeMensagem("🗑️ Descartado"), Callback: new RespostaDeCallback()), reply);
        Assert.Empty(InboxFiles());
        Assert.Null(Confirmacoes.Obter<ConfirmacaoDeVoz>(2000));
        Assert.Equal(new Resposta(Callback: new RespostaDeCallback("Essa confirmação expirou")), await TocarVoz('c'));
    }

    [Theory]
    [InlineData('c')]
    [InlineData('d')]
    public async Task Botao_sem_Confirmacao_ou_com_mais_de_24_horas_expirou(char acao)
    {
        ElaDiz("x", UmaNota("Ideia"));
        var semConfirmacao = await TocarVoz(acao, messageId: 999);
        await EnviarVoz();
        _clock.Advance(TimeSpan.FromHours(24));

        var velha = await TocarVoz(acao);

        Assert.Equal(new Resposta(Callback: new RespostaDeCallback("Essa confirmação expirou")), semConfirmacao);
        Assert.Equal(new Resposta(Callback: new RespostaDeCallback("Essa confirmação expirou")), velha);
        Assert.Empty(InboxFiles());
    }

    [Fact]
    public async Task Falha_ao_gravar_a_Nota_avisa_e_a_Confirmacao_continua_para_tentar_de_novo()
    {
        ElaDiz("x", UmaNota("Ideia sobre o projeto"));
        await EnviarVoz();
        Directory.Delete(_vault, recursive: true); // o Vault sumiu: a gravação não tem onde acontecer

        var failed = await TocarVoz('c');
        Directory.CreateDirectory(_vault);
        var again = await TocarVoz('c');

        Assert.Equal(new Resposta(Callback: new RespostaDeCallback("❌ Erro ao salvar nota")), failed);
        Assert.Equal("✅ Nota criada", again.Edicao!.Texto);
        Assert.Single(InboxFiles());
    }

    // ----- Falhas da transcrição -----

    [Fact]
    public async Task Download_do_audio_que_falha_tenta_3_vezes_e_avisa()
    {
        _arquivos.Failure = (_, _) => new IOException("rede caiu");

        var reply = await EnviarVoz();

        Assert.Equal(Resposta.Texto("❌ Não consegui baixar o áudio, tenta de novo"), reply);
        Assert.Equal(3, _arquivos.Downloads.Count);
        Assert.Empty(_transcricao.Calls);
    }

    [Fact]
    public async Task Telegram_recusando_o_audio_por_tamanho_nao_e_repetido()
    {
        _arquivos.Failure = (_, _) => new ArquivoGrandeDemaisException("passa de 20 MB");

        var reply = await EnviarVoz();

        Assert.Equal(Resposta.Texto("❌ Áudio grande demais (máximo 20 MB)"), reply);
        Assert.Single(_arquivos.Downloads);
    }

    [Fact]
    public async Task Transcricao_que_falha_tenta_3_vezes_e_pede_outro_audio_ou_texto()
    {
        _transcricao.Failure = _ => new HttpRequestException("sem rede");

        var reply = await EnviarVoz();

        Assert.Equal(Resposta.Texto("❌ Não consegui entender o áudio. Manda outro ou escreve"), reply);
        Assert.Equal(3, _transcricao.Calls.Count);
        Assert.Empty(_interpretacao.Calls);
        Assert.Empty(InboxFiles());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   \n ")]
    public async Task Audio_sem_fala_pede_outro_audio_ou_texto(string transcricao)
    {
        _transcricao.Texto = transcricao;

        var reply = await EnviarVoz();

        Assert.Equal(Resposta.Texto("❌ Não consegui entender o áudio. Manda outro ou escreve"), reply);
        Assert.Single(_transcricao.Calls);
        Assert.Empty(_interpretacao.Calls);
    }

    [Fact]
    public async Task Transcricao_que_se_recupera_de_uma_falha_passageira_segue_normal()
    {
        ElaDiz("oi", UmaNota("oi"));
        _transcricao.Failure = attempt => attempt == 1 ? new HttpRequestException("sem rede") : null;

        var reply = await EnviarVoz();

        Assert.StartsWith("🎙️ \"oi\"", reply.Envio!.Texto);
        Assert.Equal(2, _transcricao.Calls.Count);
    }

    [Fact]
    public async Task Sem_chave_a_voz_avisa_que_nao_esta_configurada_sem_repetir()
    {
        _transcricao.Failure = _ => new IANaoConfiguradaException();

        var reply = await EnviarVoz();

        Assert.Equal(Resposta.Texto("Áudio não configurado"), reply);
        Assert.Single(_transcricao.Calls);
    }

    // ----- Falhas da interpretação: nada se perde, vira Nota -----

    [Fact]
    public async Task Interpretacao_que_falha_propoe_guardar_a_transcricao_como_Nota()
    {
        _transcricao.Texto = "compra leite e pão";
        _interpretacao.Failure = _ => new RespostaDaIAInvalidaException("JSON truncado");

        var reply = await EnviarVoz();

        Assert.Equal(
            $"🎙️ \"compra leite e pão\"\n→ 📝 Nota: compra leite e pão\n⚠️ Não consegui interpretar; proponho guardar como Nota.\n{AjudaDeCorrecao}",
            reply.Envio!.Texto);
        Assert.Equal(3, _interpretacao.Calls.Count);
        Assert.Equal("✅ Nota criada", (await TocarVoz('c')).Edicao!.Texto);
        Assert.Contains("compra leite e pão", await File.ReadAllTextAsync(Path.Combine(Inbox, Assert.Single(InboxFiles()))));
    }

    [Fact]
    public async Task Interpretacao_sem_chave_tambem_vira_Nota_sem_repetir()
    {
        _transcricao.Texto = "uma ideia";
        // _interpretacao sem Intencao = IA não configurada.

        var reply = await EnviarVoz();

        Assert.Contains("⚠️ Não consegui interpretar", reply.Envio!.Texto);
        Assert.Single(_interpretacao.Calls);
    }

    [Theory]
    [InlineData(AcaoDaFala.Compras)]
    [InlineData(AcaoDaFala.Lembrete)]
    public async Task Compras_e_lembrete_ainda_sem_destino_viram_Nota_com_o_que_foi_dito(AcaoDaFala acao)
    {
        ElaDiz("compra leite e pão", new Intencao(acao, ["leite", "pão"], TipoDeLista.Semana, "ligar pro banco", "2026-10-09T10:00"));

        var reply = await EnviarVoz();

        Assert.Equal($"🎙️ \"compra leite e pão\"\n→ 📝 Nota: compra leite e pão\n{AjudaDeCorrecao}", reply.Envio!.Texto);
    }

    [Fact]
    public async Task Nota_sem_texto_da_IA_usa_a_transcricao()
    {
        ElaDiz("uma ideia solta", new Intencao(AcaoDaFala.Nota, [], TipoDeLista.Semana, null));

        var reply = await EnviarVoz();

        Assert.Contains("→ 📝 Nota: uma ideia solta", reply.Envio!.Texto);
    }

    // ----- Desligamento -----

    [Fact]
    public async Task Desligar_durante_a_transcricao_propaga_o_cancelamento_e_nao_deixa_Confirmacao()
    {
        using var shutdown = new CancellationTokenSource();
        _transcricao.Failure = _ =>
        {
            shutdown.Cancel();
            return new HttpRequestException("a conexão foi cortada");
        };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _handler.HandleAsync(VoiceUpdate(), shutdown.Token));

        Assert.Single(_transcricao.Calls);
        Assert.Null(Confirmacoes.Obter<ConfirmacaoDeVoz>(2000));
        Assert.Empty(InboxFiles());
    }

    [Fact]
    public async Task Desligar_durante_a_interpretacao_propaga_o_cancelamento_em_vez_de_virar_Nota()
    {
        using var shutdown = new CancellationTokenSource();
        _transcricao.Texto = "oi";
        _interpretacao.Failure = _ =>
        {
            shutdown.Cancel();
            return new HttpRequestException("a conexão foi cortada");
        };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _handler.HandleAsync(VoiceUpdate(), shutdown.Token));

        Assert.Null(Confirmacoes.Obter<ConfirmacaoDeVoz>(2000));
    }

    // ----- Correção respondendo à prévia -----

    [Fact]
    public async Task Responder_a_previa_com_texto_corrige_com_a_fala_anterior_e_edita_a_previa_antiga()
    {
        ElaDiz("tenho uma ideia sobre o projeto", UmaNota("Ideia sobre o projeto"));
        var primeira = await EnviarVoz();
        _interpretacao.PorFala["na verdade é para amanhã"] = UmaNota("Ideia sobre o projeto para amanhã");

        var correcao = await Corrigir(primeira, "na verdade é para amanhã");

        var chamada = _interpretacao.Calls[^1];
        Assert.Equal("na verdade é para amanhã", chamada.Fala);
        Assert.Equal("tenho uma ideia sobre o projeto", chamada.FalaAnterior);
        Assert.Equal(
            $"🎙️ \"tenho uma ideia sobre o projeto ➜ na verdade é para amanhã\"\n→ 📝 Nota: Ideia sobre o projeto para amanhã\n{AjudaDeCorrecao}",
            correcao.Envio!.Texto);
        Assert.Equal(["✅ Confirmar → voz:c:2001", "❌ Descartar → voz:d:2001"], ButtonsOf(correcao.Envio.Teclado));
        Assert.Equal(new EdicaoDeOutraMensagem(3001, "↩️ Corrigido abaixo"), correcao.EdicaoDeOutra);
        Assert.Null(correcao.Edicao);
        Assert.Empty(InboxFiles());
    }

    [Fact]
    public async Task A_confirmacao_antiga_e_invalidada_e_a_nova_grava_o_texto_corrigido()
    {
        ElaDiz("tenho uma ideia", UmaNota("Ideia"));
        var primeira = await EnviarVoz();
        _interpretacao.PorFala["e acrescenta a data"] = UmaNota("Ideia com data");
        await Corrigir(primeira, "e acrescenta a data");

        var antiga = await TocarVoz('c', 2000);
        var nova = await TocarVoz('c', 2001);

        Assert.Equal(new Resposta(Callback: new RespostaDeCallback("Essa confirmação expirou")), antiga);
        Assert.Equal("✅ Nota criada", nova.Edicao!.Texto);
        Assert.Equal(
            "---\ncreated: 2026-10-08T14:32:05+01:00\nsource: telegram\ntelegram_message_id: 2001\n---\n\nIdeia com data",
            await File.ReadAllTextAsync(Path.Combine(Inbox, Assert.Single(InboxFiles()))));
    }

    [Fact]
    public async Task Responder_a_previa_com_outro_audio_tambem_corrige()
    {
        ElaDiz("tenho uma ideia", UmaNota("Ideia"));
        var primeira = await EnviarVoz();
        _transcricao.Texto = "acrescenta a data";
        _interpretacao.PorFala["acrescenta a data"] = UmaNota("Ideia com data");

        var correcao = await _handler.HandleAsync(VoiceUpdate(messageId: 2001, replyTo: PreviaDoBot(primeira)), CancellationToken.None);

        Assert.Equal("tenho uma ideia", _interpretacao.Calls[^1].FalaAnterior);
        Assert.Contains("🎙️ \"tenho uma ideia ➜ acrescenta a data\"", correcao.Envio!.Texto);
        Assert.Equal(new EdicaoDeOutraMensagem(3001, "↩️ Corrigido abaixo"), correcao.EdicaoDeOutra);
        Assert.Equal(["✅ Confirmar → voz:c:2001", "❌ Descartar → voz:d:2001"], ButtonsOf(correcao.Envio.Teclado));
    }

    [Fact]
    public async Task A_correcao_funciona_sem_os_botoes_e_depois_de_um_reinicio()
    {
        ElaDiz("tenho uma ideia", UmaNota("Ideia"));
        var primeira = await EnviarVoz();
        _interpretacao.PorFala["com a data"] = UmaNota("Ideia com data");
        Confirmacoes.Remover(2000); // como se o bot tivesse reiniciado: a prévia antiga ficou no chat, a Confirmação não

        var correcao = await Corrigir(primeira, "com a data", comBotoes: false);

        Assert.Equal("tenho uma ideia", _interpretacao.Calls[^1].FalaAnterior);
        Assert.Contains("→ 📝 Nota: Ideia com data", correcao.Envio!.Texto);
        Assert.Equal("✅ Nota criada", (await TocarVoz('c', 2001)).Edicao!.Texto);
    }

    [Fact]
    public async Task Correcoes_em_sequencia_encadeiam_toda_a_conversa()
    {
        ElaDiz("compra leite", UmaNota("leite"));
        var primeira = await EnviarVoz();
        _interpretacao.PorFala["é pro mês"] = UmaNota("leite do mês");
        _interpretacao.PorFala["e pão"] = UmaNota("leite e pão do mês");
        var segunda = await Corrigir(primeira, "é pro mês", messageId: 2001);

        var terceira = await Corrigir(segunda, "e pão", messageId: 2002);

        Assert.Equal("compra leite ➜ é pro mês", _interpretacao.Calls[^1].FalaAnterior);
        Assert.StartsWith("🎙️ \"compra leite ➜ é pro mês ➜ e pão\"", terceira.Envio!.Texto);
    }

    [Fact]
    public async Task Correcao_cuja_interpretacao_falha_guarda_a_conversa_toda_como_Nota()
    {
        ElaDiz("compra leite", UmaNota("leite"));
        var primeira = await EnviarVoz();
        _interpretacao.Failure = _ => new HttpRequestException("sem rede");

        var correcao = await Corrigir(primeira, "e pão");

        Assert.Contains("→ 📝 Nota: compra leite e pão\n⚠️ Não consegui interpretar", correcao.Envio!.Texto);
    }

    [Fact]
    public async Task Comando_em_resposta_a_uma_previa_continua_sendo_comando()
    {
        ElaDiz("oi", UmaNota("oi"));
        var primeira = await EnviarVoz();
        var chamadas = _interpretacao.Calls.Count;

        var reply = await Corrigir(primeira, "/start");

        Assert.StartsWith("Marvim pronto.", reply.Envio!.Texto);
        Assert.Equal(chamadas, _interpretacao.Calls.Count);
        Assert.Null(reply.EdicaoDeOutra);
    }

    [Fact]
    public async Task Texto_em_resposta_a_uma_previa_ja_confirmada_ou_descartada_e_uma_Nota_normal()
    {
        ElaDiz("oi", UmaNota("oi"));
        await EnviarVoz();
        await TocarVoz('d');
        var editada = new Message
        {
            Id = 3001,
            Date = new DateTime(2026, 10, 8, 13, 32, 10, DateTimeKind.Utc),
            Text = "🗑️ Descartado",
            From = new User { Id = 777, IsBot = true, FirstName = "Marvim" },
            Chat = new Chat { Id = AllowedUserId, Type = ChatType.Private },
        };
        var update = TextUpdate("Comprar leite", messageId: 2001);
        update.Message!.ReplyToMessage = editada;

        var reply = await _handler.HandleAsync(update, CancellationToken.None);

        Assert.Equal(Resposta.Texto("✅ Nota criada"), reply);
        Assert.Single(_interpretacao.Calls);
    }
}
