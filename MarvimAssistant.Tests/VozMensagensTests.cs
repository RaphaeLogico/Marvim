using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;

namespace MarvimAssistant.Tests;

public sealed class VozMensagensTests
{
    private static Message BotMessage(string? text, InlineKeyboardMarkup? markup = null, bool isBot = true) => new()
    {
        Id = 3001,
        Date = new DateTime(2026, 10, 8, 13, 32, 0, DateTimeKind.Utc),
        Text = text,
        ReplyMarkup = markup,
        From = new User { Id = isBot ? 777 : 42, IsBot = isBot, FirstName = isBot ? "Marvim" : "Rapha" },
        Chat = new Chat { Id = 42, Type = ChatType.Private },
    };

    // ----- A prévia -----

    [Fact]
    public void Previa_tem_a_transcricao_a_acao_e_como_corrigir()
    {
        var visao = VozMensagens.Previa("tenho uma ideia", VozMensagens.AcaoDeNota("Ideia nova", []), interpretacaoFalhou: false, 2000);

        Assert.Equal(
            "🎙️ \"tenho uma ideia\"\n→ 📝 Nota: Ideia nova\nResponda a esta mensagem com outro áudio ou texto para corrigir.",
            visao.Texto);
        var buttons = visao.Teclado.InlineKeyboard.Select(row => row.Select(b => $"{b.Text} → {b.CallbackData}").ToArray()).ToArray();
        Assert.Equal([["✅ Confirmar → voz:c:2000", "❌ Descartar → voz:d:2000"]], buttons);
    }

    [Fact]
    public void Previa_de_Nota_mostra_as_Categorias()
    {
        var linhas = VozMensagens.AcaoDeNota("gastos #financas", ["Financas", "Casa"]);

        Assert.Equal(["→ 📝 Nota: gastos #financas", "Categorias: Financas, Casa"], linhas);
    }

    [Fact]
    public void Previa_avisa_quando_a_interpretacao_falhou()
    {
        var visao = VozMensagens.Previa("oi", VozMensagens.AcaoDeNota("oi", []), interpretacaoFalhou: true, 1);

        Assert.Equal(
            "🎙️ \"oi\"\n→ 📝 Nota: oi\n⚠️ Não consegui interpretar; proponho guardar como Nota.\nResponda a esta mensagem com outro áudio ou texto para corrigir.",
            visao.Texto);
    }

    [Fact]
    public void A_transcricao_vai_numa_linha_so_mesmo_com_quebras_e_espacos()
    {
        var visao = VozMensagens.Previa("primeira   linha\nsegunda\r\n terceira", VozMensagens.AcaoDeNota("x", []), false, 1);

        Assert.Equal("🎙️ \"primeira linha segunda terceira\"", visao.Texto.Split('\n')[0]);
    }

    [Fact]
    public void Transcricao_enorme_e_cortada_e_a_Nota_longa_tambem()
    {
        var longa = new string('a', 3000);

        var visao = VozMensagens.Previa(longa, VozMensagens.AcaoDeNota(longa, []), false, 1);

        Assert.Equal("🎙️ \"".Length + VozMensagens.MaxQuoteLength + 1, visao.Texto.Split('\n')[0].Length); // a abertura, o texto cortado com "…" e a aspa final
        Assert.True(visao.Texto.Length < 4096);
        Assert.EndsWith("…\"", visao.Texto.Split('\n')[0]);
        Assert.EndsWith("…", visao.Texto.Split('\n')[1]);
    }

    // ----- Encadear correções -----

    [Fact]
    public void Encadear_junta_a_fala_e_a_correcao_com_a_seta()
    {
        Assert.Equal("compra leite ➜ não, é pro mês", VozMensagens.Encadear("compra leite", "não, é pro mês"));
        Assert.Equal("a ➜ b ➜ c", VozMensagens.Encadear("a ➜ b", "c"));
    }

    [Fact]
    public void Encadear_guarda_o_fim_quando_a_cadeia_passa_do_limite()
    {
        var cadeia = VozMensagens.Encadear(new string('a', 2000), "correção final");

        Assert.Equal(VozMensagens.MaxQuoteLength, cadeia.Length);
        Assert.StartsWith("…", cadeia);
        Assert.EndsWith("➜ correção final", cadeia);
    }

    [Fact]
    public void SemSeparadores_volta_a_um_texto_corrido()
    {
        Assert.Equal("compra leite não, é pro mês", VozMensagens.SemSeparadores("compra leite ➜ não, é pro mês"));
    }

