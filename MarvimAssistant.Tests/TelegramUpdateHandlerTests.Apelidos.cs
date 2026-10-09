namespace MarvimAssistant.Tests;

public sealed partial class TelegramUpdateHandlerTests
{
    private string ApelidosFile => Path.Combine(HubsFolder, "_apelidos.md");

    private async Task WriteApelidosAsync(string content)
    {
        Directory.CreateDirectory(HubsFolder);
        await File.WriteAllTextAsync(ApelidosFile, content);
    }

    [Fact]
    public async Task Apelido_define_o_nome_do_Hub_no_Wikilink_na_resposta_e_no_Hub_criado()
    {
        await WriteApelidosAsync("financas = Finanças\n");

        var reply = await _handler.HandleAsync(TextUpdate("Pagar luz #financas"), CancellationToken.None);

        Assert.Equal(Resposta.Texto("✅ Nota criada · Finanças · novo Hub: Finanças"), reply);
        var content = await ReadOnlyNotaAsync();
        Assert.Contains("tags: [financas]\n", content);
        Assert.Contains("categorias: [\"[[Finanças]]\"]\n", content);
        Assert.Equal("---\ntags: [hub]\n---\n\n# Finanças\n", await File.ReadAllTextAsync(Path.Combine(HubsFolder, "Finanças.md")));
    }

    [Theory]
    [InlineData("financas = Finanças", "#financas")]
    [InlineData("Finanças = Finanças", "#financas")]
    [InlineData("FINANCAS=Finanças", "#Financas")]
    [InlineData("  financas   =   Finanças  ", "#FINANÇAS")]
    [InlineData("financas = Finanças\r\n", "#financas")]
    public async Task Apelido_vale_para_qualquer_grafia_da_chave_e_da_hashtag(string linhaDeApelido, string hashtag)
    {
        await WriteApelidosAsync(linhaDeApelido);

        var reply = await _handler.HandleAsync(TextUpdate($"Pagar luz {hashtag}"), CancellationToken.None);

        Assert.Equal(Resposta.Texto("✅ Nota criada · Finanças · novo Hub: Finanças"), reply);
    }

    [Fact]
    public async Task Chave_escrita_com_o_jogo_da_velha_como_na_mensagem_tambem_vale()
    {
        await WriteApelidosAsync("#financas = Finanças\n");

        var reply = await _handler.HandleAsync(TextUpdate("Pagar luz #financas"), CancellationToken.None);

        Assert.Equal(Resposta.Texto("✅ Nota criada · Finanças · novo Hub: Finanças"), reply);
    }

    [Fact]
    public async Task Apelido_que_seria_a_propria_nota_de_Apelidos_e_ignorado()
    {
        await WriteApelidosAsync("viagem = _apelidos\n");

        var reply = await _handler.HandleAsync(TextUpdate("ir à praia #viagem"), CancellationToken.None);

        Assert.Equal(Resposta.Texto("✅ Nota criada · Viagem · novo Hub: Viagem"), reply);
    }

    [Theory]
    [InlineData("#")]
    [InlineData("^")]
    [InlineData("|")]
    [InlineData("*")]
    [InlineData("?")]
    [InlineData("\"")]
    [InlineData("<")]
    [InlineData(">")]
    [InlineData("\\")]
    [InlineData("\u0007")]
    public async Task Apelido_com_caractere_proibido_em_nome_de_arquivo_e_ignorado(string forbidden)
    {
        await WriteApelidosAsync($"viagem = Pra{forbidden}ia\n");

        var reply = await _handler.HandleAsync(TextUpdate("ir à praia #viagem"), CancellationToken.None);

        Assert.Equal(Resposta.Texto("✅ Nota criada · Viagem · novo Hub: Viagem"), reply);
    }

    [Fact]
    public async Task Chave_repetida_vale_a_ultima_linha()
    {
        await WriteApelidosAsync("financas = Dinheiro\nfinancas = Finanças\n");

        var reply = await _handler.HandleAsync(TextUpdate("Pagar luz #financas"), CancellationToken.None);

        Assert.Equal(Resposta.Texto("✅ Nota criada · Finanças · novo Hub: Finanças"), reply);
    }

    [Fact]
    public async Task Sem_a_nota_de_Apelidos_o_Hub_usa_o_nome_da_hashtag()
    {
        var reply = await _handler.HandleAsync(TextUpdate("ir à praia #viagem"), CancellationToken.None);

        Assert.Equal(Resposta.Texto("✅ Nota criada · Viagem · novo Hub: Viagem"), reply);
        Assert.False(File.Exists(ApelidosFile));
    }

    [Fact]
    public async Task Hashtag_sem_Apelido_usa_a_regra_da_primeira_letra_mesmo_com_outros_Apelidos()
    {
        await WriteApelidosAsync("financas = Finanças\n");

        var reply = await _handler.HandleAsync(TextUpdate("ir à praia #viagem #financas"), CancellationToken.None);

        Assert.Equal(Resposta.Texto("✅ Nota criada · Viagem, Finanças · novo Hub: Viagem, Finanças"), reply);
        var content = await ReadOnlyNotaAsync();
        Assert.Contains("tags: [viagem, financas]\n", content);
        Assert.Contains("categorias: [\"[[Viagem]]\", \"[[Finanças]]\"]\n", content);
    }

