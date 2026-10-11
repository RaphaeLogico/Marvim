using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace MarvimAssistant.Tests;

public sealed partial class TelegramUpdateHandlerTests
{
    private static readonly byte[] BigPhoto = [0xFF, 0xD8, 0xFF, 0xE0, 0x01, 0x02, 0x03, 0x04];

    private string AnexosFolder => Path.Combine(_vault, "Anexos");

    private string[] AnexoFiles() =>
        Directory.Exists(AnexosFolder)
            ? Directory.GetFiles(AnexosFolder).Select(f => Path.GetFileName(f)).Order(StringComparer.Ordinal).ToArray()
            : [];

    /// <summary>Uma foto como o Telegram a entrega: vários tamanhos (aqui fora de ordem), e a legenda opcional.</summary>
    private Update PhotoUpdate(
        string? caption = null, int messageId = 1234, long fromUserId = AllowedUserId, ChatType chatType = ChatType.Private, long bigFileSize = 200_000,
        string bigFileId = "photo-big", string? mediaGroupId = null)
    {
        _arquivos.With("photo-small", 0x01).With("photo-medium", 0x02, 0x02);
        if (bigFileId == "photo-big")
            _arquivos.With("photo-big", BigPhoto);

        var update = NonTextUpdate(m =>
        {
            m.Photo =
            [
                new PhotoSize { FileId = "photo-medium", FileUniqueId = "u2", Width = 320, Height = 240, FileSize = 20_000 },
                new PhotoSize { FileId = bigFileId, FileUniqueId = "u3", Width = 1280, Height = 960, FileSize = bigFileSize },
                new PhotoSize { FileId = "photo-small", FileUniqueId = "u1", Width = 90, Height = 68, FileSize = 1_000 },
            ];
            m.Caption = caption;
            m.MediaGroupId = mediaGroupId;
        }, fromUserId, chatType);
        update.Message!.Id = messageId;
        return update;
    }

    private Task<Resposta> SendPhoto(string? caption = null, int messageId = 1234) =>
        _handler.HandleAsync(PhotoUpdate(caption, messageId), CancellationToken.None);

    [Fact]
    public async Task Foto_com_legenda_vira_Nota_com_o_Anexo_na_pasta_Anexos()
    {
        var reply = await SendPhoto("Recibo do mercado");

        Assert.Equal(Resposta.Texto("✅ Nota criada"), reply);
        var note = AssertNoteExists("2026-10-08 1432 - Recibo do mercado.md");
        Assert.Equal(
            "---\ncreated: 2026-10-08T14:32:05+01:00\nsource: telegram\ntelegram_message_id: 1234\n---\n\n" +
            "Recibo do mercado\n\n![[Anexos/2026-10-08 1432 - Recibo do mercado.jpg]]",
            await File.ReadAllTextAsync(note));
        Assert.Equal(["2026-10-08 1432 - Recibo do mercado.jpg"], AnexoFiles());
        Assert.Equal(BigPhoto, await File.ReadAllBytesAsync(Path.Combine(AnexosFolder, "2026-10-08 1432 - Recibo do mercado.jpg")));
    }

    [Fact]
    public async Task Foto_sem_legenda_vira_Nota_chamada_Imagem_so_com_a_imagem_no_corpo()
    {
        var reply = await SendPhoto();

        Assert.Equal(Resposta.Texto("✅ Nota criada"), reply);
        var note = AssertNoteExists("2026-10-08 1432 - Imagem.md");
        Assert.Equal(
            "---\ncreated: 2026-10-08T14:32:05+01:00\nsource: telegram\ntelegram_message_id: 1234\n---\n\n" +
            "![[Anexos/2026-10-08 1432 - Imagem.jpg]]",
            await File.ReadAllTextAsync(note));
        Assert.Equal(["2026-10-08 1432 - Imagem.jpg"], AnexoFiles());
    }

    [Fact]
    public async Task Foto_baixa_o_maior_tamanho_e_so_ele()
    {
        await SendPhoto("Recibo");

        Assert.Equal(["photo-big"], _arquivos.Downloads);
    }

