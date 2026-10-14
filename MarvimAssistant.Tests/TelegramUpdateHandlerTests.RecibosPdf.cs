namespace MarvimAssistant.Tests;

/// <summary>O cupom digital em PDF: segue o caminho do Recibo por foto, com o PDF indo para <c>Anexos/</c> e para a IA como <c>application/pdf</c>.</summary>
public sealed partial class TelegramUpdateHandlerTests
{
    private Task<Resposta> EnviarPdf(string caption = "/recibo", string fileName = "continente.pdf", long? fileSize = 200_000, int messageId = 1234)
    {
        var update = DocumentUpdate(fileName, "application/pdf", caption, messageId, fileSize);
        return _handler.HandleAsync(update, CancellationToken.None);
    }

    [Fact]
    public async Task PDF_com_legenda_recibo_vira_a_previa_e_vai_para_a_IA_como_application_pdf()
    {
        ListasComPendentes();

        var reply = await EnviarPdf();

        Assert.StartsWith("🧾 Recibo · Lista da Semana", reply.Envio!.Texto);
        Assert.Equal(["✅ Confirmar → rec:c:1234", "❌ Descartar → rec:d:1234", "🔄 Lista do Mês → rec:t:1234"], ButtonsOf(reply.Envio.Teclado));
        var call = Assert.Single(_leitor.Calls);
        Assert.Equal("application/pdf", call.MimeType);
        Assert.Equal(OriginalPng, call.Imagem);
        Assert.Equal(["arroz", "leite", "café", "sal"], call.Pendentes);
    }

    [Fact]
    public async Task O_PDF_vai_para_Anexos_com_extensao_pdf_e_o_Confirmar_embute_o_PDF_no_bloco_de_Recibos()
    {
        ListasComPendentes();
        await EnviarPdf();

        Assert.Equal(["Recibo 2026-10-08.pdf"], AnexoFiles());
        Assert.Equal("Anexos/Recibo 2026-10-08.pdf", Confirmacoes.Obter<ConfirmacaoDeRecibo>(1234)!.Anexo);

        await TocarRecibo('c');

        Assert.Contains("## Recibos\n\n### 08/10/2026 14:32 · 4,67 €\n![[Anexos/Recibo 2026-10-08.pdf]]\n", ComprasContent(SemanaDeHoje));
    }

    [Fact]
    public async Task Trocar_a_lista_de_um_PDF_le_o_PDF_de_novo_como_application_pdf()
    {
        ListasComPendentes();
        WriteCompras(MesDeHoje, CabecalhoDoMes + "- [ ] sabão\n");
        await EnviarPdf();

        await TocarRecibo('t');

        Assert.Equal(2, _leitor.Calls.Count);
        Assert.All(_leitor.Calls, call => Assert.Equal("application/pdf", call.MimeType));
    }

    [Fact]
    public async Task PDF_sem_a_legenda_recibo_explica_como_mandar_e_nao_baixa_nada()
    {
        ListasComPendentes();

        var reply = await EnviarPdf(caption: "olha isso");

        Assert.Equal(Resposta.Texto(ReciboMensagens.PdfSemLegendaReply), reply);
        Assert.Empty(_arquivos.Downloads);
        Assert.Empty(_leitor.Calls);
        Assert.Empty(AnexoFiles());
        Assert.Empty(InboxFiles());
    }

    [Fact]
    public async Task PDF_com_legenda_recibo_mes_usa_a_lista_do_mes()
    {
        WriteCompras(MesDeHoje, CabecalhoDoMes + "- [ ] sabão\n");
        _leitor.Leitura = ArrozLeiteEChocolate();

        var reply = await EnviarPdf("/recibo /mes");

        Assert.StartsWith("🧾 Recibo · Lista do Mês", reply.Envio!.Texto);
    }

    [Fact]
    public async Task Leitor_que_nao_le_PDF_avisa_antes_de_baixar_e_nao_grava_nada()
    {
        ListasComPendentes();
        _leitor.AceitaPdf = false;

        var reply = await EnviarPdf();

        Assert.Equal(Resposta.Texto(ReciboMensagens.PdfNaoSuportadoReply), reply);
        Assert.Empty(_arquivos.Downloads);
        Assert.Empty(_leitor.Calls);
        Assert.Empty(AnexoFiles());
    }

    [Fact]
    public async Task PDF_que_a_IA_acha_ilegivel_avisa_e_nao_deixa_o_arquivo()
    {
        ListasComPendentes();
        _leitor.Leitura = LeituraDoRecibo.Ilegivel("não parece um recibo");

        var reply = await EnviarPdf();

        Assert.Equal(Resposta.Texto(ReciboMensagens.Ilegivel("não parece um recibo")), reply);
        Assert.Empty(AnexoFiles());
        Assert.Null(Confirmacoes.Obter<ConfirmacaoDeRecibo>(1234));
    }

    [Fact]
    public async Task PDF_com_nome_sem_extensao_ainda_e_guardado_como_pdf()
    {
        ListasComPendentes();

        await EnviarPdf(fileName: "cupom");

        Assert.Equal(["Recibo 2026-10-08.pdf"], AnexoFiles());
    }

    [Fact]
    public async Task PDF_grande_demais_e_recusado_sem_baixar()
    {
        ListasComPendentes();

        var reply = await EnviarPdf(fileSize: 30_000_000);

        Assert.Equal(Resposta.Texto("❌ Imagem grande demais (máximo 20 MB)"), reply);
        Assert.Empty(_arquivos.Downloads);
    }

    [Theory]
    [InlineData(".pdf", "application/pdf")]
    [InlineData(".PDF", "application/pdf")]
    [InlineData(".jpg", "image/jpeg")]
    [InlineData(".png", "image/png")]
    public void A_extensao_guardada_diz_o_tipo_para_a_IA(string extensao, string esperado)
    {
        Assert.Equal(esperado, ExtensaoDeImagem.MimeTypeFor(extensao));
    }

    [Fact]
    public void Uma_extensao_desconhecida_nao_tem_tipo()
    {
        Assert.Null(ExtensaoDeImagem.MimeTypeFor(".docx"));
    }
}