    [Fact]
    public async Task Linhas_invalidas_sao_ignoradas_e_as_validas_continuam_valendo()
    {
        await WriteApelidosAsync(
            "# Apelidos das Categorias\n" +
            "---\n" +
            "\n" +
            "linha sem sinal de igual\n" +
            "= Sem chave\n" +
            "semnome =\n" +
            "barra = Com/Barra\n" +
            "dois = Com:DoisPontos\n" +
            "ponto = Termina.\n" +
            "colchete = Com [colchete]\n" +
            "trab = Trabalho\n");

        var reply = await _handler.HandleAsync(
            TextUpdate("#trab #barra #dois #ponto #colchete #semnome"), CancellationToken.None);

        Assert.Equal(
            Resposta.Texto("✅ Nota criada · Trabalho, Barra, Dois, Ponto, Colchete, Semnome · novo Hub: Trabalho, Barra, Dois, Ponto, Colchete, Semnome"),
            reply);
    }

    [Fact]
    public async Task Apelido_editado_entre_duas_mensagens_vale_na_mensagem_seguinte_sem_reiniciar()
    {
        var first = await _handler.HandleAsync(TextUpdate("primeira #financas", messageId: 1), CancellationToken.None);
        await WriteApelidosAsync("financas = Finanças\n");

        var second = await _handler.HandleAsync(TextUpdate("segunda #financas", messageId: 2), CancellationToken.None);

        Assert.Equal(Resposta.Texto("✅ Nota criada · Financas · novo Hub: Financas"), first);
        Assert.Equal(Resposta.Texto("✅ Nota criada · Finanças · novo Hub: Finanças"), second);
        var hubFiles = Directory.GetFiles(HubsFolder).Select(f => Path.GetFileName(f)).OrderBy(n => n, StringComparer.Ordinal);
        Assert.Equal(["Financas.md", "Finanças.md", "_apelidos.md"], hubFiles);
    }

    [Fact]
    public async Task Categorias_com_o_mesmo_Apelido_apontam_para_o_mesmo_Hub_que_aparece_uma_vez_so()
    {
        await WriteApelidosAsync("financas = Finanças\ndinheiro = Finanças\n");

        var reply = await _handler.HandleAsync(TextUpdate("#financas #dinheiro pagar luz"), CancellationToken.None);

        Assert.Equal(Resposta.Texto("✅ Nota criada · Finanças · novo Hub: Finanças"), reply);
        var content = await ReadOnlyNotaAsync();
        Assert.Contains("tags: [financas, dinheiro]\n", content);
        Assert.Contains("categorias: [\"[[Finanças]]\"]\n", content);
    }

    [Fact]
    public async Task Hub_que_o_usuario_ja_criou_com_o_nome_do_Apelido_nao_e_criado_de_novo()
    {
        await WriteApelidosAsync("financas = Finanças\n");
        const string myHub = "# Finanças\n\nmeu hub\n";
        await File.WriteAllTextAsync(Path.Combine(_vault, "Finanças.md"), myHub);

        var reply = await _handler.HandleAsync(TextUpdate("Pagar luz #financas"), CancellationToken.None);

        Assert.Equal(Resposta.Texto("✅ Nota criada · Finanças"), reply);
        Assert.False(File.Exists(Path.Combine(HubsFolder, "Finanças.md")));
        Assert.Equal(myHub, await File.ReadAllTextAsync(Path.Combine(_vault, "Finanças.md")));
    }

    [Fact]
    public async Task O_Marvim_nunca_altera_a_nota_de_Apelidos()
    {
        const string meusApelidos = "# Meus apelidos\r\nfinancas = Finanças\r\n\r\ncomentário = qualquer coisa\r\n";
        await WriteApelidosAsync(meusApelidos);

        await _handler.HandleAsync(TextUpdate("um #financas", messageId: 1), CancellationToken.None);
        await _handler.HandleAsync(TextUpdate("dois #viagem", messageId: 2), CancellationToken.None);

        Assert.Equal(meusApelidos, await File.ReadAllTextAsync(ApelidosFile));
    }

    [Fact]
    public async Task Nota_de_Apelidos_ilegivel_nao_impede_a_Nota_e_os_Hubs_usam_o_nome_da_hashtag()
    {
        // Uma pasta no lugar do arquivo torna a leitura impossível de verdade.
        Directory.CreateDirectory(ApelidosFile);

        var reply = await _handler.HandleAsync(TextUpdate("Pagar luz #financas"), CancellationToken.None);

        Assert.Equal(Resposta.Texto("✅ Nota criada · Financas · novo Hub: Financas"), reply);
        AssertNoteExists("2026-10-08 1432 - Pagar luz.md");
    }
}
