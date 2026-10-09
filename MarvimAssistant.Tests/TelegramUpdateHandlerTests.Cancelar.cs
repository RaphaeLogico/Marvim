using Microsoft.Extensions.Logging.Abstractions;

namespace MarvimAssistant.Tests;

public sealed partial class TelegramUpdateHandlerTests
{
    private Task<Resposta> Cancel(int messageId = 1234) => Tap("cancelar", messageId);

    private static Resposta Toast(string text) => new(Callback: new RespostaDeCallback(text));

    private async Task SetStatusByHand(string path, string from, string to) =>
        await File.WriteAllTextAsync(path, (await File.ReadAllTextAsync(path)).Replace($"status: {from}", $"status: {to}"));

    [Fact]
    public async Task Cancelar_um_Lembrete_aguardando_horario_marca_cancelado_e_tira_os_botoes()
    {
        await CreateLembrete();

        var reply = await Cancel();

        Assert.Null(reply.Envio);
        Assert.Equal("❌ Lembrete cancelado", reply.Edicao!.Texto);
        Assert.Null(reply.Edicao.Teclado);
        Assert.Equal(new RespostaDeCallback(), reply.Callback);
        Assert.Equal(
            "---\ncreated: 2026-10-08T14:32:05+01:00\nsource: telegram\ntelegram_message_id: 1234\n" +
            "status: cancelado\nremind_at:\ntentativas: 0\nproxima_tentativa:\n---\n\nLigar pro banco",
            SoleLembreteContent());
    }

    [Fact]
    public async Task Cancelar_um_Lembrete_pendente_marca_cancelado_e_mantem_o_horario()
    {
        await CreateLembrete();
        await Tap("+15m");

        var reply = await Cancel();

        Assert.Equal("❌ Lembrete cancelado", reply.Edicao!.Texto);
        Assert.Null(reply.Edicao.Teclado);
        var content = SoleLembreteContent();
        Assert.Contains("\nstatus: cancelado\n", content);
        Assert.Contains("\nremind_at: 2026-10-08T14:47:05+01:00\n", content);
    }

    [Fact]
    public async Task O_arquivo_do_Lembrete_cancelado_continua_no_Vault()
    {
        await CreateLembrete();
        await Tap("+15m");
        var before = LembreteFiles();

        await Cancel();

        Assert.Equal(before, LembreteFiles());
    }

    [Theory]
    [InlineData("enviado", "Esse Lembrete já foi enviado")]
    [InlineData("cancelado", "Esse Lembrete já foi cancelado")]
    [InlineData("falhou", "Esse Lembrete não pode mais ser cancelado")]
    public async Task Cancelar_um_Lembrete_que_ja_nao_pode_ser_cancelado_so_avisa_e_nao_muda_o_arquivo(string status, string toast)
    {
        await CreateLembrete();
        await Tap("+15m");
        var path = SoleLembretePath();
        await SetStatusByHand(path, "pendente", status);
        var before = await File.ReadAllTextAsync(path);

        var reply = await Cancel();

        Assert.Equal(Toast(toast), reply);
        Assert.Equal(before, await File.ReadAllTextAsync(path));
    }

    [Fact]
    public async Task Cancelar_duas_vezes_avisa_que_ja_foi_cancelado()
    {
        await CreateLembrete();
        await Cancel();

        var second = await Cancel();

        Assert.Equal(Toast("Esse Lembrete já foi cancelado"), second);
    }

    [Fact]
    public async Task Cancelar_um_Lembrete_que_nao_existe_avisa()
    {
        var reply = await Cancel(messageId: 999);

        Assert.Equal(Toast("Esse Lembrete não existe mais"), reply);
        Assert.Empty(LembreteFiles());
    }

    [Fact]
    public async Task Cancelar_um_Lembrete_que_nao_existe_numa_pasta_com_outros_Lembretes_avisa_e_nao_mexe_neles()
    {
        await CreateLembrete();
        var before = SoleLembreteContent();

        var reply = await Cancel(messageId: 999);

        Assert.Equal(Toast("Esse Lembrete não existe mais"), reply);
        Assert.Equal(before, SoleLembreteContent());
    }

    [Fact]
    public async Task Cancelar_com_o_arquivo_ilegivel_no_momento_avisa_do_erro_e_nao_muda_nada()
    {
        await CreateLembrete();
        var path = SoleLembretePath();

        Resposta reply;
        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
            reply = await Cancel();

        Assert.Equal(Toast("❌ Erro ao salvar lembrete"), reply);
        Assert.Contains("\nstatus: aguardando_horario\n", SoleLembreteContent());
    }

