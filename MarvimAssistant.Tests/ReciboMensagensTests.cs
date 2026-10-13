namespace MarvimAssistant.Tests;

public sealed class ReciboMensagensTests
{
    private static LeituraDoRecibo Leitura(
        CompraCasada[]? casadas = null, CompraExtra[]? extras = null, long descontos = 0, long? soma = null, long? total = null, bool calculado = false)
    {
        casadas ??= [];
        extras ??= [];
        var sum = soma ?? casadas.Sum(c => c.ValorCentimos) + extras.Sum(e => e.ValorCentimos) + descontos;
        return new LeituraDoRecibo(true, null, casadas, extras, descontos, sum, total ?? sum, calculado);
    }

    // ----- A legenda -----

    [Theory]
    [InlineData("/recibo", TipoDeLista.Semana)]
    [InlineData("  /recibo  ", TipoDeLista.Semana)]
    [InlineData("/RECIBO", TipoDeLista.Semana)]
    [InlineData("/recibo@marvim_bot", TipoDeLista.Semana)]
    [InlineData("/recibo /mes", TipoDeLista.Mes)]
    [InlineData("/recibo /mês", TipoDeLista.Mes)]
    [InlineData("/recibo@marvim_bot /MES", TipoDeLista.Mes)]
    [InlineData("/recibo    /mes  ", TipoDeLista.Mes)]
    public void Legenda_de_recibo_diz_a_lista(string caption, TipoDeLista esperado)
    {
        Assert.True(ReciboMensagens.TryParseLegenda(caption, out var tipo));
        Assert.Equal(esperado, tipo);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("recibo")]
    [InlineData("Recibo do mercado")]
    [InlineData("/recibo arroz")]
    [InlineData("/recibo /mesa")]
    [InlineData("/recibo /mes extra")]
    [InlineData("/recibos")]
    [InlineData("/recibo/mes")]
    [InlineData("/compras")]
    [InlineData("olha o /recibo")]
    public void Outra_legenda_nao_e_um_Recibo(string? caption)
    {
        Assert.False(ReciboMensagens.TryParseLegenda(caption, out _));
    }

    // ----- A prévia -----

    [Fact]
    public void Previa_completa_no_formato_da_spec()
    {
        var leitura = Leitura(
            [new CompraCasada(0, 249), new CompraCasada(1, 89), new CompraCasada(2, 410)], [new CompraExtra("chocolate", 129)]);

        var visao = ReciboMensagens.Previa(TipoDeLista.Semana, ["arroz", "leite", "café", "azeite", "sal"], leitura, 1234);

        Assert.Equal(
            "🧾 Recibo · Lista da Semana\n" +
            "Comprados: arroz 2,49 €, leite 0,89 €, café 4,10 €\n" +
            "Fora da lista: chocolate 1,29 €\n" +
            "Faltaram: azeite, sal\n" +
            "Total: 8,77 €",
            visao.Texto);
    }

    [Fact]
    public void Previa_omite_as_partes_vazias()
    {
        var leitura = Leitura([new CompraCasada(0, 249)]);

        var visao = ReciboMensagens.Previa(TipoDeLista.Mes, ["arroz"], leitura, 1);

        Assert.Equal("🧾 Recibo · Lista do Mês\nComprados: arroz 2,49 €\nTotal: 2,49 €", visao.Texto);
    }

    [Fact]
    public void Previa_so_com_extras_quando_nada_da_lista_foi_comprado()
    {
        var leitura = Leitura(extras: [new CompraExtra("chocolate", 129)]);

        var visao = ReciboMensagens.Previa(TipoDeLista.Semana, ["arroz"], leitura, 1);

        Assert.Equal("🧾 Recibo · Lista da Semana\nFora da lista: chocolate 1,29 €\nFaltaram: arroz\nTotal: 1,29 €", visao.Texto);
    }

