using Telegram.Bot.Types;

namespace MarvimAssistant.Tests;

public sealed partial class TelegramUpdateHandlerTests
{
    private string HubsFolder => Path.Combine(_vault, "Hubs");

    [Fact]
    public async Task Categoria_nova_cria_o_Hub_e_a_resposta_avisa()
    {
        var reply = await _handler.HandleAsync(TextUpdate("Pagar conta de luz #financas"), CancellationToken.None);

        Assert.Equal(Resposta.Texto("✅ Nota criada · Financas · novo Hub: Financas"), reply);
        Assert.Equal(
            "---\ntags: [hub]\n---\n\n# Financas\n",
            await File.ReadAllTextAsync(Path.Combine(HubsFolder, "Financas.md")));
    }

    [Fact]
    public async Task Varias_Categorias_novas_criam_um_Hub_para_cada_uma()
    {
        var reply = await _handler.HandleAsync(TextUpdate("reunião #trabalho #familia"), CancellationToken.None);

        Assert.Equal(Resposta.Texto("✅ Nota criada · Trabalho, Familia · novo Hub: Trabalho, Familia"), reply);
        Assert.Equal(["Familia.md", "Trabalho.md"], Directory.GetFiles(HubsFolder).Select(f => Path.GetFileName(f)).Order().ToArray());
    }

    [Fact]
    public async Task Hub_que_ja_existe_na_pasta_de_Hubs_nunca_e_alterado()
    {
        Directory.CreateDirectory(HubsFolder);
        var hubPath = Path.Combine(HubsFolder, "Finanças.md");
        const string myContent = "---\ntags: [hub, dinheiro]\n---\n\n# Finanças\n\nMeu orçamento do mês.\n";
        await File.WriteAllTextAsync(hubPath, myContent);

        var reply = await _handler.HandleAsync(TextUpdate("Pagar luz #Finanças"), CancellationToken.None);

        Assert.Equal(Resposta.Texto("✅ Nota criada · Finanças"), reply);
        Assert.Equal(myContent, await File.ReadAllTextAsync(hubPath));
        Assert.Single(Directory.GetFiles(HubsFolder));
    }

    [Theory]
    [InlineData("Projetos/finanças.md")]
    [InlineData("Áreas/Pessoal/FINANÇAS.md")]
    [InlineData("Finanças.md")]
    public async Task Nota_com_o_nome_do_Hub_em_qualquer_pasta_do_Vault_evita_criar_outro(string existingNota)
    {
        var existingPath = Path.Combine(_vault, existingNota.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(existingPath)!);
        await File.WriteAllTextAsync(existingPath, "minha nota");

        var reply = await _handler.HandleAsync(TextUpdate("Pagar luz #Finanças"), CancellationToken.None);

        Assert.Equal(Resposta.Texto("✅ Nota criada · Finanças"), reply);
        Assert.False(Directory.Exists(HubsFolder));
        Assert.Equal("minha nota", await File.ReadAllTextAsync(existingPath));
    }

    [Fact]
    public async Task Nota_escondida_na_pasta_de_configuracao_nao_conta_como_Hub()
    {
        Directory.CreateDirectory(Path.Combine(_vault, ".obsidian"));
        await File.WriteAllTextAsync(Path.Combine(_vault, ".obsidian", "Financas.md"), "configuração");

        var reply = await _handler.HandleAsync(TextUpdate("Pagar luz #financas"), CancellationToken.None);

        Assert.Equal(Resposta.Texto("✅ Nota criada · Financas · novo Hub: Financas"), reply);
        Assert.True(File.Exists(Path.Combine(HubsFolder, "Financas.md")));
    }

    [Fact]
    public async Task Nota_de_Apelidos_nunca_e_alterada_nem_vira_Hub()
    {
        Directory.CreateDirectory(HubsFolder);
        var apelidosPath = Path.Combine(HubsFolder, "_apelidos.md");
        await File.WriteAllTextAsync(apelidosPath, "financas = Finanças\n");

        var reply = await _handler.HandleAsync(TextUpdate("teste #_apelidos"), CancellationToken.None);

        Assert.Equal(Resposta.Texto("✅ Nota criada · _apelidos"), reply);
        Assert.Equal("financas = Finanças\n", await File.ReadAllTextAsync(apelidosPath));
        Assert.Single(Directory.GetFiles(HubsFolder));
    }