    [Fact]
    public async Task Cancelar_de_outro_usuario_e_ignorado()
    {
        await CreateLembrete();

        var reply = await _handler.HandleAsync(CallbackUpdate(fromUserId: 999, data: "lem:1234:cancelar"), CancellationToken.None);

        Assert.Equal(Resposta.Nenhuma, reply);
        Assert.Contains("\nstatus: aguardando_horario\n", SoleLembreteContent());
    }

    [Fact]
    public async Task Lembrete_cancelado_nao_dispara_quando_o_horario_chega()
    {
        var envio = new FakeEnvio();
        var disparo = new DisparoDeLembretes(_lembretes, envio, _clock, NullLogger<DisparoDeLembretes>.Instance);
        await CreateLembrete();
        await Tap("+15m");
        await Cancel();

        _clock.Advance(TimeSpan.FromHours(1));
        await disparo.ExecutarAsync(CancellationToken.None);

        Assert.Equal(0, envio.Sent.Count);
        Assert.Contains("\nstatus: cancelado\n", SoleLembreteContent());
    }

    [Fact]
    public async Task Cancelar_enquanto_o_aviso_e_enviado_termina_em_cancelado_com_o_arquivo_integro()
    {
        // O usuário toca em Cancelar depois de o disparo reler o Lembrete e antes de gravar "enviado".
        var envio = new FakeEnvio { BeforeSend = _ => Cancel().GetAwaiter().GetResult() };
        var disparo = new DisparoDeLembretes(_lembretes, envio, _clock, NullLogger<DisparoDeLembretes>.Instance);
        await CreateLembrete();
        await Tap("+15m");
        _clock.Advance(TimeSpan.FromHours(1));

        await disparo.ExecutarAsync(CancellationToken.None);

        Assert.Equal(1, envio.Sent.Count);
        Assert.Equal(
            "---\ncreated: 2026-10-08T14:32:05+01:00\nsource: telegram\ntelegram_message_id: 1234\n" +
            "status: cancelado\nremind_at: 2026-10-08T14:47:05+01:00\ntentativas: 0\nproxima_tentativa:\n---\n\nLigar pro banco",
            SoleLembreteContent());
    }

    [Fact]
    public async Task Disparo_e_Cancelar_ao_mesmo_tempo_deixam_o_Lembrete_num_estado_valido_e_coerente_com_a_resposta()
    {
        const int Rounds = 60;
        var envio = new FakeEnvio();
        var disparo = new DisparoDeLembretes(_lembretes, envio, _clock, NullLogger<DisparoDeLembretes>.Instance);
        for (var id = 1; id <= Rounds; id++)
        {
            await CreateLembrete($"Lembrete {id}", messageId: id);
            await Tap("+15m", messageId: id);
        }

        _clock.Advance(TimeSpan.FromHours(1));
        var tick = Task.Run(() => disparo.ExecutarAsync(CancellationToken.None));
        var cancels = Enumerable.Range(1, Rounds).Select(id => Task.Run(() => Cancel(id))).ToArray();
        await Task.WhenAll(cancels.Append(tick));

        var sent = 0;
        for (var id = 1; id <= Rounds; id++)
        {
            var path = Directory.GetFiles(LembretesFolder, $"* - Lembrete {id}.md").Single();
            var content = await File.ReadAllTextAsync(path);
            var status = Assert.Single(content.Split('\n'), line => line.StartsWith("status:")).Split(':')[1].Trim();
            var reply = cancels[id - 1].Result;

            // O frontmatter sai inteiro, qualquer que seja a ordem em que as duas operações chegaram.
            Assert.Equal(
                $"---\ncreated: 2026-10-08T14:32:05+01:00\nsource: telegram\ntelegram_message_id: {id}\n" +
                $"status: {status}\nremind_at: 2026-10-08T14:47:05+01:00\ntentativas: 0\nproxima_tentativa:\n---\n\nLembrete {id}",
                content);
            switch (status)
            {
                case "cancelado": // Cancelar chegou primeiro, ou entre a leitura do disparo e a gravação de "enviado".
                    Assert.Equal("❌ Lembrete cancelado", reply.Edicao!.Texto);
                    break;
                case "enviado": // O disparo gravou primeiro: Cancelar encontrou o Lembrete já enviado.
                    Assert.Equal(Toast("Esse Lembrete já foi enviado"), reply);
                    sent++;
                    break;
                default:
                    Assert.Fail($"Estado inesperado para o Lembrete {id}: {status}");
                    break;
            }
        }

        Assert.True(envio.Sent.Count >= sent, "Todo Lembrete marcado como enviado foi mesmo enviado");
        Assert.True(envio.Sent.Count <= Rounds, "Nenhum Lembrete é enviado duas vezes");
    }
}