    [Fact]
    public void Previa_mostra_os_descontos_e_o_total_calculado()
    {
        var leitura = Leitura([new CompraCasada(0, 249)], descontos: -20, calculado: true);

        var visao = ReciboMensagens.Previa(TipoDeLista.Semana, ["arroz"], leitura, 1);

        Assert.Equal("🧾 Recibo · Lista da Semana\nComprados: arroz 2,49 €\nDescontos: -0,20 €\nTotal: 2,29 € (total calculado)", visao.Texto);
    }

    [Fact]
    public void Previa_avisa_quando_a_soma_nao_bate_com_o_total()
    {
        var leitura = Leitura([new CompraCasada(0, 249)], total: 900);

        var visao = ReciboMensagens.Previa(TipoDeLista.Semana, ["arroz"], leitura, 1);

        Assert.EndsWith("Total: 9,00 €\n⚠️ A soma das linhas (2,49 €) não bate com o total (9,00 €)", visao.Texto);
    }

    [Fact]
    public void Previa_corta_listas_longas_em_e_mais_N()
    {
        var pendentes = Enumerable.Range(0, 40).Select(i => $"item{i}").ToList();
        var leitura = Leitura(extras: Enumerable.Range(0, 30).Select(i => new CompraExtra($"extra{i}", 100)).ToArray());

        var visao = ReciboMensagens.Previa(TipoDeLista.Semana, pendentes, leitura, 1);

        Assert.Contains("e mais 5\n", visao.Texto); // extras: 30 - 25
        Assert.Contains("item24 e mais 15\n", visao.Texto + "\n"); // faltaram: 40 - 25
        Assert.DoesNotContain("item25", visao.Texto);
    }

    [Fact]
    public void Previa_nunca_passa_do_limite_do_Telegram()
    {
        var enormes = Enumerable.Range(0, 25).Select(i => new string((char)('a' + i % 26), 200)).ToList();
        var leitura = Leitura(extras: enormes.Select(n => new CompraExtra(n, 100)).ToArray());

        var visao = ReciboMensagens.Previa(TipoDeLista.Semana, enormes, leitura, 1);

        Assert.True(visao.Texto.Length <= 4096);
    }

    [Fact]
    public void Previa_corta_o_nome_comprido_de_um_Item()
    {
        var longo = new string('x', 100);
        var leitura = Leitura([new CompraCasada(0, 100)]);

        var visao = ReciboMensagens.Previa(TipoDeLista.Semana, [longo], leitura, 1);

        Assert.Contains($"Comprados: {new string('x', 59)}… 1,00 €", visao.Texto);
    }

    [Theory]
    [InlineData(TipoDeLista.Semana, "🔄 Lista do Mês")]
    [InlineData(TipoDeLista.Mes, "🔄 Lista da Semana")]
    public void Previa_tem_Confirmar_Descartar_e_a_troca_para_a_outra_lista(TipoDeLista tipo, string trocar)
    {
        var visao = ReciboMensagens.Previa(tipo, ["arroz"], Leitura([new CompraCasada(0, 249)]), 1234);

        var rows = visao.Teclado.InlineKeyboard.Select(row => row.Select(b => $"{b.Text} → {b.CallbackData}").ToArray()).ToArray();
        Assert.Equal(["✅ Confirmar → rec:c:1234", "❌ Descartar → rec:d:1234"], rows[0]);
        Assert.Equal([$"{trocar} → rec:t:1234"], rows[1]);
        Assert.Equal(2, rows.Length);
    }

    [Fact]
    public void Os_dados_dos_botoes_cabem_nos_64_bytes_do_Telegram()
    {
        var visao = ReciboMensagens.Previa(TipoDeLista.Semana, ["arroz"], Leitura([new CompraCasada(0, 1)]), int.MaxValue);

        Assert.All(visao.Teclado.InlineKeyboard.SelectMany(row => row), b => Assert.True(b.CallbackData!.Length <= 64));
    }

