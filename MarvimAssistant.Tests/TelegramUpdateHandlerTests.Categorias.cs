using Microsoft.Extensions.Logging.Abstractions;
using Telegram.Bot.Types;

namespace MarvimAssistant.Tests;

public sealed partial class TelegramUpdateHandlerTests
{
    [Fact]
    public async Task Hashtag_vira_tag_e_Wikilink_no_frontmatter_e_o_corpo_fica_intacto()
    {
        const string text = "Pagar conta de luz #financas";

        var reply = await _handler.HandleAsync(TextUpdate(text), CancellationToken.None);

        Assert.Equal(Resposta.Texto("✅ Nota criada · Financas · novo Hub: Financas"), reply);
        var path = AssertNoteExists("2026-10-08 1432 - Pagar conta de.md");
        Assert.Equal(
            "---\ncreated: 2026-10-08T14:32:05+01:00\nsource: telegram\ntelegram_message_id: 1234\n" +
            "tags: [financas]\ncategorias: [\"[[Financas]]\"]\n---\n\n" + text,
            await File.ReadAllTextAsync(path));
    }

    [Fact]
    public async Task Hashtags_no_comeco_nao_entram_no_titulo()
    {
        await _handler.HandleAsync(TextUpdate("#financas #contas pagar conta de luz"), CancellationToken.None);

        AssertNoteExists("2026-10-08 1432 - pagar conta de.md");
    }

    [Fact]
    public async Task Mensagem_so_com_hashtags_vira_Nota_sem_titulo_mas_com_as_Categorias()
    {
        var reply = await _handler.HandleAsync(TextUpdate("#financas #trabalho"), CancellationToken.None);

        Assert.Equal(Resposta.Texto("✅ Nota criada · Financas, Trabalho · novo Hub: Financas, Trabalho"), reply);
        var path = AssertNoteExists("2026-10-08 1432.md");
        Assert.Contains("tags: [financas, trabalho]\n", await File.ReadAllTextAsync(path));
    }

    [Fact]
    public async Task Categoria_repetida_ou_com_outra_grafia_e_a_mesma_e_vale_a_ordem_da_primeira_aparicao()
    {
        var reply = await _handler.HandleAsync(
            TextUpdate("#Finanças e depois #trabalho, #financas de novo e #FINANCAS"), CancellationToken.None);

        Assert.Equal(Resposta.Texto("✅ Nota criada · Finanças, Trabalho · novo Hub: Finanças, Trabalho"), reply);
        var path = Assert.Single(Directory.GetFiles(Inbox));
        var content = await File.ReadAllTextAsync(path);
        Assert.Contains("tags: [financas, trabalho]\n", content);
        Assert.Contains("categorias: [\"[[Finanças]]\", \"[[Trabalho]]\"]\n", content);
    }

    [Theory]
    [InlineData("Estou aprendendo C# hoje")]
    [InlineData("veja site.com/#ancora agora")]
    [InlineData("ficaram #123 candidatos")]
    [InlineData("entre parênteses (#financas) não conta")]
    [InlineData("sozinho # no meio")]
    [InlineData("colado a#financas fora")]
    public async Task Texto_que_nao_e_hashtag_nao_cria_Categoria(string text)
    {
        var reply = await _handler.HandleAsync(TextUpdate(text), CancellationToken.None);

        Assert.Equal(Resposta.Texto("✅ Nota criada"), reply);
        var path = Assert.Single(Directory.GetFiles(Inbox));
        var content = await File.ReadAllTextAsync(path);
        Assert.DoesNotContain("tags:", content);
        Assert.DoesNotContain("categorias:", content);
        Assert.EndsWith("---\n\n" + text, content);
    }

    [Theory]
    [InlineData("#trabalho/projeto-x preparar relatório", "Trabalho", "trabalho")]
    [InlineData("preparar relatório #trabalho.", "Trabalho", "trabalho")]
    [InlineData("linha um\n#trabalho linha dois", "Trabalho", "trabalho")]
    [InlineData("anotar #ideia_boa agora", "Ideia_boa", "ideia_boa")]
    [InlineData("anotar #pós-venda agora", "Pós-venda", "pos-venda")]
    public async Task Hashtag_termina_no_primeiro_caractere_invalido_e_vale_em_qualquer_posicao(string text, string hubName, string key)
    {
        var reply = await _handler.HandleAsync(TextUpdate(text), CancellationToken.None);

        Assert.Equal(Resposta.Texto($"✅ Nota criada · {hubName} · novo Hub: {hubName}"), reply);
        var content = await File.ReadAllTextAsync(Assert.Single(Directory.GetFiles(Inbox)));
        Assert.Contains($"tags: [{key}]\n", content);
        Assert.Contains($"categorias: [\"[[{hubName}]]\"]\n", content);
    }

    [Theory]
    [InlineData("#true", "tags: [\"true\"]\n")]
    [InlineData("#Null", "tags: [\"null\"]\n")]
    [InlineData("#sim #yes", "tags: [sim, \"yes\"]\n")]
    [InlineData("#1e3", "tags: [\"1e3\"]\n")]
    [InlineData("#0x1f", "tags: [\"0x1f\"]\n")]
    [InlineData("#2024q1", "tags: [\"2024q1\"]\n")]
    [InlineData("#-extra", "tags: [\"-extra\"]\n")]
    public async Task Tag_que_o_YAML_leria_como_booleano_nulo_ou_numero_vai_entre_aspas(string text, string expectedTagsLine)
    {
        await _handler.HandleAsync(TextUpdate(text), CancellationToken.None);

        Assert.Contains(expectedTagsLine, await ReadOnlyNotaAsync());
    }

    private async Task<string> ReadOnlyNotaAsync() =>
        await File.ReadAllTextAsync(Assert.Single(Directory.GetFiles(Inbox)));

    [Fact]
    public async Task Duplicata_e_detectada_mesmo_com_o_frontmatter_maior_que_o_que_o_bot_grava()
    {
        // Uma Nota cujo frontmatter ganhou outras propriedades (editadas no Obsidian) antes do id da mensagem.
        Directory.CreateDirectory(Inbox);
        await File.WriteAllTextAsync(
            Path.Combine(Inbox, "2026-10-08 1432 - Pagar conta de.md"),
            "---\ncreated: 2026-10-08T14:32:05+01:00\nsource: telegram\nstatus: revisada\nprioridade: alta\n" +
            "aliases: [conta de luz]\ntelegram_message_id: 77\ntags: [financas]\n---\n\nPagar conta de luz #financas");

        var reply = await _handler.HandleAsync(TextUpdate("Pagar conta de luz #financas", messageId: 77), CancellationToken.None);

        Assert.Equal(Resposta.Texto("✅ Nota criada · Financas · novo Hub: Financas"), reply);
        Assert.Single(InboxFiles());
    }

    [Fact]
    public async Task Linha_de_id_no_corpo_da_Nota_nao_conta_como_duplicata()
    {
        Directory.CreateDirectory(Inbox);
        await File.WriteAllTextAsync(
            Path.Combine(Inbox, "2026-10-08 1000 - Outra nota.md"),
            "---\ncreated: 2026-10-08T10:00:00+01:00\nsource: telegram\ntelegram_message_id: 5\n---\n\ntelegram_message_id: 88");

        await _handler.HandleAsync(TextUpdate("Mensagem nova", messageId: 88), CancellationToken.None);

        Assert.Equal(2, InboxFiles().Length);
    }
}