    // ----- Ler a prévia de volta -----

    [Fact]
    public void Le_a_transcricao_e_o_id_da_prévia_com_botoes()
    {
        var visao = VozMensagens.Previa("tenho uma ideia", VozMensagens.AcaoDeNota("Ideia", []), false, 2000);

        Assert.True(VozMensagens.TryReadPreview(BotMessage(visao.Texto, visao.Teclado), out var lida));
        Assert.Equal(new VozRespondida("tenho uma ideia", 3001, 2000), lida);
    }

    [Fact]
    public void Le_a_prévia_mesmo_sem_os_botoes_e_sem_o_id()
    {
        var visao = VozMensagens.Previa("tenho uma ideia", VozMensagens.AcaoDeNota("Ideia", []), false, 2000);

        Assert.True(VozMensagens.TryReadPreview(BotMessage(visao.Texto), out var lida));
        Assert.Equal(new VozRespondida("tenho uma ideia", 3001, null), lida);
    }

    [Fact]
    public void A_transcricao_com_aspas_dentro_volta_inteira()
    {
        var visao = VozMensagens.Previa("ele disse \"oi\" e saiu", VozMensagens.AcaoDeNota("x", []), false, 1);

        Assert.True(VozMensagens.TryReadPreview(BotMessage(visao.Texto), out var lida));
        Assert.Equal("ele disse \"oi\" e saiu", lida.Fala);
    }

    [Fact]
    public void A_cadeia_de_correcoes_volta_como_a_fala_anterior()
    {
        var visao = VozMensagens.Previa("compra leite ➜ é pro mês", VozMensagens.AcaoDeNota("x", []), false, 1);

        Assert.True(VozMensagens.TryReadPreview(BotMessage(visao.Texto), out var lida));
        Assert.Equal("compra leite ➜ é pro mês", lida.Fala);
    }

    [Theory]
    [InlineData("🎙️ \"oi\"\n→ 📝 Nota: oi")] // sem a dica de correção (uma prévia já editada)
    [InlineData("✅ Nota criada")]
    [InlineData("🗑️ Descartado")]
    [InlineData("↩️ Corrigido abaixo")]
    [InlineData("🎙️ oi sem aspas\nResponda a esta mensagem com outro áudio ou texto para corrigir.")]
    [InlineData("🎙️ \"\"\nResponda a esta mensagem com outro áudio ou texto para corrigir.")]
    [InlineData("Outra coisa\nResponda a esta mensagem com outro áudio ou texto para corrigir.")]
    [InlineData("")]
    [InlineData(null)]
    public void O_que_nao_e_prévia_de_voz_nao_e_lido(string? text)
    {
        Assert.False(VozMensagens.TryReadPreview(BotMessage(text), out _));
    }

    [Fact]
    public void Mensagem_de_usuario_com_o_texto_da_prévia_nao_conta()
    {
        var visao = VozMensagens.Previa("oi", VozMensagens.AcaoDeNota("oi", []), false, 1);

        Assert.False(VozMensagens.TryReadPreview(BotMessage(visao.Texto, isBot: false), out _));
        Assert.False(VozMensagens.TryReadPreview(null, out _));
    }

    // ----- Os botões -----

    [Theory]
    [InlineData("voz:c:2000", true, 2000)]
    [InlineData("voz:d:7", false, 7)]
    public void Le_o_callback_dos_botoes(string data, bool confirmar, int messageId)
    {
        Assert.True(VozMensagens.TryParseCallback(data, out var botao));
        Assert.Equal(new BotaoDeVoz(confirmar, messageId), botao);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("voz")]
    [InlineData("voz:c")]
    [InlineData("voz:x:1")]
    [InlineData("voz:c:")]
    [InlineData("voz:c:-1")]
    [InlineData("voz:c:abc")]
    [InlineData("voz:c:1:extra")]
    [InlineData("rec:c:1")]
    public void Callback_que_nao_e_de_voz_nao_e_lido(string? data)
    {
        Assert.False(VozMensagens.TryParseCallback(data, out _));
    }

    [Fact]
    public void Limites_da_voz()
    {
        Assert.Equal(180, VozMensagens.MaxSeconds);
        Assert.Equal("🎙️ Áudio longo demais (máx. 3 min)", VozMensagens.LongAudioReply);
    }
}