    [Fact]
    public async Task Hashtag_na_legenda_vira_Categoria_com_Hub_e_a_Nota_se_chama_Imagem()
    {
        var reply = await SendPhoto("#financas");

        Assert.Equal(Resposta.Texto("✅ Nota criada · Financas · novo Hub: Financas"), reply);
        var note = AssertNoteExists("2026-10-08 1432 - Imagem.md");
        Assert.Equal(
            "---\ncreated: 2026-10-08T14:32:05+01:00\nsource: telegram\ntelegram_message_id: 1234\n" +
            "tags: [financas]\ncategorias: [\"[[Financas]]\"]\n---\n\n#financas\n\n![[Anexos/2026-10-08 1432 - Imagem.jpg]]",
            await File.ReadAllTextAsync(note));
        Assert.True(File.Exists(Path.Combine(_vault, "Hubs", "Financas.md")));
    }

    [Fact]
    public async Task Duas_fotos_com_o_mesmo_nome_nao_se_sobrescrevem_e_cada_Nota_aponta_para_o_seu_Anexo()
    {
        _arquivos.With("photo-big", BigPhoto);
        await SendPhoto("Recibo", messageId: 1);
        await _handler.HandleAsync(PhotoUpdate("Recibo", messageId: 2), CancellationToken.None);

        Assert.Equal(["2026-10-08 1432 - Recibo (2).jpg", "2026-10-08 1432 - Recibo.jpg"], AnexoFiles());
        Assert.EndsWith("![[Anexos/2026-10-08 1432 - Recibo.jpg]]", await File.ReadAllTextAsync(AssertNoteExists("2026-10-08 1432 - Recibo.md")));
        Assert.EndsWith("![[Anexos/2026-10-08 1432 - Recibo (2).jpg]]", await File.ReadAllTextAsync(AssertNoteExists("2026-10-08 1432 - Recibo (2).md")));
    }

    [Fact]
    public async Task Legenda_que_comeca_com_barra_nao_e_comando_e_vira_Nota_normal()
    {
        var reply = await SendPhoto("/lembrete Ligar pro banco");

        Assert.Equal(Resposta.Texto("✅ Nota criada"), reply);
        AssertNoteExists("2026-10-08 1432 - lembrete Ligar pro.md");
        Assert.False(Directory.Exists(LembretesFolder));
    }

    [Fact]
    public async Task Falha_ao_gravar_a_Nota_apaga_o_Anexo_para_nao_deixar_imagem_orfa()
    {
        await File.WriteAllTextAsync(Path.Combine(_vault, "inbox"), "um arquivo no lugar da pasta");

        var reply = await SendPhoto("Recibo");

        Assert.Equal(Resposta.Texto("❌ Erro ao salvar nota"), reply);
        Assert.Empty(AnexoFiles());
    }

    [Fact]
    public async Task Falha_ao_baixar_a_imagem_responde_erro_sem_Nota_nem_Anexo()
    {
        _arquivos.Failure = (_, _) => new HttpRequestException("rede caiu");

        var reply = await SendPhoto("Recibo");

        Assert.Equal(Resposta.Texto("❌ Erro ao salvar nota"), reply);
        Assert.Empty(InboxFiles());
        Assert.Empty(AnexoFiles());
    }

    [Fact]
    public async Task Foto_reprocessada_depois_de_uma_queda_nao_baixa_nem_grava_de_novo()
    {
        await SendPhoto("Recibo");

        var again = await SendPhoto("Recibo");

        Assert.Equal(Resposta.Texto("✅ Nota criada"), again);
        Assert.Single(InboxFiles());
        Assert.Single(AnexoFiles());
        Assert.Single(_arquivos.Downloads);
    }

    [Fact]
    public async Task Foto_de_outro_usuario_ou_fora_de_chat_privado_e_ignorada_sem_baixar_nada()
    {
        var stranger = await _handler.HandleAsync(PhotoUpdate("Recibo", fromUserId: 999), CancellationToken.None);
        var group = await _handler.HandleAsync(PhotoUpdate("Recibo", chatType: ChatType.Group), CancellationToken.None);

        Assert.Equal(Resposta.Nenhuma, stranger);
        Assert.Equal(Resposta.Nenhuma, group);
        Assert.Empty(_arquivos.Downloads);
        Assert.Empty(AnexoFiles());
    }


    [Fact]
    public async Task Desligar_no_meio_do_download_deixa_a_excecao_passar_sem_Nota_nem_Anexo_parcial()
    {
        using var shutdown = new CancellationTokenSource();
        _arquivos.Failure = (_, _) =>
        {
            shutdown.Cancel();
            return new OperationCanceledException(shutdown.Token);
        };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _handler.HandleAsync(PhotoUpdate("Recibo"), shutdown.Token));