    // ----- O resumo depois do Confirmar -----

    [Theory]
    [InlineData(3, 0, new string[0], false, "✅ Recibo conciliado: 3 comprados · 8,77 €")]
    [InlineData(2, 1, new[] { "sal" }, false, "✅ Recibo conciliado: 2 comprados, 1 fora da lista, faltaram sal · 8,77 €")]
    [InlineData(2, 0, new[] { "azeite", "sal" }, false, "✅ Recibo conciliado: 2 comprados, faltaram azeite e sal · 8,77 €")]
    [InlineData(1, 0, new[] { "a", "b", "c" }, false, "✅ Recibo conciliado: 1 comprados, faltaram a, b e c · 8,77 €")]
    [InlineData(1, 0, new[] { "a", "b", "c", "d", "e" }, false, "✅ Recibo conciliado: 1 comprados, faltaram a, b, c, d e e · 8,77 €")]
    [InlineData(1, 0, new[] { "a", "b", "c", "d", "e", "f" }, false, "✅ Recibo conciliado: 1 comprados, faltaram 6 itens · 8,77 €")]
    [InlineData(3, 2, new string[0], true, "✅ Recibo conciliado: 3 comprados, 2 fora da lista · 8,77 € · Lista do Mês concluída")]
    public void Resumo_da_Conciliacao_em_portugues_corrido(int comprados, int extras, string[] faltaram, bool concluida, string esperado)
    {
        var resultado = new ResultadoDaConciliacao(true, comprados, extras, faltaram, concluida);

        Assert.Equal(esperado, ReciboMensagens.Conciliado(TipoDeLista.Mes, resultado, 877));
    }

    // ----- Os botões -----

    [Theory]
    [InlineData("rec:c:1234", AcaoDoRecibo.Confirmar, 1234)]
    [InlineData("rec:t:7", AcaoDoRecibo.TrocarLista, 7)]
    [InlineData("rec:d:2147483647", AcaoDoRecibo.Descartar, int.MaxValue)]
    public void Le_o_callback_dos_botoes(string data, AcaoDoRecibo acao, int messageId)
    {
        Assert.True(ReciboMensagens.TryParseCallback(data, out var botao));
        Assert.Equal(new BotaoDeRecibo(acao, messageId), botao);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("rec")]
    [InlineData("rec:c")]
    [InlineData("rec:x:1")]
    [InlineData("rec:cc:1")]
    [InlineData("rec:c:")]
    [InlineData("rec:c:-1")]
    [InlineData("rec:c:abc")]
    [InlineData("rec:c:99999999999")]
    [InlineData("rec:c:1:extra")]
    [InlineData("cmp:t:s1:0:abcdef12")]
    public void Callback_que_nao_e_de_Recibo_nao_e_lido(string? data)
    {
        Assert.False(ReciboMensagens.TryParseCallback(data, out _));
    }

    [Theory]
    [InlineData(null, "📷 Não consegui ler o recibo. Manda outra foto")]
    [InlineData("  ", "📷 Não consegui ler o recibo. Manda outra foto")]
    [InlineData("foto desfocada", "📷 Não consegui ler o recibo (foto desfocada). Manda outra foto")]
    public void Recibo_ilegivel_diz_o_motivo_e_pede_outra_foto(string? motivo, string esperado)
    {
        Assert.Equal(esperado, ReciboMensagens.Ilegivel(motivo));
    }

    [Theory]
    [InlineData(TipoDeLista.Semana, "🧾 Manda a foto do recibo para a lista da Semana")]
    [InlineData(TipoDeLista.Mes, "🧾 Manda a foto do recibo para a lista do Mês")]
    public void Pergunta_da_foto_diz_a_lista(TipoDeLista tipo, string esperado)
    {
        Assert.Equal(esperado, ReciboMensagens.PerguntaDaFoto(tipo));
    }
}