    [Fact]
    public async Task Nota_na_lixeira_do_Obsidian_nao_conta_como_Hub()
    {
        Directory.CreateDirectory(Path.Combine(_vault, ".trash"));
        await File.WriteAllTextAsync(Path.Combine(_vault, ".trash", "Financas.md"), "apagada");

        var reply = await _handler.HandleAsync(TextUpdate("Pagar luz #financas"), CancellationToken.None);

        Assert.Equal(Resposta.Texto("✅ Nota criada · Financas · novo Hub: Financas"), reply);
    }

    [Theory]
    [InlineData("con")]
    [InlineData("nul")]
    [InlineData("aux")]
    [InlineData("prn")]
    [InlineData("com1")]
    [InlineData("lpt1")]
    public async Task Resposta_so_diz_novo_Hub_se_o_arquivo_do_Hub_existe_mesmo_com_nome_reservado_do_Windows(string category)
    {
        var hubName = char.ToUpperInvariant(category[0]) + category[1..];

        var reply = await _handler.HandleAsync(TextUpdate($"teste #{category}"), CancellationToken.None);

        var hubFileExists = File.Exists(Path.Combine(HubsFolder, $"{hubName}.md"));
        Assert.Equal(hubFileExists, reply.Envio!.Texto.Contains("novo Hub"));
        AssertNoteExists($"2026-10-08 1432 - teste.md");
    }

    [Fact]
    public async Task Mensagem_sem_Categoria_nao_cria_a_pasta_de_Hubs()
    {
        await _handler.HandleAsync(TextUpdate("Comprar leite e pão"), CancellationToken.None);

        Assert.False(Directory.Exists(HubsFolder));
    }

    [Fact]
    public async Task Falha_ao_criar_o_Hub_nao_impede_a_Nota_nem_muda_a_resposta_de_sucesso()
    {
        // Um arquivo ocupando o lugar da pasta Hubs impede a criação do Hub de verdade.
        await File.WriteAllTextAsync(HubsFolder, "não sou uma pasta");

        var reply = await _handler.HandleAsync(TextUpdate("Pagar luz #financas"), CancellationToken.None);

        Assert.Equal(Resposta.Texto("✅ Nota criada · Financas"), reply);
        AssertNoteExists("2026-10-08 1432 - Pagar luz.md");
    }

    [Fact]
    public async Task Nota_que_nao_foi_gravada_nao_cria_Hub()
    {
        await File.WriteAllTextAsync(Inbox, "não sou uma pasta");

        var reply = await _handler.HandleAsync(TextUpdate("Pagar luz #financas"), CancellationToken.None);

        Assert.Equal(Resposta.Texto("❌ Erro ao salvar nota"), reply);
        Assert.False(Directory.Exists(HubsFolder));
    }

    [Fact]
    public async Task Duplicata_nao_cria_Nota_nem_Hub_de_novo_se_ele_ja_existe()
    {
        var update = TextUpdate("Pagar luz #financas", messageId: 9);
        await _handler.HandleAsync(update, CancellationToken.None);

        var reply = await _handler.HandleAsync(update, CancellationToken.None);

        Assert.Equal(Resposta.Texto("✅ Nota criada · Financas"), reply);
        Assert.Single(InboxFiles());
        Assert.Single(Directory.GetFiles(HubsFolder));
    }

    [Fact]
    public async Task Duplicata_recria_o_Hub_que_o_usuario_apagou_no_meio_tempo()
    {
        var update = TextUpdate("Pagar luz #financas", messageId: 9);
        await _handler.HandleAsync(update, CancellationToken.None);
        File.Delete(Path.Combine(HubsFolder, "Financas.md"));

        var reply = await _handler.HandleAsync(update, CancellationToken.None);

        Assert.Equal(Resposta.Texto("✅ Nota criada · Financas · novo Hub: Financas"), reply);
        Assert.Single(InboxFiles());
        Assert.True(File.Exists(Path.Combine(HubsFolder, "Financas.md")));
    }
}