        Assert.Empty(InboxFiles());
        Assert.Empty(AnexoFiles());
    }

    [Fact]
    public async Task Desligar_depois_do_download_e_antes_da_Nota_apaga_o_Anexo_e_deixa_a_excecao_passar()
    {
        using var shutdown = new CancellationTokenSource();
        _arquivos.AfterDownload = _ => shutdown.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _handler.HandleAsync(PhotoUpdate("Recibo"), shutdown.Token));

        Assert.Empty(InboxFiles());
        Assert.Empty(AnexoFiles());
    }

    [Fact]
    public async Task Anexo_com_o_nome_ocupado_ganha_sufixo_sem_a_Nota_mudar_de_nome()
    {
        Directory.CreateDirectory(AnexosFolder);
        await File.WriteAllBytesAsync(Path.Combine(AnexosFolder, "2026-10-08 1432 - Recibo.jpg"), [0x00]);

        await SendPhoto("Recibo");

        AssertNoteExists("2026-10-08 1432 - Recibo.md");
        Assert.EndsWith("![[Anexos/2026-10-08 1432 - Recibo (2).jpg]]", await File.ReadAllTextAsync(Path.Combine(Inbox, "2026-10-08 1432 - Recibo.md")));
        Assert.Equal([0x00], await File.ReadAllBytesAsync(Path.Combine(AnexosFolder, "2026-10-08 1432 - Recibo.jpg")));
    }

    [Fact]
    public async Task Nota_com_o_nome_ocupado_ganha_sufixo_sem_o_Anexo_mudar_de_nome()
    {
        Directory.CreateDirectory(Inbox);
        await File.WriteAllTextAsync(Path.Combine(Inbox, "2026-10-08 1432 - Recibo.md"), "uma Nota minha");

        await SendPhoto("Recibo");

        Assert.Equal(["2026-10-08 1432 - Recibo.jpg"], AnexoFiles());
        Assert.EndsWith("![[Anexos/2026-10-08 1432 - Recibo.jpg]]", await File.ReadAllTextAsync(AssertNoteExists("2026-10-08 1432 - Recibo (2).md")));
        Assert.Equal("uma Nota minha", await File.ReadAllTextAsync(AssertNoteExists("2026-10-08 1432 - Recibo.md")));
    }

    [Fact]
    public async Task Apelido_vale_para_a_Hashtag_da_legenda()
    {
        await WriteApelidosAsync("financas = Finanças\n");

        var reply = await SendPhoto("Recibo #financas");

        Assert.Equal(Resposta.Texto("✅ Nota criada · Finanças · novo Hub: Finanças"), reply);
        Assert.Contains("categorias: [\"[[Finanças]]\"]", await File.ReadAllTextAsync(AssertNoteExists("2026-10-08 1432 - Recibo.md")));
    }

    [Fact]
    public async Task Legenda_so_com_caracteres_proibidos_no_titulo_tambem_chama_Imagem()
    {
        await SendPhoto("???");

        Assert.EndsWith("???\n\n![[Anexos/2026-10-08 1432 - Imagem.jpg]]", await File.ReadAllTextAsync(AssertNoteExists("2026-10-08 1432 - Imagem.md")));
    }

    [Fact]
    public async Task Fotos_do_mesmo_tamanho_em_pixels_desempatam_pelo_maior_arquivo()
    {
        _arquivos.With("same-small", 0x01).With("same-big", 0x02, 0x02);
        var update = NonTextUpdate(m => m.Photo =
        [
            new PhotoSize { FileId = "same-small", FileUniqueId = "u1", Width = 800, Height = 600, FileSize = 10_000 },
            new PhotoSize { FileId = "same-big", FileUniqueId = "u2", Width = 800, Height = 600, FileSize = 90_000 },
        ]);

        await _handler.HandleAsync(update, CancellationToken.None);

        Assert.Equal(["same-big"], _arquivos.Downloads);
    }

    [Fact]
    public async Task Vault_inexistente_responde_erro_sem_criar_o_Vault_nem_baixar_nada()
    {
        Directory.Delete(_vault, recursive: true);

        var reply = await SendPhoto("Recibo");

        Assert.Equal(Resposta.Texto("❌ Erro ao salvar nota"), reply);
        Assert.False(Directory.Exists(_vault));
        Assert.Empty(_arquivos.Downloads);
    }
}
